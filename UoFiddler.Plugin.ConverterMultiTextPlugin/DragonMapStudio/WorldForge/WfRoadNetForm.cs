// /***************************************************************************
//  *
//  * WorldForge – window "Wegenetz" and its edit layer over the CGI view.
//  *   Edit (switch 'Bearbeiten'): click = new point, joined to the chosen point with the chosen style · click on a point = choose it ·
//  *   Umschalt+click on a point = join the chosen one to it · drag a point = move it · right click on a point = delete it ·
//  *   right click on a road = give it the chosen style · Strg+right click on a road = delete the road.
//  *   "Bauen" builds the new / changed roads; "Alles neu bauen" takes the last build of the network back (if it is still the
//  *   newest step of the map) and builds all roads again – so a moved point gives a new road without leftovers.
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
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfRoadNetForm : Form, IIsoEditLayer
    {
        public sealed class Host
        {
            public IsoMapView View;

            /// <summary>Builds the given roads (all = take the last network build back first); returns the message.</summary>
            public Func<WfRoadNet, bool, string> Build;

            public Action<string> Say;
        }

        private readonly Host _host;
        private WfRoadNet _net;
        private MapData _map;
        private WfRoadNode _current;
        private WfRoadNode _dragging;
        private bool _moved;

        private readonly CheckBox _edit = new CheckBox { Text = "Bearbeiten (Klicks in der CGI-Ansicht)", AutoSize = true, Appearance = Appearance.Button, Checked = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        private readonly ComboBox _style = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        private readonly PropertyGrid _grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, PropertySort = PropertySort.Categorized };
        private readonly ListBox _nodes = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly Label _info = new Label { Dock = DockStyle.Bottom, Height = 70, Padding = new Padding(4) };

        public WfRoadNetForm(Host host)
        {
            _host = host;
            Text = "Wegenetz";
            Width = 520;
            Height = 760;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 112, Padding = new Padding(4), WrapContents = true };
            _edit.CheckedChanged += (s, e) => _host.View.EditLayer = _edit.Checked ? this : null;
            top.Controls.Add(_edit);
            top.Controls.Add(new Label { Text = "Stil für neue Wege:", AutoSize = true, Margin = new Padding(8, 8, 2, 0) });
            top.Controls.Add(_style);
            var newStyle = new Button { Text = "Neuer Stil", AutoSize = true };
            newStyle.Click += (s, e) => NewStyle();
            var toAll = new Button { Text = "Stil auf alle Wege", AutoSize = true };
            toAll.Click += (s, e) =>
            {
                foreach (WfRoadEdge ed in _net.Edges)
                {
                    ed.Style = CurrentStyle?.Name ?? ed.Style;
                    ed.Built = false;
                }
                Changed();
            };
            top.Controls.AddRange(new Control[] { newStyle, toAll });

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 76, Padding = new Padding(4), WrapContents = true };
            var build = new Button { Text = "▶ Bauen (neue / geänderte)", AutoSize = true, Height = 30, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            build.Click += (s, e) => DoBuild(false);
            var rebuild = new Button { Text = "Alles neu bauen", AutoSize = true, Height = 30 };
            rebuild.Click += (s, e) => DoBuild(true);
            var chain = new Button { Text = "Nächste Nachbarn verbinden", AutoSize = true, Height = 30 };
            chain.Click += (s, e) => ConnectNearest();
            var clear = new Button { Text = "Netz leeren", AutoSize = true, Height = 30 };
            clear.Click += (s, e) =>
            {
                if (MessageBox.Show(this, "Alle Punkte und Wege des Netzes löschen? (Die gebauten Wege in der Karte bleiben.)", Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    _net.Nodes.Clear();
                    _net.Edges.Clear();
                    _current = null;
                    Changed();
                }
            };
            buttons.Controls.AddRange(new Control[] { build, rebuild, chain, clear });

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(_grid);
            split.Panel2.Controls.Add(_nodes);
            split.Panel2.Controls.Add(new Label { Dock = DockStyle.Top, Height = 18, Text = "Punkte (Doppelklick = umbenennen, z. B. Stadtname):" });
            Controls.Add(split);
            Controls.Add(top);
            Controls.Add(_info);
            Controls.Add(buttons);

            _style.SelectedIndexChanged += (s, e) => _grid.SelectedObject = CurrentStyle;
            _grid.PropertyValueChanged += (s, e) =>
            {
                WfRoadStyle st = CurrentStyle;
                foreach (WfRoadEdge ed in _net.Edges.Where(x => x.Style == st?.Name))
                {
                    ed.Built = false;
                }
                FillStyles(st?.Name);
                Changed();
            };
            _nodes.SelectedIndexChanged += (s, e) =>
            {
                if (_nodes.SelectedItem is NodeItem n)
                {
                    _current = n.Node;
                    _host.View.CenterOn(n.Node.X, n.Node.Y);
                    _host.View.Invalidate();
                }
            };
            _nodes.DoubleClick += (s, e) =>
            {
                if (_nodes.SelectedItem is NodeItem n)
                {
                    string t = Microsoft.VisualBasic.Interaction.InputBox("Name des Punkts:", Text, n.Node.Name);
                    if (t != null)
                    {
                        n.Node.Name = t.Trim();
                        Changed();
                    }
                }
            };
            _info.Text = "Klick = neuer Punkt (verbunden mit dem gewählten) · Klick auf Punkt = wählen · Umschalt+Klick = verbinden · ziehen = verschieben · " +
                         "Rechtsklick auf Punkt = löschen · Rechtsklick auf Weg = gewählter Stil · Strg+Rechtsklick auf Weg = Weg löschen. Gestrichelt = noch nicht gebaut.";
            Reload();
        }

        private WfRoadStyle CurrentStyle => _style.SelectedItem as WfRoadStyle;

        private sealed class NodeItem
        {
            public NodeItem(WfRoadNode n) => Node = n;

            public WfRoadNode Node { get; }

            public override string ToString() => $"{Node.Id}: {(string.IsNullOrEmpty(Node.Name) ? "Punkt" : Node.Name)} ({Node.X}, {Node.Y})";
        }

        /// <summary>The network of the map shown (loaded once per map).</summary>
        public void Reload()
        {
            MapData map = _host.View.MapShown;
            if (!ReferenceEquals(map, _map) || _net == null)
            {
                _map = map;
                _net = map == null ? new WfRoadNet() : WfRoadNet.Load(WfRoadNet.FileFor(map));
                _current = null;
            }
            FillStyles(CurrentStyle?.Name);
            FillNodes();
            _host.View.EditLayer = _edit.Checked ? this : null;
        }

        private void FillStyles(string select)
        {
            _style.Items.Clear();
            foreach (WfRoadStyle s in _net.Styles)
            {
                _style.Items.Add(s);
            }
            int i = _net.Styles.FindIndex(s => s.Name == select);
            _style.SelectedIndex = i >= 0 ? i : (_style.Items.Count > 0 ? 0 : -1);
        }

        private void FillNodes()
        {
            _nodes.BeginUpdate();
            _nodes.Items.Clear();
            foreach (WfRoadNode n in _net.Nodes)
            {
                _nodes.Items.Add(new NodeItem(n));
            }
            _nodes.EndUpdate();
        }

        private void NewStyle()
        {
            string n = Microsoft.VisualBasic.Interaction.InputBox("Name des neuen Weg-Stils:", Text, "Mein Weg");
            if (string.IsNullOrWhiteSpace(n) || _net.Styles.Any(s => s.Name == n.Trim()))
            {
                return;
            }
            WfRoadStyle st = (CurrentStyle ?? new WfRoadStyle()).Clone();
            st.Name = n.Trim();
            _net.Styles.Add(st);
            FillStyles(st.Name);
            Save();
        }

        private void Changed()
        {
            Save();
            FillNodes();
            _host.View.Invalidate();
        }

        private void Save()
        {
            if (_map == null)
            {
                return;
            }
            try
            {
                _net.Save(WfRoadNet.FileFor(_map));
            }
            catch (Exception ex)
            {
                _host.Say?.Invoke("Wegenetz nicht gespeichert: " + ex.Message);
            }
        }

        private void DoBuild(bool all)
        {
            if (_map == null || !ReferenceEquals(_map, _host.View.MapShown))
            {
                Reload();
            }
            if (_map == null)
            {
                _host.Say?.Invoke("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                string msg = _host.Build?.Invoke(_net, all);
                Save();
                _host.Say?.Invoke(msg);
                _info.Text = msg;
            }
            finally
            {
                Cursor = Cursors.Default;
                _host.View.Invalidate();
            }
        }

        /// <summary>Joins every point to its nearest neighbour that is not yet joined (a tree like the roads between towns).</summary>
        private void ConnectNearest()
        {
            if (_net.Nodes.Count < 2)
            {
                return;
            }
            var inTree = new HashSet<int> { _net.Nodes[0].Id };
            while (inTree.Count < _net.Nodes.Count)
            {
                (WfRoadNode a, WfRoadNode b, double d) best = (null, null, double.MaxValue);
                foreach (WfRoadNode a in _net.Nodes.Where(n => inTree.Contains(n.Id)))
                {
                    foreach (WfRoadNode b in _net.Nodes.Where(n => !inTree.Contains(n.Id)))
                    {
                        double d = Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
                        if (d < best.d)
                        {
                            best = (a, b, d);
                        }
                    }
                }
                _net.Connect(best.a, best.b, CurrentStyle?.Name ?? "Erdweg");
                inTree.Add(best.b.Id);
            }
            Changed();
        }

        // ------------------------------------------------------------------ edit layer

        private WfRoadNode NodeAt(Point t) => _net.Nodes.Where(n => Math.Abs(n.X - t.X) <= 2 && Math.Abs(n.Y - t.Y) <= 2)
            .OrderBy(n => Math.Abs(n.X - t.X) + Math.Abs(n.Y - t.Y)).FirstOrDefault();

        private WfRoadEdge EdgeAt(Point t)
        {
            WfRoadEdge best = null;
            double bestD = 2.5;
            foreach (WfRoadEdge e in _net.Edges)
            {
                WfRoadNode a = _net.Node(e.A), b = _net.Node(e.B);
                if (a == null || b == null)
                {
                    continue;
                }
                double vx = b.X - a.X, vy = b.Y - a.Y, len = vx * vx + vy * vy;
                double u = len == 0 ? 0 : Math.Clamp(((t.X - a.X) * vx + (t.Y - a.Y) * vy) / len, 0, 1);
                double d = Math.Sqrt(Math.Pow(a.X + u * vx - t.X, 2) + Math.Pow(a.Y + u * vy - t.Y, 2));
                if (d < bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }

        public bool MouseDown(Point tile, MouseEventArgs e)
        {
            if (_map == null || !ReferenceEquals(_map, _host.View.MapShown))
            {
                Reload();
            }
            if (_map == null || !_map.InBounds(tile.X, tile.Y))
            {
                return false;
            }
            WfRoadNode hit = NodeAt(tile);
            if (e.Button == MouseButtons.Right)
            {
                if (hit != null)
                {
                    _net.RemoveNode(hit);
                    if (_current == hit)
                    {
                        _current = null;
                    }
                    Changed();
                    return true;
                }
                WfRoadEdge edge = EdgeAt(tile);
                if (edge != null)
                {
                    if ((Control.ModifierKeys & Keys.Control) != 0)
                    {
                        _net.Edges.Remove(edge);
                    }
                    else if (CurrentStyle != null)
                    {
                        edge.Style = CurrentStyle.Name;
                        edge.Built = false;
                    }
                    Changed();
                    return true;
                }
                _current = null;
                _host.View.Invalidate();
                return true;
            }
            if (e.Button != MouseButtons.Left)
            {
                return false;
            }
            if (hit != null)
            {
                if ((Control.ModifierKeys & Keys.Shift) != 0 && _current != null && _current != hit)
                {
                    _net.Connect(_current, hit, CurrentStyle?.Name ?? "Erdweg");
                    Changed();
                }
                _current = hit;
                _dragging = hit;
                _moved = false;
                _host.View.Invalidate();
                return true;
            }
            WfRoadNode n = _net.AddNode(tile.X, tile.Y);
            if (_current != null)
            {
                _net.Connect(_current, n, CurrentStyle?.Name ?? "Erdweg");
            }
            _current = n;
            Changed();
            return true;
        }

        public bool MouseMove(Point tile, MouseEventArgs e)
        {
            if (_dragging == null || e.Button != MouseButtons.Left || _map == null || !_map.InBounds(tile.X, tile.Y))
            {
                return false;
            }
            if (_dragging.X != tile.X || _dragging.Y != tile.Y)
            {
                _dragging.X = tile.X;
                _dragging.Y = tile.Y;
                _net.Touch(_dragging);
                _moved = true;
            }
            return true;
        }

        public bool MouseUp(Point tile, MouseEventArgs e)
        {
            if (_dragging == null)
            {
                return false;
            }
            _dragging = null;
            if (_moved)
            {
                Changed();
            }
            return true;
        }

        public void Paint(Graphics g, IsoMapView view, float px)
        {
            if (_net == null || !ReferenceEquals(_map, view.MapShown))
            {
                return;
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (WfRoadEdge e in _net.Edges)
            {
                WfRoadNode a = _net.Node(e.A), b = _net.Node(e.B);
                if (a == null || b == null)
                {
                    continue;
                }
                Color c = CoastRegionSet.ColorOf("Weg " + e.Style);
                using var pen = new Pen(Color.FromArgb(220, c), 3f * px);
                if (!e.Built)
                {
                    pen.DashStyle = DashStyle.Dash;
                }
                g.DrawLine(pen, view.CellMiddle(a.X, a.Y), view.CellMiddle(b.X, b.Y));
            }
            using var font = new Font("Segoe UI", 9f * px, FontStyle.Bold, GraphicsUnit.Pixel);
            foreach (WfRoadNode n in _net.Nodes)
            {
                PointF m = view.CellMiddle(n.X, n.Y);
                float r = (n == _current ? 8f : 6f) * px;
                using (var fill = new SolidBrush(n == _current ? Color.Gold : Color.White))
                {
                    g.FillEllipse(fill, m.X - r, m.Y - r, 2 * r, 2 * r);
                }
                g.DrawEllipse(Pens.Black, m.X - r, m.Y - r, 2 * r, 2 * r);
                string label = string.IsNullOrEmpty(n.Name) ? n.Id.ToString() : n.Name;
                g.DrawString(label, font, Brushes.Black, m.X + r + 1 * px, m.Y - r + 1 * px);
                g.DrawString(label, font, Brushes.White, m.X + r, m.Y - r);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (ReferenceEquals(_host.View.EditLayer, this))
            {
                _host.View.EditLayer = null;
            }
            Save();
            base.OnFormClosed(e);
        }
    }
}
