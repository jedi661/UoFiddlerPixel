// /***************************************************************************
//  *
//  * WorldForge – what a coast style looks like and does: a test island built with the style in the real iso view (mouse wheel
//  * = zoom, middle mouse button = move), a cross section through the island (land, sea bed, water height) and a text in plain
//  * words. Shown in the coast style dialog and in the coast regions window, so one sees the difference before building.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfCoastStyleInfo : UserControl
    {
        private readonly Label _title = new Label { Dock = DockStyle.Top, Height = 24, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Padding = new Padding(26, 0, 0, 0) };
        private readonly IsoMapView _view = new IsoMapView { Dock = DockStyle.Fill };
        private readonly Panel _profile = new Panel { Dock = DockStyle.Bottom, Height = 96, BackColor = Color.FromArgb(24, 28, 34) };
        private readonly TextBox _text = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9f) };
        private MapData _built;
        private Color _color = Color.Gray;

        public WfCoastStyleInfo()
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 5 };
            var hint = new Label { Dock = DockStyle.Bottom, Height = 18, Text = "Test-Insel: links Wiese, rechts Sandstrand · Mausrad = Zoom · mittlere Maustaste = verschieben", ForeColor = SystemColors.GrayText, Font = new Font("Segoe UI", 8f) };
            split.Panel1.Controls.Add(_view);
            split.Panel1.Controls.Add(_profile);
            split.Panel1.Controls.Add(hint);
            split.Panel2.Controls.Add(_text);
            Controls.Add(split);
            Controls.Add(_title);
            _title.Paint += (s, e) =>
            {
                using var b = new SolidBrush(_color);
                e.Graphics.FillRectangle(b, 4, 5, 16, 14);
                e.Graphics.DrawRectangle(Pens.Black, 4, 5, 16, 14);
            };
            _profile.Paint += (s, e) => DrawProfile(e.Graphics, _profile.ClientRectangle);
            _profile.Resize += (s, e) => _profile.Invalidate();
            Load += (s, e) =>
            {
                try
                {
                    split.SplitterDistance = Math.Max(120, (int)(split.Height * 0.6));
                }
                catch (Exception)
                {
                    // too small
                }
            };
        }

        /// <summary>Builds the test island with the style and shows it (null = empty).</summary>
        public void ShowStyle(CoastStyle style, string name = null)
        {
            name ??= style?.Name ?? string.Empty;
            _color = CoastRegionSet.ColorOf(name);
            _title.Text = style == null ? "kein Stil" : name + (style.Rows <= 0 ? "  ·  ganzes Meer" : $"  ·  {style.Rows} Reihen") + (style.Line == CoastLine.Low ? "  ·  Low" : "  ·  High");
            _title.Invalidate();
            if (style == null)
            {
                _built = null;
                _view.SetMap(null);
                _text.Text = string.Empty;
                _profile.Invalidate();
                return;
            }
            var (map, report) = CoastPreview.Build(style);
            _built = map;
            _view.SetMap(map);
            // the south-east coast with the bay: in the iso view the shore faces the viewer there
            _view.CenterOn(CoastPreview.Size * 0.62, CoastPreview.Size * 0.62);
            _text.Text = CoastPreview.Explain(style, map).Replace("\n", Environment.NewLine).Replace("\r\r", "\r") + Environment.NewLine + "Bau: " + report;
            _profile.Invalidate();
        }

        /// <summary>Cross section through the middle row of the island: land / sea bed (colour of the tile), water height (blue).</summary>
        private void DrawProfile(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var font = new Font("Segoe UI", 7.5f);
            if (_built == null)
            {
                return;
            }
            int n = _built.Width, y = n / 2 + 4;
            const int zTop = 6, zBottom = -22;
            float colW = (r.Width - 30f) / n;
            float Y(int z) => r.Top + 4 + (zTop - z) * (r.Height - 18f) / (zTop - zBottom);
            for (int x = 0; x < n; x++)
            {
                ushort id = _built.LandId(x, y);
                int z = _built.LandZ(x, y);
                bool mapWater = id >= 0xA8 && id <= 0xAB;
                Color c = mapWater ? Color.FromArgb(40, 90, 170) : UoArtCache.LandColor(id);
                float x0 = r.Left + 26 + x * colW;
                using (var b = new SolidBrush(c))
                {
                    g.FillRectangle(b, x0, Y(z), colW + 0.5f, Y(zBottom) - Y(z));
                }
                var water = _built.StaticsAt(x, y).Where(st => (st.Id >= 0x1796 && st.Id <= 0x17B2) || UoArtCache.ItemIsWet(st.Id)).ToList();
                foreach (StaticItem st in water)
                {
                    using var wb = new SolidBrush(Color.FromArgb(150, 70, 150, 255));
                    g.FillRectangle(wb, x0, Y(st.Z) - 1.5f, colW + 0.5f, 3f);
                }
            }
            using var grid = new Pen(Color.FromArgb(70, 255, 255, 255)) { DashStyle = DashStyle.Dot };
            foreach (int z in new[] { 0, -5, -15 })
            {
                g.DrawLine(grid, r.Left + 24, Y(z), r.Right - 2, Y(z));
                g.DrawString(z.ToString(), font, Brushes.Gainsboro, r.Left + 1, Y(z) - 7);
            }
            g.DrawString("Schnitt durch die Insel (Höhe Z) – Farbe = Land/Meeresboden, blau = Wasser-Statics", font, Brushes.Gainsboro, r.Left + 26, r.Bottom - 14);
        }
    }
}
