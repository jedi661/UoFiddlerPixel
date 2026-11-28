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
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WorldForgeForm : Form
    {
        /// <summary>Hands a finished world to the studio (colour map, statics layer, name, then build MUL).</summary>
        public delegate void ResultHandler(IndexedMap map, StaticsLayer layer, string name, bool buildMul);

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
            tool.Items.Add(new ToolStripButton("Vorschau (F5)", null, (s, e) => StartPreview()));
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
            extras.DropDownItems.Add("Gelände-Legende als PNG speichern (für Skizzen) …", null, (s, e) => SaveLegend());
            extras.DropDownItems.Add("Vorschau als PNG speichern …", null, (s, e) => SavePreviewPng());
            extras.DropDownItems.Add("Farbkarte (BMP/PNG) + Statics-Ebene speichern …", null, (s, e) => ExportFiles());
            tool.Items.Add(extras);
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
            _preview.MapContextRequested += (mp, sp) =>
            {
                var menu = new ContextMenuStrip();
                foreach (WfFeatureKind k in Enum.GetValues(typeof(WfFeatureKind)))
                {
                    WfFeatureKind kind = k;
                    menu.Items.Add("Hier: " + WfModelText.KindName(kind), null, (s, e) => AddFeature(kind, mp));
                }
                menu.Show(_preview, sp);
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

        private void NewArchipelago(bool dungeons)
        {
            var p = new WfProject { Name = "Archipel", Width = 2304, Height = 1600, Seed = Environment.TickCount & 0xFFFF };
            p.Water.ShelfWidth = 3;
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
                _preview.SetImage(WfForge.Render(_world, view, palette, _worldMap, 2400));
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
                _result(_worldMap.Clone(), WfForge.ToLayer(_world), SafeName(_project.Name), build);
                Log(build ? "An Dragon Map Studio übergeben, MUL-Bau gestartet." : "An Dragon Map Studio übergeben.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Übernehmen fehlgeschlagen: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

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
                WfForge.ToLayer(_world).Save(StaticsLayer.PathFor(dlg.FileName));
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
