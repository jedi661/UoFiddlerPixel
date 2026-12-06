// /***************************************************************************
//  *
//  * WorldForge – window "Gelände bauen" for the CGI view: Bergpfad (switchbacks), Hängebrücke, Geländer, Wasserfall, Zeltlager.
//  * Points A / B are picked with a click into the CGI view (buttons 'A wählen', 'B wählen'); the area is the marked area.
//  * Everything that changes the map is one undo step.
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
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfLandmarkForm : Form, IIsoEditLayer
    {
        public sealed class Host
        {
            public IsoMapView View;

            /// <summary>Runs a change of the map as one undo step (name, work returns the message).</summary>
            public Action<string, Func<MapData, string>> Change;

            public Func<ushort[]> LandTiles;
            public Func<BridgeTemplate> BridgePlan;
            public Action<List<MultiPart>, string> Use;
            public Action<string> Say;
        }

        private readonly Host _host;
        private Point? _a;
        private Point? _b;
        private char _picking;
        private IIsoEditLayer _before;
        private readonly Label _points = new Label { AutoSize = true, Margin = new Padding(8, 8, 4, 0) };
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly WfPathOptions _path = new WfPathOptions();
        private readonly WfRopeBridgeOptions _rope = new WfRopeBridgeOptions();
        private readonly WfWaterfallOptions _fall = new WfWaterfallOptions();
        private readonly WfCampOptions _camp = new WfCampOptions();
        private readonly WfPathOptions _rails = new WfPathOptions();
        private readonly Random _rnd = new Random();
        private readonly PictureBox _campPicture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(28, 32, 38) };
        private (List<MultiPart> parts, List<WfAnchor> anchors, string report) _campResult;

        public WfLandmarkForm(Host host)
        {
            _host = host;
            Text = "Gelände bauen – Bergpfad, Hängebrücke, Geländer, Wasserfall, Zeltlager";
            Width = 640;
            Height = 720;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(4), WrapContents = false };
            var pickA = new Button { Text = "A wählen", AutoSize = true };
            pickA.Click += (s, e) => StartPick('A');
            var pickB = new Button { Text = "B wählen", AutoSize = true };
            pickB.Click += (s, e) => StartPick('B');
            top.Controls.AddRange(new Control[] { pickA, pickB, _points });
            UpdatePoints();

            AddTab("Bergpfad", _path, "Von A (unten) nach B (oben): Serpentinen, nie steiler als 'Steigung'. Geländer, wo der Boden daneben abfällt.",
                ("▶ Bergpfad bauen", () => WithPoints((a, b) => _host.Change("Bergpfad", map => WfLandmarks.MountainPath(map, a, b, _path, _host.LandTiles(), _rnd)))));
            AddTab("Hängebrücke", _rope, "Von A nach B über eine Schlucht (West–Ost oder Nord–Süd): ohne Pfeiler, hängt in der Mitte durch, Pfosten an den Enden. Teile aus dem Brücken-Plan der CGI-Ansicht.",
                ("▶ Hängebrücke bauen", () => WithPoints((a, b) => _host.Change("Hängebrücke", map => WfLandmarks.RopeBridge(map, a, b, _host.BridgePlan(), _rope, _rnd)))));
            AddTab("Geländer", _rails, "Im markierten Bereich: Geländer an jede Kante, an der der Boden um mindestens 'Abhang ab Höhe' abfällt (Kategorie Geländer).",
                ("▶ Geländer im Bereich", () => WithArea(area => _host.Change("Geländer", map => WfLandmarks.RailsInArea(map, area, _rails.RailDrop, _rails.RailX, _rails.RailY)))));
            AddTab("Wasserfall", _fall, "Im markierten Bereich: an jeder Stufe eines Flusses (Wasser oben, darunter mindestens 'Fallhöhe' tiefer) Wasserfall-Statics, Gischt und ein Becken. Schick mir gern die IDs deiner Wasserfall-Grafiken – dann trage ich sie fest ein.",
                ("▶ Wasserfälle im Bereich", () => WithArea(area => _host.Change("Wasserfall", map => WfLandmarks.Waterfalls(map, area, _fall)))));

            var campTab = new TabPage("Zeltlager");
            var campGrid = new PropertyGrid { Dock = DockStyle.Top, Height = 300, ToolbarVisible = false, SelectedObject = _camp };
            campGrid.PropertyValueChanged += (s, e) => CampPreview();
            var campButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(4) };
            var dice = new Button { Text = "🎲 Neu würfeln", AutoSize = true };
            dice.Click += (s, e) =>
            {
                _camp.Seed = _rnd.Next(1, 100000);
                campGrid.Refresh();
                CampPreview();
            };
            var useCamp = new Button { Text = "▶ In die CGI-Karte setzen (Klick)", AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            useCamp.Click += (s, e) =>
            {
                if (_campResult.parts?.Count > 0)
                {
                    _host.Use?.Invoke(_campResult.parts, "Zeltlager");
                }
            };
            var saveCamp = new Button { Text = "In den Sammelkasten …", AutoSize = true };
            saveCamp.Click += (s, e) =>
            {
                if (_campResult.parts == null || _campResult.parts.Count == 0)
                {
                    return;
                }
                string n = Microsoft.VisualBasic.Interaction.InputBox("Name im Sammelkasten (Kategorie Zeltlager):", Text, "Zeltlager");
                if (!string.IsNullOrWhiteSpace(n))
                {
                    _host.Say?.Invoke("Gespeichert: " + WfLibrary.SaveParts("Zeltlager", n.Trim(), _campResult.report, _campResult.parts, _campResult.anchors));
                }
            };
            campButtons.Controls.AddRange(new Control[] { dice, useCamp, saveCamp });
            campTab.Controls.Add(_campPicture);
            campTab.Controls.Add(campGrid);
            campTab.Controls.Add(campButtons);
            _tabs.TabPages.Add(campTab);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedTab == campTab && (_campResult.parts == null || _campResult.parts.Count == 0))
                {
                    CampPreview();
                }
            };

            Controls.Add(_tabs);
            Controls.Add(top);
        }

        private void AddTab(string title, object options, string hint, params (string text, Action click)[] buttons)
        {
            var tab = new TabPage(title);
            var grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false, SelectedObject = options };
            var text = new Label { Dock = DockStyle.Top, Height = 56, Text = hint, Padding = new Padding(4) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(4) };
            foreach ((string t, Action click) in buttons)
            {
                var b = new Button { Text = t, AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                b.Click += (s, e) => click();
                bar.Controls.Add(b);
            }
            tab.Controls.Add(grid);
            tab.Controls.Add(text);
            tab.Controls.Add(bar);
            _tabs.TabPages.Add(tab);
        }

        private void CampPreview()
        {
            _campResult = WfLandmarks.Camp(_camp);
            _campPicture.Image?.Dispose();
            _campPicture.Image = WfLibrary.Render(_campResult.parts, 1000);
            _host.Say?.Invoke("Zeltlager: " + WfLibrary.Describe(_campResult.parts) + " · " + _campResult.report);
        }

        private void WithPoints(Action<Point, Point> run)
        {
            if (_a == null || _b == null)
            {
                _host.Say?.Invoke("Erst Punkt A und B in der CGI-Ansicht wählen (Knöpfe 'A wählen', 'B wählen').");
                return;
            }
            run(_a.Value, _b.Value);
        }

        private void WithArea(Action<Rectangle> run)
        {
            Rectangle a = _host.View.Area;
            if (a.IsEmpty)
            {
                _host.Say?.Invoke("Erst in der CGI-Ansicht einen Bereich markieren (Werkzeug 'Bereich').");
                return;
            }
            run(a);
        }

        private void UpdatePoints()
        {
            MapData map = _host.View.MapShown;
            string P(Point? p) => p == null ? "–" : $"({p.Value.X}, {p.Value.Y}, Z {map?.LandZ(p.Value.X, p.Value.Y) ?? 0})";
            _points.Text = $"A {P(_a)}   B {P(_b)}" + (_picking != '\0' ? $"   ← Klick in die CGI-Ansicht für {_picking}" : string.Empty);
        }

        private void StartPick(char which)
        {
            if (_picking == '\0')
            {
                _before = _host.View.EditLayer;
            }
            _picking = which;
            _host.View.EditLayer = this;
            UpdatePoints();
            _host.View.Focus();
        }

        private void EndPick()
        {
            _picking = '\0';
            _host.View.EditLayer = _before;
            _before = null;
            UpdatePoints();
        }

        public bool MouseDown(Point tile, MouseEventArgs e)
        {
            if (_picking == '\0')
            {
                return false;
            }
            if (e.Button == MouseButtons.Left && _host.View.MapShown != null && _host.View.MapShown.InBounds(tile.X, tile.Y))
            {
                if (_picking == 'A')
                {
                    _a = tile;
                }
                else
                {
                    _b = tile;
                }
            }
            EndPick();
            _host.View.Invalidate();
            return true;
        }

        public bool MouseMove(Point tile, MouseEventArgs e) => false;

        public bool MouseUp(Point tile, MouseEventArgs e) => _picking != '\0';

        public void Paint(Graphics g, IsoMapView view, float px)
        {
            using var font = new Font("Segoe UI", 10f * px, FontStyle.Bold, GraphicsUnit.Pixel);
            foreach ((Point? p, string label, Color c) in new[] { (_a, "A", Color.LimeGreen), (_b, "B", Color.OrangeRed) })
            {
                if (p == null)
                {
                    continue;
                }
                using var fill = new SolidBrush(Color.FromArgb(120, c));
                g.FillPolygon(fill, view.CellPoly(p.Value.X, p.Value.Y));
                PointF m = view.CellMiddle(p.Value.X, p.Value.Y);
                g.DrawString(label, font, Brushes.White, m.X - 4 * px, m.Y - 22 * px);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (ReferenceEquals(_host.View.EditLayer, this))
            {
                _host.View.EditLayer = _before;
            }
            _campPicture.Image?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
