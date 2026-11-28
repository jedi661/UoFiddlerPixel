/***************************************************************************
 *
 *  * Dragon Map Studio – "Ebenen-Fenster": a second view of the same CGI map in its own window (e.g. on a second
 *  *  monitor). It shows the other level – under the map (land only as outline, entrance / NoDraw orange) while the
 *  *  main view shows the surface, or the other way round – follows the main view and can build itself: select,
 *  *  place static, delete, eraser, wall, area, cellar level with storeys. Same map, same undo.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Dialogs
{
    public sealed class LevelViewHost
    {
        public IsoMapView MainView;
        public Func<MapData> Map;
        public Func<Point> Origin;
        public Action<IsoMapView> Configure;
        public StudioSettings Settings;
        public Action SaveSoon;
        public Action OpenObjects;
        public Action<string> Status;
    }

    public sealed class LevelViewForm : Form
    {
        private readonly LevelViewHost _host;
        private readonly IsoMapView _view = new IsoMapView { Dock = DockStyle.Fill };
        private readonly Label _title = new Label { Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White };
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.FromArgb(30, 41, 59), ForeColor = Color.White };
        private readonly Timer _sync = new Timer { Interval = 400 };
        private ToolStripButton _under;
        private ToolStripButton _land;
        private ToolStripButton _items;
        private bool _follow = true;
        private bool _manual;
        private MapData _shown;

        public LevelViewForm(LevelViewHost host)
        {
            _host = host;
            Text = L.T("Ebenen-Fenster") + " – Dragon Map Studio";
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;
            Rectangle r = Parse(host.Settings?.LevelWindow);
            Bounds = r.IsEmpty ? new Rectangle(Screen.PrimaryScreen.WorkingArea.Right - 900, 100, 880, 700) : r;
            ResizeEnd += (s, e) => Remember();
            Move += (s, e) => Remember();
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Z)
                {
                    _host.MainView.Undo();
                    _view.Refresh(true);
                    e.Handled = true;
                }
                else if (e.Control && e.KeyCode == Keys.Y)
                {
                    _host.MainView.Redo();
                    _view.Refresh(true);
                    e.Handled = true;
                }
            };
            BuildUi();
            _host.Configure?.Invoke(_view);
            _view.BrushSettings = new CgiBrushSettings();
            _view.MaxZ = 127;
            _view.Message += (s, t) => Say(t);
            _view.MouseEnter += (s, e) => _view.CopyToolFrom(_host.MainView);
            _view.MapChanged += (s, e) => _host.MainView.Refresh(true);
            _host.MainView.ViewChanged += MainViewChanged;
            _host.MainView.MapChanged += MainMapChanged;
            FormClosed += (s, e) =>
            {
                _sync.Stop();
                _host.MainView.ViewChanged -= MainViewChanged;
                _host.MainView.MapChanged -= MainMapChanged;
            };
            _sync.Tick += (s, e) => Follow(false);
            Shown += (s, e) =>
            {
                Follow(true);
                _sync.Start();
            };
        }

        private static Rectangle Parse(string text)
        {
            int[] v = (text ?? string.Empty).Split(',').Select(t => int.TryParse(t, out int n) ? n : int.MinValue).ToArray();
            if (v.Length != 4 || v.Any(n => n == int.MinValue) || v[2] < 200 || v[3] < 200)
            {
                return Rectangle.Empty;
            }
            var r = new Rectangle(v[0], v[1], v[2], v[3]);
            return Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(r)) ? r : Rectangle.Empty;
        }

        private void Remember()
        {
            if (_host.Settings != null && WindowState == FormWindowState.Normal)
            {
                _host.Settings.LevelWindow = $"{Left},{Top},{Width},{Height}";
                _host.SaveSoon?.Invoke();
            }
        }

        private void Say(string t)
        {
            _status.Text = "  " + t;
            _host.Status?.Invoke(t);
        }

        private void MainViewChanged(object sender, EventArgs e)
        {
            if (_follow && !_view.IsDisposed && _view.Map != null)
            {
                Point c = _host.MainView.CameraTile;
                _view.CenterOn(c.X, c.Y);
            }
        }

        private void MainMapChanged(object sender, EventArgs e)
        {
            if (!_view.IsDisposed)
            {
                _view.Refresh(true);
            }
        }

        /// <summary>Same map as the main view (also after loading / region window), the other level unless chosen by hand.</summary>
        private void Follow(bool force)
        {
            MapData map = _host.Map();
            if (map == null || _view.IsDisposed)
            {
                return;
            }
            if (map != _shown)
            {
                _shown = map;
                _view.SetMap(map);
                _view.CoordOffset = _host.Origin?.Invoke() ?? Point.Empty;
                force = true;
            }
            _view.CoordLines = _host.MainView.CoordLines;
            bool wantUnder = _manual ? _view.UnderView : !_host.MainView.UnderView;
            if (force || _view.UnderView != wantUnder)
            {
                ShowLevel(wantUnder);
            }
        }

        private void ShowLevel(bool under)
        {
            _view.UnderView = under;
            _view.SurfaceHidden = under;
            _under.Checked = under;
            _land.Checked = !under;
            _items.Checked = !under;
            _title.Text = "  " + (under ? L.T("Unter der Karte: Keller, Kanalisation, Höhlen") : L.T("Oberfläche: das Haus / die Stadt darüber"));
            _title.BackColor = under ? Color.FromArgb(126, 34, 206) : Color.FromArgb(22, 128, 61);
            if (_follow)
            {
                Point c = _host.MainView.CameraTile;
                _view.CenterOn(c.X, c.Y);
            }
            _view.Refresh(true);
        }

        private void BuildUi()
        {
            var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, BackColor = Color.FromArgb(237, 233, 254) };
            var toolButtons = new List<(ToolStripButton b, IsoTool t)>();
            void Tool(string text, IsoTool t, string tip)
            {
                var b = new ToolStripButton(L.T(text)) { ToolTipText = L.T(tip) };
                b.Click += (s, e) =>
                {
                    _view.CopyToolFrom(_host.MainView);
                    _view.Tool = t;
                    foreach ((ToolStripButton ob, IsoTool ot) in toolButtons)
                    {
                        ob.Checked = ot == t;
                    }
                    _view.Focus();
                    Say(L.T("Ebenen-Ansicht") + ": " + L.T(text) + " – " + L.T("gebaut wird hier auf dieser Ebene (Item, Wand-Set usw. wie in der Hauptansicht gewählt)"));
                };
                toolButtons.Add((b, t));
                tools.Items.Add(b);
            }
            Tool("Auswahl", IsoTool.Select, "Statics wählen und verschieben (Pfeile, Bild↑/↓ = Höhe)");
            Tool("Static setzen", IsoTool.Place, "Das in der Hauptansicht / Objekt-Liste gewählte Item hier setzen");
            Tool("Löschen", IsoTool.Delete, "Static unter der Maus löschen");
            Tool("Radierer", IsoTool.Eraser, "Statics unter dem Pinsel löschen");
            Tool("Wand", IsoTool.Wall, "Wand ziehen (Wand-Set der Hauptansicht)");
            Tool("Bereich", IsoTool.Area, "Bereich markieren (Strg+C / Strg+V, Entf …)");
            toolButtons[0].b.Checked = true;
            tools.Items.Add(new ToolStripSeparator());
            var objects = new ToolStripButton("🔎 " + L.T("Objekte")) { ToolTipText = L.T("Objekte & Texturen: Item suchen (Name / ID), Doppelklick = wählen – dann hier 'Static setzen'") };
            objects.Click += (s, e) => _host.OpenObjects?.Invoke();
            tools.Items.Add(objects);
            tools.Items.Add(new ToolStripSeparator());
            _under = new ToolStripButton("⬇ " + L.T("Unter der Karte")) { CheckOnClick = true, ToolTipText = L.T("Diese Ansicht unter der Karte (Keller, Höhlen) oder auf der Oberfläche – unabhängig von der Hauptansicht") };
            _under.Click += (s, e) =>
            {
                _manual = true;
                ShowLevel(_under.Checked);
            };
            var layer = new ToolStripButton(L.T("Keller-Ebene")) { CheckOnClick = true, ToolTipText = L.T("Flache Bau-Ebene: die Maus trifft die Felder auf dieser Höhe (wie in der Hauptansicht)") };
            var z = new NumericUpDown { Minimum = -128, Maximum = 127, Increment = 5, Width = 52, Value = Math.Clamp(_host.MainView.LayerZ, -128, 127) };
            layer.Click += (s, e) =>
            {
                _view.LayerZ = (int)z.Value;
                _view.LayerMode = layer.Checked;
                if (layer.Checked && _view.Tool == IsoTool.Select)
                {
                    toolButtons[1].b.PerformClick();
                }
            };
            z.ValueChanged += (s, e) => _view.LayerZ = (int)z.Value;
            var down = new ToolStripButton("▼20");
            down.Click += (s, e) => z.Value = Math.Max(z.Minimum, z.Value - 20);
            var up = new ToolStripButton("▲20");
            up.Click += (s, e) => z.Value = Math.Min(z.Maximum, z.Value + 20);
            var sameZ = new ToolStripButton(L.T("= Hauptansicht")) { ToolTipText = L.T("Dieselbe Keller-Ebene wie in der Hauptansicht") };
            sameZ.Click += (s, e) => z.Value = Math.Clamp(_host.MainView.LayerZ, -128, 127);
            _land = new ToolStripButton(L.T("Land")) { CheckOnClick = true, ToolTipText = L.T("Land-Tiles der Karte zeigen (aus = nur Umriss; Eingang / NoDraw bleiben orange sichtbar)") };
            _land.Click += (s, e) => _view.LandHidden = !_land.Checked;
            _items = new ToolStripButton(L.T("Items oben")) { CheckOnClick = true, ToolTipText = L.T("Statics auf / über dem Boden zeigen (Häuser, Bäume)") };
            _items.Click += (s, e) => _view.SurfaceStaticsHidden = !_items.Checked;
            var grid = new ToolStripButton(L.T("Gitter")) { CheckOnClick = true, ToolTipText = L.T("Gitter ein / aus") };
            grid.Click += (s, e) =>
            {
                _view.ShowGrid = grid.Checked;
                _view.LayerGrid = grid.Checked;
                _view.Refresh(true);
            };
            tools.Items.AddRange(new ToolStripItem[] { _under, layer, new ToolStripControlHost(z) { ToolTipText = L.T("Höhe der Keller-Ebene (absolutes Z)") }, down, up, sameZ, new ToolStripSeparator(), _land, _items, grid });

            var bottom = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Bottom };
            var follow = new ToolStripButton(L.T("folgt der Hauptansicht")) { CheckOnClick = true, Checked = true, ToolTipText = L.T("Die Ebenen-Ansicht zeigt immer dieselbe Stelle wie die Hauptansicht") };
            follow.Click += (s, e) =>
            {
                _follow = follow.Checked;
                Follow(true);
            };
            var auto = new ToolStripButton(L.T("automatisch andere Ebene")) { ToolTipText = L.T("Wieder automatisch: immer die andere Ebene als die Hauptansicht") };
            auto.Click += (s, e) =>
            {
                _manual = false;
                Follow(true);
            };
            var zin = new ToolStripButton("Zoom +");
            zin.Click += (s, e) => _view.ZoomStep(1);
            var zout = new ToolStripButton("Zoom −");
            zout.Click += (s, e) => _view.ZoomStep(-1);
            bottom.Items.AddRange(new ToolStripItem[] { follow, auto, zin, zout });

            Controls.Add(_view);
            Controls.Add(_title);
            Controls.Add(tools);
            Controls.Add(bottom);
            Controls.Add(_status);
            Say(L.T("Zweite Ansicht derselben Karte – auf einen anderen Monitor ziehen. Hier bauen geht wie in der Hauptansicht (gleiches Rückgängig)."));
        }
    }
}
