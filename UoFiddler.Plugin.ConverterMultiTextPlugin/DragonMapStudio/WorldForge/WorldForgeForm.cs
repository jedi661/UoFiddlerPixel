// /***************************************************************************
//  *
//  * WorldForge – window: element list, settings, preview, phases, log; hands the finished world to Dragon Map Studio.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WorldForgeForm : Form
    {
        /// <summary>Hands a finished world to the studio (colour map, statics layer, name, then build MUL).</summary>
        public delegate void ResultHandler(IndexedMap map, StaticsLayer layer, string name, bool buildMul, Action<BuildOptions> adjustBuild, List<int[]> coastPlan);

        private readonly Func<DragonRuleSet> _rules;
        private readonly Func<IndexedMap> _studioMap;
        private readonly ResultHandler _result;

        private WfProject _project = new WfProject();
        private string _projectFile;
        private bool _dirty;

        private readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
        private readonly PropertyGrid _featureGrid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, HelpVisible = true };
        private readonly PropertyGrid _projectGrid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, HelpVisible = true };
        private readonly DataGridView _floraGrid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = true, AllowUserToDeleteRows = true, AutoGenerateColumns = false, RowHeadersWidth = 24 };
        private readonly WfPreviewControl _preview = new WfPreviewControl { Dock = DockStyle.Fill };
        private readonly ListBox _log = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, Font = new Font("Consolas", 9f) };
        private readonly ToolStripProgressBar _progress = new ToolStripProgressBar { Width = 160 };
        private readonly ToolStripStatusLabel _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ToolStripStatusLabel _pos = new ToolStripStatusLabel { Width = 120 };
        private readonly ToolStripComboBox _view = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly ToolStripButton _auto = new ToolStripButton("Auto-Vorschau") { CheckOnClick = true, Checked = true };
        private readonly ToolStripButton _showFixes = new ToolStripButton("Korrekturen zeigen") { CheckOnClick = true, ToolTipText = "Magenta = vom Korrektur-Lauf geändert, Türkis = Küstenlinie (abgesenkt, Wasser-Statics)." };
        private readonly ToolStripDropDownButton _phases = new ToolStripDropDownButton("Phasen");
        private readonly ToolStripButton _cancel = new ToolStripButton("Abbrechen") { Enabled = false };
        private ToolStripButton _take;
        private ToolStripButton _takeBuild;
        private readonly System.Windows.Forms.Timer _debounce = new System.Windows.Forms.Timer { Interval = 700 };
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly TabPage _tabFeature = new TabPage("Element");

        private WfPhases _enabledPhases = WfPhases.All;
        private CancellationTokenSource _cts;
        private WfWorld _world;
        private IndexedMap _worldMap;
        private bool _worldIsFull;
        private bool _busy;
        private int _previewSize = 900;

        public WorldForgeForm(Func<DragonRuleSet> rules, Func<IndexedMap> studioMap, ResultHandler result)
        {
            _rules = rules;
            _studioMap = studioMap;
            _result = result;
            Text = "WorldForge – Welt-Generator";
            Width = 1500;
            Height = 950;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            BuildUi();
            NewArchipelago(true);
            _dirty = false;
            UpdateTitle();
        }

        // ================================================================== layout

        private void BuildUi()
        {
            var tool = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
            var mnuNew = new ToolStripDropDownButton("Neu");
            mnuNew.DropDownItems.Add("Aus Welt-Rezept … (Anzahl / Größe / Form der Inseln, Themen, Berge, Flüsse, Städte, Dungeons, Vorlagen)", null, (s, e) => OpenRecipe());
            mnuNew.DropDownItems.Add(new ToolStripSeparator());
            mnuNew.DropDownItems.Add("Zufalls-Archipel (wie 'Sundered Sea', mit Dungeon-Bereich)", null, (s, e) => { if (ConfirmDiscard()) { NewArchipelago(true); } });
            mnuNew.DropDownItems.Add("Zufalls-Archipel ohne Dungeons", null, (s, e) => { if (ConfirmDiscard()) { NewArchipelago(false); } });
            mnuNew.DropDownItems.Add("Neuer Seed (gleiche Elemente, andere Küsten / Flüsse / Wälder)", null, (s, e) => Reroll());
            mnuNew.DropDownItems.Add(new ToolStripSeparator());
            mnuNew.DropDownItems.Add("Leere Welt (nur Meer)", null, (s, e) => { if (ConfirmDiscard()) { NewEmpty(); } });
            mnuNew.DropDownItems.Add("Aus Skizze / Bild …", null, (s, e) => { if (ConfirmDiscard()) { NewFromSketch(); } });
            mnuNew.DropDownItems.Add("Aus der aktuellen Karte in Dragon Map Studio", null, (s, e) => { if (ConfirmDiscard()) { NewFromStudio(); } });
            tool.Items.Add(mnuNew);
            tool.Items.Add(new ToolStripButton("Öffnen …", null, (s, e) => OpenProject()));
            tool.Items.Add(new ToolStripButton("Speichern", null, (s, e) => SaveProject(false)));
            tool.Items.Add(new ToolStripButton("Speichern unter …", null, (s, e) => SaveProject(true)));
            tool.Items.Add(new ToolStripSeparator());
            tool.Items.Add(new ToolStripButton("Meine Sets", null, (s, e) => OpenSets()) { ToolTipText = "Deine Farb-Stempel, Vorlagen und Streu-Sets aus Dragon: markieren und per Klick in die Vorschau setzen (oder zufällig verteilen)." });
            tool.Items.Add(new ToolStripButton("Welt-Rezept", null, (s, e) => OpenRecipe()) { ToolTipText = "Welt aus einem Rezept: wie viele Kontinente / Inseln / Eilande, Größe, Form (rund, länglich, lang und schmal, zerklüftet, Ring, Atoll, Vulkan), Themen, Berge, Flüsse, Seen, Städte, Dungeons, eigene Vorlagen – speichern und wieder laden." });
            tool.Items.Add(new ToolStripButton("Küste / Test-Insel", null, (s, e) => ShowCoastStyles())
            {
                ToolTipText = "Küsten-Stile ansehen (Test-Insel + Erklärung) und die Test-Insel mit einem Küsten-Bereich in die Welt setzen. Stile mischen: Bereich mit Strg + Ziehen markieren ▸ Rechtsklick ▸ Küste."
            });
            tool.Items.Add(new ToolStripButton("Vorschau (F5)", null, (s, e) => StartPreview()));
            tool.Items.Add(new ToolStripButton("Aufbau zeigen", null, (s, e) => ShowBuildUp()) { ToolTipText = "Die Vorschau Schritt für Schritt: Grund → Wasser → Orte & Wege → Bewuchs → Höhlen & Dungeons." });
            tool.Items.Add(new ToolStripButton("Welt bauen (F6)", null, (s, e) => StartFull()) { Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold) });
            foreach (var (phase, name) in WfForge.PhaseNames)
            {
                var item = new ToolStripMenuItem(name) { Checked = true, CheckOnClick = true, Tag = phase, Enabled = phase != WfPhases.Ground };
                item.CheckedChanged += (s, e) =>
                {
                    _enabledPhases = item.Checked ? _enabledPhases | phase : _enabledPhases & ~phase;
                    ScheduleAutoPreview();
                };
                _phases.DropDownItems.Add(item);
            }
            tool.Items.Add(_phases);
            tool.Items.Add(_cancel);
            _cancel.Click += (s, e) => _cts?.Cancel();
            tool.Items.Add(new ToolStripSeparator());
            _take = new ToolStripButton("Ins Studio übernehmen", null, (s, e) => TakeOver(false)) { Enabled = false, ToolTipText = "Farbkarte + Statics-Ebene in Dragon Map Studio öffnen (gebaute Welt)." };
            _takeBuild = new ToolStripButton("Übernehmen + MUL bauen", null, (s, e) => TakeOver(true)) { Enabled = false, ToolTipText = "Wie Übernehmen, danach baut Dragon Map Studio die MUL-Dateien." };
            tool.Items.Add(_take);
            tool.Items.Add(_takeBuild);
            tool.Items.Add(new ToolStripSeparator());
            var extras = new ToolStripDropDownButton("Extras");
            extras.DropDownItems.Add("UO-Karte als Grundlage öffnen (map#.mul / .uop) …", null, (s, e) => { if (ConfirmDiscard()) { OpenMulMap(); } });
            extras.DropDownItems.Add("Stil aus der gebauten Welt lernen (Pflanzen, Küste, Flachwasser) …", null, (s, e) => LearnStyle());
            extras.DropDownItems.Add("Stil anwenden …", null, (s, e) => ApplyStyle());
            extras.DropDownItems.Add(new ToolStripSeparator());
            extras.DropDownItems.Add("Vorlage aus der Auswahl speichern (Strg + Ziehen in der Vorschau) …", null, (s, e) => SaveTemplate(_preview.Selection));
            extras.DropDownItems.Add("Vorlage einsetzen …", null, (s, e) => InsertTemplate(null));
            extras.DropDownItems.Add(new ToolStripSeparator());
            extras.DropDownItems.Add("Gelände-Legende als PNG speichern (für Skizzen) …", null, (s, e) => SaveLegend());
            extras.DropDownItems.Add("Vorschau als PNG speichern …", null, (s, e) => SavePreviewPng());
            extras.DropDownItems.Add("Farbkarte (BMP/PNG) + Statics-Ebene speichern …", null, (s, e) => ExportFiles());
            tool.Items.Add(extras);
            tool.Items.Add(new ToolStripButton("Selbsttest (Bilder + Bericht)", null, (s, e) => RunSelfCheck())
            {
                ToolTipText = "Baut typische Stellen (Küsten in 8 Richtungen, Mündung, Stadt, Berg) mit dem Compiler, prüft sie, macht Bilder der CGI-Ansicht, " +
                              "lädt Galerie-Bilder zum Vergleich und packt alles in ein ZIP zum Schicken."
            });
            tool.Items.Add(new ToolStripButton("Hilfe (F1)", null, (s, e) => ShowHelp()));

            // left: elements + settings
            var addBar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
            var add = new ToolStripDropDownButton("+ Element");
            foreach (WfFeatureKind k in Enum.GetValues(typeof(WfFeatureKind)))
            {
                WfFeatureKind kind = k;
                add.DropDownItems.Add(WfModelText.KindName(kind), null, (s, e) => AddFeature(kind, null));
            }
            addBar.Items.Add(add);
            addBar.Items.Add(new ToolStripButton("Kopie", null, (s, e) => DuplicateFeature()));
            addBar.Items.Add(new ToolStripButton("Löschen", null, (s, e) => DeleteFeature()));
            addBar.Items.Add(new ToolStripButton("▲", null, (s, e) => MoveFeature(-1)));
            addBar.Items.Add(new ToolStripButton("▼", null, (s, e) => MoveFeature(1)));
            var listPanel = new Panel { Dock = DockStyle.Fill };
            listPanel.Controls.Add(_list);
            listPanel.Controls.Add(addBar);
            _list.SelectedIndexChanged += (s, e) => SelectFeature(_list.SelectedItem as WfFeature, false);

            _tabFeature.Controls.Add(_featureGrid);
            var tabProject = new TabPage("Welt & Phasen");
            tabProject.Controls.Add(_projectGrid);
            var tabFlora = new TabPage("Bewuchs-Regeln");
            tabFlora.Controls.Add(_floraGrid);
            _tabs.TabPages.Add(_tabFeature);
            _tabs.TabPages.Add(tabProject);
            _tabs.TabPages.Add(tabFlora);
            _featureGrid.PropertyValueChanged += (s, e) =>
            {
                if (_list.SelectedIndex >= 0)
                {
                    _list.Items[_list.SelectedIndex] = _list.SelectedItem;
                }
                _tabFeature.Text = _featureGrid.SelectedObject is WfFeature f ? "Element: " + f.Name : "Element";
                Changed();
            };
            _projectGrid.PropertyValueChanged += (s, e) =>
            {
                _preview.SetMapSize(_project.Width, _project.Height);
                Changed();
            };
            SetupFloraGrid();

            var leftSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 260 };
            leftSplit.Panel1.Controls.Add(listPanel);
            leftSplit.Panel2.Controls.Add(_tabs);

            // centre: preview + view bar
            var viewBar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
            foreach (WfView v in Enum.GetValues(typeof(WfView)))
            {
                _view.Items.Add(DescOf(v));
            }
            _view.SelectedIndex = 0;
            _view.SelectedIndexChanged += (s, e) => RenderWorld();
            viewBar.Items.Add(new ToolStripLabel("Ansicht:"));
            viewBar.Items.Add(_view);
            var showFeatures = new ToolStripButton("Elemente zeigen") { CheckOnClick = true, Checked = true };
            showFeatures.CheckedChanged += (s, e) => { _preview.ShowFeatures = showFeatures.Checked; _preview.Invalidate(); };
            _showFixes.CheckedChanged += (s, e) => RenderWorld();
            viewBar.Items.Add(_showFixes);
            viewBar.Items.Add(showFeatures);
            var grid = new ToolStripButton("Raster 512") { CheckOnClick = true };
            grid.CheckedChanged += (s, e) => { _preview.ShowGrid = grid.Checked; _preview.Invalidate(); };
            viewBar.Items.Add(grid);
            viewBar.Items.Add(new ToolStripButton("Ganze Welt", null, (s, e) => _preview.FitToView()));
            viewBar.Items.Add(_auto);
            var size = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
            size.Items.AddRange(new object[] { "Vorschau 600", "Vorschau 900", "Vorschau 1400" });
            size.SelectedIndex = 1;
            size.SelectedIndexChanged += (s, e) =>
            {
                _previewSize = size.SelectedIndex == 0 ? 600 : size.SelectedIndex == 1 ? 900 : 1400;
                StartPreview();
            };
            viewBar.Items.Add(size);
            viewBar.Items.Add(new ToolStripLabel("  Linke Maus: Element ziehen · Griff: Größe · Rechte Maus: verschieben / Menü · Rad: Zoom"));
            var centre = new Panel { Dock = DockStyle.Fill };
            centre.Controls.Add(_preview);
            centre.Controls.Add(viewBar);
            _preview.SelectionChanged += (s, e) => SelectFeature(_preview.Selected, true);
            _preview.FeatureEdited += (s, e) =>
            {
                _featureGrid.Refresh();
                Changed();
            };
            _preview.MapPositionChanged += p => _pos.Text = $"X {p.X}  Y {p.Y}";
            _preview.MapContextRequested += (mp, sp) => ShowMapMenu(mp, sp);
            _preview.SelectionRectChanged += (s, e) =>
            {
                Rectangle r = _preview.Selection;
                SetStatus(r.IsEmpty ? "Keine Auswahl." : $"Auswahl {r.X},{r.Y} – {r.Width}×{r.Height}: Rechtsklick in die Auswahl für Bereich-Aktionen / Vorlage.");
            };

            var mainSplit = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 380, FixedPanel = FixedPanel.Panel1 };
            mainSplit.Panel1.Controls.Add(leftSplit);
            mainSplit.Panel2.Controls.Add(centre);

            var bottomSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, FixedPanel = FixedPanel.Panel2 };
            bottomSplit.Panel1.Controls.Add(mainSplit);
            bottomSplit.Panel2.Controls.Add(_log);

            var status = new StatusStrip();
            status.Items.Add(_status);
            status.Items.Add(_pos);
            status.Items.Add(_progress);

            Controls.Add(bottomSplit);
            Controls.Add(tool);
            Controls.Add(status);
            Shown += (s, e) =>
            {
                try
                {
                    bottomSplit.SplitterDistance = Math.Max(200, bottomSplit.Height - 150);
                    mainSplit.SplitterDistance = 390;
                    leftSplit.SplitterDistance = Math.Max(120, leftSplit.Height / 3);
                }
                catch (Exception)
                {
                    // small screens
                }
                StartPreview();
            };
            _debounce.Tick += (s, e) =>
            {
                _debounce.Stop();
                StartPreview();
            };
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    StartPreview();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.F6)
                {
                    StartFull();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.F1)
                {
                    ShowHelp();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Delete && _preview.Focused)
                {
                    DeleteFeature();
                    e.Handled = true;
                }
            };
            FormClosing += (s, e) =>
            {
                if (!ConfirmDiscard())
                {
                    e.Cancel = true;
                    return;
                }
                _cts?.Cancel();
            };
        }

        private static string DescOf(Enum v)
        {
            var a = v.GetType().GetField(v.ToString())?.GetCustomAttributes(typeof(DescriptionAttribute), false).FirstOrDefault() as DescriptionAttribute;
            return a?.Description ?? v.ToString();
        }

        private void SetupFloraGrid()
        {
            var terrain = new DataGridViewComboBoxColumn
            {
                HeaderText = "Gelände", DataPropertyName = nameof(WfFloraRule.Terrain), Width = 130, ValueType = typeof(WfTerrain),
                DisplayMember = "Text", ValueMember = "Value",
                DataSource = Enumerable.Range(0, WfTerrainInfo.Count).Select(t => new { Text = WfTerrainInfo.Name((WfTerrain)t), Value = (WfTerrain)t }).ToList()
            };
            var file = new DataGridViewComboBoxColumn { HeaderText = "Item-Datei", DataPropertyName = nameof(WfFloraRule.ItemFile), Width = 120 };
            _floraGrid.Columns.Add(terrain);
            _floraGrid.Columns.Add(file);
            _floraGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dichte", DataPropertyName = nameof(WfFloraRule.Density), Width = 55 });
            _floraGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Gruppen", DataPropertyName = nameof(WfFloraRule.Clustering), Width = 60 });
            _floraGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Abstand", DataPropertyName = nameof(WfFloraRule.Spacing), Width = 55 });
            _floraGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Namen (TileData, mit ;)", DataPropertyName = nameof(WfFloraRule.Names), Width = 160 });
            _floraGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Z fest", DataPropertyName = nameof(WfFloraRule.FixedZ), Width = 45 });
            _floraGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Quelle", DataPropertyName = nameof(WfFloraRule.Source), Width = 150, ReadOnly = true });
            _floraGrid.DataError += (s, e) => e.ThrowException = false;
            _floraGrid.CellValueChanged += (s, e) => Changed();
            _floraGrid.UserDeletedRow += (s, e) => Changed();
        }

        private void BindFlora()
        {
            var file = (DataGridViewComboBoxColumn)_floraGrid.Columns[1];
            file.Items.Clear();
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            DragonRuleSet rules = _rules();
            if (rules != null)
            {
                foreach (ItemFile f in rules.ItemFiles)
                {
                    names.Add(Path.GetFileName(f.Path ?? string.Empty));
                }
            }
            foreach (WfFloraRule r in _project.Flora.Rules)
            {
                names.Add(r.ItemFile ?? string.Empty);
            }
            foreach (string n in names)
            {
                file.Items.Add(n);
            }
            var list = new BindingList<WfFloraRule>(_project.Flora.Rules) { AllowNew = true };
            list.AddingNew += (s, e) => e.NewObject = new WfFloraRule { Terrain = WfTerrain.Grass, ItemFile = "grass.txt", Density = 0.05 };
            _floraGrid.DataSource = list;
        }

        // ================================================================== project

        private void SetProject(WfProject p, string file)
        {
            _cts?.Cancel();
            _project = p;
            _projectFile = file;
            _preview.Features = p.Features;
            _preview.Selected = null;
            UpdateCoastOverlay();
            _preview.SetMapSize(p.Width, p.Height);
            _preview.FitToView();
            _projectGrid.SelectedObject = p;
            RefreshList();
            BindFlora();
            SelectFeature(null, true);
            _world = null;
            _worldMap = null;
            _worldIsFull = false;
            UpdateTakeButtons();
            _dirty = true;
            UpdateTitle();
            if (IsHandleCreated)
            {
                StartPreview();
            }
        }

        private WfSetsForm _setsForm;

        private void OpenSets()
        {
            if (_setsForm == null || _setsForm.IsDisposed)
            {
                _setsForm = new WfSetsForm(new WfSetsHost
                {
                    Preview = _preview,
                    Log = Log,
                    Add = f =>
                    {
                        _project.Features.Add(f);
                        RefreshList();
                        Changed();
                    },
                    RandomLand = rnd =>
                    {
                        if (_world == null)
                        {
                            return null;
                        }
                        for (int k = 0; k < 4000; k++)
                        {
                            int x = rnd.Next(_world.Width), y = rnd.Next(_world.Height);
                            if (_world.IsLand(y * _world.Width + x))
                            {
                                return new Point((int)(x / _world.Scale), (int)(y / _world.Scale));
                            }
                        }
                        return null;
                    }
                });
                _setsForm.Show(this);
            }
            else
            {
                _setsForm.Activate();
            }
        }

        private WfRecipeForm _recipeForm;

        private void OpenRecipe()
        {
            if (_recipeForm == null || _recipeForm.IsDisposed)
            {
                _recipeForm = new WfRecipeForm(() => _project, (p, msg) =>
                {
                    SetProject(p, null);
                    Log(msg);
                    StartPreview();
                }, ShowBuildUp);
                _recipeForm.Show(this);
            }
            else
            {
                _recipeForm.Activate();
            }
        }

        /// <summary>The preview phase by phase so one can watch the world being built.</summary>
        private async void ShowBuildUp()
        {
            DragonRuleSet rules = _rules();
            if (rules == null || rules.Palette.All(e => !e.Defined))
            {
                SetStatus("Keine Dragon-Regeln geladen (Dragon Map Studio → Regeln).");
                return;
            }
            _cts?.Cancel();
            var cts = new CancellationTokenSource();
            _cts = cts;
            WfProject p = _project.Clone();
            IndexedMap studio = p.Base == WfBase.StudioMap ? _studioMap() : null;
            double scale = Math.Min(1, _previewSize / (double)Math.Max(p.Width, p.Height));
            var steps = new (WfPhases phase, string name)[]
            {
                (WfPhases.Ground, "Grund (Land, Strände, Berge)"),
                (WfPhases.Water, "Wasser (Flüsse, Seen, Lava)"),
                (WfPhases.Settlements, "Orte & Wege"),
                (WfPhases.Flora, "Bewuchs"),
                (WfPhases.Dungeons, "Höhlen & Dungeons")
            };
            WfPhases phases = WfPhases.None;
            _cancel.Enabled = true;
            try
            {
                for (int k = 0; k < steps.Length; k++)
                {
                    if (k > 0 && (_enabledPhases & steps[k].phase) == 0)
                    {
                        continue;
                    }
                    phases |= steps[k].phase;
                    SetStatus($"Aufbau {k + 1}/{steps.Length}: {steps[k].name} …");
                    WfPhases now = phases;
                    var result = await Task.Run(() =>
                    {
                        WfWorld w = WfForge.Build(p, rules, studio, scale, now, null, cts.Token);
                        return (w, WfForge.ToColorMap(p, w, rules));
                    }, cts.Token);
                    if (cts != _cts || IsDisposed)
                    {
                        return;
                    }
                    _world = result.w;
                    _worldMap = result.Item2;
                    _layerCache = null;
                    _worldIsFull = false;
                    RenderWorld();
                    SetStatus($"Aufbau {k + 1}/{steps.Length}: {steps[k].name}");
                    await Task.Delay(1100, cts.Token);
                }
                SetStatus("Aufbau fertig – so sieht die Vorschau aus. 'Welt bauen (F6)' baut sie in voller Größe.");
            }
            catch (OperationCanceledException)
            {
                SetStatus("Aufbau abgebrochen.");
            }
            catch (Exception ex)
            {
                SetStatus("Fehler: " + ex.Message);
            }
            finally
            {
                if (cts == _cts)
                {
                    _cancel.Enabled = false;
                }
            }
        }

        private void NewArchipelago(bool dungeons)
        {
            var p = new WfProject { Name = "Archipel", Width = 2304, Height = 1600, Seed = Environment.TickCount & 0xFFFF };
            p.Features = WfRandomWorld.Archipelago(p.Width, p.Height, p.Seed, dungeons);
            SetProject(p, null);
            Log($"Neue Welt: Zufalls-Archipel, Seed {p.Seed}, {p.Features.Count} Elemente.");
        }

        private void Reroll()
        {
            WfProject p = _project.Clone();
            p.Seed = Environment.TickCount & 0xFFFF;
            SetProject(p, _projectFile);
            Log($"Neu gewürfelt: Seed {p.Seed}.");
        }

        private void NewEmpty()
        {
            SetProject(new WfProject { Name = "Leere Welt" }, null);
            Log("Neue leere Welt – Elemente mit '+ Element' oder Rechtsklick in die Vorschau hinzufügen.");
        }

        private void NewFromSketch()
        {
            using (var dlg = new OpenFileDialog { Filter = "Bilder|*.png;*.bmp;*.jpg;*.jpeg;*.gif;*.tif|Alle Dateien|*.*", Title = "Skizze oder Bild wählen" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                var p = new WfProject { Name = Path.GetFileNameWithoutExtension(dlg.FileName), Base = WfBase.Sketch, SketchFile = dlg.FileName };
                try
                {
                    using (Bitmap b = WfForge.LoadBitmap(dlg.FileName))
                    {
                        // a picture with mostly UO-like colours is a rendered map; a diamond on black = isometric
                        int dark = 0, total = 0;
                        for (int y = 0; y < b.Height; y += Math.Max(1, b.Height / 40))
                        {
                            for (int x = 0; x < b.Width; x += Math.Max(1, b.Width / 40))
                            {
                                Color c = b.GetPixel(x, y);
                                total++;
                                if (c.R + c.G + c.B < 40)
                                {
                                    dark++;
                                }
                            }
                        }
                        bool iso = total > 0 && dark > total / 5;
                        p.SketchMode = WfSketchMode.Rendered;
                        p.SketchProjection = iso ? WfProjection.Isometric : WfProjection.TopDown;
                        if (!iso)
                        {
                            p.Width = Math.Max(256, (int)Math.Round(b.Width / 8.0) * 8);
                            p.Height = Math.Max(256, (int)Math.Round(b.Height / 8.0) * 8);
                            while (p.Width > 7168 || p.Height > 4096)
                            {
                                p.Width = p.Width / 16 * 8;
                                p.Height = p.Height / 16 * 8;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Bild nicht lesbar: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SetProject(p, null);
                _tabs.SelectedIndex = 1;
                Log($"Skizze: {p.SketchFile} – Art '{DescOf(p.SketchMode)}', Ansicht '{DescOf(p.SketchProjection)}'. Unter 'Welt & Phasen' → Skizze anpassen " +
                    "(eigene Zeichnung in Gelände-Farben: Art 'Gelände-Farben'; nur Umrisse: Art 'Nur Umriss').");
            }
        }

        private void NewFromStudio()
        {
            IndexedMap m = _studioMap();
            if (m == null)
            {
                MessageBox.Show(this, "In Dragon Map Studio ist keine Karte offen.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var p = new WfProject { Name = Path.GetFileNameWithoutExtension(m.FilePath ?? "Karte"), Base = WfBase.StudioMap, Width = m.Width, Height = m.Height };
            SetProject(p, null);
            Log("Grundlage: aktuelle Karte aus Dragon Map Studio. Flüsse, Städte, Wege, Bewuchs und Höhlen kommen darauf (Grund bleibt, wie gemalt).");
        }

        private void OpenProject()
        {
            if (!ConfirmDiscard())
            {
                return;
            }
            Directory.CreateDirectory(WfProject.Folder);
            using (var dlg = new OpenFileDialog { Filter = "WorldForge-Projekt|*.worldforge.json|JSON|*.json", InitialDirectory = WfProject.Folder })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    SetProject(WfProject.Load(dlg.FileName), dlg.FileName);
                    _dirty = false;
                    UpdateTitle();
                    Log("Geöffnet: " + dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Projekt nicht lesbar: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private bool SaveProject(bool askName)
        {
            string file = _projectFile;
            if (askName || string.IsNullOrEmpty(file))
            {
                Directory.CreateDirectory(WfProject.Folder);
                using (var dlg = new SaveFileDialog
                {
                    Filter = "WorldForge-Projekt|*.worldforge.json", InitialDirectory = WfProject.Folder,
                    FileName = SafeName(_project.Name) + ".worldforge.json"
                })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK)
                    {
                        return false;
                    }
                    file = dlg.FileName;
                }
            }
            try
            {
                _floraGrid.EndEdit();
                _project.Save(file);
                _projectFile = file;
                _dirty = false;
                UpdateTitle();
                Log("Gespeichert: " + file);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Speichern fehlgeschlagen: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private bool ConfirmDiscard()
        {
            if (!_dirty || _project.Features.Count == 0 && _project.Base == WfBase.Features)
            {
                return true;
            }
            DialogResult r = MessageBox.Show(this, "Das WorldForge-Projekt wurde geändert. Speichern?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel)
            {
                return false;
            }
            return r == DialogResult.No || SaveProject(false);
        }

        private static string SafeName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                s = s.Replace(c, '_');
            }
            return string.IsNullOrWhiteSpace(s) ? "Welt" : s.Trim();
        }

        private void UpdateTitle()
        {
            Text = $"WorldForge – {_project.Name}{(_dirty ? " *" : string.Empty)}  ({_project.Width}×{_project.Height}, Seed {_project.Seed})";
        }

        private void Changed()
        {
            _dirty = true;
            _worldIsFull = false;
            UpdateTakeButtons();
            UpdateTitle();
            _preview.Invalidate();
            ScheduleAutoPreview();
        }

        private void ScheduleAutoPreview()
        {
            if (_auto.Checked)
            {
                _debounce.Stop();
                _debounce.Start();
            }
        }

        // ================================================================== elements

        private void RefreshList()
        {
            object sel = _list.SelectedItem;
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (WfFeature f in _project.Features)
            {
                _list.Items.Add(f);
            }
            _list.EndUpdate();
            if (sel != null && _list.Items.Contains(sel))
            {
                _list.SelectedItem = sel;
            }
        }

        private void SelectFeature(WfFeature f, bool fromPreview)
        {
            _preview.Selected = f;
            _featureGrid.SelectedObject = f;
            _tabFeature.Text = f == null ? "Element" : "Element: " + f.Name;
            if (fromPreview)
            {
                _list.SelectedItem = f;
                if (f != null)
                {
                    _tabs.SelectedTab = _tabFeature;
                }
            }
            _preview.Invalidate();
        }

        private void AddFeature(WfFeatureKind kind, Point? at)
        {
            int cx = at?.X ?? _project.Width / 2, cy = at?.Y ?? _project.Height / 2;
            int r = Math.Max(20, Math.Min(_project.Width, _project.Height) / 8);
            var f = new WfFeature { Kind = kind, Name = WfModelText.KindName(kind).Split(' ')[0], X = cx, Y = cy, RadiusX = r, RadiusY = (int)(r * 0.8), SeedOffset = Environment.TickCount & 0x3FF };
            switch (kind)
            {
                case WfFeatureKind.Ring:
                    f.RadiusY = f.RadiusX;
                    f.Mountains = 0.3;
                    break;
                case WfFeatureKind.Volcano:
                    f.Theme = WfTheme.Volcanic;
                    f.Peak = 80;
                    f.RadiusX = f.RadiusY = (int)(r * 0.7);
                    break;
                case WfFeatureKind.Atoll:
                    f.Theme = WfTheme.Jungle;
                    f.Mountains = 0;
                    f.AutoTowns = 0;
                    break;
                case WfFeatureKind.MountainRange:
                    f.RadiusX = Math.Max(12, r / 4);
                    f.X = cx - r / 2;
                    f.X2 = cx + r / 2;
                    f.Y2 = cy - r / 4;
                    f.Peak = 90;
                    break;
                case WfFeatureKind.Lake:
                    f.RadiusX = Math.Max(10, r / 4);
                    f.RadiusY = Math.Max(8, r / 5);
                    break;
                case WfFeatureKind.Town:
                    f.RadiusX = _project.Settlements.TownRadius;
                    f.Name = "Stadt";
                    break;
                case WfFeatureKind.DungeonArea:
                    f.RadiusX = Math.Max(60, r);
                    f.RadiusY = Math.Max(60, r);
                    f.Name = "Dungeons";
                    break;
            }
            int same = _project.Features.Count(q => q.Kind == kind);
            if (same > 0)
            {
                f.Name += " " + (same + 1);
            }
            _project.Features.Add(f);
            RefreshList();
            SelectFeature(f, true);
            Changed();
        }

        private void DuplicateFeature()
        {
            if (!(_preview.Selected is WfFeature f))
            {
                return;
            }
            WfFeature c = f.Clone();
            c.Name = f.Name + " (Kopie)";
            c.X += 40;
            c.Y += 40;
            c.X2 += 40;
            c.Y2 += 40;
            c.SeedOffset += 17;
            _project.Features.Insert(_project.Features.IndexOf(f) + 1, c);
            RefreshList();
            SelectFeature(c, true);
            Changed();
        }

        private void DeleteFeature()
        {
            if (!(_preview.Selected is WfFeature f))
            {
                return;
            }
            _project.Features.Remove(f);
            RefreshList();
            SelectFeature(null, true);
            Changed();
        }

        private void MoveFeature(int dir)
        {
            if (!(_preview.Selected is WfFeature f))
            {
                return;
            }
            int i = _project.Features.IndexOf(f), j = i + dir;
            if (j < 0 || j >= _project.Features.Count)
            {
                return;
            }
            _project.Features.RemoveAt(i);
            _project.Features.Insert(j, f);
            RefreshList();
            SelectFeature(f, true);
            Changed();
        }

        // ================================================================== map menu, regions, templates, learning

        private void ShowMapMenu(Point mp, Point sp)
        {
            var menu = new ContextMenuStrip();
            Rectangle sel = _preview.Selection;
            if (!sel.IsEmpty && sel.Contains(mp))
            {
                menu.Items.Add(new ToolStripLabel($"Auswahl {sel.Width}×{sel.Height}") { Font = new Font(Font, FontStyle.Bold) });
                foreach (WfRegionAction a in Enum.GetValues(typeof(WfRegionAction)))
                {
                    WfRegionAction action = a;
                    menu.Items.Add("Bereich: " + DescOf(action), null, (s, e) => AddRegion(sel, action));
                }
                menu.Items.Add("Dungeon-Bereich hier", null, (s, e) => AddRect(WfFeatureKind.DungeonArea, sel, "Dungeons"));
                menu.Items.Add("Vorlage aus der Auswahl speichern …", null, (s, e) => SaveTemplate(sel));
                menu.Items.Add("In CGI ansehen (Ausschnitt mit dem Compiler bauen)", null, (s, e) => ShowCgi(sel));
                menu.Items.Add("Als Text auswerten (Gelände, Höhe, Statics) …", null, (s, e) => ExportAreaText(sel));
                menu.Items.Add("Auswahl aufheben", null, (s, e) => { _preview.Selection = Rectangle.Empty; _preview.Invalidate(); });
                menu.Items.Add(new ToolStripSeparator());
            }
            WfFeature f = _preview.FeatureAt(sp);
            if (f != null)
            {
                menu.Items.Add(new ToolStripLabel(f.Name) { Font = new Font(Font, FontStyle.Bold) });
                menu.Items.Add("Element neu würfeln (andere Form / Wälder)", null, (s, e) =>
                {
                    f.SeedOffset = (f.SeedOffset + 1 + Environment.TickCount % 997) % 100000;
                    _featureGrid.Refresh();
                    Changed();
                });
                menu.Items.Add("Element kopieren", null, (s, e) => { SelectFeature(f, true); DuplicateFeature(); });
                menu.Items.Add(f.Enabled ? "Element ausschalten" : "Element einschalten", null, (s, e) =>
                {
                    f.Enabled = !f.Enabled;
                    RefreshList();
                    Changed();
                });
                menu.Items.Add("Element löschen", null, (s, e) => { SelectFeature(f, true); DeleteFeature(); });
                menu.Items.Add(new ToolStripSeparator());
            }
            menu.Items.Add(WfCoastMenu.Build(!sel.IsEmpty && sel.Contains(mp) ? sel : (Rectangle?)null, mp, _project.CoastRegionSet(),
                (r, style) => AddCoastRegion(r, style), RemoveCoastRegion, PlaceTestIsland, ShowCoastStyles));
            menu.Items.Add(new ToolStripSeparator());
            var add = new ToolStripMenuItem("Hier hinzufügen");
            foreach (WfFeatureKind k in Enum.GetValues(typeof(WfFeatureKind)))
            {
                WfFeatureKind kind = k;
                if (kind == WfFeatureKind.Template)
                {
                    add.DropDownItems.Add("Vorlage …", null, (s, e) => InsertTemplate(mp));
                    continue;
                }

                if (kind == WfFeatureKind.Multi)
                {
                    add.DropDownItems.Add("Multi / Burg …", null, (s, e) => InsertMulti(mp));
                    continue;
                }
                add.DropDownItems.Add(WfModelText.KindName(kind), null, (s, e) => AddFeature(kind, mp));
            }
            menu.Items.Add(add);
            menu.Items.Add(LibraryMenu(mp));
            menu.Show(_preview, sp);
        }

        // ================================================================== coast regions (mixed coast styles), test island

        private void UpdateCoastOverlay()
        {
            _preview.RegionOverlay = (_project.CoastRegions ?? new List<WfCoastRegion>()).Select((r, i) => (new Rectangle(r.X, r.Y, r.W, r.H), CoastRegionSet.ColorOf(r.Style), $"{i + 1}: {r.Style}")).ToList();
            _preview.Invalidate();
        }

        private void AddCoastRegion(Rectangle r, string style, bool quiet = false)
        {
            _project.CoastRegions ??= new List<WfCoastRegion>();
            _project.CoastRegions.Add(new WfCoastRegion { X = r.X, Y = r.Y, W = r.Width, H = r.Height, Style = style });
            _preview.Selection = Rectangle.Empty;
            UpdateCoastOverlay();
            Changed();
            if (!quiet)
            {
                Log($"Küsten-Bereich {r.Width}×{r.Height} bei {r.X},{r.Y}: Stil '{style}' (der Rest: '{_project.Water.CoastStyle}'). Wirkt beim Bauen (CGI / MUL)." + CoastModeHint());
            }
        }

        private void RemoveCoastRegion(CoastRegion r)
        {
            int i = (_project.CoastRegions ?? new List<WfCoastRegion>()).FindLastIndex(q => q.X == r.Area.X && q.Y == r.Area.Y && q.W == r.Area.Width && q.H == r.Area.Height && q.Style == r.Style);
            if (i < 0)
            {
                return;
            }
            _project.CoastRegions.RemoveAt(i);
            UpdateCoastOverlay();
            Changed();
            Log($"Küsten-Bereich '{r.Style}' entfernt.");
        }

        private string CoastModeHint() => _project.Water.CoastMode == WfCoastMode.Osi ? string.Empty
            : " Hinweis: Küsten-Bereiche wirken nur mit Wasser ▸ Küsten-Art „Küsten-Baukasten“.";

        /// <summary>The test island of the coast style preview as a small island element (no mountains, rivers, towns), optionally with a coast region.</summary>
        private void PlaceTestIsland(Point at, string style)
        {
            int size = CoastPreview.Size;
            var f = new WfFeature
            {
                Kind = WfFeatureKind.Island, Name = "Test-Insel" + (style != null ? " " + style : string.Empty), X = at.X, Y = at.Y,
                RadiusX = size * 3 / 8, RadiusY = size * 5 / 16, Theme = WfTheme.Temperate, Mountains = 0, Rivers = 0, AutoTowns = 0, SeedOffset = Environment.TickCount & 0x3FF
            };
            _project.Features.Add(f);
            if (style != null)
            {
                AddCoastRegion(new Rectangle(at.X - size / 2, at.Y - size / 2, size, size), style, true);
            }
            RefreshList();
            SelectFeature(f, true);
            Changed();
            Log($"Test-Insel bei {at.X},{at.Y}" + (style != null ? $" mit Küsten-Bereich '{style}'" : string.Empty) + ". Ansehen: Rechtsklick ▸ In CGI ansehen, oder Welt bauen." + CoastModeHint());
        }

        private void ShowCoastStyles()
        {
            var at = new Point(_project.Width / 2, _project.Height / 2);
            RectangleF v = _preview.VisibleMapRect;
            if (v.Width > 0)
            {
                at = new Point((int)(v.X + v.Width / 2), (int)(v.Y + v.Height / 2));
            }
            using var f = new WfCoastStyleViewer(_project.Water.CoastStyle, style => PlaceTestIsland(at, style), "in die WorldForge-Welt");
            f.ShowDialog(this);
        }

        private void AddRect(WfFeatureKind kind, Rectangle r, string name)
        {
            int same = _project.Features.Count(q => q.Kind == kind);
            var f = new WfFeature
            {
                Kind = kind, Name = name + (same > 0 ? " " + (same + 1) : string.Empty), X = r.X + r.Width / 2, Y = r.Y + r.Height / 2,
                RadiusX = Math.Max(4, r.Width / 2), RadiusY = Math.Max(4, r.Height / 2), Theme = WfTheme.Temperate, SeedOffset = Environment.TickCount & 0x3FF
            };
            _project.Features.Add(f);
            RefreshList();
            SelectFeature(f, true);
            Changed();
        }

        private void AddRegion(Rectangle r, WfRegionAction action)
        {
            AddRect(WfFeatureKind.Region, r, "Bereich " + DescOf(action).Split(' ')[0]);
            if (_preview.Selected is WfFeature f)
            {
                f.RegionAction = action;
                _featureGrid.Refresh();
                RefreshList();
            }
            _preview.Selection = Rectangle.Empty;
            Log($"Bereich angelegt: {DescOf(action)} – {r.Width}×{r.Height} bei {r.X},{r.Y}. Wirkt beim nächsten Vorschau / Bauen; als Element in der Liste änder- und löschbar.");
        }

        private void SaveTemplate(Rectangle r)
        {
            if (r.IsEmpty)
            {
                MessageBox.Show(this, "Zuerst in der Vorschau mit Strg + Ziehen einen Bereich markieren.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!_worldIsFull || _world == null)
            {
                MessageBox.Show(this, "Vorlagen werden aus der gebauten Welt (volle Größe, mit Statics) ausgeschnitten: zuerst 'Welt bauen' (F6).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = Prompt("Name der Vorlage:", _project.Name + " " + r.X + "_" + r.Y);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            WfTemplate t = WfTemplate.FromWorld(_world, r, name);
            t.Source = _project.Name;
            string path = t.Save();
            Log($"Vorlage gespeichert: {path} ({t.Width}×{t.Height}, {t.Statics.Count:N0} Statics). Einsetzen: Rechtsklick ▸ Hier hinzufügen ▸ Vorlage.");
        }

        private void InsertTemplate(Point? at)
        {
            Directory.CreateDirectory(WfTemplate.Folder);
            using (var dlg = new OpenFileDialog { Filter = "WorldForge-Vorlage|*.wftemplate.json", InitialDirectory = WfTemplate.Folder })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                WfTemplate t;
                try
                {
                    t = WfTemplate.Load(dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Vorlage nicht lesbar: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Point c = at ?? new Point(_project.Width / 2, _project.Height / 2);
                var f = new WfFeature
                {
                    Kind = WfFeatureKind.Template, Name = t.Name, TemplateFile = dlg.FileName, X = c.X, Y = c.Y,
                    RadiusX = Math.Max(2, t.Width / 2), RadiusY = Math.Max(2, t.Height / 2)
                };
                _project.Features.Add(f);
                RefreshList();
                SelectFeature(f, true);
                Changed();
                Log($"Vorlage '{t.Name}' eingesetzt ({t.Width}×{t.Height}) – mit der Maus an ihren Platz ziehen.");
            }
        }

        /// <summary>
        /// A multi / castle as element: learned template of the MultiEditor, text multi of the folder WorldForge\Multis
        /// (castle kit "Als TXT speichern"), another file or a multi.mul id
        /// </summary>
        private void InsertMulti(Point? at)
        {
            Directory.CreateDirectory(WfMultis.Folder);
            using var dlg = new Form { Text = "Multi / Burg einsetzen", Width = 520, Height = 460, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false };
            var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            foreach (string n in WfMultis.TemplateNames())
            {
                list.Items.Add(WfMultis.TemplatePrefix + n);
            }

            foreach (string f in WfMultis.FolderFiles())
            {
                list.Items.Add(f);
            }

            var idBox = new TextBox { Width = 90, Text = "0x54" };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 70, Padding = new Padding(6) };
            var ok = new Button { Text = "Einsetzen", Width = 90, DialogResult = DialogResult.OK };
            var file = new Button { Text = "Datei …", Width = 80 };
            var byId = new Button { Text = "multi.mul-ID:", Width = 100 };
            string chosen = null;
            file.Click += (s, e) =>
            {
                using var fd = new OpenFileDialog { Filter = "Text-Multi|*.txt;*.uoa;*.csv|Alle Dateien|*.*", InitialDirectory = WfMultis.Folder };
                if (fd.ShowDialog(dlg) == DialogResult.OK)
                {
                    chosen = fd.FileName;
                    dlg.DialogResult = DialogResult.OK;
                }
            };
            byId.Click += (s, e) =>
            {
                chosen = idBox.Text.Trim();
                dlg.DialogResult = DialogResult.OK;
            };
            list.DoubleClick += (s, e) =>
            {
                if (list.SelectedItem != null)
                {
                    dlg.DialogResult = DialogResult.OK;
                }
            };
            bar.Controls.AddRange(new Control[] { ok, file, byId, idBox });
            var hint = new Label
            {
                Dock = DockStyle.Top, Height = 48, ForeColor = SystemColors.GrayText, Padding = new Padding(6, 4, 6, 0),
                Text = "Gelernte Vorlagen des MultiEditors und TXT-Multis aus dem Ordner WorldForge\\Multis (Burg-Baukasten: 'Als TXT speichern' dorthin). " +
                       "Der Boden darunter wird eingeebnet, Städte und Bewuchs halten Abstand."
            };
            dlg.Controls.Add(list);
            dlg.Controls.Add(hint);
            dlg.Controls.Add(bar);
            dlg.AcceptButton = ok;
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            chosen ??= list.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(chosen))
            {
                return;
            }

            var parts = WfMultis.Load(chosen, out string error);
            if (parts.Count == 0)
            {
                MessageBox.Show(this, "Multi nicht lesbar: " + (error ?? "keine Teile") + "\n" + chosen, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int mw = parts.Max(q => q.Dx) + 1, mh = parts.Max(q => q.Dy) + 1;
            Point c = at ?? new Point(_project.Width / 2, _project.Height / 2);
            string name = chosen.StartsWith(WfMultis.TemplatePrefix) ? chosen.Substring(WfMultis.TemplatePrefix.Length)
                : File.Exists(chosen) ? Path.GetFileNameWithoutExtension(chosen) : "Multi " + chosen;
            var feature = new WfFeature
            {
                Kind = WfFeatureKind.Multi, Name = name, MultiSource = chosen, X = c.X, Y = c.Y,
                RadiusX = Math.Max(2, mw / 2 + 1), RadiusY = Math.Max(2, mh / 2 + 1)
            };
            _project.Features.Add(feature);
            RefreshList();
            SelectFeature(feature, true);
            Changed();
            Log($"Multi '{name}' eingesetzt ({mw}×{mh}, {parts.Count} Teile) – mit der Maus an seinen Platz ziehen.");
        }

        /// <summary>Menu "Sammelkasten-Bauteil hier": every piece of the Sammelkasten as a multi element at 'at'.</summary>
        private ToolStripMenuItem LibraryMenu(Point at)
        {
            var root = new ToolStripMenuItem("Sammelkasten-Bauteil hier");
            List<WfPiece> pieces = WfLibrary.Pieces();
            if (pieces.Count == 0)
            {
                root.DropDownItems.Add(new ToolStripMenuItem("(Sammelkasten leer – in der CGI-Ansicht ▦ Sammelkasten)") { Enabled = false });
                return root;
            }
            foreach (IGrouping<string, WfPiece> cat in pieces.GroupBy(p => p.Category))
            {
                var c = new ToolStripMenuItem(cat.Key);
                foreach (WfPiece p in cat)
                {
                    WfPiece piece = p;
                    c.DropDownItems.Add(p.Name, null, (s, e) => AddLibraryPiece(piece, at));
                }
                root.DropDownItems.Add(c);
            }
            return root;
        }

        private void AddLibraryPiece(WfPiece piece, Point at)
        {
            List<MultiPart> parts = WfMultis.Load(piece.Source, out string error);
            if (parts.Count == 0)
            {
                MessageBox.Show(this, "Bauteil nicht lesbar: " + (error ?? "keine Teile") + "\n" + piece.Source, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int mw = parts.Max(q => q.Dx) + 1, mh = parts.Max(q => q.Dy) + 1;
            var feature = new WfFeature
            {
                Kind = WfFeatureKind.Multi, Name = piece.Name, MultiSource = piece.Source, X = at.X, Y = at.Y,
                RadiusX = Math.Max(2, mw / 2 + 1), RadiusY = Math.Max(2, mh / 2 + 1)
            };
            _project.Features.Add(feature);
            RefreshList();
            SelectFeature(feature, true);
            Changed();
            Log($"Sammelkasten-Bauteil '{piece.Name}' eingesetzt ({mw}×{mh}, {parts.Count} Teile) – wird bei jedem Generieren mitgebaut (Boden darunter eingeebnet).");
        }

        private void OpenMulMap()
        {
            using (var dlg = new OpenFileDialog { Filter = "UO-Karte|map*.mul;map*LegacyMUL.uop|Alle Dateien|*.*", Title = "UO-Karte wählen (map0.mul …)" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                var p = new WfProject { Name = Path.GetFileNameWithoutExtension(dlg.FileName), Base = WfBase.MulMap, MulMapFile = dlg.FileName };
                p.Water.ShelfWidth = 0;
                try
                {
                    MapSizePreset size = MulMapIO.GuessSize(dlg.FileName, 0, 0, MulMapIO.GuessMapNumber(dlg.FileName));
                    p.Width = size.Width;
                    p.Height = size.Height;
                }
                catch (Exception)
                {
                    // size from the loaded map later
                }
                // a loaded map keeps its own towns and plants: WorldForge only adds what is switched on
                p.Settlements.Towns = false;
                p.Settlements.Roads = false;
                p.Flora.Enabled = false;
                p.Water.Rivers = false;
                p.Dungeons.CaveEntrances = 0;
                SetProject(p, null);
                _tabs.SelectedIndex = 1;
                Log($"UO-Karte als Grundlage: {dlg.FileName}. Statics bleiben (Einstellung 'Statics der Karte behalten'). Phasen sind aus – " +
                    "einschalten, was dazukommen soll. Dann F6 und 'Extras ▸ Stil lernen' oder Auswahl ▸ 'Vorlage speichern'. Ausschnitt: 'Welt & Phasen ▸ UO-Karte'.");
            }
        }

        private void LearnStyle()
        {
            if (!_worldIsFull || _world == null)
            {
                MessageBox.Show(this, "Gelernt wird aus der gebauten Welt mit ihren Statics (am besten eine geladene UO-Karte): zuerst 'Welt bauen' (F6).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_world.Statics.Count == 0)
            {
                MessageBox.Show(this, "Die gebaute Welt hat keine Statics – nichts zu lernen.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = Prompt("Name des Stils:", _project.Name);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                WfStyle style = WfLearn.Learn(_world, name);
                style.Source = _project.Base == WfBase.MulMap ? _project.MulMapFile : _project.Name;
                string path = style.Save();
                Log($"=== Stil '{name}' gelernt: {style.Flora.Count} Pflanzen-Regeln → {path} ===");
                foreach (string line in style.Report)
                {
                    Log("  " + line);
                }
                if (MessageBox.Show(this, "Auch die Städte / Gebäude-Gebiete der Karte als Vorlagen speichern?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    List<string> towns = WfLearn.ExtractTowns(_world, name);
                    Log($"Städte als Vorlagen: {towns.Count} gespeichert in {WfTemplate.Folder}");
                    foreach (string t in towns)
                    {
                        Log("  " + Path.GetFileName(t));
                    }
                }
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            Log("Anwenden: 'Extras ▸ Stil anwenden' in einem anderen Projekt (z. B. Zufalls-Archipel).");
        }

        private void ApplyStyle()
        {
            Directory.CreateDirectory(WfStyle.Folder);
            using (var dlg = new OpenFileDialog { Filter = "WorldForge-Stil|*.wfstyle.json", InitialDirectory = WfStyle.Folder })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    WfStyle style = WfStyle.Load(dlg.FileName);
                    DialogResult r = MessageBox.Show(this, $"Stil '{style.Name}': {style.Flora.Count} Pflanzen-Regeln.\n\nJa = Regeln gleicher Gelände ersetzen\nNein = dazunehmen",
                        Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Cancel)
                    {
                        return;
                    }
                    style.ApplyTo(_project, r == DialogResult.Yes);
                    _project.Flora.Enabled = true;
                    BindFlora();
                    _projectGrid.Refresh();
                    Changed();
                    Log($"Stil '{style.Name}' angewendet ({style.Flora.Count} Regeln, Küsten-Profil {(style.CoastProfile != null ? "ja" : "nein")}, Flachwasser-Statics {(string.IsNullOrEmpty(style.ShelfStatics) ? "-" : style.ShelfStatics)}).");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Stil nicht lesbar: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private string Prompt(string label, string value)
        {
            using (var f = new Form { Text = Text, Width = 420, Height = 140, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var lbl = new Label { Text = label, Left = 10, Top = 10, Width = 390 };
                var box = new TextBox { Text = value, Left = 10, Top = 32, Width = 385 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 240, Top = 62, Width = 75 };
                var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 320, Top = 62, Width = 75 };
                f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }

        // ================================================================== build

        private void StartPreview()
        {
            double scale = Math.Min(1, _previewSize / (double)Math.Max(_project.Width, _project.Height));
            Run(scale, false);
        }

        private void StartFull()
        {
            Run(1, true);
        }

        private void Run(double scale, bool full)
        {
            DragonRuleSet rules = _rules();
            if (rules == null || rules.Palette.All(e => !e.Defined))
            {
                SetStatus("Keine Dragon-Regeln geladen (Dragon Map Studio → Regeln).");
                return;
            }
            if (_busy)
            {
                _cts?.Cancel();
            }
            _floraGrid.EndEdit();
            WfProject p = _project.Clone();
            IndexedMap studio = p.Base == WfBase.StudioMap ? _studioMap() : null;
            WfPhases phases = _enabledPhases | WfPhases.Ground;
            var cts = new CancellationTokenSource();
            _cts = cts;
            _busy = true;
            _cancel.Enabled = true;
            SetStatus(full ? "Welt wird gebaut …" : "Vorschau …");
            var progress = new Progress<int>(v => _progress.Value = Math.Clamp(v, 0, 100));
            Task.Run(() =>
            {
                WfWorld w = WfForge.Build(p, rules, studio, scale, phases, progress, cts.Token);
                IndexedMap map = WfForge.ToColorMap(p, w, rules);
                return (w, map);
            }, cts.Token).ContinueWith(t =>
            {
                if (IsDisposed || cts != _cts)
                {
                    return;
                }
                _busy = false;
                _cancel.Enabled = false;
                _progress.Value = 0;
                if (t.IsCanceled || (t.Exception?.InnerException is OperationCanceledException))
                {
                    SetStatus("Abgebrochen.");
                    return;
                }
                if (t.Exception != null)
                {
                    Exception ex = t.Exception.InnerException ?? t.Exception;
                    SetStatus("Fehler: " + ex.Message);
                    Log("Fehler: " + ex.Message);
                    return;
                }
                _world = t.Result.w;
                _worldMap = t.Result.map;
                _layerCache = null;
                _worldIsFull = full;
                UpdateTakeButtons();
                RenderWorld();
                if (full)
                {
                    Log($"=== Welt gebaut: {_world.Width}×{_world.Height}, {_world.Statics.Count:N0} Statics ===");
                    foreach (string line in _world.Log)
                    {
                        Log(line);
                    }
                    SetStatus("Fertig – 'Ins Studio übernehmen' öffnet die Welt in Dragon Map Studio.");
                }
                else
                {
                    string summary = string.Join("  ·  ", _world.Log.Where(l => !l.StartsWith("   ", StringComparison.Ordinal) && !l.StartsWith("  ", StringComparison.Ordinal)));
                    SetStatus($"Vorschau {_world.Width}×{_world.Height}: {summary}");
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void RenderWorld()
        {
            if (_world == null)
            {
                return;
            }
            var view = (WfView)Math.Max(0, _view.SelectedIndex);
            Color[] palette = _rules()?.GetColors();
            try
            {
                _preview.SetMapSize(_world.Scale >= 0.999 ? _world.Width : _project.Width, _world.Scale >= 0.999 ? _world.Height : _project.Height);
                _preview.SetImage(WfForge.Render(_world, view, palette, _worldMap, 2400, _showFixes.Checked));
            }
            catch (Exception ex)
            {
                SetStatus("Vorschau-Bild: " + ex.Message);
            }
        }

        private void UpdateTakeButtons()
        {
            _take.Enabled = _takeBuild.Enabled = _worldIsFull && _world != null && _worldMap != null && _result != null;
        }

        private void TakeOver(bool build)
        {
            if (!_worldIsFull || _world == null || _worldMap == null)
            {
                return;
            }
            try
            {
                _result(_worldMap.Clone(), WfForge.ToLayer(_world, _worldMap, _rules(), _project), SafeName(_project.Name), build, AdjustBuild, CoastPlan());
                Log(build ? "An Dragon Map Studio übergeben, MUL-Bau gestartet." : "An Dragon Map Studio übergeben.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Übernehmen fehlgeschlagen: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }


        /// <summary>Plan of the coastline (x, y, land z, static id) – the studio compares the built map with it.</summary>
        private List<int[]> CoastPlan()
        {
            var plan = new List<int[]>();
            if (_world?.CoastRing == null)
            {
                return plan;
            }
            var waterStatic = new Dictionary<int, ushort>();
            foreach (LayerStatic st in _world.Statics)
            {
                if (st.Absolute && st.Dz == _project.Water.CoastWaterZ)
                {
                    waterStatic[st.Y * _world.Width + st.X] = st.Id;
                }
            }
            foreach (int i in _world.CoastRing.OrderBy(i => i))
            {
                waterStatic.TryGetValue(i, out ushort sid);
                plan.Add(new[] { i % _world.Width, i / _world.Width, (int)Math.Round(_world.Alt[i]), sid });
            }
            return plan;
        }

        /// <summary>Compiler settings for a WorldForge world (coast by WorldForge, no compiler coast / Dragon water statics …).</summary>
        private void AdjustBuild(BuildOptions o)
        {
            WfWaterSettings water = _project.Water;
            string ids = string.Join(" ", WfProject.ParseIds(water.ShelfStatics).Where(WfValid.Static).Distinct().Select(i => i.ToString("x4")));
            string waterGroup = _project.Groups.DeepWater.ToString("x2");
            // the coast builder of the compiler only for the coast mode 'coast builder'; the old modes keep their own coast
            o.CoastStyleName = water.CoastMode == WfCoastMode.Osi ? (string.IsNullOrWhiteSpace(water.CoastStyle) ? "Caeri-High" : water.CoastStyle) : CoastStyleNameConverter.OldDragon;
            o.CoastWaterGroups = waterGroup;
            if (water.CoastMode == WfCoastMode.Osi)
            {
                // mixed coast styles: the coast regions of the project (right click ▸ Küste)
                o.CoastRegions = _project.CoastRegionSet();
                // coast builder: built by the compiler as the last step on the finished map; no other coast, no Dragon water statics
                o.CoastProfile = false;
                o.CoastWaterStatics = false;
                o.SmoothCoast = false;
                o.ExtraHeightsAfterTransitions = true;
            }
            else if (water.CoastMode == WfCoastMode.CentrEd || water.CoastMode == WfCoastMode.Gallery)
            {
                // WorldForge set the coast (statics on the beach edge, lowered land): no compiler coast, no Dragon water statics
                o.CoastProfile = false;
                o.CoastWaterStatics = false;
                o.SmoothCoast = false;
                o.SkipStaticTransitionGroups = waterGroup;
                o.ExtraHeightsAfterTransitions = true;
                if (!water.CoastDragonShoreTiles)
                {
                    // plain sand under the water statics: no brown shore tiles (Dragon sand/water land transitions)
                    o.SkipMapTransitionGroups = waterGroup;
                }
            }
            else if (water.CoastMode == WfCoastMode.Shelf || water.CompilerCoast == WfCompilerCoast.WorldForge && water.CoastMode != WfCoastMode.Dragon)
            {
                o.CoastProfile = false;
                o.CoastWaterStatics = false;
                o.SmoothCoast = false;
            }
            else if (ids.Length > 0)
            {
                o.CoastWaterStaticIds = ids;
                o.WaterSurfaceZ = water.ShelfStaticZ;
            }
        }

        /// <summary>A cut-out of the built world (whole 8×8 blocks, at most <paramref name="max"/>²) built with the real compiler.</summary>
        private async Task<(MapData data, Rectangle crop, BuildOptions options, StaticsLayer layer, List<string> log)> BuildCutAsync(Rectangle r, int max)
        {
            r = Rectangle.Intersect(r, new Rectangle(0, 0, _world.Width, _world.Height));
            int x0 = Math.Max(0, r.X / 8 * 8), y0 = Math.Max(0, r.Y / 8 * 8);
            int w = Math.Min(max, (r.Right - x0 + 7) / 8 * 8), h = Math.Min(max, (r.Bottom - y0 + 7) / 8 * 8);
            var crop = Rectangle.Intersect(new Rectangle(x0, y0, w, h), new Rectangle(0, 0, _world.Width, _world.Height));
            crop.Width -= crop.Width % 8;
            crop.Height -= crop.Height % 8;
            DragonRuleSet rules = _rules();
            StaticsLayer layer = _layerCache ??= WfForge.ToLayer(_world, _worldMap, rules, _project);
            IndexedMap part = _worldMap.Crop(crop);
            var o = new BuildOptions { WriteReport = false };
            AdjustBuild(o);
            o.CoastRegionOrigin = crop.Location;
            o.ExtraStatics = layer.Items.Where(s => crop.Contains(s.X, s.Y)).Select(s => { s.X -= crop.X; s.Y -= crop.Y; return s; }).ToList();
            o.ExtraHeights = new Dictionary<int, (sbyte z, ushort colour)>();
            foreach (var kv in layer.Heights)
            {
                if (crop.Contains(kv.Key.x, kv.Key.y))
                {
                    o.ExtraHeights[(kv.Key.y - crop.Y) * crop.Width + kv.Key.x - crop.X] = kv.Value;
                }
            }
            var log = new List<string>();
            MapData data = await Task.Run(() => new DragonCompiler(rules, o, line => { lock (log) { log.Add(line); } }).BuildInMemory(part, null, CancellationToken.None));
            // patterns of the quick bar marked 'use with WorldForge'
            WfAutomation.ApplyActive(data, new Rectangle(0, 0, data.Width, data.Height), _project.Seed, log.Add);
            return (data, crop, o, layer, log);
        }

        private StaticsLayer _layerCache;

        /// <summary>The WorldForge world of the selection as text (terrain, height, statics) to the error file + clipboard.</summary>
        private void ExportAreaText(Rectangle r)
        {
            if (_world == null)
            {
                return;
            }
            int cx = (int)((r.X + r.Width / 2) * _world.Scale), cy = (int)((r.Y + r.Height / 2) * _world.Scale);
            int radius = Math.Clamp((int)(Math.Max(r.Width, r.Height) / 2 * _world.Scale), 3, 20);
            string text = WfInspect.Describe(Prompt("Notiz (was ist falsch?):", string.Empty), cx, cy, radius, null, _worldIsFull ? _worldMap : null, _rules(),
                _worldIsFull ? WfForge.ToLayer(_world, _worldMap, _rules(), _project) : null, null, _world, null, _project.Name + (_worldIsFull ? string.Empty : " (Vorschau-Maßstab)"));
            WfCgiForm.AppendError(text);
            Log("Text-Auswertung gespeichert: " + WfCgiForm.ErrorFile + " (auch in der Zwischenablage).");
        }

        private Dictionary<(int x, int y), (int z, int id)> PlanDictionary()
        {
            var plan = new Dictionary<(int x, int y), (int z, int id)>();
            foreach (int[] a in CoastPlan())
            {
                plan[(a[0], a[1])] = (a[2], a[3]);
            }
            return plan;
        }

        /// <summary>Builds the selected part of the built world with the real compiler and shows it in a CGI window (with error markers).</summary>
        private async void ShowCgi(Rectangle r)
        {
            if (!_worldIsFull || _world == null || _worldMap == null)
            {
                MessageBox.Show(this, "Zuerst die Welt bauen (F6) – die CGI-Ansicht zeigt die gebaute Welt mit allen Statics.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetStatus($"CGI-Ausschnitt wird gebaut …");
            try
            {
                var cut = await BuildCutAsync(r, 512);
                foreach (string line in cut.log)
                {
                    Log("  Compiler: " + line);
                }
                var win = new WfCgiForm(cut.data, cut.crop, _worldMap, _rules(), cut.layer, PlanDictionary(), _world, cut.options, _project.Name);
                win.Show(this);
                SetStatus($"CGI-Ausschnitt {cut.crop.Width}×{cut.crop.Height} bei {cut.crop.X},{cut.crop.Y} gebaut – Rechtsklick in der Ansicht: Fehler markieren.");
            }
            catch (Exception ex)
            {
                SetStatus("CGI-Ausschnitt: " + ex.Message);
            }
        }

        /// <summary>
        /// Self test: typical spots built with the real compiler, checked, rendered with the client art (PNG), gallery pictures to compare,
        /// report + everything in a ZIP (to send).
        /// </summary>
        private async void RunSelfCheck()
        {
            if (_busy)
            {
                return;
            }
            DragonRuleSet rules = _rules();
            if (rules == null)
            {
                return;
            }
            try
            {
                if (!_worldIsFull || _world == null || _worldMap == null)
                {
                    SetStatus("Selbsttest: Welt wird gebaut …");
                    WfProject p = _project.Clone();
                    IndexedMap studio = p.Base == WfBase.StudioMap ? _studioMap() : null;
                    WfPhases phases = _enabledPhases | WfPhases.Ground;
                    var result = await Task.Run(() =>
                    {
                        WfWorld w = WfForge.Build(p, rules, studio, 1, phases, null, CancellationToken.None);
                        return (w, WfForge.ToColorMap(p, w, rules));
                    });
                    _world = result.w;
                    _worldMap = result.Item2;
                    _worldIsFull = true;
                    _layerCache = null;
                    UpdateTakeButtons();
                    RenderWorld();
                }
                _layerCache = null;
                string folder = Path.Combine(WfProject.Folder, "Pruefung", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(folder);
                var report = new List<string>
                {
                    $"WorldForge – Selbsttest {DateTime.Now:yyyy-MM-dd HH:mm}  Projekt '{_project.Name}' {_world.Width}×{_world.Height} Seed {_project.Seed}",
                    _project.Water.CoastMode == WfCoastMode.Osi
                        ? $"Küsten-Art: Küsten-Baukasten, Stil '{_project.Water.CoastStyle}' ({CoastStyle.Load(_project.Water.CoastStyle)?.ToString() ?? "Stil-Datei fehlt!"})"
                        : $"Küsten-Art {_project.Water.CoastMode} (alt), Absenken {_project.Water.CoastDepth}, Wasser-Z {_project.Water.CoastWaterZ}, Statics '{_project.Water.ShelfStatics}'",
                    string.Empty,
                    "Protokoll der Welt:"
                };
                report.AddRange(_world.Log.Select(l => "  " + l));
                report.Add(string.Empty);
                report.AddRange(WfSelfCheck.CheckWorld(_world, _worldMap, rules));
                report.Add(string.Empty);
                using (Bitmap over = WfForge.Render(_world, WfView.Terrain, rules.GetColors(), _worldMap, 2400))
                {
                    over.Save(Path.Combine(folder, "00_uebersicht.png"), ImageFormat.Png);
                }
                using (Bitmap over = WfForge.Render(_world, WfView.Terrain, rules.GetColors(), _worldMap, 2400, true))
                {
                    over.Save(Path.Combine(folder, "00_uebersicht_korrekturen.png"), ImageFormat.Png);
                }
                var plan = PlanDictionary();
                List<WfSpot> spots = WfSelfCheck.PickSpots(_world, _project.Seed);
                int n = 0, totalProblems = 0;
                var text = new StringBuilder();
                foreach (WfSpot spot in spots)
                {
                    n++;
                    SetStatus($"Selbsttest: {n}/{spots.Count} {spot.Name} …");
                    var cut = await BuildCutAsync(new Rectangle(spot.X - 32, spot.Y - 32, 64, 64), 64);
                    double cx = spot.X - cut.crop.X, cy = spot.Y - cut.crop.Y;
                    string baseName = $"{n:00}_{Safe(spot.Name)}_{spot.X}_{spot.Y}";
                    try
                    {
                        using (Bitmap b = WfSelfCheck.RenderCgi(cut.data, cx, cy, 1100, 750, 0))
                        {
                            b.Save(Path.Combine(folder, baseName + "_nah.png"), ImageFormat.Png);
                        }
                        using (Bitmap b = WfSelfCheck.RenderCgi(cut.data, cx, cy, 1100, 750, -2))
                        {
                            b.Save(Path.Combine(folder, baseName + "_weit.png"), ImageFormat.Png);
                        }
                    }
                    catch (Exception ex)
                    {
                        report.Add($"  (Bild {baseName}: {ex.Message})");
                    }
                    report.Add($"{n:00} {spot.Name} bei {spot.X},{spot.Y}  (Ausschnitt {cut.crop})");
                    report.AddRange(WfSelfCheck.CheckCut(cut.data, cut.crop, plan, _world, rules, out int problems, cut.options));
                    totalProblems += problems;
                    text.AppendLine(CoastBuilder.Grid(cut.data, (int)cx, (int)cy, 7, $"{n:00} {spot.Name} – Küste"));
                    text.Append(WfInspect.Describe(spot.Name, (int)cx, (int)cy, 6, cut.data, _worldMap, rules, cut.layer, plan, _world, cut.options,
                        $"Selbsttest {_project.Name}", (cut.crop.X, cut.crop.Y)));
                }
                report.Add(string.Empty);
                report.Add($"Probleme an den Stellen gesamt: {totalProblems:N0}");
                SetStatus("Selbsttest: Galerie-Bilder zum Vergleich …");
                var galleryErrors = new List<string>();
                List<string> gallery = await WfSelfCheck.FetchGallery(folder, CancellationToken.None, galleryErrors);
                report.Add(gallery.Count > 0 ? $"Galerie-Vergleich: {gallery.Count} Bilder (galerie_*.png)" : "Galerie-Vergleich: keine Bilder – " + string.Join(" | ", galleryErrors));
                File.WriteAllLines(Path.Combine(folder, "bericht.txt"), report);
                File.WriteAllText(Path.Combine(folder, "stellen_raster.txt"), text.ToString());
                string zip = WfSelfCheck.Pack(folder);
                Log($"=== Selbsttest fertig: {spots.Count} Stellen, {totalProblems:N0} Probleme – Paket: {zip} ===");
                foreach (string line in report.Skip(report.Count - spots.Count * 2 - 4))
                {
                    Log(line);
                }
                SetStatus("Selbsttest fertig – Paket: " + zip);
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = folder, UseShellExecute = true });
                }
                catch (Exception)
                {
                    // no explorer
                }
            }
            catch (Exception ex)
            {
                SetStatus("Selbsttest: " + ex.Message);
                Log("Selbsttest: Fehler – " + ex);
            }
        }

        private static string Safe(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

        // ================================================================== extras

        private void SaveLegend()
        {
            using (var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = "WorldForge_Gelaende_Farben.png" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    WfForge.SaveLegend(dlg.FileName);
                    Log("Legende gespeichert: " + dlg.FileName + " – mit diesen Farben gemalte Bilder: Skizzen-Art 'Gelände-Farben'.");
                }
            }
        }

        private void SavePreviewPng()
        {
            if (_world == null)
            {
                return;
            }
            using (var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = SafeName(_project.Name) + "_vorschau.png" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    using (Bitmap b = WfForge.Render(_world, (WfView)Math.Max(0, _view.SelectedIndex), _rules()?.GetColors(), _worldMap, 8192))
                    {
                        b.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Log("Vorschau gespeichert: " + dlg.FileName);
                }
            }
        }

        private void ExportFiles()
        {
            if (!_worldIsFull || _worldMap == null)
            {
                MessageBox.Show(this, "Zuerst die Welt bauen (F6).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool png = _worldMap.Bits == 16;
            using (var dlg = new SaveFileDialog { Filter = png ? "PNG (16 Bit)|*.png" : "BMP (8 Bit)|*.bmp", FileName = "WorldForge_" + SafeName(_project.Name) + (png ? ".png" : ".bmp") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                IndexedBitmapIO.Save(dlg.FileName, _worldMap, _rules().GetColors());
                WfForge.ToLayer(_world, _worldMap, _rules(), _project).Save(StaticsLayer.PathFor(dlg.FileName));
                Log($"Gespeichert: {dlg.FileName} + {Path.GetFileName(StaticsLayer.PathFor(dlg.FileName))} ({_world.Statics.Count:N0} Statics)");
            }
        }

        private void ShowHelp()
        {
            var f = new Form { Text = "WorldForge – Hilfe", Width = 820, Height = 760, StartPosition = FormStartPosition.CenterParent };
            f.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f), Text = WfHelp.Text.Replace("\n", "\r\n") });
            f.Show(this);
        }

        // ================================================================== log

        private void SetStatus(string s) => _status.Text = s;

        private void Log(string s)
        {
            _log.Items.Add($"{DateTime.Now:HH:mm:ss}  {s}");
            _log.TopIndex = Math.Max(0, _log.Items.Count - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _debounce.Dispose();
                _cts?.Cancel();
            }
            base.Dispose(disposing);
        }
    }
}
