// /***************************************************************************
//  *
//  * WorldForge – coast regions: mix coast styles by marking areas (a beach, an island …). The window stays open while one
//  * marks areas in the CGI view; every area gets a style, the rest of the map takes the default style. The areas are shown
//  * as coloured frames with the style name in the map, and the right side shows what the chosen style looks like and does.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfCoastRegionsForm : Form
    {
        /// <summary>What the window needs from the quick bar.</summary>
        public sealed class Host
        {
            /// <summary>The region list of the shown map (null = no map).</summary>
            public Func<CoastRegionSet> Regions { get; set; }

            /// <summary>The marked area (rectangle / bounding box of the drawn region), null = nothing marked.</summary>
            public Func<Rectangle?> Marked { get; set; }

            /// <summary>The list changed: save it and redraw the frames.</summary>
            public Action Changed { get; set; }

            /// <summary>Show / hide the frames in the map.</summary>
            public Action<bool> ShowFrames { get; set; }

            public bool FramesShown { get; set; } = true;

            /// <summary>Moves the view to an area.</summary>
            public Action<Rectangle> JumpTo { get; set; }

            /// <summary>Builds the coast: null = the whole map with all regions, else only that rectangle.</summary>
            public Action<Rectangle?> Build { get; set; }

            /// <summary>Checks the coast with the style of every cell.</summary>
            public Action Check { get; set; }

            public Action<string> Say { get; set; }

            /// <summary>Draws the test island with a coast region of the given style into the map (middle of the view).</summary>
            public Action<string> TestIsland { get; set; }
        }

        private readonly Host _host;
        private readonly ComboBox _default = new ComboBox { Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _style = new ComboBox { Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22, IntegralHeight = false };
        private readonly WfCoastStyleInfo _info = new WfCoastStyleInfo { Dock = DockStyle.Fill };
        private readonly CheckBox _frames = new CheckBox { Text = "Bereiche in der Karte zeigen", AutoSize = true, Checked = true };
        private bool _filling;
        private System.Collections.Generic.List<string> _names = new System.Collections.Generic.List<string>();
        private string _shown;

        public WfCoastRegionsForm(Host host)
        {
            _host = host;
            Text = "Küsten-Bereiche – Stile mischen";
            Width = 1060;
            Height = 720;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false;
            KeyPreview = true;

            var left = new Panel { Dock = DockStyle.Left, Width = 360, Padding = new Padding(8) };
            var intro = new Label
            {
                Dock = DockStyle.Top,
                Height = 92,
                Text = "So mischst du Küsten-Stile:\n1. In der Karte einen Bereich markieren (Bereich aufziehen oder Lasso / Zauberstab) – z. B. einen Strand oder eine Insel.\n" +
                       "2. Unten einen Stil wählen und 'Markierten Bereich hinzufügen'.\n3. 'Küste bauen' – jeder Bereich bekommt seinen Stil, der Rest den Standard-Stil.",
            };
            var defRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, WrapContents = false };
            defRow.Controls.Add(new Label { Text = "Standard-Stil:", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
            defRow.Controls.Add(_default);
            var listLabel = new Label { Dock = DockStyle.Top, Height = 20, Text = "Bereiche (der untere gewinnt, wenn sich Bereiche überlappen):", ForeColor = SystemColors.GrayText };

            var addRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 70, FlowDirection = FlowDirection.LeftToRight };
            var add = new Button { Text = "Markierten Bereich hinzufügen", Width = 210, Height = 28 };
            var change = new Button { Text = "Stil des Bereichs ändern", Width = 210, Height = 28 };
            addRow.Controls.Add(new Label { Text = "Stil:", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
            addRow.Controls.Add(_style);
            addRow.Controls.Add(add);
            addRow.Controls.Add(change);

            var editRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36 };
            var remove = new Button { Text = "Entfernen", Width = 80, Height = 28 };
            var up = new Button { Text = "▲", Width = 32, Height = 28 };
            var down = new Button { Text = "▼", Width = 32, Height = 28 };
            var jump = new Button { Text = "Hin springen", Width = 92, Height = 28 };
            var reMark = new Button { Text = "= Markierung", Width = 92, Height = 28 };
            editRow.Controls.AddRange(new Control[] { remove, up, down, jump, reMark });

            var buildRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 104, FlowDirection = FlowDirection.LeftToRight };
            var buildAll = new Button { Text = "Küste bauen – ganze Karte, alle Bereiche", Width = 336, Height = 30 };
            var buildOne = new Button { Text = "Nur gewählten Bereich bauen", Width = 165, Height = 28 };
            var check = new Button { Text = "Küste prüfen", Width = 165, Height = 28 };
            var island = new Button { Text = "Test-Insel mit diesem Stil in die Karte", Width = 336, Height = 28 };
            buildRow.Height = 136;
            buildRow.Controls.AddRange(new Control[] { _frames, buildAll, buildOne, check, island });
            island.Click += (s, e) =>
            {
                string n = _list.SelectedItem is CoastRegion sr && _list.Focused ? sr.Style : _style.SelectedItem as string;
                if (n != null)
                {
                    _host.TestIsland?.Invoke(n);
                    Fill();
                }
            };

            left.Controls.Add(_list);
            left.Controls.Add(listLabel);
            left.Controls.Add(defRow);
            left.Controls.Add(intro);
            left.Controls.Add(editRow);
            left.Controls.Add(addRow);
            left.Controls.Add(buildRow);

            var tips = new ToolTip();
            tips.SetToolTip(add, "Den in der Karte markierten Bereich (Rechteck oder Lasso / Zauberstab: sein umgebendes Rechteck) mit dem gewählten Stil anlegen.");
            tips.SetToolTip(change, "Der gewählte Bereich bekommt den Stil aus der Auswahl links daneben.");
            tips.SetToolTip(reMark, "Den gewählten Bereich auf die aktuelle Markierung in der Karte setzen (Größe / Lage ändern).");
            tips.SetToolTip(up, "Nach oben = früher gebaut; bei Überlappung gewinnt der untere Bereich.");
            tips.SetToolTip(buildAll, "Baut die Küste der ganzen Karte: jeder Bereich mit seinem Stil, alles andere mit dem Standard-Stil. Ein zweiter Bau ändert nichts. Strg+Z nimmt alles zurück.");
            tips.SetToolTip(buildOne, "Baut nur den gewählten Bereich neu (mit seinem Stil).");
            tips.SetToolTip(island, "Zeichnet die Test-Insel (48×48: Wiese, Sandstrand, Bucht, Landzunge) in die Mitte der Ansicht, legt einen Küsten-Bereich mit dem gewählten Stil darum und baut die Küste. Strg+Z nimmt alles zurück.");
            tips.SetToolTip(check, "Prüft die Küste – jede Kachel nach dem Stil ihres Bereichs. Fehler werden magenta markiert.");

            Controls.Add(_info);
            Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 });
            Controls.Add(left);

            _list.DrawItem += DrawRegion;
            _list.SelectedIndexChanged += (s, e) =>
            {
                if (!_filling && _list.SelectedItem is CoastRegion r)
                {
                    Preview(r.Style);
                }
            };
            _list.DoubleClick += (s, e) =>
            {
                if (_list.SelectedItem is CoastRegion r)
                {
                    _host.JumpTo?.Invoke(r.Area);
                }
            };
            _style.SelectedIndexChanged += (s, e) =>
            {
                if (!_filling && _style.SelectedItem is string n)
                {
                    Preview(n);
                }
            };
            _default.SelectedIndexChanged += (s, e) =>
            {
                if (_filling || !(_default.SelectedItem is string n) || !(Set() is CoastRegionSet set))
                {
                    return;
                }
                set.DefaultStyle = n;
                Preview(n);
                _host.Changed?.Invoke();
                _list.Invalidate();
            };
            add.Click += (s, e) => AddMarked();
            change.Click += (s, e) =>
            {
                if (_list.SelectedItem is CoastRegion r && _style.SelectedItem is string n)
                {
                    r.Style = n;
                    Changed(r);
                }
            };
            reMark.Click += (s, e) =>
            {
                Rectangle? m = _host.Marked?.Invoke();
                if (_list.SelectedItem is CoastRegion r && m.HasValue)
                {
                    r.Area = m.Value;
                    Changed(r);
                }
                else if (!m.HasValue)
                {
                    _host.Say?.Invoke("Erst in der Karte einen Bereich markieren.");
                }
            };
            remove.Click += (s, e) =>
            {
                if (_list.SelectedItem is CoastRegion r && Set() is CoastRegionSet set)
                {
                    set.Regions.Remove(r);
                    Changed(null);
                }
            };
            up.Click += (s, e) => Move(-1);
            down.Click += (s, e) => Move(1);
            jump.Click += (s, e) =>
            {
                if (_list.SelectedItem is CoastRegion r)
                {
                    _host.JumpTo?.Invoke(r.Area);
                }
            };
            _frames.Checked = _host.FramesShown;
            _frames.CheckedChanged += (s, e) => _host.ShowFrames?.Invoke(_frames.Checked);
            buildAll.Click += (s, e) => _host.Build?.Invoke(null);
            buildOne.Click += (s, e) =>
            {
                if (_list.SelectedItem is CoastRegion r)
                {
                    _host.Build?.Invoke(r.Area);
                }
                else
                {
                    _host.Say?.Invoke("Erst einen Bereich in der Liste wählen.");
                }
            };
            check.Click += (s, e) => _host.Check?.Invoke();
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Close();
                }
            };
            Activated += (s, e) => Fill();
            Fill();
        }

        private CoastRegionSet Set() => _host.Regions?.Invoke();

        /// <summary>Refills the lists from the region list of the shown map (another map may be shown now).</summary>
        public void Fill()
        {
            CoastRegionSet set = Set();
            _filling = true;
            try
            {
                var names = _names = CoastStyle.Names();
                object keepStyle = _style.SelectedItem;
                object keepRegion = _list.SelectedItem;
                _default.Items.Clear();
                _style.Items.Clear();
                foreach (string n in names)
                {
                    _default.Items.Add(n);
                    _style.Items.Add(n);
                }
                _default.SelectedItem = set?.DefaultStyle;
                _style.SelectedItem = keepStyle is string ks && names.Contains(ks) ? ks : names.FirstOrDefault(n => n != set?.DefaultStyle) ?? names.FirstOrDefault();
                _list.Items.Clear();
                if (set != null)
                {
                    foreach (CoastRegion r in set.Regions)
                    {
                        _list.Items.Add(r);
                    }
                }
                if (keepRegion != null && _list.Items.Contains(keepRegion))
                {
                    _list.SelectedItem = keepRegion;
                }
                Enabled = true;
            }
            finally
            {
                _filling = false;
            }
            if (_shown == null)
            {
                Preview(_list.SelectedItem is CoastRegion r ? r.Style : _style.SelectedItem as string ?? set?.DefaultStyle);
            }
        }

        private void Preview(string name)
        {
            if (string.IsNullOrEmpty(name) || name == _shown)
            {
                return;
            }
            _shown = name;
            Cursor = Cursors.WaitCursor;
            try
            {
                _info.ShowStyle(CoastStyle.Load(name), name);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void AddMarked()
        {
            CoastRegionSet set = Set();
            Rectangle? m = _host.Marked?.Invoke();
            if (set == null)
            {
                _host.Say?.Invoke("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            if (!m.HasValue)
            {
                MessageBox.Show(this, "Erst in der Karte einen Bereich markieren (Werkzeug 'Bereich' aufziehen, oder Lasso / Zauberstab).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!(_style.SelectedItem is string n))
            {
                return;
            }
            var r = new CoastRegion { Area = m.Value, Style = n };
            set.Regions.Add(r);
            Changed(r);
            _host.Say?.Invoke($"Bereich {m.Value.Width} × {m.Value.Height} bei ({m.Value.X}, {m.Value.Y}) bekommt den Stil '{n}'. 'Küste bauen' setzt ihn um.");
        }

        private void Move(int dir)
        {
            CoastRegionSet set = Set();
            if (set == null || !(_list.SelectedItem is CoastRegion r))
            {
                return;
            }
            int i = set.Regions.IndexOf(r), j = i + dir;
            if (i < 0 || j < 0 || j >= set.Regions.Count)
            {
                return;
            }
            set.Regions.RemoveAt(i);
            set.Regions.Insert(j, r);
            Changed(r);
        }

        private void Changed(CoastRegion select)
        {
            _host.Changed?.Invoke();
            Fill();
            if (select != null && _list.Items.Contains(select))
            {
                _list.SelectedItem = select;
                Preview(select.Style);
            }
        }

        private void DrawRegion(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0 || !(_list.Items[e.Index] is CoastRegion r))
            {
                return;
            }
            Color c = CoastRegionSet.ColorOf(r.Style);
            using (var b = new SolidBrush(c))
            {
                e.Graphics.FillRectangle(b, e.Bounds.Left + 3, e.Bounds.Top + 4, 14, e.Bounds.Height - 8);
            }
            e.Graphics.DrawRectangle(Pens.Black, e.Bounds.Left + 3, e.Bounds.Top + 4, 14, e.Bounds.Height - 8);
            bool missing = !_names.Contains(r.Style, StringComparer.OrdinalIgnoreCase);
            string text = $"{e.Index + 1}. {r}" + (missing ? "  – Stil fehlt!" : string.Empty);
            TextRenderer.DrawText(e.Graphics, text, e.Font, new Point(e.Bounds.Left + 22, e.Bounds.Top + 3), missing ? Color.Red : e.ForeColor);
            e.DrawFocusRectangle();
        }
    }
}
