// /***************************************************************************
//  *
//  * WorldForge – the piece editor of the Sammelkasten: the parts of a piece in the iso view (with the cell grid), click = select
//  * (Strg = more), arrow keys move on X / Y, Bild ↑/↓ the height (Umschalt = 5), Entf deletes, Strg+D copies. The table shows
//  * every part (cells can be edited). Anchors ("Andockpunkte": Ufer, Weg, Tor, Platz, Mauer …) tell the generators where the
//  * piece joins the map. "Protokoll" = the structure as plain text (plan per height, every part, anchors) to send along.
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
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfPieceEditorForm : Form
    {
        /// <summary>One editable part (class, so the table and the view share it).</summary>
        private sealed class Part
        {
            public ushort Id;
            public int X;
            public int Y;
            public int Z;
            public ushort Hue;
        }

        private readonly List<Part> _parts;
        private readonly BindingList<WfAnchor> _anchors;
        private readonly HashSet<Part> _sel = new HashSet<Part>();
        private readonly Stack<List<Part>> _undo = new Stack<List<Part>>();
        private readonly string _source;
        private string _name;
        private string _category;
        private string _note;
        private bool _dirty;

        private readonly ViewPanel _view = new ViewPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(28, 32, 38) };
        private readonly DataGridView _grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly DataGridView _anchorGrid = new DataGridView { Dock = DockStyle.Fill, RowHeadersVisible = false, AutoGenerateColumns = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft };
        private readonly NumericUpDown _cut = new NumericUpDown { Width = 60, Minimum = -128, Maximum = 127, Value = 127 };
        private bool _filling;

        // layout of the last paint: part → screen rectangle of its art
        private readonly List<(Part part, RectangleF rect, Bitmap art)> _drawn = new List<(Part, RectangleF, Bitmap)>();
        private float _zoom = 1f;
        private PointF _pan = new PointF(0, 0);
        private Point _drag;
        private bool _panning;

        /// <summary>Called after saving (the file).</summary>
        public Action<string> Saved;

        public WfPieceEditorForm(string name, string category, string note, string source, IEnumerable<MultiPart> parts, IEnumerable<WfAnchor> anchors)
        {
            _name = name;
            _category = category ?? "Allgemein";
            _note = note;
            _source = source;
            _parts = parts.Select(q => new Part { Id = q.Id, X = q.Dx, Y = q.Dy, Z = q.Dz, Hue = q.Hue }).ToList();
            _anchors = new BindingList<WfAnchor>((anchors ?? Enumerable.Empty<WfAnchor>()).ToList());
            Text = "Bauteil bearbeiten – " + name;
            Width = 1200;
            Height = 820;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;

            var bar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
            void Btn(string text, string tip, Action a) => bar.Items.Add(new ToolStripButton(text, null, (s, e) => a()) { ToolTipText = tip });
            Btn("← X−1", "Auswahl nach Westen (Pfeil links)", () => Move(-1, 0, 0));
            Btn("→ X+1", "Auswahl nach Osten (Pfeil rechts)", () => Move(1, 0, 0));
            Btn("↑ Y−1", "Auswahl nach Norden (Pfeil hoch)", () => Move(0, -1, 0));
            Btn("↓ Y+1", "Auswahl nach Süden (Pfeil runter)", () => Move(0, 1, 0));
            Btn("Z+1", "Höher (Bild ↑, Umschalt = +5)", () => Move(0, 0, 1));
            Btn("Z−1", "Tiefer (Bild ↓, Umschalt = −5)", () => Move(0, 0, -1));
            bar.Items.Add(new ToolStripSeparator());
            Btn("Alle", "Alles auswählen (Strg+A)", () => { _sel.Clear(); _sel.UnionWith(_parts); SyncGrid(); _view.Invalidate(); });
            Btn("Gleiche Art", "Alle Teile mit der ID der Auswahl auswählen", () => { var ids = _sel.Select(p => p.Id).ToHashSet(); _sel.UnionWith(_parts.Where(p => ids.Contains(p.Id))); SyncGrid(); _view.Invalidate(); });
            Btn("Kopieren", "Auswahl kopieren, die Kopie liegt 1 Feld weiter östlich (Strg+D)", () => Duplicate());
            Btn("🎨 Einfärben", "Farbton (Hue) für die Auswahl – oder alle Teile – wählen; 'keine' = Originalfarbe", () => Colour());
            Btn("Stockwerk +", "Die Auswahl (oder alles) noch einmal darüber setzen – z. B. ein zweites Stockwerk +20 Z. Fragt nach Höhe und Anzahl.", () => AddStorey());
            Btn("Löschen", "Auswahl löschen (Entf)", () => Delete());
            Btn("+ Teil", "Ein Teil mit einer Item-ID hinzufügen (an der Auswahl oder bei 0,0)", () => AddPart());
            Btn("ID ändern", "Die Item-ID der Auswahl ändern", () => ChangeId());
            bar.Items.Add(new ToolStripSeparator());
            Btn("Boden = 0", "Alles so verschieben, dass das tiefste Teil auf Z 0 steht", () => Shift(0, 0, -_parts.Min(p => p.Z)));
            Btn("Mitte = 0,0", "Alles so verschieben, dass die Mitte bei 0,0 liegt", () => Shift(-(_parts.Min(p => p.X) + _parts.Max(p => p.X)) / 2, -(_parts.Min(p => p.Y) + _parts.Max(p => p.Y)) / 2, 0));
            Btn("Spiegeln ↔", "Positionen der Auswahl (oder aller) an der senkrechten Mitte spiegeln – die Grafiken selbst drehen sich nicht", () => Mirror(true));
            Btn("Spiegeln ↕", "Positionen an der waagrechten Mitte spiegeln", () => Mirror(false));
            Btn("Rückgängig", "Strg+Z", () => Undo());
            bar.Items.Add(new ToolStripSeparator());
            bar.Items.Add(new ToolStripLabel("bis Z"));
            bar.Items.Add(new ToolStripControlHost(_cut) { ToolTipText = "Teile über dieser Höhe ausblenden (zum Arbeiten an unteren Lagen)" });
            _cut.ValueChanged += (s, e) => _view.Invalidate();

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(4), WrapContents = false };
            var save = new Button { Text = "Speichern", AutoSize = true, Height = 30, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            save.Click += (s, e) => SaveAs(false);
            var saveAs = new Button { Text = "Speichern unter …", AutoSize = true, Height = 30 };
            saveAs.Click += (s, e) => SaveAs(true);
            var copy = new Button { Text = "Protokoll kopieren", AutoSize = true, Height = 30 };
            copy.Click += (s, e) =>
            {
                Clipboard.SetText(Protocol());
                _status.Text = "Protokoll in der Zwischenablage – zum Schicken einfügen.";
            };
            var protocolFile = new Button { Text = "Protokoll speichern …", AutoSize = true, Height = 30 };
            protocolFile.Click += (s, e) => SaveProtocol();
            var noteButton = new Button { Text = "Hinweis …", AutoSize = true, Height = 30 };
            noteButton.Click += (s, e) =>
            {
                string t = Microsoft.VisualBasic.Interaction.InputBox("Hinweis zum Bauteil (wird im Sammelkasten gezeigt):", "Hinweis", _note ?? string.Empty);
                if (t != null)
                {
                    _note = t;
                    _dirty = true;
                }
            };
            bottom.Controls.AddRange(new Control[] { save, saveAs, copy, protocolFile, noteButton });

            var right = new TabControl { Dock = DockStyle.Fill };
            var tabParts = new TabPage("Teile");
            tabParts.Controls.Add(_grid);
            var tabAnchors = new TabPage("Andockpunkte");
            var anchorBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, WrapContents = false };
            var addAnchor = new Button { Text = "+ an der Auswahl", AutoSize = true };
            addAnchor.Click += (s, e) => AddAnchor();
            var delAnchor = new Button { Text = "Entfernen", AutoSize = true };
            delAnchor.Click += (s, e) =>
            {
                if (_anchorGrid.CurrentRow?.DataBoundItem is WfAnchor a)
                {
                    _anchors.Remove(a);
                    _dirty = true;
                    _view.Invalidate();
                }
            };
            anchorBar.Controls.AddRange(new Control[] { addAnchor, delAnchor });
            tabAnchors.Controls.Add(_anchorGrid);
            tabAnchors.Controls.Add(anchorBar);
            tabAnchors.Controls.Add(new Label
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                Text = "Andockpunkte sagen den Generatoren, wo das Bauteil anschließt: 'Ufer' = Brückenende (der Wege-Bau setzt Brücken mit zwei Ufer-Punkten über Flüsse), " +
                       "'Weg' / 'Tor' = hier kommt ein Weg an, 'Platz' = Mitte eines Platzes, 'Mauer' = Anschluss an eine Burgmauer. Richtung N/O/S/W = wohin der Anschluss zeigt."
            });
            right.TabPages.Add(tabParts);
            right.TabPages.Add(tabAnchors);

            var split = new SplitContainer { Dock = DockStyle.Fill };
            split.Panel1.Controls.Add(_view);
            split.Panel2.Controls.Add(right);
            Controls.Add(split);
            Controls.Add(bar);
            Controls.Add(bottom);
            Controls.Add(_status);
            Load += (s, e) =>
            {
                try
                {
                    split.SplitterDistance = (int)(ClientSize.Width * 0.62);
                }
                catch (Exception)
                {
                    // too small
                }
            };

            SetupGrids();
            _view.Paint += (s, e) => Draw(e.Graphics);
            _view.MouseDown += View_MouseDown;
            _view.MouseMove += View_MouseMove;
            _view.MouseUp += (s, e) => _panning = false;
            _view.MouseWheel += (s, e) =>
            {
                _zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.2f : 1 / 1.2f), 0.2f, 6f);
                _view.Invalidate();
            };
            FillGrid();
            UpdateStatus();
        }

        // ------------------------------------------------------------------ grids

        private void SetupGrids()
        {
            _grid.Columns.Add("id", "ID");
            _grid.Columns.Add("name", "Name");
            _grid.Columns.Add("x", "X");
            _grid.Columns.Add("y", "Y");
            _grid.Columns.Add("z", "Z");
            _grid.Columns.Add("hue", "Hue");
            _grid.Columns.Add("h", "Höhe");
            _grid.Columns["name"].ReadOnly = true;
            _grid.Columns["h"].ReadOnly = true;
            _grid.Columns["name"].FillWeight = 260;
            _grid.SelectionChanged += (s, e) =>
            {
                if (_filling)
                {
                    return;
                }
                _sel.Clear();
                foreach (DataGridViewRow r in _grid.SelectedRows)
                {
                    if (r.Tag is Part p)
                    {
                        _sel.Add(p);
                    }
                }
                _view.Invalidate();
                UpdateStatus();
            };
            _grid.CellEndEdit += (s, e) =>
            {
                if (_grid.Rows[e.RowIndex].Tag is not Part p)
                {
                    return;
                }
                PushUndo();
                string v = Convert.ToString(_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value, CultureInfo.InvariantCulture) ?? string.Empty;
                switch (_grid.Columns[e.ColumnIndex].Name)
                {
                    case "id":
                        if (TryNum(v, true, out int id) && id > 1 && id <= 0xFFFF)
                        {
                            p.Id = (ushort)id;
                        }
                        break;
                    case "x":
                        if (TryNum(v, false, out int x)) { p.X = x; }
                        break;
                    case "y":
                        if (TryNum(v, false, out int y)) { p.Y = y; }
                        break;
                    case "z":
                        if (TryNum(v, false, out int z)) { p.Z = Math.Clamp(z, -128, 127); }
                        break;
                    case "hue":
                        if (TryNum(v, false, out int hue)) { p.Hue = (ushort)Math.Clamp(hue, 0, 0xFFFF); }
                        break;
                }
                _dirty = true;
                BeginInvoke((Action)(() => { FillGrid(); _view.Invalidate(); }));
            };

            _anchorGrid.Columns.Add(new DataGridViewComboBoxColumn { DataPropertyName = "Kind", HeaderText = "Art", DataSource = WfAnchor.Kinds, FlatStyle = FlatStyle.Flat });
            _anchorGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "X", HeaderText = "X" });
            _anchorGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Y", HeaderText = "Y" });
            _anchorGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Z", HeaderText = "Z" });
            _anchorGrid.Columns.Add(new DataGridViewComboBoxColumn { DataPropertyName = "Dir", HeaderText = "Richtung", DataSource = WfAnchor.Dirs, FlatStyle = FlatStyle.Flat });
            _anchorGrid.DataSource = new BindingSource { DataSource = new AnchorView(_anchors) };
            _anchorGrid.CellEndEdit += (s, e) =>
            {
                _dirty = true;
                _view.Invalidate();
            };
            _anchorGrid.DataError += (s, e) => e.ThrowException = false;
        }

        /// <summary>WfAnchor has fields; the grid needs properties.</summary>
        private sealed class AnchorView : BindingList<AnchorRow>
        {
            public AnchorView(BindingList<WfAnchor> list) : base(list.Select(a => new AnchorRow(a)).ToList())
            {
                list.ListChanged += (s, e) =>
                {
                    Clear();
                    foreach (WfAnchor a in list)
                    {
                        Add(new AnchorRow(a));
                    }
                };
            }
        }

        private sealed class AnchorRow
        {
            public AnchorRow(WfAnchor a) => A = a;

            [Browsable(false)]
            public WfAnchor A { get; }

            public string Kind { get => A.Kind; set => A.Kind = value; }
            public int X { get => A.X; set => A.X = value; }
            public int Y { get => A.Y; set => A.Y = value; }
            public int Z { get => A.Z; set => A.Z = value; }
            public string Dir { get => A.Dir; set => A.Dir = value ?? string.Empty; }
        }

        private static bool TryNum(string s, bool hexDefault, out int v)
        {
            s = (s ?? string.Empty).Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v);
            }
            return hexDefault
                ? int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)
                : int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        }

        private void FillGrid()
        {
            _filling = true;
            _grid.Rows.Clear();
            foreach (Part p in _parts.OrderBy(p => p.Z).ThenBy(p => p.Y).ThenBy(p => p.X))
            {
                int i = _grid.Rows.Add($"0x{p.Id:X4}", UoArtCache.ItemName(p.Id), p.X, p.Y, p.Z, p.Hue, UoArtCache.ItemHeight(p.Id));
                _grid.Rows[i].Tag = p;
                _grid.Rows[i].Selected = _sel.Contains(p);
            }
            _filling = false;
        }

        private void SyncGrid()
        {
            _filling = true;
            foreach (DataGridViewRow r in _grid.Rows)
            {
                r.Selected = r.Tag is Part p && _sel.Contains(p);
            }
            DataGridViewRow first = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Selected);
            if (first != null)
            {
                _grid.FirstDisplayedScrollingRowIndex = first.Index;
            }
            _filling = false;
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (_parts.Count == 0)
            {
                _status.Text = "keine Teile";
                return;
            }
            string sel = _sel.Count == 0 ? "nichts ausgewählt (Klick = Teil, Strg+Klick = mehrere, rechte Maustaste ziehen = verschieben, Mausrad = Zoom)"
                : _sel.Count == 1 ? $"ausgewählt: 0x{_sel.First().Id:X4} {UoArtCache.ItemName(_sel.First().Id)} bei ({_sel.First().X}, {_sel.First().Y}, Z {_sel.First().Z})"
                : $"{_sel.Count} Teile ausgewählt";
            _status.Text = WfLibrary.Describe(Snapshot()) + "  ·  " + sel + (_dirty ? "  ·  geändert" : string.Empty);
        }

        // ------------------------------------------------------------------ editing

        private List<MultiPart> Snapshot() => _parts.Select(p => new MultiPart { Id = p.Id, Dx = p.X, Dy = p.Y, Dz = p.Z, Hue = p.Hue, Visible = true }).ToList();

        private void PushUndo()
        {
            _undo.Push(_parts.Select(p => new Part { Id = p.Id, X = p.X, Y = p.Y, Z = p.Z, Hue = p.Hue }).ToList());
            if (_undo.Count > 200)
            {
                List<List<Part>> keep = _undo.Take(200).ToList();
                _undo.Clear();
                for (int i = keep.Count - 1; i >= 0; i--)
                {
                    _undo.Push(keep[i]);
                }
            }
        }

        private void Undo()
        {
            if (_undo.Count == 0)
            {
                return;
            }
            _parts.Clear();
            _parts.AddRange(_undo.Pop());
            _sel.Clear();
            Changed();
        }

        private void Changed()
        {
            _dirty = true;
            FillGrid();
            _view.Invalidate();
            UpdateStatus();
        }

        private IEnumerable<Part> Targets() => _sel.Count > 0 ? _sel : _parts;

        private void Move(int dx, int dy, int dz)
        {
            if (_sel.Count == 0)
            {
                _status.Text = "Erst Teile auswählen (Klick ins Bild oder in die Tabelle).";
                return;
            }
            PushUndo();
            foreach (Part p in _sel)
            {
                p.X += dx;
                p.Y += dy;
                p.Z = Math.Clamp(p.Z + dz, -128, 127);
            }
            Changed();
        }

        private void Shift(int dx, int dy, int dz)
        {
            if (_parts.Count == 0)
            {
                return;
            }
            PushUndo();
            foreach (Part p in _parts)
            {
                p.X += dx;
                p.Y += dy;
                p.Z = Math.Clamp(p.Z + dz, -128, 127);
            }
            foreach (WfAnchor a in _anchors)
            {
                a.X += dx;
                a.Y += dy;
                a.Z += dz;
            }
            _anchors.ResetBindings();
            Changed();
        }

        private void Mirror(bool horizontal)
        {
            List<Part> t = Targets().ToList();
            if (t.Count == 0)
            {
                return;
            }
            PushUndo();
            int a = horizontal ? t.Min(p => p.X) + t.Max(p => p.X) : t.Min(p => p.Y) + t.Max(p => p.Y);
            foreach (Part p in t)
            {
                if (horizontal)
                {
                    p.X = a - p.X;
                }
                else
                {
                    p.Y = a - p.Y;
                }
            }
            Changed();
        }

        private void Duplicate()
        {
            if (_sel.Count == 0)
            {
                return;
            }
            PushUndo();
            var copies = _sel.Select(p => new Part { Id = p.Id, X = p.X + 1, Y = p.Y, Z = p.Z, Hue = p.Hue }).ToList();
            _parts.AddRange(copies);
            _sel.Clear();
            _sel.UnionWith(copies);
            Changed();
            SyncGrid();
        }

        private void Colour()
        {
            List<Part> target = Targets().ToList();
            if (target.Count == 0)
            {
                return;
            }
            using var pick = new UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Dialogs.HuePickerForm(target[0].Hue, _parts.Select(p => p.Hue).Where(h => h != 0).Distinct().ToList());
            if (pick.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            PushUndo();
            foreach (Part p in target)
            {
                p.Hue = pick.Hue;
            }
            Changed();
            SyncGrid();
        }

        /// <summary>Copies the selection (or all parts) upwards: 'count' times, each 'height' Z higher – a tower gets more storeys.</summary>
        private void AddStorey()
        {
            List<Part> source = Targets().ToList();
            if (source.Count == 0)
            {
                return;
            }
            int bottom = source.Min(p => p.Z);
            int top = source.Max(p => p.Z + UoArtCache.ItemHeight(p.Id));
            int suggest = Math.Max(1, top - bottom);
            string t = Microsoft.VisualBasic.Interaction.InputBox(
                $"{(_sel.Count > 0 ? _sel.Count + " ausgewählte Teile" : "Alle " + source.Count + " Teile")} noch einmal darüber setzen.\n\n" +
                "Höhe je Stockwerk (Z) und Anzahl, z. B. „20“ oder „20 2“ (= zwei Stockwerke dazu).\n" +
                $"Vorschlag: {suggest} (Höhe der Teile).",
                "Stockwerk aufsetzen", suggest.ToString());
            string[] w = t.Split(new[] { ' ', ',', ';', 'x', '×' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0 || !int.TryParse(w[0], out int height) || height == 0)
            {
                return;
            }
            int count = w.Length > 1 && int.TryParse(w[1], out int c) ? Math.Clamp(c, 1, 10) : 1;
            if (source.Max(p => p.Z) + height * count > 127 || source.Min(p => p.Z) + height * count < -128)
            {
                MessageBox.Show(this, "So hoch geht es nicht – Z muss zwischen −128 und 127 bleiben.", "Stockwerk aufsetzen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            PushUndo();
            var copies = new List<Part>();
            for (int k = 1; k <= count; k++)
            {
                copies.AddRange(source.Select(p => new Part { Id = p.Id, X = p.X, Y = p.Y, Z = p.Z + height * k, Hue = p.Hue }));
            }
            _parts.AddRange(copies);
            _sel.Clear();
            _sel.UnionWith(copies);
            Changed();
            SyncGrid();
        }

        private void Delete()
        {
            if (_sel.Count == 0)
            {
                return;
            }
            PushUndo();
            _parts.RemoveAll(p => _sel.Contains(p));
            _sel.Clear();
            Changed();
        }

        private void AddPart()
        {
            string t = Microsoft.VisualBasic.Interaction.InputBox("Item-ID (hex, z. B. 0x2547):", "Teil hinzufügen", _sel.Count > 0 ? $"0x{_sel.First().Id:X4}" : "0x");
            if (!TryNum(t, true, out int id) || id <= 1 || id > 0xFFFF)
            {
                return;
            }
            PushUndo();
            Part at = _sel.FirstOrDefault();
            var p = new Part { Id = (ushort)id, X = at?.X ?? 0, Y = at?.Y ?? 0, Z = at?.Z ?? 0 };
            _parts.Add(p);
            _sel.Clear();
            _sel.Add(p);
            Changed();
            SyncGrid();
        }

        private void ChangeId()
        {
            if (_sel.Count == 0)
            {
                return;
            }
            string t = Microsoft.VisualBasic.Interaction.InputBox("Neue Item-ID für die Auswahl (hex):", "ID ändern", $"0x{_sel.First().Id:X4}");
            if (!TryNum(t, true, out int id) || id <= 1 || id > 0xFFFF)
            {
                return;
            }
            PushUndo();
            foreach (Part p in _sel)
            {
                p.Id = (ushort)id;
            }
            Changed();
        }

        private void AddAnchor()
        {
            Part at = _sel.FirstOrDefault();
            _anchors.Add(new WfAnchor { Kind = "Weg", X = at?.X ?? 0, Y = at?.Y ?? 0, Z = at?.Z ?? 0 });
            _dirty = true;
            _view.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_grid.IsCurrentCellInEditMode || _anchorGrid.IsCurrentCellInEditMode)
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }
            int step = (keyData & Keys.Shift) != 0 ? 5 : 1;
            switch (keyData & ~Keys.Shift)
            {
                case Keys.Left: Move(-1, 0, 0); return true;
                case Keys.Right: Move(1, 0, 0); return true;
                case Keys.Up: Move(0, -1, 0); return true;
                case Keys.Down: Move(0, 1, 0); return true;
                case Keys.PageUp: Move(0, 0, step); return true;
                case Keys.PageDown: Move(0, 0, -step); return true;
                case Keys.Delete: Delete(); return true;
                case Keys.Control | Keys.D: Duplicate(); return true;
                case Keys.Control | Keys.Z: Undo(); return true;
                case Keys.Control | Keys.A:
                    _sel.Clear();
                    _sel.UnionWith(_parts);
                    SyncGrid();
                    _view.Invalidate();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ------------------------------------------------------------------ view

        private sealed class ViewPanel : Panel
        {
            public ViewPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                SetStyle(ControlStyles.Selectable, true);
            }
        }

        private PointF Iso(float x, float y, float z, PointF origin) =>
            new PointF(origin.X + (x - y) * 22 * _zoom, origin.Y + ((x + y) * 22 - z * 4) * _zoom);

        private void Draw(Graphics g)
        {
            _drawn.Clear();
            g.InterpolationMode = _zoom < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            var origin = new PointF(_view.Width / 2f + _pan.X, _view.Height / 2f + _pan.Y);
            int cut = (int)_cut.Value;
            if (_parts.Count > 0)
            {
                // the cell grid of the piece (and two cells around it), cell 0,0 marked
                int x0 = _parts.Min(p => p.X) - 2, x1 = _parts.Max(p => p.X) + 2, y0 = _parts.Min(p => p.Y) - 2, y1 = _parts.Max(p => p.Y) + 2;
                using var pen = new Pen(Color.FromArgb(55, 255, 255, 255));
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        PointF[] cell = { Iso(x, y, 0, origin), Iso(x + 1, y, 0, origin), Iso(x + 1, y + 1, 0, origin), Iso(x, y + 1, 0, origin) };
                        if (x == 0 && y == 0)
                        {
                            using var b = new SolidBrush(Color.FromArgb(60, 255, 200, 0));
                            g.FillPolygon(b, cell);
                        }
                        g.DrawPolygon(pen, cell);
                    }
                }
            }
            foreach (Part p in _parts.Where(p => p.Z <= cut).OrderBy(p => p.X + p.Y).ThenBy(p => p.Z).ThenBy(p => UoArtCache.ItemHeight(p.Id) == 0 ? 0 : 1))
            {
                Bitmap art = UoArtCache.Static(p.Id, p.Hue);
                // bottom of the art at the south corner of its cell
                PointF south = Iso(p.X + 1, p.Y + 1, p.Z, origin);
                RectangleF r;
                if (art == null)
                {
                    r = new RectangleF(south.X - 10 * _zoom, south.Y - 30 * _zoom, 20 * _zoom, 30 * _zoom);
                    g.FillRectangle(Brushes.DimGray, r);
                    g.DrawString($"{p.Id:X4}", Font, Brushes.White, r.Location);
                }
                else
                {
                    r = new RectangleF(south.X - art.Width / 2f * _zoom, south.Y - art.Height * _zoom, art.Width * _zoom, art.Height * _zoom);
                    g.DrawImage(art, r);
                }
                _drawn.Add((p, r, art));
                if (_sel.Contains(p))
                {
                    using var sel = new Pen(Color.FromArgb(230, 255, 210, 0), 2f);
                    g.DrawRectangle(sel, r.X, r.Y, r.Width, r.Height);
                }
            }
            foreach (WfAnchor a in _anchors)
            {
                PointF c = Iso(a.X + 0.5f, a.Y + 0.5f, a.Z, origin);
                using var b = new SolidBrush(Color.FromArgb(220, 40, 200, 255));
                g.FillEllipse(b, c.X - 6, c.Y - 6, 12, 12);
                g.DrawString(a.Kind + (string.IsNullOrEmpty(a.Dir) ? string.Empty : " " + a.Dir), Font, Brushes.Cyan, c.X + 7, c.Y - 7);
            }
            g.DrawString("Osten = rechts unten, Süden = links unten · gelbes Feld = 0,0", Font, Brushes.Gray, 4, 4);
        }

        private Part HitTest(Point pt)
        {
            for (int i = _drawn.Count - 1; i >= 0; i--)
            {
                (Part part, RectangleF r, Bitmap art) = _drawn[i];
                if (!r.Contains(pt))
                {
                    continue;
                }
                if (art == null)
                {
                    return part;
                }
                int ax = (int)((pt.X - r.X) / _zoom), ay = (int)((pt.Y - r.Y) / _zoom);
                try
                {
                    if (ax >= 0 && ay >= 0 && ax < art.Width && ay < art.Height && art.GetPixel(ax, ay).A > 0)
                    {
                        return part;
                    }
                }
                catch (Exception)
                {
                    return part;
                }
            }
            return null;
        }

        private void View_MouseDown(object sender, MouseEventArgs e)
        {
            _view.Focus();
            if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle)
            {
                _panning = true;
                _drag = e.Location;
                return;
            }
            Part hit = HitTest(e.Location);
            if ((ModifierKeys & Keys.Control) == 0)
            {
                _sel.Clear();
            }
            if (hit != null && !_sel.Remove(hit))
            {
                _sel.Add(hit);
            }
            SyncGrid();
            _view.Invalidate();
        }

        private void View_MouseMove(object sender, MouseEventArgs e)
        {
            if (_panning)
            {
                _pan = new PointF(_pan.X + e.X - _drag.X, _pan.Y + e.Y - _drag.Y);
                _drag = e.Location;
                _view.Invalidate();
            }
        }

        // ------------------------------------------------------------------ save / protocol

        private string Protocol() => WfLibrary.Protocol(_name, _source, Snapshot(), _anchors.ToList()) + (string.IsNullOrWhiteSpace(_note) ? string.Empty : Environment.NewLine + "Hinweis: " + _note + Environment.NewLine);

        private void SaveProtocol()
        {
            using var dlg = new SaveFileDialog { Title = "Protokoll speichern", Filter = "Text (*.txt)|*.txt", FileName = WfLibrary.SafeName(_name) + "-protokoll.txt" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(dlg.FileName, Protocol());
                _status.Text = "Protokoll gespeichert: " + dlg.FileName;
            }
        }

        private void SaveAs(bool ask)
        {
            if (_parts.Count == 0)
            {
                MessageBox.Show(this, "Das Bauteil hat keine Teile.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (ask)
            {
                string n = Microsoft.VisualBasic.Interaction.InputBox("Name des Bauteils:", "Speichern unter", _name);
                if (string.IsNullOrWhiteSpace(n))
                {
                    return;
                }
                string c = Microsoft.VisualBasic.Interaction.InputBox("Kategorie (z. B. Burgmauern, Türme, Brücken):", "Speichern unter", _category);
                if (string.IsNullOrWhiteSpace(c))
                {
                    return;
                }
                _name = n.Trim();
                _category = c.Trim();
            }
            try
            {
                string file = WfLibrary.SaveParts(_category, _name, _note, Snapshot(), _anchors.ToList());
                _dirty = false;
                Text = "Bauteil bearbeiten – " + _name;
                _status.Text = "Gespeichert: " + file;
                Saved?.Invoke(file);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Nicht gespeichert: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_dirty && e.CloseReason == CloseReason.UserClosing)
            {
                DialogResult r = MessageBox.Show(this, "Änderungen speichern?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel)
                {
                    e.Cancel = true;
                    return;
                }
                if (r == DialogResult.Yes)
                {
                    SaveAs(false);
                }
            }
            base.OnFormClosing(e);
        }
    }
}
