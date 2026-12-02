/***************************************************************************
 *
 * MultiEditor – castle construction kit window ("Burg-Baukasten")
 *   left:   building style (combo, learn, edit the parts) and the castle options
 *   right:  what was built – iso view (art) and ground plan, both cut at a chosen height
 *   bottom: build, random, new multi, insert, save as text
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Ultima;
using UoFiddler.Plugin.MultiEditor.Classes;

namespace UoFiddler.Plugin.MultiEditor.Forms
{
    public sealed class CastleBuilderForm : Form
    {
        private readonly Func<List<ImportTile>> _getCurrentTiles;
        private readonly Action<List<ImportTile>, string> _createNew;
        private readonly Action<List<ImportTile>> _insert;

        private readonly ComboBox _styleCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox _towerStyleCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox _keepStyleCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private const string SameStyle = "(wie Baustil)";
        private readonly PropertyGrid _optionGrid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, PropertySort = PropertySort.Categorized };
        private readonly PropertyGrid _styleGrid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, PropertySort = PropertySort.Categorized };
        private readonly PictureBox _iso = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, BackColor = Color.FromArgb(40, 44, 52) };
        private readonly PictureBox _plan = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, BackColor = Color.FromArgb(40, 44, 52) };
        private readonly TrackBar _cut = new TrackBar { Dock = DockStyle.Fill, TickStyle = TickStyle.None, Minimum = 0, Maximum = 100, Value = 100 };
        private readonly Label _cutLabel = new Label { AutoSize = false, Width = 120, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Left };
        private readonly CheckBox _tint = new CheckBox { Text = "Teile einfärben", AutoSize = true, Dock = DockStyle.Right };
        private readonly TextBox _info = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Info };
        private readonly TabControl _views = new TabControl { Dock = DockStyle.Fill };

        private CastleOptions _options = new CastleOptions();
        private CastleResult _result;
        private readonly Random _rnd = new Random();

        private static readonly Dictionary<CastlePart, Color> _colors = new Dictionary<CastlePart, Color>
        {
            [CastlePart.Foundation] = Color.FromArgb(150, 140, 120),
            [CastlePart.Courtyard] = Color.FromArgb(190, 180, 150),
            [CastlePart.Wall] = Color.FromArgb(95, 95, 105),
            [CastlePart.Window] = Color.FromArgb(90, 160, 230),
            [CastlePart.Floor] = Color.FromArgb(160, 110, 60),
            [CastlePart.Walk] = Color.FromArgb(215, 195, 120),
            [CastlePart.Roof] = Color.FromArgb(150, 70, 60),
            [CastlePart.Battlement] = Color.FromArgb(220, 60, 50),
            [CastlePart.Stair] = Color.FromArgb(245, 150, 30),
            [CastlePart.Gable] = Color.FromArgb(120, 40, 40),
            [CastlePart.Entrance] = Color.FromArgb(250, 210, 60),
            [CastlePart.Gate] = Color.Black
        };

        private static readonly Dictionary<CastlePart, string> _names = new Dictionary<CastlePart, string>
        {
            [CastlePart.Foundation] = "Fundament",
            [CastlePart.Courtyard] = "Hof",
            [CastlePart.Wall] = "Mauer",
            [CastlePart.Window] = "Fenster",
            [CastlePart.Floor] = "Boden",
            [CastlePart.Walk] = "Wehrgang",
            [CastlePart.Roof] = "Dach",
            [CastlePart.Battlement] = "Zinnen",
            [CastlePart.Stair] = "Treppe",
            [CastlePart.Gable] = "Giebel",
            [CastlePart.Entrance] = "Stufen",
            [CastlePart.Gate] = "Tor"
        };

        public CastleBuilderForm(Func<List<ImportTile>> getCurrentTiles, Action<List<ImportTile>, string> createNew, Action<List<ImportTile>> insert)
        {
            _getCurrentTiles = getCurrentTiles;
            _createNew = createNew;
            _insert = insert;

            Text = L.T("Burg-Baukasten – Wehrmauer, Türme, Torhaus, Burgfried", "Castle kit – curtain wall, towers, gatehouse, keep");
            Width = 1250;
            Height = 820;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;

            // ---------- left side ----------
            var styleRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 90, ColumnCount = 2, RowCount = 3 };
            styleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
            styleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            styleRow.Controls.Add(new Label { Text = L.T("Baustil:", "Style:"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            styleRow.Controls.Add(_styleCombo, 1, 0);
            styleRow.Controls.Add(new Label { Text = L.T("Türme / Tor:", "Towers / gate:"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            styleRow.Controls.Add(_towerStyleCombo, 1, 1);
            styleRow.Controls.Add(new Label { Text = L.T("Burgfried:", "Keep:"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            styleRow.Controls.Add(_keepStyleCombo, 1, 2);

            var styleButtons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(2) };
            var learn = Btn(L.T("Lernen ▾", "Learn ▾"), null, 90);
            var learnMenu = new ContextMenuStrip();
            learnMenu.Items.Add(L.T("Aus aktuellem Multi im Editor", "From the current multi"), null, (_, _) => LearnCurrent());
            learnMenu.Items.Add(L.T("Aus Datei (TXT, UOA, WSC, CSV, XML …)…", "From file (TXT, UOA, WSC, CSV, XML …)…"), null, (_, _) => LearnFiles());
            learnMenu.Items.Add(L.T("Aus Multi.mul (ID)…", "From Multi.mul (id)…"), null, (_, _) => LearnMul());
            learn.Click += (_, _) => learnMenu.Show(learn, new Point(0, learn.Height));
            styleButtons.Controls.Add(learn);
            styleButtons.Controls.Add(Btn(L.T("Kopie", "Copy"), (_, _) => CopyStyle(), 60));
            styleButtons.Controls.Add(Btn(L.T("Mischen…", "Mix…"), (_, _) => MixStyles(), 70));
            styleButtons.Controls.Add(Btn(L.T("Löschen", "Delete"), (_, _) => DeleteStyle(), 65));
            styleButtons.Controls.Add(Btn(L.T("Speichern", "Save"), (_, _) => { CastleStyleLibrary.Instance.Save(); FillStyles(Style); Say(L.T("Baustile gespeichert.", "Styles saved.")); }, 75));

            var leftTabs = new TabControl { Dock = DockStyle.Fill };
            var tOpt = new TabPage(L.T("Burg", "Castle"));
            tOpt.Controls.Add(_optionGrid);
            var tStyle = new TabPage(L.T("Bauteile", "Parts"));
            tStyle.Controls.Add(_styleGrid);
            leftTabs.TabPages.Add(tOpt);
            leftTabs.TabPages.Add(tStyle);

            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(leftTabs);
            left.Controls.Add(styleButtons);
            left.Controls.Add(styleRow);

            // ---------- right side ----------
            var cutRow = new Panel { Dock = DockStyle.Top, Height = 32, Padding = new Padding(4) };
            cutRow.Controls.Add(_cut);
            cutRow.Controls.Add(_cutLabel);
            cutRow.Controls.Add(_tint);

            var tIso = new TabPage(L.T("Ansicht", "View"));
            tIso.Controls.Add(_iso);
            var tPlan = new TabPage(L.T("Grundriss", "Plan"));
            tPlan.Controls.Add(_plan);
            _views.TabPages.Add(tIso);
            _views.TabPages.Add(tPlan);

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(_views);
            right.Controls.Add(cutRow);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);

            // ---------- bottom ----------
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(4) };
            var build = Btn(L.T("Erzeugen (F5)", "Build (F5)"), (_, _) => DoBuild(), 110);
            build.Font = new Font(build.Font, FontStyle.Bold);
            bar.Controls.Add(build);
            bar.Controls.Add(Btn(L.T("Zufall (F6)", "Random (F6)"), (_, _) => DoRandom(), 100));
            bar.Controls.Add(Btn(L.T("Standardwerte", "Defaults"), (_, _) => { _options = new CastleOptions(); _optionGrid.SelectedObject = _options; DoBuild(); }, 100));
            bar.Controls.Add(new Label { Width = 20 });
            bar.Controls.Add(Btn(L.T("Als neues Multi", "As new multi"), (_, _) => DoCreate(), 120));
            bar.Controls.Add(Btn(L.T("Ins Multi einfügen", "Insert into multi"), (_, _) => DoInsert(), 130));
            bar.Controls.Add(Btn(L.T("Als TXT speichern…", "Save as TXT…"), (_, _) => DoSaveText(), 130));
            bar.Controls.Add(Btn(L.T("Hilfe", "Help"), (_, _) => HelpForm.ShowHelp(this, 17), 60));

            var infoPanel = new Panel { Dock = DockStyle.Bottom, Height = 110 };
            infoPanel.Controls.Add(_info);

            Controls.Add(split);
            Controls.Add(infoPanel);
            Controls.Add(bar);

            var tip = new ToolTip();
            tip.SetToolTip(learn, L.T("Bauteile aus einem vorhandenen Multi lernen: Mauer, Fenster, Böden, Zinnen-Ring, Treppen, Giebeldach. Nicht Gefundenes bleibt wie im gewählten Stil.",
                "Learn parts from a multi: wall, windows, floors, battlements, stairs, gable roof. Missing parts stay as in the chosen style."));
            tip.SetToolTip(_cut, L.T("Schnitt: zeigt nur Teile bis zu dieser Höhe – so sieht man in die Stockwerke.", "Cut: shows only parts up to this height – look into the storeys."));
            tip.SetToolTip(_tint, L.T("Färbt die Teile nach ihrer Aufgabe (Mauer, Zinnen, Treppe …).", "Tints the parts by their role."));

            Load += (_, _) => split.SplitterDistance = 360;
            _optionGrid.SelectedObject = _options;
            _optionGrid.PropertyValueChanged += (_, _) => DoBuild();
            _styleGrid.PropertyValueChanged += (_, _) =>
            {
                _styleCombo.Refresh();
                DoBuild();
            };
            _styleCombo.SelectedIndexChanged += (_, _) =>
            {
                _styleGrid.SelectedObject = Style;
                DoBuild();
            };
            _towerStyleCombo.SelectedIndexChanged += (_, _) => DoBuild();
            _keepStyleCombo.SelectedIndexChanged += (_, _) => DoBuild();
            _cut.Scroll += (_, _) => ShowResult();
            _tint.CheckedChanged += (_, _) => ShowResult();
            _views.SelectedIndexChanged += (_, _) => ShowResult();
            _plan.SizeChanged += (_, _) => { if (_views.SelectedIndex == 1) ShowResult(); };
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
            FormClosed += (_, _) => CastleStyleLibrary.Instance.Save();

            FillStyles(null);
        }

        private CastleStyle Style => _styleCombo.SelectedItem as CastleStyle ?? CastleStyleLibrary.Instance.Styles.FirstOrDefault();

        private CastleStyle TowerStyle => _towerStyleCombo.SelectedItem as CastleStyle;

        private CastleStyle KeepStyle => _keepStyleCombo.SelectedItem as CastleStyle;

        private static Button Btn(string text, EventHandler click, int width)
        {
            var b = new Button { Text = text, Width = width, Height = 26 };
            if (click != null)
            {
                b.Click += click;
            }

            return b;
        }

        private void Say(string text)
        {
            _info.Text = text;
        }

        private void FillStyles(CastleStyle select)
        {
            _styleCombo.BeginUpdate();
            _styleCombo.Items.Clear();
            foreach (CastleStyle s in CastleStyleLibrary.Instance.Styles)
            {
                _styleCombo.Items.Add(s);
            }

            _styleCombo.EndUpdate();
            _styleCombo.SelectedItem = select != null && _styleCombo.Items.Contains(select) ? select : _styleCombo.Items.Count > 0 ? _styleCombo.Items[0] : null;

            foreach (ComboBox c in new[] { _towerStyleCombo, _keepStyleCombo })
            {
                object keep = c.SelectedItem;
                c.BeginUpdate();
                c.Items.Clear();
                c.Items.Add(SameStyle);
                foreach (CastleStyle st in CastleStyleLibrary.Instance.Styles)
                {
                    c.Items.Add(st);
                }

                c.EndUpdate();
                c.SelectedItem = keep != null && c.Items.Contains(keep) ? keep : SameStyle;
            }
        }

        // ---------- building ----------

        private void DoBuild()
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                _result = CastleBuilder.Build(_options, Style, TowerStyle, KeepStyle);
                _cut.Maximum = Math.Max(1, _result.TopZ + 20);
                _cut.Value = _cut.Maximum;
                _optionGrid.Refresh();
                ShowResult();
                var counts = _result.Parts.Values.GroupBy(p => p).OrderBy(g => g.Key).Select(g => $"{_names[g.Key]} {g.Count()}");
                Say(string.Join(Environment.NewLine, _result.Notes) + Environment.NewLine + string.Join(" · ", counts));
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

        private void DoRandom()
        {
            var o = new CastleOptions
            {
                Width = _rnd.Next(30, 64),
                Depth = _rnd.Next(28, 56),
                WallThickness = _rnd.Next(2, 4),
                WallStoreys = _rnd.Next(1, 3),
                CornerTowers = _rnd.Next(6) > 0,
                TowerSize = 7 + (2 * _rnd.Next(0, 3)),
                TowersPerSide = _rnd.Next(0, 3),
                Gatehouse = _rnd.Next(5) > 0,
                GateWidth = _rnd.Next(2, 5),
                GateSide = _rnd.Next(5, 7),
                GateDepth = _rnd.Next(7, 10),
                Keep = _rnd.Next(8) > 0,
                KeepWidth = _rnd.Next(9, 20),
                KeepDepth = _rnd.Next(8, 16),
                KeepStoreys = _rnd.Next(2, 6),
                KeepRoof = _rnd.Next(2) == 0 ? CastleRoof.Flach : CastleRoof.Giebel,
                KeepPlace = _rnd.Next(3) == 0 ? KeepPlace.Mitte : KeepPlace.Norden,
                WindowEvery = _rnd.Next(3, 6)
            };
            o.TowerStoreys = o.WallStoreys + _rnd.Next(1, 3);
            o.GateStoreys = o.WallStoreys + 1;
            o.Normalize();
            _options = o;
            _optionGrid.SelectedObject = _options;
            DoBuild();
        }

        private List<ImportTile> VisibleTiles()
        {
            if (_result == null)
            {
                return new List<ImportTile>();
            }

            return _result.Tiles.Where(t => t.Z <= _cut.Value).ToList();
        }

        private void ShowResult()
        {
            if (_result == null)
            {
                return;
            }

            _cutLabel.Text = _cut.Value >= _cut.Maximum ? L.T("Schnitt: alles", "Cut: all") : L.T($"Schnitt bis z {_cut.Value}", $"Cut at z {_cut.Value}");
            List<ImportTile> tiles = VisibleTiles();
            if (_views.SelectedIndex == 0)
            {
                Image old = _iso.Image;
                try
                {
                    _iso.Image = MultiPreview.Render(tiles, 4000, 4000, _tint.Checked ? t => _result.Parts.TryGetValue(t, out CastlePart p) ? _colors[p] : null : null);
                }
                catch (Exception ex)
                {
                    _iso.Image = null;
                    Say(L.T("Ansicht nicht möglich (Client-Dateien geladen?): ", "View not possible (client files loaded?): ") + ex.Message);
                }

                old?.Dispose();
            }
            else
            {
                Image old = _plan.Image;
                _plan.Image = RenderPlan(tiles);
                old?.Dispose();
            }
        }

        /// <summary>
        /// Ground plan: the top part of every cell (up to the cut), coloured by role, with legend
        /// </summary>
        private Bitmap RenderPlan(List<ImportTile> tiles)
        {
            int w = Math.Max(1, _result.Width), h = Math.Max(1, _result.Depth);
            int cs = Math.Clamp(Math.Min(Math.Max(200, _plan.Width - 20) / w, Math.Max(200, _plan.Height - 60) / h), 4, 24);
            int legendH = 44;
            var bmp = new Bitmap((w * cs) + 2, (h * cs) + legendH + 2);
            var top = new Dictionary<(int, int), ImportTile>();
            foreach (ImportTile t in tiles)
            {
                if (!top.TryGetValue((t.X, t.Y), out ImportTile o) || t.Z > o.Z || (t.Z == o.Z && Rank(t) > Rank(o)))
                {
                    top[(t.X, t.Y)] = t;
                }
            }

            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(40, 44, 52));
                int maxZ = Math.Max(1, tiles.Count > 0 ? tiles.Max(t => t.Z) : 1);
                foreach (var kv in top)
                {
                    ImportTile t = kv.Value;
                    Color c = _result.Parts.TryGetValue(t, out CastlePart p) ? _colors[p] : Color.Gray;
                    double light = 0.65 + (0.35 * t.Z / maxZ);
                    c = Color.FromArgb((int)Math.Min(255, c.R * light), (int)Math.Min(255, c.G * light), (int)Math.Min(255, c.B * light));
                    using var br = new SolidBrush(c);
                    g.FillRectangle(br, 1 + (t.X * cs), 1 + (t.Y * cs), cs, cs);
                }

                if (cs >= 8)
                {
                    using var pen = new Pen(Color.FromArgb(40, 0, 0, 0));
                    for (int x = 0; x <= w; ++x)
                    {
                        g.DrawLine(pen, 1 + (x * cs), 1, 1 + (x * cs), 1 + (h * cs));
                    }

                    for (int y = 0; y <= h; ++y)
                    {
                        g.DrawLine(pen, 1, 1 + (y * cs), 1 + (w * cs), 1 + (y * cs));
                    }
                }

                // legend
                using var font = new Font("Segoe UI", 8f);
                int lx = 4, ly = (h * cs) + 6;
                foreach (var kv in _colors)
                {
                    string name = _names[kv.Key];
                    int tw = (int)g.MeasureString(name, font).Width + 22;
                    if (lx + tw > bmp.Width)
                    {
                        lx = 4;
                        ly += 18;
                    }

                    using var br = new SolidBrush(kv.Value);
                    g.FillRectangle(br, lx, ly + 3, 10, 10);
                    g.DrawString(name, font, Brushes.Gainsboro, lx + 13, ly);
                    lx += tw;
                }
            }

            return bmp;
        }

        private int Rank(ImportTile t)
        {
            return _result.Parts.TryGetValue(t, out CastlePart p) ? p switch
            {
                CastlePart.Battlement => 5,
                CastlePart.Stair => 4,
                CastlePart.Wall or CastlePart.Window => 3,
                _ => 1
            } : 0;
        }

        private List<ImportTile> ResultTiles()
        {
            if (_result == null)
            {
                DoBuild();
            }

            return _result?.Tiles.Select(t => t.Clone()).ToList() ?? new List<ImportTile>();
        }

        private void DoCreate()
        {
            List<ImportTile> tiles = ResultTiles();
            if (tiles.Count > 0)
            {
                _createNew?.Invoke(tiles, "Burg");
            }
        }

        private void DoInsert()
        {
            List<ImportTile> tiles = ResultTiles();
            if (tiles.Count > 0)
            {
                _insert?.Invoke(tiles);
            }
        }

        private void DoSaveText()
        {
            List<ImportTile> tiles = ResultTiles();
            if (tiles.Count == 0)
            {
                return;
            }

            using var dlg = new SaveFileDialog { Filter = "Multi TXT (*.txt)|*.txt", FileName = "Burg.txt" };
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            // the multi center as first line like the exported multis (0x1 0 0 0 0), tiles around it
            int cx = _result.Width / 2, cy = _result.Depth / 2;
            var list = new List<ImportTile> { new ImportTile { Id = 1, X = 0, Y = 0, Z = 0, Flag = 0 } };
            list.AddRange(tiles.Select(t =>
            {
                ImportTile c = t.Clone();
                c.X -= cx;
                c.Y -= cy;
                return c;
            }));
            MultiFormats.SaveTextList(dlg.FileName, list, true, false);
            Say(L.T($"{tiles.Count} Teile gespeichert: {dlg.FileName} (Mitte {cx},{cy} = 0,0)", $"{tiles.Count} parts saved: {dlg.FileName} (center {cx},{cy} = 0,0)"));
        }

        // ---------- styles ----------

        private void AddLearned(IList<ImportTile> tiles, string name)
        {
            var report = new List<string>();
            CastleStyle learned = CastleStyle.Learn(tiles, Style, name, report);
            CastleStyleLibrary.Instance.Styles.Add(learned);
            CastleStyleLibrary.Instance.Save();
            FillStyles(learned);
            DoBuild();
            Say(L.T($"Gelernt aus {name} ({tiles.Count} Teile):", $"Learned from {name} ({tiles.Count} parts):") + Environment.NewLine + string.Join(Environment.NewLine, report));
        }

        private void LearnCurrent()
        {
            List<ImportTile> tiles = _getCurrentTiles?.Invoke();
            if (tiles == null || tiles.Count == 0)
            {
                Say(L.T("Im Editor ist kein Multi geladen.", "No multi loaded in the editor."));
                return;
            }

            AddLearned(tiles, "Gelernt: aktuelles Multi");
        }

        private void LearnFiles()
        {
            using var dlg = new OpenFileDialog { Filter = MultiFormats.ImportFilter };
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                ImportResult r = MultiFormats.Load(dlg.FileName);
                if (r.Tiles.Count == 0)
                {
                    Say(L.T("Keine Teile in der Datei.", "No parts in the file."));
                    return;
                }

                AddLearned(r.Tiles, "Gelernt: " + Path.GetFileNameWithoutExtension(dlg.FileName));
            }
            catch (Exception ex)
            {
                Say(ex.Message);
            }
        }

        private void LearnMul()
        {
            var d = new SimpleDialog(L.T("Aus Multi.mul lernen", "Learn from Multi.mul"))
                .AddText("id", L.T("Multi-ID:", "Multi id:"), "0x54")
                .AddInfo(L.T("Klassische Burgen / Festungen: 0x4C, 0x4D (Festung), 0x54 (Burg).", "Classic castles / keeps: 0x4C, 0x4D (fortress), 0x54 (castle)."));
            if (!d.ShowOk(this) || !SimpleDialog.TryParseId(d.GetText("id"), out int id))
            {
                return;
            }

            try
            {
                MultiComponentList m = Multis.GetComponents(id);
                if (m == MultiComponentList.Empty)
                {
                    Say(L.T($"Multi 0x{id:X} ist leer.", $"Multi 0x{id:X} is empty."));
                    return;
                }

                AddLearned(MultiFormats.FromSdk(m), $"Gelernt: Multi 0x{id:X}");
            }
            catch (Exception ex)
            {
                Say(ex.Message);
            }
        }

        /// <summary>
        /// A new style from two: per group of parts choose A, B or chance
        /// </summary>
        private void MixStyles()
        {
            var styles = CastleStyleLibrary.Instance.Styles;
            using var dlg = new Form { Text = L.T("Zwei Baustile mischen", "Mix two styles"), Width = 470, Height = 420, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false };
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8), AutoScroll = true };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var a = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var b = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            a.Items.AddRange(styles.Cast<object>().ToArray());
            b.Items.AddRange(styles.Cast<object>().ToArray());
            a.SelectedItem = Style;
            b.SelectedIndex = styles.Count > 1 ? (styles.IndexOf(Style) + 1) % styles.Count : 0;
            var name = new TextBox { Dock = DockStyle.Fill };
            void Row(string label, Control c)
            {
                table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
                table.Controls.Add(c);
            }

            Row("Stil A:", a);
            Row("Stil B:", b);
            var groups = new Dictionary<string, ComboBox>();
            int k = 0;
            foreach (string grp in CastleStyle.PartGroups)
            {
                var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                c.Items.AddRange(new object[] { "aus A", "aus B", "Zufall" });
                c.SelectedIndex = k++ % 2;
                groups[grp] = c;
                Row(grp.Substring(grp.IndexOf(' ') + 1) + ":", c);
            }

            Row("Name:", name);
            void Suggest() => name.Text = $"Mix: {a.SelectedItem} + {b.SelectedItem}";
            a.SelectedIndexChanged += (_, _) => Suggest();
            b.SelectedIndexChanged += (_, _) => Suggest();
            Suggest();

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 80 };
            bar.Controls.Add(new Button { Text = L.T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel, Width = 80 });
            bar.Controls.Add(ok);
            dlg.Controls.Add(table);
            dlg.Controls.Add(bar);
            dlg.AcceptButton = ok;
            if (dlg.ShowDialog(this) != DialogResult.OK || a.SelectedItem is not CastleStyle sa || b.SelectedItem is not CastleStyle sb)
            {
                return;
            }

            CastleStyle mixed = CastleStyle.Mix(sa, sb, groups.ToDictionary(p => p.Key, p => p.Value.SelectedIndex), _rnd, string.IsNullOrWhiteSpace(name.Text) ? "Mix" : name.Text.Trim());
            styles.Add(mixed);
            CastleStyleLibrary.Instance.Save();
            FillStyles(mixed);
            Say(L.T($"Neuer Baustil „{mixed.Name}“ – im Reiter „Bauteile“ weiter anpassen.", $"New style \"{mixed.Name}\" – adjust it in tab \"Parts\"."));
        }

        private void CopyStyle()
        {
            CastleStyle c = Style?.Clone() ?? new CastleStyle();
            c.Name += " (Kopie)";
            CastleStyleLibrary.Instance.Styles.Add(c);
            FillStyles(c);
        }

        private void DeleteStyle()
        {
            CastleStyle s = Style;
            if (s == null || CastleStyleLibrary.Instance.Styles.Count <= 1)
            {
                Say(L.T("Der letzte Baustil bleibt.", "The last style stays."));
                return;
            }

            if (MessageBox.Show(this, L.T($"Baustil „{s.Name}“ löschen?", $"Delete style \"{s.Name}\"?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            CastleStyleLibrary.Instance.Styles.Remove(s);
            CastleStyleLibrary.Instance.Save();
            FillStyles(null);
        }
    }
}
