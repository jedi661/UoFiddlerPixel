/***************************************************************************
 *
 * MultiEditor – "Nach Vorlage bauen": new multis after the pattern of existing ones
 *   left:   learned templates (from the current multi, files or multi.mul), learning also feeds the role knowledge
 *   middle: size, turn, floors, parts of a second template (combine two)
 *   right:  preview of the result and what was found in the template
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Ultima;
using UoFiddler.Controls.Classes;
using UoFiddler.Plugin.MultiEditor.Classes;
using UoFiddler.Plugin.MultiEditor.UserControls;

namespace UoFiddler.Plugin.MultiEditor.Forms
{
    public sealed class TemplateBuilderForm : Form
    {
        private readonly Func<List<ImportTile>> _getCurrentTiles;
        private readonly Action<List<ImportTile>, string> _createNew;
        private readonly Action<List<ImportTile>> _insert;

        private readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly NumericUpDown _width = new NumericUpDown { Minimum = 0, Maximum = 400, Width = 70 };
        private readonly NumericUpDown _depth = new NumericUpDown { Minimum = 0, Maximum = 400, Width = 70 };
        private readonly NumericUpDown _seed = new NumericUpDown { Minimum = 1, Maximum = 999999, Value = 1, Width = 80 };
        private readonly ComboBox _rotation = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
        private readonly CheckBox _reroll = new CheckBox { Text = L.T("Zufalls-Böden neu mischen", "Mix floors anew"), Checked = true, AutoSize = true };
        private readonly CheckBox _walkCheck = new CheckBox { Text = L.T("Begehbarkeit prüfen", "Check walkability"), Checked = true, AutoSize = true };
        private const string Memory = "TemplateBuilder";
        private readonly ComboBox _parts = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly PictureBox _preview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(40, 44, 52) };
        private readonly PictureBox _source = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(40, 44, 52) };
        private readonly TextBox _info = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Info };
        private readonly Random _rnd = new Random();

        private List<ImportTile> _result = new List<ImportTile>();
        private TemplateAnalysis _analysis;
        private bool _loading;
        private static string NoParts => L.T("(eigene Bauteile)", "(own parts)");

        private MultiTemplate _current;

        // ---- sections (per template): own counts and locks ----
        private readonly DataGridView _zoneGrid = new DataGridView
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        private readonly PictureBox _zonePlan = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(40, 44, 52) };
        private readonly Dictionary<string, int> _countsX = new Dictionary<string, int>(), _countsY = new Dictionary<string, int>();
        private readonly HashSet<string> _lockedX = new HashSet<string>(), _lockedY = new HashSet<string>();

        // ---- attach a second template ----
        private readonly ComboBox _attach = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        private readonly ComboBox _attachSide = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        private readonly ComboBox _attachAlign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        private readonly NumericUpDown _attachGap = new NumericUpDown { Minimum = -10, Maximum = 40, Value = 0, Width = 50 };
        private static string NoAttach => L.T("(nichts anbauen)", "(attach nothing)");
        private readonly MultiThumbList _mulList;

        public TemplateBuilderForm(Func<List<ImportTile>> getCurrentTiles, Action<List<ImportTile>, string> createNew, Action<List<ImportTile>> insert,
            Func<Dictionary<int, string>> getMultiNames = null)
        {
            _getCurrentTiles = getCurrentTiles;
            _createNew = createNew;
            _insert = insert;

            Text = L.T("Nach Vorlage bauen – neue Multis nach dem Muster vorhandener", "Build from template – new multis after the pattern of existing ones");
            Width = 1200;
            Height = 780;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;

            // ---------- left: templates ----------
            var learnBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 66, Padding = new Padding(2) };
            learnBar.Controls.Add(Btn(L.T("Aktuelles Multi lernen", "Learn current multi"), (_, _) => LearnCurrent(), 150));
            learnBar.Controls.Add(Btn(L.T("Datei…", "File…"), (_, _) => LearnFiles(), 60));
            learnBar.Controls.Add(Btn("Multi.mul…", (_, _) => LearnMul(), 80));
            learnBar.Controls.Add(Btn(L.T("Umbenennen", "Rename"), (_, _) => Rename(), 90));
            learnBar.Controls.Add(Btn(L.T("Löschen", "Delete"), (_, _) => Delete(), 70));
            var learned = new Panel { Dock = DockStyle.Fill };
            learned.Controls.Add(_list);
            learned.Controls.Add(learnBar);

            // multi.mul with thumbnails: click = use as template right away, double click / button = keep it as a learned template
            _mulList = new MultiThumbList(getMultiNames) { Dock = DockStyle.Fill };
            var mulBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(2) };
            mulBar.Controls.Add(Btn(L.T("Als Vorlage speichern", "Keep as template"), (_, _) => KeepMul(_mulList.SelectedId), 150));
            mulBar.Controls.Add(new Label
            {
                AutoSize = false, Width = 300, Height = 30, ForeColor = SystemColors.GrayText,
                Text = L.T("Klick = sofort als Vorlage benutzen, Doppelklick = dauerhaft speichern (lernt auch die Rollen).",
                           "Click = use as template, double click = keep it (also learns the roles).")
            });
            var mulPage = new Panel { Dock = DockStyle.Fill };
            mulPage.Controls.Add(_mulList);
            mulPage.Controls.Add(mulBar);
            _mulList.MultiSelected += id => UseMul(id);
            _mulList.MultiActivated += id => KeepMul(id);

            var leftTabs = new TabControl { Dock = DockStyle.Fill };
            var tLearned = new TabPage(L.T("Gelernte Vorlagen", "Learned templates"));
            tLearned.Controls.Add(learned);
            var tMul = new TabPage("Multi.mul");
            tMul.Controls.Add(mulPage);
            leftTabs.TabPages.Add(tLearned);
            leftTabs.TabPages.Add(tMul);
            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(leftTabs);

            // ---------- options ----------
            _rotation.Items.AddRange(new object[] { "0°", "90°", "180°", "270°" });
            _rotation.SelectedIndex = 0;
            _parts.Items.Add(NoParts);
            _parts.SelectedIndex = 0;
            var opt = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 100, Padding = new Padding(4) };
            _attachSide.Items.AddRange(new object[] { L.T("Osten", "east"), L.T("Süden", "south"), L.T("Westen", "west"), L.T("Norden", "north") });
            _attachSide.SelectedIndex = 0;
            _attachAlign.Items.AddRange(new object[] { L.T("Anfang", "start"), L.T("Mitte", "middle"), L.T("Ende", "end") });
            _attachAlign.SelectedIndex = 1;
            _attach.Items.Add(NoAttach);
            _attach.SelectedIndex = 0;
            opt.Controls.AddRange(new Control[]
            {
                Lbl(L.T("Breite:", "Width:")), _width, Lbl(L.T("Tiefe:", "Depth:")), _depth, Lbl(L.T("Drehen:", "Turn:")), _rotation,
                Lbl(L.T("Zufallszahl:", "Seed:")), _seed, _reroll, _walkCheck,
                Lbl(L.T("Bauteile von:", "Parts from:")), _parts,
                Lbl(L.T("Anbauen:", "Attach:")), _attach, _attachSide, _attachAlign, Lbl(L.T("Abstand:", "Gap:")), _attachGap
            });

            var srcGroup = new GroupBox { Text = L.T("Vorlage", "Template"), Dock = DockStyle.Fill };
            srcGroup.Controls.Add(_source);
            var resGroup = new GroupBox { Text = L.T("Neu", "New"), Dock = DockStyle.Fill };
            resGroup.Controls.Add(_preview);
            var pics = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            pics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            pics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            pics.Controls.Add(srcGroup, 0, 0);
            pics.Controls.Add(resGroup, 1, 0);

            // tab "Sections": plan of the template with the sections, table with own counts / locks
            _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "axis", HeaderText = L.T("Achse", "Axis"), ReadOnly = true, FillWeight = 40 });
            _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "range", HeaderText = L.T("Bereich", "Range"), ReadOnly = true, FillWeight = 70 });
            _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "period", HeaderText = L.T("Periode", "Period"), ReadOnly = true, FillWeight = 50 });
            _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ratio", HeaderText = L.T("Gleich", "Equal"), ReadOnly = true, FillWeight = 50 });
            _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "count", HeaderText = L.T("Anzahl (leer = auto)", "Count (empty = auto)"), FillWeight = 80 });
            _zoneGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "lock", HeaderText = L.T("Gesperrt", "Locked"), FillWeight = 50 });
            var zoneSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            zoneSplit.Panel1.Controls.Add(_zonePlan);
            zoneSplit.Panel2.Controls.Add(_zoneGrid);
            zoneSplit.Panel2.Controls.Add(new Label
            {
                Dock = DockStyle.Top, Height = 34, ForeColor = SystemColors.GrayText,
                Text = L.T("Jeder Abschnitt wiederholt sich in der Vorlage. Anzahl = so oft im Ergebnis (z.B. nur den Ostflügel verlängern). Gesperrt = bleibt wie in der Vorlage. Die anderen folgen Breite / Tiefe.",
                           "Every section repeats in the template. Count = that often in the result (e.g. only make the east wing longer). Locked = stays as in the template. The others follow width / depth.")
            });

            var rightTabs = new TabControl { Dock = DockStyle.Fill };
            var tView = new TabPage(L.T("Ansicht", "View"));
            tView.Controls.Add(pics);
            var tZones = new TabPage(L.T("Abschnitte", "Sections"));
            tZones.Controls.Add(zoneSplit);
            rightTabs.TabPages.Add(tView);
            rightTabs.TabPages.Add(tZones);

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(rightTabs);
            right.Controls.Add(opt);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(4) };
            var build = Btn(L.T("Erzeugen (F5)", "Build (F5)"), (_, _) => DoBuild(), 110);
            build.Font = new Font(build.Font, FontStyle.Bold);
            bar.Controls.Add(build);
            bar.Controls.Add(Btn(L.T("Zufall (F6)", "Random (F6)"), (_, _) => DoRandom(), 100));
            bar.Controls.Add(new Label { Width = 20 });
            bar.Controls.Add(Btn(L.T("Als neues Multi", "As new multi"), (_, _) => { if (_result.Count > 0) _createNew?.Invoke(_result.Select(t => t.Clone()).ToList(), Selected?.Name ?? "Vorlage"); }, 120));
            bar.Controls.Add(Btn(L.T("Ins Multi einfügen", "Insert into multi"), (_, _) => { if (_result.Count > 0) _insert?.Invoke(_result.Select(t => t.Clone()).ToList()); }, 130));
            bar.Controls.Add(Btn(L.T("Als TXT speichern…", "Save as TXT…"), (_, _) => SaveText(), 130));
            bar.Controls.Add(Btn(L.T("Als Burg-Stil lernen", "Learn as castle style"), (_, _) => LearnCastleStyle(), 140));
            bar.Controls.Add(Btn(L.T("Hilfe", "Help"), (_, _) => HelpForm.ShowHelp(this, 18), 60));

            var infoPanel = new Panel { Dock = DockStyle.Bottom, Height = 110 };
            infoPanel.Controls.Add(_info);

            Controls.Add(split);
            Controls.Add(infoPanel);
            Controls.Add(bar);

            var tip = new ToolTip();
            tip.SetToolTip(_width, L.T("Neue Breite (0 = wie die Vorlage). Wächst/schrumpft in den Abschnitten, die sich in der Vorlage wiederholen.", "New width (0 = as template)."));
            tip.SetToolTip(_depth, L.T("Neue Tiefe (0 = wie die Vorlage).", "New depth (0 = as template)."));
            tip.SetToolTip(_parts, L.T("Grundriss dieser Vorlage, aber Mauern, Fenster, Böden und Dächer einer anderen Vorlage (nach ihrer Rolle).", "Layout of this template with the parts of another one."));
            tip.SetToolTip(_reroll, L.T("Gemischte Böden (z.B. Pflaster 0x050F-0x0514) werden neu verteilt – jede Variante sieht anders aus.", "Mixed floors are mixed anew."));

            tip.SetToolTip(_walkCheck, L.T("Prüft das Ergebnis: Stufen zu hoch, fehlender Boden, Decke zu niedrig.", "Checks the result: steps too high, missing floor, ceiling too low."));

            // remember the window and the last choices
            WindowMemory.Attach(this, Memory);
            _loading = true;
            _rotation.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "Rotation", 0), 0, 3);
            _reroll.Checked = WindowMemory.GetBool(Memory, "Reroll", true);
            _walkCheck.Checked = WindowMemory.GetBool(Memory, "WalkCheck", true);
            _seed.Value = Math.Clamp(WindowMemory.GetInt(Memory, "Seed", 1), (int)_seed.Minimum, (int)_seed.Maximum);
            _loading = false;
            Load += (_, _) =>
            {
                split.SplitterDistance = Math.Clamp(WindowMemory.GetInt(Memory, "Split", 380), 220, Math.Max(240, split.Width - 300));
                leftTabs.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "LeftTab", 0), 0, leftTabs.TabCount - 1);
            };
            FormClosing += (_, _) =>
            {
                WindowMemory.Set(Memory, "Rotation", _rotation.SelectedIndex);
                WindowMemory.Set(Memory, "Reroll", _reroll.Checked);
                WindowMemory.Set(Memory, "WalkCheck", _walkCheck.Checked);
                WindowMemory.Set(Memory, "Seed", (int)_seed.Value);
                WindowMemory.Set(Memory, "Split", split.SplitterDistance);
                WindowMemory.Set(Memory, "LeftTab", leftTabs.SelectedIndex);
                WindowMemory.Set(Memory, "Template", (_list.SelectedItem as MultiTemplate)?.Source + "|" + (_list.SelectedItem as MultiTemplate)?.Name);
                WindowMemory.Set(Memory, "Parts", (_parts.SelectedItem as MultiTemplate)?.Source + "|" + (_parts.SelectedItem as MultiTemplate)?.Name);
                WindowMemory.Set(Memory, "Attach", (_attach.SelectedItem as MultiTemplate)?.Source + "|" + (_attach.SelectedItem as MultiTemplate)?.Name);
                WindowMemory.Set(Memory, "AttachSide", _attachSide.SelectedIndex);
                WindowMemory.Set(Memory, "AttachAlign", _attachAlign.SelectedIndex);
                WindowMemory.Set(Memory, "AttachGap", (int)_attachGap.Value);
            };
            _list.SelectedIndexChanged += (_, _) =>
            {
                if (_list.SelectedItem is MultiTemplate t)
                {
                    _current = t;
                    SelectTemplate();
                }
            };
            foreach (Control c in new Control[] { _width, _depth, _seed })
            {
                ((NumericUpDown)c).ValueChanged += (_, _) => { if (!_loading) DoBuild(); };
            }

            _rotation.SelectedIndexChanged += (_, _) => { if (!_loading) DoBuild(); };
            _attach.SelectedIndexChanged += (_, _) => { if (!_loading) DoBuild(); };
            _attachSide.SelectedIndexChanged += (_, _) => { if (!_loading) DoBuild(); };
            _attachAlign.SelectedIndexChanged += (_, _) => { if (!_loading) DoBuild(); };
            _attachGap.ValueChanged += (_, _) => { if (!_loading) DoBuild(); };
            _zoneGrid.CellValueChanged += (_, e) => ZoneEdited(e.RowIndex);
            _zoneGrid.CurrentCellDirtyStateChanged += (_, _) =>
            {
                if (_zoneGrid.IsCurrentCellDirty && _zoneGrid.CurrentCell is DataGridViewCheckBoxCell)
                {
                    _zoneGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };
            _zoneGrid.SelectionChanged += (_, _) => DrawZonePlan();
            _zonePlan.SizeChanged += (_, _) => DrawZonePlan();
            _reroll.CheckedChanged += (_, _) => { if (!_loading) DoBuild(); };
            _parts.SelectedIndexChanged += (_, _) => { if (!_loading) DoBuild(); };
            _walkCheck.CheckedChanged += (_, _) => { if (!_loading) DoBuild(); };
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    DoBuild();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.F6)
                {
                    DoRandom();
                    e.Handled = true;
                }
            };

            // last template and parts donor
            MultiTemplate Find(string key) => TemplateLibrary.Instance.Templates.FirstOrDefault(t => t.Source + "|" + t.Name == key);
            MultiTemplate donor = Find(WindowMemory.Get(Memory, "Parts", string.Empty));
            MultiTemplate attach = Find(WindowMemory.Get(Memory, "Attach", string.Empty));
            _loading = true;
            _attachSide.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "AttachSide", 0), 0, 3);
            _attachAlign.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "AttachAlign", 1), 0, 2);
            _attachGap.Value = Math.Clamp(WindowMemory.GetInt(Memory, "AttachGap", 0), (int)_attachGap.Minimum, (int)_attachGap.Maximum);
            _loading = false;
            FillList(Find(WindowMemory.Get(Memory, "Template", string.Empty)));
            if (donor != null)
            {
                _parts.SelectedItem = donor;
            }

            if (attach != null)
            {
                _attach.SelectedItem = attach;
            }
        }

        private MultiTemplate Selected => _current;

        private static MultiTemplate FromMul(int id, string name)
        {
            MultiComponentList m = Multis.GetComponents(id);
            if (m == MultiComponentList.Empty)
            {
                return null;
            }

            return new MultiTemplate
            {
                Name = string.IsNullOrWhiteSpace(name) ? $"Multi 0x{id:X}" : $"Multi 0x{id:X} {name}",
                Source = $"multi.mul 0x{id:X}",
                Tiles = TemplateVariator.Normalize(MultiFormats.FromSdk(m))
            };
        }

        /// <summary>A multi of multi.mul as template right away (not stored)</summary>
        private void UseMul(int id)
        {
            if (id < 0)
            {
                return;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                MultiTemplate t = FromMul(id, _mulList.NameOf(id));
                if (t == null || t.Tiles.Count == 0)
                {
                    Say(L.T($"Multi 0x{id:X} ist leer.", $"Multi 0x{id:X} is empty."));
                    return;
                }

                _current = t;
                SelectTemplate();
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Keep a multi of multi.mul as learned template</summary>
        private void KeepMul(int id)
        {
            if (id < 0)
            {
                Say(L.T("Erst ein Multi in der Liste anklicken.", "Click a multi in the list first."));
                return;
            }

            MultiTemplate t = FromMul(id, _mulList.NameOf(id));
            if (t == null)
            {
                return;
            }

            if (TemplateLibrary.Instance.Templates.Any(x => x.Source == t.Source))
            {
                Say(L.T($"{t.Name} ist schon als Vorlage gespeichert.", $"{t.Name} is already a template."));
                return;
            }

            AddTemplate(t.Tiles, t.Name, t.Source);
            Say(L.T($"{t.Name} als Vorlage gespeichert (Reiter „Gelernte Vorlagen“).", $"{t.Name} kept as template."));
        }

        private static Label Lbl(string text) => new Label { Text = text, AutoSize = true, Margin = new Padding(6, 7, 2, 0) };

        private static Button Btn(string text, EventHandler click, int width)
        {
            var b = new Button { Text = text, Width = width, Height = 26 };
            b.Click += click;
            return b;
        }

        private void Say(string text) => _info.Text = text;

        private void FillList(MultiTemplate select)
        {
            _loading = true;
            _list.BeginUpdate();
            _list.Items.Clear();
            object keepParts = _parts.SelectedItem;
            object keepAttach = _attach.SelectedItem;
            _parts.Items.Clear();
            _parts.Items.Add(NoParts);
            _attach.Items.Clear();
            _attach.Items.Add(NoAttach);
            foreach (MultiTemplate t in TemplateLibrary.Instance.Templates)
            {
                _list.Items.Add(t);
                _parts.Items.Add(t);
                _attach.Items.Add(t);
            }

            _list.EndUpdate();
            _parts.SelectedItem = keepParts != null && _parts.Items.Contains(keepParts) ? keepParts : NoParts;
            _attach.SelectedItem = keepAttach != null && _attach.Items.Contains(keepAttach) ? keepAttach : NoAttach;
            _loading = false;
            if (select != null && _list.Items.Contains(select))
            {
                _list.SelectedItem = select;
            }
            else if (_list.Items.Count > 0)
            {
                _list.SelectedIndex = 0;
            }
            else
            {
                Say(L.T("Noch keine Vorlage: ein Multi laden und „Aktuelles Multi lernen“, oder eine Datei / eine Multi.mul-ID lernen.\r\n" +
                        "Danach lässt es sich in den Abschnitten, die sich wiederholen, strecken und stauchen, drehen, mit neuen Zufalls-Böden versehen " +
                        "oder mit den Bauteilen einer zweiten Vorlage bauen.",
                        "No template yet: load a multi and \"Learn current multi\", or learn a file / multi.mul id."));
            }
        }

        private void SelectTemplate()
        {
            MultiTemplate t = Selected;
            if (t == null)
            {
                return;
            }

            _analysis = TemplateVariator.Analyze(t.Tiles);
            _countsX.Clear();
            _countsY.Clear();
            _lockedX.Clear();
            _lockedY.Clear();
            FillZones();
            _loading = true;
            _width.Value = Math.Min(_width.Maximum, _analysis.Width);
            _depth.Value = Math.Min(_depth.Maximum, _analysis.Depth);
            _loading = false;
            Image old = _source.Image;
            _source.Image = SafeRender(t.Tiles);
            old?.Dispose();
            DoBuild();
        }

        private static Bitmap SafeRender(IList<ImportTile> tiles)
        {
            try
            {
                return MultiPreview.Render(tiles, 1600, 1600);
            }
            catch
            {
                return null;
            }
        }

        private void DoBuild()
        {
            MultiTemplate t = Selected;
            if (t == null)
            {
                return;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                var notes = new List<string>();
                var o = new VariatorOptions
                {
                    Width = (int)_width.Value,
                    Depth = (int)_depth.Value,
                    Rotation = _rotation.SelectedIndex,
                    RerollFloors = _reroll.Checked,
                    Seed = (int)_seed.Value,
                    CountsX = new Dictionary<string, int>(_countsX),
                    CountsY = new Dictionary<string, int>(_countsY),
                    LockedX = new HashSet<string>(_lockedX),
                    LockedY = new HashSet<string>(_lockedY)
                };
                _result = TemplateVariator.Generate(t.Tiles, o, notes);
                if (_parts.SelectedItem is MultiTemplate donor && !ReferenceEquals(donor, t))
                {
                    _result = TemplateVariator.Restyle(_result, donor.Tiles, o.Seed, notes);
                    notes.Add(L.T($"Bauteile von „{donor.Name}“.", $"Parts from \"{donor.Name}\"."));
                }

                if (_attach.SelectedItem is MultiTemplate other)
                {
                    List<ImportTile> second = TemplateVariator.Generate(other.Tiles, new VariatorOptions { RerollFloors = _reroll.Checked, Seed = (int)_seed.Value + 1 }, null);
                    _result = TemplateVariator.Attach(_result, second, (AttachSide)_attachSide.SelectedIndex, (AttachAlign)_attachAlign.SelectedIndex, (int)_attachGap.Value, notes);
                    notes.Add(L.T($"Angebaut: „{other.Name}“.", $"Attached: \"{other.Name}\"."));
                }

                Image old = _preview.Image;
                _preview.Image = SafeRender(_result);
                old?.Dispose();
                Say(string.Join("\r\n", notes) + "\r\n" + (_analysis?.Describe() ?? string.Empty) + WalkSummary());
            }
            catch (Exception ex)
            {
                Say(ex.Message);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Walkability of the result (without a start point: steps, floors, ceilings)</summary>
        private string WalkSummary()
        {
            if (!_walkCheck.Checked || _result.Count == 0)
            {
                return string.Empty;
            }

            try
            {
                var checker = new WalkabilityChecker();
                checker.Run(_result, null);
                if (checker.Issues.Count == 0)
                {
                    return "\r\n" + L.T($"Begehbarkeit: in Ordnung ({checker.WalkableSurfaces} begehbare Flächen).", $"Walkability: fine ({checker.WalkableSurfaces} walkable surfaces).");
                }

                string kinds = string.Join(", ", checker.Issues.GroupBy(i => i.KindName).Select(g => $"{g.Key} {g.Count()}"));
                string first = string.Join("; ", checker.Issues.Take(6).Select(i => $"{i.X},{i.Y} z {i.Z}"));
                return "\r\n" + L.T($"Begehbarkeit: {checker.Issues.Count} Hinweise ({kinds}), z.B. {first}", $"Walkability: {checker.Issues.Count} hints ({kinds}), e.g. {first}");
            }
            catch (Exception ex)
            {
                return "\r\n" + L.T("Begehbarkeit nicht prüfbar: ", "Walkability not checked: ") + ex.Message;
            }
        }

        private void FillZones()
        {
            _loading = true;
            _zoneGrid.Rows.Clear();
            if (_analysis != null)
            {
                foreach ((string axis, RepeatZone z) in _analysis.ZonesX.Select(z => ("X", z)).Concat(_analysis.ZonesY.Select(z => ("Y", z))))
                {
                    int row = _zoneGrid.Rows.Add(axis, $"{z.Start}–{z.End - 1}", z.Period, $"{z.Ratio:P0}", string.Empty, false);
                    _zoneGrid.Rows[row].Tag = (axis, z);
                    _zoneGrid.Rows[row].Cells["count"].ToolTipText = L.T($"In der Vorlage {z.Count}×", $"{z.Count}× in the template");
                }
            }

            _loading = false;
            DrawZonePlan();
        }

        private void ZoneEdited(int row)
        {
            if (_loading || row < 0 || _zoneGrid.Rows[row].Tag is not ValueTuple<string, RepeatZone> tag)
            {
                return;
            }

            (string axis, RepeatZone z) = tag;
            Dictionary<string, int> counts = axis == "X" ? _countsX : _countsY;
            HashSet<string> locked = axis == "X" ? _lockedX : _lockedY;
            string text = Convert.ToString(_zoneGrid.Rows[row].Cells["count"].Value)?.Trim() ?? string.Empty;
            if (int.TryParse(text, out int n) && n >= 1)
            {
                counts[z.Key] = Math.Min(n, 200);
            }
            else
            {
                counts.Remove(z.Key);
            }

            if (_zoneGrid.Rows[row].Cells["lock"].Value is true)
            {
                locked.Add(z.Key);
            }
            else
            {
                locked.Remove(z.Key);
            }

            DrawZonePlan();
            DoBuild();
        }

        /// <summary>Plan of the template from above (lighter = higher); the sections as stripes, the selected one bright</summary>
        private void DrawZonePlan()
        {
            MultiTemplate t = Selected;
            if (t == null || _analysis == null || _zonePlan.Width < 20)
            {
                return;
            }

            int w = Math.Max(1, _analysis.Width), d = Math.Max(1, _analysis.Depth);
            int cs = Math.Clamp(Math.Min((_zonePlan.Width - 10) / w, (_zonePlan.Height - 10) / d), 2, 16);
            var bmp = new Bitmap((w * cs) + 2, (d * cs) + 2);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(40, 44, 52));
                List<ImportTile> tiles = TemplateVariator.Normalize(t.Tiles);
                int minZ = tiles.Count > 0 ? tiles.Min(x => x.Z) : 0, maxZ = tiles.Count > 0 ? Math.Max(minZ + 1, tiles.Max(x => x.Z)) : 1;
                foreach (var cell in tiles.GroupBy(x => (x.X, x.Y)))
                {
                    int z = cell.Max(x => x.Z);
                    int v = 70 + (int)(140.0 * (z - minZ) / (maxZ - minZ));
                    using var br = new SolidBrush(Color.FromArgb(v, v, v));
                    g.FillRectangle(br, 1 + (cell.Key.X * cs), 1 + (cell.Key.Y * cs), cs, cs);
                }

                (string axis, RepeatZone zone)? selected = _zoneGrid.CurrentRow?.Tag is ValueTuple<string, RepeatZone> sel ? sel : null;
                foreach (DataGridViewRow r in _zoneGrid.Rows)
                {
                    if (r.Tag is not ValueTuple<string, RepeatZone> tag)
                    {
                        continue;
                    }

                    (string axis, RepeatZone z) = tag;
                    bool isSel = selected.HasValue && selected.Value.axis == axis && selected.Value.zone == z;
                    bool locked = (axis == "X" ? _lockedX : _lockedY).Contains(z.Key);
                    Color c = locked ? Color.FromArgb(isSel ? 140 : 70, 220, 60, 60) : axis == "X" ? Color.FromArgb(isSel ? 150 : 60, 60, 140, 255) : Color.FromArgb(isSel ? 150 : 60, 60, 220, 120);
                    using var br = new SolidBrush(c);
                    if (axis == "X")
                    {
                        g.FillRectangle(br, 1 + (z.Start * cs), 1, z.Period * z.Count * cs, d * cs);
                    }
                    else
                    {
                        g.FillRectangle(br, 1, 1 + (z.Start * cs), w * cs, z.Period * z.Count * cs);
                    }
                }
            }

            Image old = _zonePlan.Image;
            _zonePlan.Image = bmp;
            old?.Dispose();
        }

        private void DoRandom()
        {
            if (_analysis == null)
            {
                return;
            }

            _loading = true;
            int minW = Math.Max(1, _analysis.MinWidth), minD = Math.Max(1, _analysis.MinDepth);
            _width.Value = Math.Min(_width.Maximum, _rnd.Next(minW, Math.Max(minW + 1, _analysis.Width * 2)));
            _depth.Value = Math.Min(_depth.Maximum, _rnd.Next(minD, Math.Max(minD + 1, _analysis.Depth * 2)));
            _seed.Value = _rnd.Next(1, 999999);
            _loading = false;
            DoBuild();
        }

        // ---------- learning ----------

        private void AddTemplate(IList<ImportTile> tiles, string name, string source)
        {
            List<ImportTile> norm = TemplateVariator.Normalize(tiles);
            if (norm.Count == 0)
            {
                Say(L.T("Keine Teile gefunden.", "No parts found."));
                return;
            }

            var t = new MultiTemplate { Name = name, Source = source, Tiles = norm };
            TemplateLibrary.Instance.Templates.Add(t);
            TemplateLibrary.Instance.Save();

            // learning also improves the role knowledge (walls, windows, floors, roofs) used for combining
            try
            {
                StyleKnowledge.Instance.Learn(norm, name);
                StyleKnowledge.Instance.Save();
            }
            catch
            {
                // knowledge is optional
            }

            FillList(t);
        }

        private void LearnCurrent()
        {
            List<ImportTile> tiles = _getCurrentTiles?.Invoke();
            if (tiles == null || tiles.Count == 0)
            {
                Say(L.T("Im Editor ist kein Multi geladen.", "No multi loaded in the editor."));
                return;
            }

            string name = Ask(L.T("Name der Vorlage", "Template name"), "Vorlage " + (TemplateLibrary.Instance.Templates.Count + 1));
            if (name != null)
            {
                AddTemplate(tiles, name, "Editor");
            }
        }

        private void LearnFiles()
        {
            using var dlg = new OpenFileDialog { Multiselect = true, Filter = MultiFormats.ImportFilter };
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            foreach (string f in dlg.FileNames)
            {
                try
                {
                    ImportResult r = MultiFormats.Load(f);
                    AddTemplate(r.Tiles, Path.GetFileNameWithoutExtension(f).Replace('_', ' '), f);
                }
                catch (Exception ex)
                {
                    Say(ex.Message);
                }
            }
        }

        private void LearnMul()
        {
            var d = new SimpleDialog(L.T("Vorlage aus Multi.mul", "Template from Multi.mul"))
                .AddText("from", L.T("Von ID:", "From id:"), "0xAE")
                .AddText("to", L.T("Bis ID (leer = nur eine):", "To id (empty = one):"), string.Empty);
            if (!d.ShowOk(this) || !SimpleDialog.TryParseId(d.GetText("from"), out int from))
            {
                return;
            }

            if (!SimpleDialog.TryParseId(d.GetText("to"), out int to))
            {
                to = from;
            }

            for (int id = Math.Max(0, from); id <= Math.Min(Multis.MaximumMultiIndex - 1, to); ++id)
            {
                try
                {
                    MultiComponentList m = Multis.GetComponents(id);
                    if (m != MultiComponentList.Empty)
                    {
                        AddTemplate(MultiFormats.FromSdk(m), $"Multi 0x{id:X}", $"multi.mul 0x{id:X}");
                    }
                }
                catch (Exception ex)
                {
                    Say(ex.Message);
                }
            }
        }

        private string Ask(string title, string value)
        {
            var d = new SimpleDialog(title).AddText("name", L.T("Name:", "Name:"), value);
            return d.ShowOk(this) && !string.IsNullOrWhiteSpace(d.GetText("name")) ? d.GetText("name").Trim() : null;
        }

        private void Rename()
        {
            MultiTemplate t = _list.SelectedItem as MultiTemplate;
            string name = t != null ? Ask(L.T("Vorlage umbenennen", "Rename template"), t.Name) : null;
            if (name == null)
            {
                return;
            }

            t.Name = name;
            TemplateLibrary.Instance.Save();
            FillList(t);
        }

        private void Delete()
        {
            MultiTemplate t = _list.SelectedItem as MultiTemplate;
            if (t == null || MessageBox.Show(this, L.T($"Vorlage „{t.Name}“ löschen?", $"Delete template \"{t.Name}\"?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            TemplateLibrary.Instance.Templates.Remove(t);
            TemplateLibrary.Instance.Save();
            FillList(null);
        }

        private void LearnCastleStyle()
        {
            MultiTemplate t = Selected;
            if (t == null)
            {
                return;
            }

            var report = new List<string>();
            CastleStyle s = CastleStyle.Learn(t.Tiles, CastleStyleLibrary.Instance.Styles.FirstOrDefault(), "Gelernt: " + t.Name, report);
            CastleStyleLibrary.Instance.Styles.Add(s);
            CastleStyleLibrary.Instance.Save();
            Say(L.T($"Burg-Stil „{s.Name}“ angelegt – im Burg-Baukasten auswählbar:", $"Castle style \"{s.Name}\" created:") + "\r\n" + string.Join("\r\n", report));
        }

        private void SaveText()
        {
            if (_result.Count == 0)
            {
                return;
            }

            using var dlg = new SaveFileDialog { Filter = "Multi TXT (*.txt)|*.txt", FileName = (Selected?.Name ?? "Vorlage") + "_neu.txt" };
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            int cx = _result.Max(t => t.X) / 2, cy = _result.Max(t => t.Y) / 2;
            var list = new List<ImportTile> { new ImportTile { Id = 1, Flag = 0 } };
            list.AddRange(_result.Select(t =>
            {
                ImportTile c = t.Clone();
                c.X -= cx;
                c.Y -= cy;
                return c;
            }));
            MultiFormats.SaveTextList(dlg.FileName, list, true, false);
            Say(L.T($"{_result.Count} Teile gespeichert: {dlg.FileName}", $"{_result.Count} parts saved: {dlg.FileName}"));
        }
    }
}
