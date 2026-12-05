// /***************************************************************************
//  *
//  * WorldForge – preview: picture of the world, outlines of the elements, drag to move / resize, zoom and pan.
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
using System.Windows.Forms;
using System.ComponentModel;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfPreviewControl : Control
    {
        private Bitmap _image;
        private int _mapW = 2304, _mapH = 1600;
        private float _zoom = 1;   // screen pixels per map tile
        private PointF _origin;    // map tile at the top left of the control
        private bool _fitted;
        private Point _dragStart;
        private bool _panning;
        private WfFeature _dragFeature;
        private bool _dragResize;
        private bool _dragEnd;
        private Point _featureStart, _featureEnd;
        private Size _radiusStart;
        private bool _dragged;
        private bool _selecting;
        private Point _selStart;

        /// <summary>Marked rectangle in map tiles (Strg + drag), empty = none.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Rectangle Selection { get; set; }

        /// <summary>Coast regions (mixed coast styles): coloured frames with the style name, null = none.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public List<(Rectangle area, Color color, string label)> RegionOverlay { get; set; }

        /// <summary>The marked rectangle changed (Strg + drag finished).</summary>
        public event EventHandler SelectionRectChanged;

        public WfPreviewControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(24, 24, 28);
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public List<WfFeature> Features { get; set; } = new List<WfFeature>();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public WfFeature Selected { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ShowFeatures { get; set; } = true;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ShowGrid { get; set; }

        /// <summary>A feature was selected by a click (null = none).</summary>
        public event EventHandler SelectionChanged;

        /// <summary>A feature was moved or resized with the mouse.</summary>
        public event EventHandler FeatureEdited;

        /// <summary>Map position under the mouse (for the status bar).</summary>
        public event Action<Point> MapPositionChanged;

        /// <summary>Right click on the map (context menu "add here").</summary>
        public event Action<Point, Point> MapContextRequested;

        /// <summary>Place mode: every left click calls this with the map position (right click / Esc ends it).</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action<Point> Placing { get; set; }

        /// <summary>The place mode was ended (right click / Esc).</summary>
        public event EventHandler PlacingEnded;

        public void EndPlacing()
        {
            if (Placing != null)
            {
                Placing = null;
                Cursor = Cursors.Default;
                PlacingEnded?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetMapSize(int w, int h)
        {
            if (w != _mapW || h != _mapH)
            {
                _mapW = Math.Max(8, w);
                _mapH = Math.Max(8, h);
                _fitted = false;
            }
            Invalidate();
        }

        /// <summary>The picture (any size; it is stretched to the map size).</summary>
        public void SetImage(Bitmap bmp)
        {
            Bitmap old = _image;
            _image = bmp;
            old?.Dispose();
            Invalidate();
        }

        /// <summary>The visible part of the map in tiles.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public RectangleF VisibleMapRect => _zoom <= 0 ? RectangleF.Empty : new RectangleF(_origin.X, _origin.Y, (float)(Width / _zoom), (float)(Height / _zoom));

        public void FitToView()
        {
            if (Width < 10 || Height < 10)
            {
                return;
            }
            _zoom = Math.Min((Width - 10f) / _mapW, (Height - 10f) / _mapH);
            _origin = new PointF(-(Width / _zoom - _mapW) / 2, -(Height / _zoom - _mapH) / 2);
            _fitted = true;
            Invalidate();
        }

        private PointF ToScreen(double x, double y) => new PointF((float)((x - _origin.X) * _zoom), (float)((y - _origin.Y) * _zoom));

        private PointF ToMap(Point p) => new PointF(p.X / _zoom + _origin.X, p.Y / _zoom + _origin.Y);

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!_fitted)
            {
                FitToView();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (!_fitted)
            {
                FitToView();
            }
            PointF a = ToScreen(0, 0), b = ToScreen(_mapW, _mapH);
            var rect = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            if (_image != null)
            {
                g.InterpolationMode = _zoom * _mapW / _image.Width > 1.5f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_image, rect);
            }
            else
            {
                using (var br = new SolidBrush(Color.FromArgb(22, 52, 92)))
                {
                    g.FillRectangle(br, rect);
                }
            }
            g.DrawRectangle(Pens.Gray, rect.X, rect.Y, rect.Width, rect.Height);
            if (ShowGrid)
            {
                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255)))
                {
                    for (int x = 512; x < _mapW; x += 512)
                    {
                        PointF p = ToScreen(x, 0);
                        g.DrawLine(pen, p.X, rect.Top, p.X, rect.Bottom);
                    }
                    for (int y = 512; y < _mapH; y += 512)
                    {
                        PointF p = ToScreen(0, y);
                        g.DrawLine(pen, rect.Left, p.Y, rect.Right, p.Y);
                    }
                }
            }
            if (RegionOverlay != null)
            {
                foreach (var (area, color, label) in RegionOverlay)
                {
                    PointF r0 = ToScreen(area.Left, area.Top), r1 = ToScreen(area.Right, area.Bottom);
                    using (var fill = new SolidBrush(Color.FromArgb(35, color)))
                    using (var pen = new Pen(color, 2f))
                    using (var back = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
                    using (var text = new SolidBrush(color))
                    {
                        g.FillRectangle(fill, r0.X, r0.Y, r1.X - r0.X, r1.Y - r0.Y);
                        g.DrawRectangle(pen, r0.X, r0.Y, r1.X - r0.X, r1.Y - r0.Y);
                        SizeF size = g.MeasureString(label, Font);
                        g.FillRectangle(back, r0.X + 2, r0.Y + 2, size.Width, size.Height);
                        g.DrawString(label, Font, text, r0.X + 2, r0.Y + 2);
                    }
                }
            }
            if (!Selection.IsEmpty)
            {
                PointF s0 = ToScreen(Selection.Left, Selection.Top), s1 = ToScreen(Selection.Right, Selection.Bottom);
                using (var fill = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                using (var pen = new Pen(Color.White, 1.5f) { DashStyle = DashStyle.Dash })
                {
                    g.FillRectangle(fill, s0.X, s0.Y, s1.X - s0.X, s1.Y - s0.Y);
                    g.DrawRectangle(pen, s0.X, s0.Y, s1.X - s0.X, s1.Y - s0.Y);
                    g.DrawString($"{Selection.Width}×{Selection.Height}", Font, Brushes.White, s0.X + 3, s0.Y + 3);
                }
            }
            if (ShowFeatures)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var font = new Font("Segoe UI", 8.5f))
                {
                    foreach (WfFeature f in Features)
                    {
                        DrawFeature(g, f, font, f == Selected);
                    }
                }
            }
        }

        private void DrawFeature(Graphics g, WfFeature f, Font font, bool selected)
        {
            Color c = !f.Enabled ? Color.Gray : f.Kind switch
            {
                WfFeatureKind.Town => Color.Orange,
                WfFeatureKind.MountainRange => Color.WhiteSmoke,
                WfFeatureKind.Lake => Color.DeepSkyBlue,
                WfFeatureKind.DungeonArea => Color.MediumPurple,
                WfFeatureKind.Region => Color.Cyan,
                WfFeatureKind.Template => Color.LightGreen,
                WfFeatureKind.Multi => Color.Orange,
                WfFeatureKind.Volcano => Color.OrangeRed,
                _ => Color.Yellow
            };
            using (var pen = new Pen(Color.FromArgb(selected ? 255 : 150, c), selected ? 2.2f : 1.2f))
            {
                if (!selected)
                {
                    pen.DashStyle = DashStyle.Dash;
                }
                PointF ctr = ToScreen(f.X, f.Y);
                if (f.Kind == WfFeatureKind.MountainRange)
                {
                    PointF e = ToScreen(f.X2, f.Y2);
                    using (var wide = new Pen(Color.FromArgb(60, c), Math.Max(2, f.RadiusX * 2 * _zoom)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(wide, ctr, e);
                    }
                    g.DrawLine(pen, ctr, e);
                    DrawHandle(g, e, c);
                }
                else if (f.Kind == WfFeatureKind.DungeonArea || f.Kind == WfFeatureKind.Region || f.Kind == WfFeatureKind.Template || f.Kind == WfFeatureKind.Multi)
                {
                    PointF p0 = ToScreen(f.X - f.RadiusX, f.Y - f.RadiusY);
                    g.DrawRectangle(pen, p0.X, p0.Y, f.RadiusX * 2 * _zoom, f.RadiusY * 2 * _zoom);
                }
                else if (f.Kind == WfFeatureKind.Town)
                {
                    float r = Math.Max(3, Math.Clamp(f.RadiusX, 12, 250) * _zoom);
                    g.DrawRectangle(pen, ctr.X - r, ctr.Y - r, r * 2, r * 2);
                }
                else
                {
                    GraphicsState st = g.Save();
                    g.TranslateTransform(ctr.X, ctr.Y);
                    g.RotateTransform((float)f.Rotation);
                    float rx = f.RadiusX * _zoom, ry = f.RadiusY * _zoom;
                    g.DrawEllipse(pen, -rx, -ry, rx * 2, ry * 2);
                    if (f.Kind == WfFeatureKind.Ring)
                    {
                        float k = (float)(1 - Math.Clamp(f.RingWidth, 0.1, 0.9));
                        g.DrawEllipse(pen, -rx * k, -ry * k, rx * 2 * k, ry * 2 * k);
                    }
                    g.Restore(st);
                }
                DrawHandle(g, ctr, c);
                if (selected && f.Kind != WfFeatureKind.MountainRange)
                {
                    PointF h = ResizeHandle(f);
                    g.FillRectangle(Brushes.White, h.X - 4, h.Y - 4, 8, 8);
                    g.DrawRectangle(Pens.Black, h.X - 4, h.Y - 4, 8, 8);
                }
                string text = f.Name;
                SizeF sz = g.MeasureString(text, font);
                using (var bg = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                {
                    g.FillRectangle(bg, ctr.X - sz.Width / 2, ctr.Y + 6, sz.Width, sz.Height);
                }
                using (var tb = new SolidBrush(c))
                {
                    g.DrawString(text, font, tb, ctr.X - sz.Width / 2, ctr.Y + 6);
                }
            }
        }

        private static void DrawHandle(Graphics g, PointF p, Color c)
        {
            using (var b = new SolidBrush(c))
            {
                g.FillEllipse(b, p.X - 4, p.Y - 4, 8, 8);
            }
            g.DrawEllipse(Pens.Black, p.X - 4, p.Y - 4, 8, 8);
        }

        private PointF ResizeHandle(WfFeature f) => ToScreen(f.X + (f.Kind == WfFeatureKind.Town ? Math.Clamp(f.RadiusX, 12, 250) : f.RadiusX),
            f.Y + (f.Kind == WfFeatureKind.Town ? Math.Clamp(f.RadiusX, 12, 250) : f.RadiusY));

        private static bool Near(PointF a, Point b, float d = 8) => Math.Abs(a.X - b.X) <= d && Math.Abs(a.Y - b.Y) <= d;

        /// <summary>Element at a screen point (for the context menu).</summary>
        public WfFeature FeatureAt(Point screen) => ShowFeatures ? HitTest(screen, out _, out _) : null;

        private WfFeature HitTest(Point p, out bool resize, out bool end)
        {
            resize = end = false;
            if (Selected != null && Features.Contains(Selected))
            {
                if (Selected.Kind == WfFeatureKind.MountainRange && Near(ToScreen(Selected.X2, Selected.Y2), p))
                {
                    end = true;
                    return Selected;
                }
                if (Selected.Kind != WfFeatureKind.MountainRange && Near(ResizeHandle(Selected), p))
                {
                    resize = true;
                    return Selected;
                }
            }
            // centres first (small elements on top of big ones), then the areas
            for (int k = Features.Count - 1; k >= 0; k--)
            {
                WfFeature f = Features[k];
                if (Near(ToScreen(f.X, f.Y), p))
                {
                    return f;
                }
                if (f.Kind == WfFeatureKind.MountainRange && Near(ToScreen(f.X2, f.Y2), p))
                {
                    end = true;
                    return f;
                }
            }
            PointF m = ToMap(p);
            WfFeature best = null;
            double bestArea = double.MaxValue;
            foreach (WfFeature f in Features)
            {
                if (f.Kind == WfFeatureKind.MountainRange)
                {
                    continue;
                }
                double dx = m.X - f.X, dy = m.Y - f.Y;
                double rx = f.Kind == WfFeatureKind.Town ? Math.Clamp(f.RadiusX, 12, 250) : f.RadiusX, ry = f.Kind == WfFeatureKind.Town ? rx : f.RadiusY;
                bool inside = f.Kind == WfFeatureKind.DungeonArea || f.Kind == WfFeatureKind.Town || f.Kind == WfFeatureKind.Region || f.Kind == WfFeatureKind.Template || f.Kind == WfFeatureKind.Multi
                    ? Math.Abs(dx) <= rx && Math.Abs(dy) <= ry
                    : dx * dx / Math.Max(1, rx * rx) + dy * dy / Math.Max(1, ry * ry) <= 1;
                if (inside && rx * ry < bestArea)
                {
                    bestArea = rx * ry;
                    best = f;
                }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            _dragStart = e.Location;
            _dragged = false;
            if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && ModifierKeys.HasFlag(Keys.Space)))
            {
                _panning = true;
                return;
            }
            if (Placing != null)
            {
                if (e.Button == MouseButtons.Right)
                {
                    EndPlacing();
                    return;
                }
                if (e.Button == MouseButtons.Left)
                {
                    PointF mp = ToMap(e.Location);
                    Placing((new Point((int)mp.X, (int)mp.Y)));
                    Invalidate();
                    return;
                }
            }
            if (e.Button == MouseButtons.Right)
            {
                _panning = true;
                return;
            }
            if (e.Button == MouseButtons.Left && ModifierKeys.HasFlag(Keys.Control))
            {
                _selecting = true;
                PointF m0 = ToMap(e.Location);
                _selStart = new Point((int)m0.X, (int)m0.Y);
                Selection = Rectangle.Empty;
                Invalidate();
                return;
            }
            if (e.Button != MouseButtons.Left || !ShowFeatures)
            {
                return;
            }
            WfFeature f = HitTest(e.Location, out bool resize, out bool end);
            if (f != Selected)
            {
                Selected = f;
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
            _dragFeature = f;
            _dragResize = resize;
            _dragEnd = end;
            if (f != null)
            {
                _featureStart = new Point(f.X, f.Y);
                _featureEnd = new Point(f.X2, f.Y2);
                _radiusStart = new Size(f.RadiusX, f.RadiusY);
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF m = ToMap(e.Location);
            MapPositionChanged?.Invoke(new Point((int)m.X, (int)m.Y));
            if (Math.Abs(e.X - _dragStart.X) + Math.Abs(e.Y - _dragStart.Y) > 3)
            {
                _dragged = true;
            }
            if (_selecting && e.Button == MouseButtons.Left)
            {
                int x0 = Math.Clamp(Math.Min(_selStart.X, (int)m.X), 0, _mapW), y0 = Math.Clamp(Math.Min(_selStart.Y, (int)m.Y), 0, _mapH);
                int x1 = Math.Clamp(Math.Max(_selStart.X, (int)m.X), 0, _mapW), y1 = Math.Clamp(Math.Max(_selStart.Y, (int)m.Y), 0, _mapH);
                Selection = Rectangle.FromLTRB(x0, y0, x1, y1);
                Invalidate();
                return;
            }
            if (_panning && e.Button != MouseButtons.None)
            {
                _origin = new PointF(_origin.X - (e.X - _dragStart.X) / _zoom, _origin.Y - (e.Y - _dragStart.Y) / _zoom);
                _dragStart = e.Location;
                Invalidate();
                return;
            }
            if (_dragFeature == null || e.Button != MouseButtons.Left || !_dragged)
            {
                return;
            }
            PointF s = ToMap(_dragStart);
            int dx = (int)Math.Round(m.X - s.X), dy = (int)Math.Round(m.Y - s.Y);
            WfFeature f = _dragFeature;
            if (_dragResize)
            {
                if (f.Kind == WfFeatureKind.Town)
                {
                    f.RadiusX = Math.Max(12, _radiusStart.Width + Math.Max(dx, dy));
                }
                else
                {
                    f.RadiusX = Math.Max(4, _radiusStart.Width + dx);
                    f.RadiusY = Math.Max(4, _radiusStart.Height + dy);
                }
            }
            else if (_dragEnd)
            {
                f.X2 = _featureEnd.X + dx;
                f.Y2 = _featureEnd.Y + dy;
            }
            else
            {
                f.X = _featureStart.X + dx;
                f.Y = _featureStart.Y + dy;
                if (f.Kind == WfFeatureKind.MountainRange)
                {
                    f.X2 = _featureEnd.X + dx;
                    f.Y2 = _featureEnd.Y + dy;
                }
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_selecting)
            {
                _selecting = false;
                if (Selection.Width < 4 || Selection.Height < 4)
                {
                    Selection = Rectangle.Empty;
                }
                SelectionRectChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
                return;
            }
            if (e.Button == MouseButtons.Right && !_dragged)
            {
                PointF m = ToMap(e.Location);
                MapContextRequested?.Invoke(new Point((int)m.X, (int)m.Y), e.Location);
            }
            if (_dragFeature != null && _dragged)
            {
                FeatureEdited?.Invoke(this, EventArgs.Empty);
            }
            _panning = false;
            _dragFeature = null;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            PointF before = ToMap(e.Location);
            _zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.25f : 0.8f), 0.02f, 16f);
            _origin = new PointF(before.X - e.X / _zoom, before.Y - e.Y / _zoom);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _image?.Dispose();
                _image = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && Placing != null)
            {
                EndPlacing();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }
}
