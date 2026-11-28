/***************************************************************************
 *
 *  * Dragon Map Studio – editor of the cave entrance patterns (page "Eingangs-Muster" of the cave workshop).
 *  *  Left the list (shipped and own patterns), right the picture like in the client and the land grid: every field
 *  *  shows its tile id and its height relative to the anchor (the ground in front of the mouth, framed yellow).
 *  *  Fields can be changed (id / height), the statics as text, then saved (shipped patterns as own copy).
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Dialogs
{
    public sealed class CaveEntranceEditor : UserControl
    {
        private readonly IsoMapView _view;
        private readonly Action<IsoTool> _selectTool;
        private readonly Action<string> _status;
        private readonly Action<MapTemplate> _useTemplate;
        private readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(24, 24, 27) };
        private readonly DataGridView _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersWidth = 56,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            BackgroundColor = Color.FromArgb(241, 245, 249)
        };
        private readonly TextBox _statics = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f) };
        private readonly Label _info = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(4) };
        private readonly TextBox _name = new TextBox { Width = 260 };
        private MapTemplate _edit;
        private bool _filling;
        private bool _dirty;

        public CaveEntranceEditor(IsoMapView view, Action<IsoTool> selectTool, Action<string> status, Action<MapTemplate> useTemplate)
        {
            _view = view;
            _useTemplate = useTemplate;
            _selectTool = selectTool;
            _status = status;
            Dock = DockStyle.Fill;
            BuildUi();
            Reload(null);
        }

        private void Say(string t) => _status?.Invoke(t);

        private void BuildUi()
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 230, FixedPanel = FixedPanel.Panel1 };
            var listTools = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(2) };
            Button B(Control parent, string text, string tip, Action a)
            {
                var b = new Button { Text = L.T(text), AutoSize = true, Height = 26, Margin = new Padding(2) };
                new ToolTip().SetToolTip(b, L.T(tip));
                b.Click += (s, e) => a();
                parent.Controls.Add(b);
                return b;
            }
            B(listTools, "Neu laden", "Liste neu einlesen (mitgelieferte, eigene, Vorlagen-Ordner)", () => Reload(_edit?.Name));
            B(listTools, "Aus Bereich …", "Den in der CGI-Ansicht mit 'Bereich' markierten Eingang als neues Muster übernehmen (Anker = Boden vor dem Mund)", FromArea);
            B(listTools, "Löschen", "Eigenes Muster löschen (mitgelieferte bleiben)", Delete);
            var listHead = new Label { Dock = DockStyle.Top, Height = 20, Text = L.T("Eingangs-Muster"), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            split.Panel1.Controls.Add(_list);
            split.Panel1.Controls.Add(listHead);
            split.Panel1.Controls.Add(listTools);

            var right = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 240 };
            right.Panel1.Controls.Add(_picture);
            var lower = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 260 };
            lower.Panel1.Controls.Add(_grid);
            var gridHead = new Label
            {
                Dock = DockStyle.Top, Height = 34, Padding = new Padding(2),
                Text = L.T("Land: je Feld 'ID Höhe' (Höhe relativ zum Anker = gelb, der Boden vor dem Mund). Feld anklicken und tippen, z. B. '01DB 22'. Orange = Eingangs-Tile, grau = unsichtbar (0000–0002).")
            };
            lower.Panel1.Controls.Add(gridHead);
            lower.Panel2.Controls.Add(_statics);
            lower.Panel2.Controls.Add(new Label { Dock = DockStyle.Top, Height = 20, Text = L.T("Statics: je Zeile 'ID X Y Z' (relativ zum Anker), z. B. 0001 0 -1 0 = NODRAW") });
            right.Panel2.Controls.Add(lower);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            bar.Controls.Add(new Label { Text = L.T("Name") + ":", AutoSize = true, Margin = new Padding(2, 8, 2, 2) });
            bar.Controls.Add(_name);
            B(bar, "Bild neu", "Bild aus dem Raster neu zeichnen", () =>
            {
                ApplyEdits();
                ShowPicture();
            });
            B(bar, "💾 Speichern", "Im Einstellungs-Ordner speichern (Hoehleneingaenge) – ein mitgeliefertes Muster wird als eigene Kopie gespeichert", Save);
            B(bar, "▶ Mit einem Klick setzen", "Werkzeug 'Eingang' mit diesem Muster: Klick vor den Berg setzt es an den Bergfuß", Use);
            B(bar, "Vorlage-Werkzeug", "Mit dem Werkzeug 'Vorlage' frei setzen (Vorschau an der Maus, genau dort, wo geklickt wird)", UseAsTemplate);

            var page = new Panel { Dock = DockStyle.Fill };
            page.Controls.Add(right);
            page.Controls.Add(_info);
            page.Controls.Add(bar);
            split.Panel2.Controls.Add(page);
            Controls.Add(split);

            _list.SelectedIndexChanged += (s, e) =>
            {
                if (!_filling)
                {
                    Show(_list.SelectedItem as Entry);
                }
            };
            _grid.CellEndEdit += (s, e) =>
            {
                _dirty = true;
                ColorCell(e.RowIndex, e.ColumnIndex);
                ApplyEdits();
                ShowPicture();
            };
            _grid.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && TryParse(_grid[e.ColumnIndex, e.RowIndex].Value as string, out ushort id, out int z))
                {
                    e.ToolTipText = $"0x{id:X4} {UoArtCache.LandName(id)} · z {z:+0;-0;0}";
                }
            };
            _statics.TextChanged += (s, e) =>
            {
                if (!_filling)
                {
                    _dirty = true;
                }
            };
            _name.TextChanged += (s, e) =>
            {
                if (!_filling)
                {
                    _dirty = true;
                }
            };
            Resize += (s, e) => ShowPicture();
        }

        private sealed class Entry
        {
            public MapTemplate Template;
            public bool Own;

            public override string ToString() => (Own ? string.Empty : "◆ ") + Template.Name + $"  ({Template.LandWidth}×{Template.LandHeight})";
        }

        /// <summary>The list again (after saving elsewhere, a new template library …).</summary>
        public void Reload(string select)
        {
            CaveEntrancePresets.Reload();
            _filling = true;
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (MapTemplate t in CaveEntrancePresets.All)
            {
                bool own = !string.IsNullOrEmpty(t.File) && t.File.StartsWith(CaveEntrancePresets.Folder, StringComparison.OrdinalIgnoreCase);
                _list.Items.Add(new Entry { Template = t, Own = own });
            }
            _list.EndUpdate();
            _filling = false;
            int i = select == null ? 0 : Math.Max(0, _list.Items.Cast<Entry>().ToList().FindIndex(e => e.Template.Name == select));
            if (_list.Items.Count > 0)
            {
                _list.SelectedIndex = Math.Min(i, _list.Items.Count - 1);
            }
            else
            {
                Show(null);
                Say(L.T("Keine Eingangs-Muster gefunden. Gesucht in") + ": " + string.Join(" · ", CaveEntrancePresets.LookedAt()));
            }
        }

        private static MapTemplate Copy(MapTemplate t)
        {
            MapTemplate c = JsonSerializer.Deserialize<MapTemplate>(JsonSerializer.Serialize(t));
            c.File = t.File;
            c.Statics ??= new List<TemplateStatic>();
            return c;
        }

        private void Show(Entry e)
        {
            if (_dirty && _edit != null && MessageBox.Show(this, L.T("Änderungen am Muster speichern?") + $"\n\n{_edit.Name}", L.T("Eingangs-Muster"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Save();
            }
            _dirty = false;
            _edit = e == null ? null : Copy(e.Template);
            _filling = true;
            _name.Text = _edit?.Name ?? string.Empty;
            FillGrid();
            _statics.Text = _edit == null ? string.Empty : string.Join(Environment.NewLine, _edit.Statics.Select(s => $"{s.Id:X4} {s.X} {s.Y} {s.Z}" + (s.Hue != 0 ? $" {s.Hue}" : string.Empty)));
            _filling = false;
            _info.Text = _edit == null ? string.Empty
                : (e.Own ? L.T("Eigenes Muster") : L.T("Mitgeliefert / Vorlagen-Ordner (Speichern legt eine eigene Kopie an)")) + $" · {_edit.LandWidth}×{_edit.LandHeight} Land, {_edit.Statics.Count} Statics" +
                  (string.IsNullOrWhiteSpace(_edit.Description) ? string.Empty : Environment.NewLine + _edit.Description) + Environment.NewLine + (_edit.File ?? string.Empty);
            ShowPicture();
        }

        private void FillGrid()
        {
            _grid.Columns.Clear();
            _grid.Rows.Clear();
            if (_edit == null || !_edit.HasLand)
            {
                return;
            }
            for (int x = 0; x < _edit.LandWidth; x++)
            {
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"x {_edit.LandX + x:+0;-0;0}", Width = 74, SortMode = DataGridViewColumnSortMode.NotSortable });
            }
            for (int y = 0; y < _edit.LandHeight; y++)
            {
                int r = _grid.Rows.Add();
                _grid.Rows[r].HeaderCell.Value = $"y {_edit.LandY + y:+0;-0;0}";
                for (int x = 0; x < _edit.LandWidth; x++)
                {
                    int k = y * _edit.LandWidth + x;
                    int z = _edit.LandZ != null && k < _edit.LandZ.Length ? _edit.LandZ[k] : 0;
                    _grid[x, r].Value = $"{_edit.LandTiles[k]:X4} {z}";
                    ColorCell(r, x);
                }
            }
        }

        private void ColorCell(int row, int col)
        {
            if (_edit == null || row < 0 || col < 0)
            {
                return;
            }
            DataGridViewCell c = _grid[col, row];
            bool anchor = _edit.LandX + col == 0 && _edit.LandY + row == 0;
            Color back = Color.White;
            if (TryParse(c.Value as string, out ushort id, out _))
            {
                back = CaveEntranceBuilder.IsNoDraw(id) ? Color.FromArgb(203, 213, 225)
                    : CaveEntranceBuilder.IsEntrancePart(id) ? Color.FromArgb(253, 186, 116)
                    : Color.White;
            }
            else
            {
                back = Color.FromArgb(254, 202, 202);
            }
            c.Style.BackColor = anchor ? Color.FromArgb(250, 204, 21) : back;
            c.Style.Font = anchor ? new Font(_grid.Font, FontStyle.Bold) : null;
        }

        private static bool TryParse(string text, out ushort id, out int z)
        {
            id = 0;
            z = 0;
            string[] p = (text ?? string.Empty).Trim().Split(new[] { ' ', '@', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0)
            {
                return false;
            }
            string h = p[0].StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? p[0].Substring(2) : p[0];
            if (!ushort.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id))
            {
                return false;
            }
            return p.Length < 2 || int.TryParse(p[1].TrimStart('+'), NumberStyles.Integer, CultureInfo.InvariantCulture, out z);
        }

        /// <summary>Grid, statics and name into the edited pattern.</summary>
        private bool ApplyEdits()
        {
            if (_edit == null)
            {
                return false;
            }
            var bad = new List<string>();
            if (_edit.HasLand)
            {
                _edit.LandZ ??= new int[_edit.LandTiles.Length];
                for (int y = 0; y < _edit.LandHeight; y++)
                {
                    for (int x = 0; x < _edit.LandWidth; x++)
                    {
                        if (TryParse(_grid[x, y].Value as string, out ushort id, out int z))
                        {
                            _edit.LandTiles[y * _edit.LandWidth + x] = id;
                            _edit.LandZ[y * _edit.LandWidth + x] = Math.Clamp(z, -128, 127);
                        }
                        else
                        {
                            bad.Add($"x {_edit.LandX + x}, y {_edit.LandY + y}");
                        }
                    }
                }
            }
            var statics = new List<TemplateStatic>();
            foreach (string raw in _statics.Lines)
            {
                string[] p = raw.Trim().Split(new[] { ' ', '\t', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0)
                {
                    continue;
                }
                string h = p[0].StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? p[0].Substring(2) : p[0];
                if (p.Length >= 4 && ushort.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort sid) &&
                    int.TryParse(p[1], out int sx) && int.TryParse(p[2], out int sy) && int.TryParse(p[3], out int sz))
                {
                    ushort hue = p.Length >= 5 && ushort.TryParse(p[4], out ushort hh) ? hh : (ushort)0;
                    statics.Add(new TemplateStatic { Id = sid, X = sx, Y = sy, Z = sz, Hue = hue });
                }
                else
                {
                    bad.Add(L.T("Static-Zeile") + $" '{raw.Trim()}'");
                }
            }
            _edit.Statics = statics;
            if (!string.IsNullOrWhiteSpace(_name.Text))
            {
                _edit.Name = _name.Text.Trim();
            }
            if (bad.Count > 0)
            {
                Say(L.T("Nicht lesbar (bleibt wie vorher)") + ": " + string.Join(" · ", bad.Take(6)));
                return false;
            }
            return true;
        }

        private void ShowPicture()
        {
            Image old = _picture.Image;
            _picture.Image = null;
            old?.Dispose();
            if (_edit == null || _picture.Width < 20 || _picture.Height < 20)
            {
                return;
            }
            try
            {
                _picture.Image = TemplatePreview.Render(_edit, Math.Max(100, _picture.Width), Math.Max(100, _picture.Height));
            }
            catch (Exception ex)
            {
                Say(L.T("Bild nicht möglich") + ": " + ex.Message);
            }
        }

        private void Save()
        {
            if (_edit == null)
            {
                return;
            }
            ApplyEdits();
            _edit.Category = "Höhleneingang";
            string old = _edit.File;
            string path = CaveEntrancePresets.Save(_edit);
            _dirty = false;
            Say(L.T("Eingangs-Muster gespeichert") + ": " + path + (old != null && !string.Equals(old, path, StringComparison.OrdinalIgnoreCase) ? " (" + L.T("eigene Kopie") + ")" : string.Empty));
            Reload(_edit.Name);
            Saved?.Invoke();
        }

        /// <summary>A pattern was saved or deleted (the other lists follow).</summary>
        public event Action Saved;

        private void Delete()
        {
            if (!(_list.SelectedItem is Entry e))
            {
                return;
            }
            if (!e.Own)
            {
                Say(L.T("Mitgelieferte Muster und Muster aus dem Vorlagen-Ordner werden hier nicht gelöscht."));
                return;
            }
            if (MessageBox.Show(this, L.T("Eingangs-Muster löschen?") + $"\n\n{e.Template.Name}", L.T("Eingangs-Muster"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }
            _dirty = false;
            CaveEntrancePresets.Delete(e.Template);
            Reload(null);
            Saved?.Invoke();
        }

        private void FromArea()
        {
            MapTemplate t = _view?.CaptureEntrance();
            if (t == null)
            {
                Say(L.T("Erst in der CGI-Ansicht mit 'Bereich' einen fertigen Eingang (mit etwas Boden davor) markieren."));
                return;
            }
            t.Name = L.T("Eingang") + $" {CaveEntrancePresets.All.Count + 1}";
            t.Category = "Höhleneingang";
            _dirty = false;
            CaveEntrancePresets.Save(t);
            Reload(t.Name);
            Saved?.Invoke();
            Say(L.T("Neues Muster aus dem Bereich – Name oben ändern und speichern."));
        }

        private int IndexInTool()
        {
            if (_edit == null)
            {
                return 0;
            }
            List<MapTemplate> all = CaveEntrancePresets.All;
            int i = all.FindIndex(t => t.Name == _edit.Name);
            return i < 0 ? 0 : i + 1;
        }

        private void Use()
        {
            if (_edit == null)
            {
                return;
            }
            if (_dirty)
            {
                Save();
            }
            _view.CaveEntranceIndex = IndexInTool();
            _view.CaveEntranceClick = true;
            _selectTool?.Invoke(IsoTool.CaveEntrance);
            _view.Invalidate();
            Say(L.T("Werkzeug Eingang") + $": '{_edit.Name}' – " + L.T("Klick vor den Berg setzt es (an den Bergfuß), Umschalt+Mausrad = Höhe, Strg+Z = zurück."));
        }

        private void UseAsTemplate()
        {
            if (_edit == null)
            {
                return;
            }
            ApplyEdits();
            _useTemplate?.Invoke(Copy(_edit));
            Say(L.T("Vorlage") + $": '{_edit.Name}' – " + L.T("Klick setzt den Anker (Boden vor dem Mund) genau auf das Feld unter der Maus."));
        }
    }
}
