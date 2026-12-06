// /***************************************************************************
//  *
//  * WorldForge – "Burg / Haus bauen" for the CGI view: the castle kit and the house generator of the MultiEditor (linked source)
//  * with a preview; the result goes to the tool 'Multi setzen' (click = middle) or into the Sammelkasten.
//  *   · castle: size from the marked area, styles of the MultiEditor (MultiEditorCastleStyles.json, shared), corner towers either
//  *     the built-in ones (square / round) or a Sammelkasten piece (e.g. an own round tower) on every corner;
//  *     "Baustil lernen" makes a castle style out of a Sammelkasten piece (a wall pattern of your own).
//  *   · house: the house styles learned in the MultiEditor (MultiEditorStyles.json) or learned here from a Sammelkasten piece.
//  * The gate of the castle becomes an anchor "Tor" (for roads).
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;
using ME = UoFiddler.Plugin.MultiEditor.Classes;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfBuildingForm : Form
    {
        public sealed class Host
        {
            /// <summary>The marked area of the CGI view (empty = none).</summary>
            public Func<Rectangle> Area;

            /// <summary>Use the parts for the tool 'Multi setzen'.</summary>
            public Action<List<MultiPart>, string> Use;

            /// <summary>Put the parts with their middle at a map position (one undo step, ground levelled if wanted).</summary>
            public Action<List<MultiPart>, string, Point> PlaceAt;

            public Action<string> Say;

            /// <summary>Called after a piece was saved into the Sammelkasten.</summary>
            public Action<string> Saved;
        }

        private readonly Host _host;
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly PropertyGrid _castleGrid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, PropertySort = PropertySort.Categorized };
        private readonly PropertyGrid _houseGrid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, PropertySort = PropertySort.Alphabetical };
        private readonly ComboBox _style = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly ComboBox _towerStyle = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly ComboBox _towerPiece = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly ComboBox _houseStyle = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(28, 32, 38) };
        private readonly TextBox _info = new TextBox { Dock = DockStyle.Bottom, Height = 110, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        private readonly ME.CastleOptions _castle = new ME.CastleOptions();
        private readonly ME.HouseGeneratorOptions _house = new ME.HouseGeneratorOptions();
        private readonly Random _rnd = new Random();

        private List<MultiPart> _parts = new List<MultiPart>();
        private List<WfAnchor> _anchors = new List<WfAnchor>();
        private string _name = "Burg";

        private const string BuiltInTowers = "(eingebaute Türme)";
        private const string SameStyle = "(wie Baustil)";

        public WfBuildingForm(Host host)
        {
            _host = host;
            Text = "Burg / Haus bauen";
            Width = 1180;
            Height = 800;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            // ---- castle tab
            var castleTab = new TabPage("Burg");
            var castleTop = new TableLayoutPanel { Dock = DockStyle.Top, Height = 132, ColumnCount = 2, Padding = new Padding(4) };
            castleTop.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            castleTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            castleTop.Controls.Add(new Label { Text = "Baustil:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 0);
            castleTop.Controls.Add(_style, 1, 0);
            castleTop.Controls.Add(new Label { Text = "Türme-Stil:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 1);
            castleTop.Controls.Add(_towerStyle, 1, 1);
            castleTop.Controls.Add(new Label { Text = "Ecktürme:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 2);
            castleTop.Controls.Add(_towerPiece, 1, 2);
            var learn = new Button { Text = "Baustil aus Sammelkasten-Bauteil lernen …", AutoSize = true };
            learn.Click += (s, e) => LearnCastleStyle();
            castleTop.Controls.Add(learn, 1, 3);
            _castleGrid.SelectedObject = _castle;
            _castleGrid.PropertyValueChanged += (s, e) => Preview();
            castleTab.Controls.Add(_castleGrid);
            castleTab.Controls.Add(castleTop);

            // ---- house tab
            var houseTab = new TabPage("Haus");
            var houseTop = new TableLayoutPanel { Dock = DockStyle.Top, Height = 72, ColumnCount = 2, Padding = new Padding(4) };
            houseTop.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            houseTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            houseTop.Controls.Add(new Label { Text = "Haus-Stil:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 0);
            houseTop.Controls.Add(_houseStyle, 1, 0);
            var learnHouse = new Button { Text = "Haus-Stil aus Sammelkasten-Bauteil lernen …", AutoSize = true };
            learnHouse.Click += (s, e) => LearnHouseStyle();
            houseTop.Controls.Add(learnHouse, 1, 1);
            _houseGrid.SelectedObject = _house;
            _houseGrid.PropertyValueChanged += (s, e) => Preview();
            houseTab.Controls.Add(_houseGrid);
            houseTab.Controls.Add(houseTop);

            _tabs.TabPages.Add(castleTab);
            _tabs.TabPages.Add(houseTab);
            _tabs.SelectedIndexChanged += (s, e) => Preview();

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(4), WrapContents = false };
            var fromArea = new Button { Text = "Größe = markierter Bereich", AutoSize = true, Height = 30 };
            fromArea.Click += (s, e) => SizeFromArea();
            var dice = new Button { Text = "🎲 Neu würfeln", AutoSize = true, Height = 30 };
            dice.Click += (s, e) =>
            {
                _castle.Seed = _rnd.Next(1, 100000);
                if (_tabs.SelectedIndex == 1 && ME.StyleKnowledge.Instance.Styles.Count > 0)
                {
                    ME.HouseGeneratorOptions r = ME.HouseGenerator.Randomize(_rnd, ME.StyleKnowledge.Instance);
                    _house.Width = r.Width;
                    _house.Depth = r.Depth;
                    _house.Floors = r.Floors;
                    _house.Roof = r.Roof;
                    _house.Style = r.Style;
                    SelectHouseStyle(r.Style);
                }
                _castleGrid.Refresh();
                _houseGrid.Refresh();
                Preview();
            };
            var use = new Button { Text = "▶ In die CGI-Karte setzen (Klick)", AutoSize = true, Height = 30, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            use.Click += (s, e) =>
            {
                if (_parts.Count > 0)
                {
                    _host.Use?.Invoke(_parts, _name);
                }
            };
            var intoArea = new Button { Text = "▶ In den markierten Bereich setzen", AutoSize = true, Height = 30 };
            intoArea.Click += (s, e) =>
            {
                Rectangle a = _host.Area?.Invoke() ?? Rectangle.Empty;
                if (a.IsEmpty)
                {
                    _host.Say?.Invoke("Erst in der CGI-Ansicht einen Bereich markieren (Werkzeug 'Bereich').");
                    return;
                }
                if (_parts.Count > 0)
                {
                    _host.PlaceAt?.Invoke(_parts, _name, new Point(a.X + a.Width / 2, a.Y + a.Height / 2));
                }
            };
            var save = new Button { Text = "In den Sammelkasten …", AutoSize = true, Height = 30 };
            save.Click += (s, e) => SaveToLibrary();
            var copy = new Button { Text = "Protokoll kopieren", AutoSize = true, Height = 30 };
            copy.Click += (s, e) =>
            {
                if (_parts.Count > 0)
                {
                    Clipboard.SetText(WfLibrary.Protocol(_name, null, _parts, _anchors) + Environment.NewLine + _info.Text);
                    _host.Say?.Invoke("Protokoll in der Zwischenablage.");
                }
            };
            bottom.Controls.AddRange(new Control[] { fromArea, dice, use, intoArea, save, copy });

            var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 430 };
            split.Panel1.Controls.Add(_tabs);
            split.Panel2.Controls.Add(_picture);
            split.Panel2.Controls.Add(_info);
            Controls.Add(split);
            Controls.Add(bottom);

            FillStyles();
            _style.SelectedIndexChanged += (s, e) => Preview();
            _towerStyle.SelectedIndexChanged += (s, e) => Preview();
            _towerPiece.SelectedIndexChanged += (s, e) => Preview();
            _houseStyle.SelectedIndexChanged += (s, e) =>
            {
                _house.Style = _houseStyle.SelectedItem as ME.HouseStyle;
                Preview();
            };
            Shown += (s, e) =>
            {
                SizeFromArea();
                Preview();
            };
        }

        private void FillStyles()
        {
            object keep = _style.SelectedItem, keepTower = _towerStyle.SelectedItem, keepPiece = _towerPiece.SelectedItem;
            _style.Items.Clear();
            _towerStyle.Items.Clear();
            _towerStyle.Items.Add(SameStyle);
            foreach (ME.CastleStyle st in ME.CastleStyleLibrary.Instance.Styles)
            {
                _style.Items.Add(new StyleItem(st));
                _towerStyle.Items.Add(new StyleItem(st));
            }
            _style.SelectedIndex = Math.Max(0, IndexOf(_style, keep));
            _towerStyle.SelectedIndex = Math.Max(0, IndexOf(_towerStyle, keepTower));

            _towerPiece.Items.Clear();
            _towerPiece.Items.Add(BuiltInTowers);
            foreach (WfPiece p in WfLibrary.Pieces())
            {
                _towerPiece.Items.Add(p);
            }
            _towerPiece.SelectedIndex = Math.Max(0, IndexOf(_towerPiece, keepPiece));

            _houseStyle.Items.Clear();
            foreach (ME.HouseStyle hs in ME.StyleKnowledge.Instance.Styles.Where(h => h.IsUsable))
            {
                _houseStyle.Items.Add(hs);
            }
            if (_houseStyle.Items.Count > 0 && _houseStyle.SelectedIndex < 0)
            {
                _houseStyle.SelectedIndex = 0;
            }
        }

        private static int IndexOf(ComboBox c, object item)
        {
            if (item == null)
            {
                return -1;
            }
            for (int i = 0; i < c.Items.Count; i++)
            {
                if (c.Items[i].ToString() == item.ToString())
                {
                    return i;
                }
            }
            return -1;
        }

        private void SelectHouseStyle(ME.HouseStyle s)
        {
            int i = _houseStyle.Items.IndexOf(s);
            if (i >= 0)
            {
                _houseStyle.SelectedIndex = i;
            }
        }

        private sealed class StyleItem
        {
            public StyleItem(ME.CastleStyle s) => Style = s;

            public ME.CastleStyle Style { get; }

            public override string ToString() => Style.Name;
        }

        private void SizeFromArea()
        {
            Rectangle a = _host.Area?.Invoke() ?? Rectangle.Empty;
            if (a.IsEmpty)
            {
                return;
            }
            _castle.Width = a.Width;
            _castle.Depth = a.Height;
            _house.Width = Math.Max(2, a.Width - 1);
            _house.Depth = Math.Max(2, a.Height - 1);
            _castleGrid.Refresh();
            _houseGrid.Refresh();
            Preview();
        }

        // ------------------------------------------------------------------ build

        private void Preview()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                var notes = new List<string>();
                List<ME.ImportTile> tiles = _tabs.SelectedIndex == 0 ? BuildCastle(notes) : BuildHouse(notes);
                _parts = Center(tiles.Where(t => t.Id > 1).Select(t => new MultiPart { Id = t.Id, Dx = t.X, Dy = t.Y, Dz = t.Z, Hue = (ushort)Math.Max(0, t.Hue), Visible = true }).ToList(), _anchors);
                _picture.Image?.Dispose();
                _picture.Image = WfLibrary.Render(_parts, 1400);
                _info.Text = WfLibrary.Describe(_parts) + Environment.NewLine + string.Join(Environment.NewLine, notes);
            }
            catch (Exception ex)
            {
                _parts = new List<MultiPart>();
                _info.Text = "Fehler beim Bauen: " + ex.Message;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Centres the parts (click = middle) and moves the anchors the same way.</summary>
        private static List<MultiPart> Center(List<MultiPart> parts, List<WfAnchor> anchors)
        {
            if (parts.Count == 0)
            {
                return parts;
            }
            int minX = parts.Min(q => q.Dx), minY = parts.Min(q => q.Dy);
            int w = parts.Max(q => q.Dx) - minX + 1, h = parts.Max(q => q.Dy) - minY + 1;
            int ox = minX + w / 2, oy = minY + h / 2;
            foreach (WfAnchor a in anchors)
            {
                a.X -= ox;
                a.Y -= oy;
            }
            return parts.Select(q => new MultiPart { Id = q.Id, Dx = q.Dx - ox, Dy = q.Dy - oy, Dz = q.Dz, Hue = q.Hue, Visible = true }).ToList();
        }

        private List<ME.ImportTile> BuildCastle(List<string> notes)
        {
            _anchors = new List<WfAnchor>();
            ME.CastleStyle style = (_style.SelectedItem as StyleItem)?.Style;
            ME.CastleStyle towers = (_towerStyle.SelectedItem as StyleItem)?.Style;
            WfPiece towerPiece = _towerPiece.SelectedItem as WfPiece;
            ME.CastleOptions o = _castle.Clone();
            if (towerPiece != null)
            {
                o.CornerTowers = false;
            }
            ME.CastleResult r = ME.CastleBuilder.Build(o, style, towers, null);
            notes.AddRange(r.Notes);
            var tiles = r.Tiles.ToList();
            foreach ((int x, int y, int z) in r.Entrances)
            {
                _anchors.Add(new WfAnchor { Kind = "Tor", X = x, Y = y, Z = z });
            }
            _name = "Burg " + (style?.Name ?? "Standard") + $" {r.Width}×{r.Depth}";
            if (towerPiece != null)
            {
                List<MultiPart> tp = WfLibrary.Load(towerPiece, out string error);
                if (tp.Count == 0)
                {
                    notes.Add($"Eckturm '{towerPiece.Name}': {error}");
                }
                else
                {
                    // the tower piece on every corner of the wall (its middle on the outer corner cell, a bit inside)
                    int w = Math.Max(1, r.Width), d = Math.Max(1, r.Depth);
                    int minX = tiles.Count > 0 ? tiles.Min(t => t.X) : 0, minY = tiles.Count > 0 ? tiles.Min(t => t.Y) : 0;
                    int inset = Math.Max(0, _castle.WallThickness / 2);
                    var corners = new[] { (minX + inset, minY + inset), (minX + w - 1 - inset, minY + inset), (minX + inset, minY + d - 1 - inset), (minX + w - 1 - inset, minY + d - 1 - inset) };
                    var towerCells = new HashSet<(int, int)>();
                    foreach ((int cx, int cy) in corners)
                    {
                        foreach (MultiPart q in tp)
                        {
                            towerCells.Add((cx + q.Dx, cy + q.Dy));
                        }
                    }
                    // the wall where a tower stands goes away
                    tiles.RemoveAll(t => towerCells.Contains((t.X, t.Y)));
                    foreach ((int cx, int cy) in corners)
                    {
                        tiles.AddRange(tp.Select(q => new ME.ImportTile { Id = q.Id, X = cx + q.Dx, Y = cy + q.Dy, Z = q.Dz, Hue = q.Hue }));
                    }
                    notes.Add($"Ecktürme: Bauteil '{towerPiece.Name}' ({tp.Count} Teile) an allen vier Ecken.");
                    _name += " mit " + towerPiece.Name;
                }
            }
            return tiles;
        }

        private List<ME.ImportTile> BuildHouse(List<string> notes)
        {
            _anchors = new List<WfAnchor>();
            if (_house.Style == null)
            {
                notes.Add("Kein Haus-Stil: im MultiEditor Häuser lernen oder hier 'Haus-Stil aus Sammelkasten-Bauteil lernen'.");
                return new List<ME.ImportTile>();
            }
            List<ME.ImportTile> tiles = ME.HouseGenerator.Generate(_house);
            _name = $"Haus {_house.Style.Name} {_house.Width}×{_house.Depth}";
            if (_house.DoorGap)
            {
                // the door gap is in the middle of the south wall
                _anchors.Add(new WfAnchor { Kind = "Tor", X = _house.Width / 2, Y = _house.Depth, Z = _house.BaseZ, Dir = "S" });
            }
            notes.Add($"{tiles.Count} Teile, {_house.Floors} Stockwerk(e), Stil '{_house.Style.Name}'.");
            return tiles;
        }

        // ------------------------------------------------------------------ learn / save

        private WfPiece AskPiece(string title)
        {
            List<WfPiece> pieces = WfLibrary.Pieces();
            if (pieces.Count == 0)
            {
                MessageBox.Show(this, "Der Sammelkasten ist leer.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            using var dlg = new Form { Text = title, Width = 420, Height = 160, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
            var combo = new ComboBox { Left = 12, Top = 14, Width = 380, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (WfPiece p in pieces)
            {
                combo.Items.Add(p);
            }
            combo.SelectedIndex = 0;
            combo.Format += (s, e) => e.Value = e.ListItem is WfPiece p ? p.Category + " / " + p.Name : e.Value;
            var ok = new Button { Text = "OK", Left = 226, Top = 70, Width = 80, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Abbrechen", Left = 312, Top = 70, Width = 80, DialogResult = DialogResult.Cancel };
            dlg.Controls.AddRange(new Control[] { combo, ok, cancel });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;
            return dlg.ShowDialog(this) == DialogResult.OK ? combo.SelectedItem as WfPiece : null;
        }

        private static List<ME.ImportTile> Tiles(WfPiece p)
        {
            List<MultiPart> parts = WfMultis.Load(p.Source, out _);
            return parts.Select(q => new ME.ImportTile { Id = q.Id, X = q.Dx, Y = q.Dy, Z = q.Dz, Hue = q.Hue }).ToList();
        }

        private void LearnCastleStyle()
        {
            WfPiece p = AskPiece("Baustil lernen aus …");
            if (p == null)
            {
                return;
            }
            var report = new List<string>();
            ME.CastleStyle basis = (_style.SelectedItem as StyleItem)?.Style;
            ME.CastleStyle learned = ME.CastleStyle.Learn(Tiles(p), basis, p.Name, report);
            ME.CastleStyleLibrary lib = ME.CastleStyleLibrary.Instance;
            lib.Styles.RemoveAll(s => s.Name == learned.Name);
            lib.Styles.Add(learned);
            lib.Save();
            FillStyles();
            _style.SelectedIndex = Math.Max(0, IndexOf(_style, new StyleItem(learned)));
            _info.Text = $"Baustil '{learned.Name}' gelernt (auch im MultiEditor verfügbar):" + Environment.NewLine + string.Join(Environment.NewLine, report);
            Preview();
        }

        private void LearnHouseStyle()
        {
            WfPiece p = AskPiece("Haus-Stil lernen aus …");
            if (p == null)
            {
                return;
            }
            ME.StyleKnowledge k = ME.StyleKnowledge.Instance;
            ME.HouseStyle hs = k.Learn(Tiles(p), p.Name);
            if (!k.Styles.Contains(hs))
            {
                k.Styles.Add(hs);
            }
            k.Save();
            FillStyles();
            _house.Style = hs.IsUsable ? hs : _house.Style;
            SelectHouseStyle(hs);
            _info.Text = hs.IsUsable ? $"Haus-Stil '{hs.Name}' gelernt." : $"Aus '{p.Name}' ließ sich kein Haus-Stil lernen (Wände / Boden nicht erkannt).";
            Preview();
        }

        private void SaveToLibrary()
        {
            if (_parts.Count == 0)
            {
                return;
            }
            string n = Microsoft.VisualBasic.Interaction.InputBox("Name im Sammelkasten:", "In den Sammelkasten", _name);
            if (string.IsNullOrWhiteSpace(n))
            {
                return;
            }
            string cat = _tabs.SelectedIndex == 0 ? "Burgen" : "Häuser";
            try
            {
                string file = WfLibrary.SaveParts(cat, n.Trim(), _info.Lines.FirstOrDefault(), _parts, _anchors);
                _host.Say?.Invoke("Gespeichert: " + file);
                _host.Saved?.Invoke(file);
                FillStyles();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Nicht gespeichert: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _picture.Image?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
