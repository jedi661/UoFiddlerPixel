// /***************************************************************************
//  *
//  * Dragon Map Studio – CGI view: small public helpers for the WorldForge quick bar (changes as one undo step).
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    public partial class IsoMapView
    {
        /// <summary>The map shown (null = none).</summary>
        public MapData MapShown => _map;

        /// <summary>Applies static / land changes as one undo step and redraws.</summary>
        public void ApplyChanges(List<StaticChange> statics, List<LandChange> land, string message)
        {
            if (_map == null || ((statics == null || statics.Count == 0) && (land == null || land.Count == 0)))
            {
                Message?.Invoke(this, message + " – nichts zu ändern.");
                return;
            }
            _selection.Clear();
            _map.Apply(statics ?? new List<StaticChange>(), land ?? new List<LandChange>());
            Refresh(true);
            MapChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Message?.Invoke(this, message);
        }

        /// <summary>The map was changed from outside (e.g. a stroke BeginLand … EndLand of a builder): redraw and tell everyone.</summary>
        public void MapChangedOutside(string message)
        {
            if (_map == null)
            {
                return;
            }
            _selection.Clear();
            Refresh(true);
            MapChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Message?.Invoke(this, message);
        }

        /// <summary>Raises / lowers only the land of the marked area (statics stay).</summary>
        public void RaiseAreaLandOnly(int dz)
        {
            if (_map == null || _area.IsEmpty)
            {
                Message?.Invoke(this, "Erst einen Bereich markieren (Werkzeug 'Bereich').");
                return;
            }
            var land = new List<LandChange>();
            for (int y = _area.Top; y < _area.Bottom; y++)
            {
                for (int x = _area.Left; x < _area.Right; x++)
                {
                    int i = y * _map.Width + x;
                    land.Add(new LandChange { Index = i, OldId = _map.Tiles[i], OldZ = _map.Z[i], NewId = _map.Tiles[i], NewZ = (sbyte)Math.Clamp(_map.Z[i] + dz, -128, 127) });
                }
            }
            ApplyChanges(null, land, $"Land im Bereich um {dz:+0;-0} (Statics bleiben).");
        }

        /// <summary>Selects all statics of the marked area with the ids of the current selection (e.g. all water statics of a coast).</summary>
        public int SelectSameInArea()
        {
            if (_map == null || _area.IsEmpty || _selection.Count == 0)
            {
                Message?.Invoke(this, "Erst ein Static wählen und einen Bereich markieren.");
                return 0;
            }
            var ids = new HashSet<ushort>(_selection.Select(s => s.Id));
            _selection.Clear();
            for (int y = _area.Top; y < _area.Bottom; y++)
            {
                for (int x = _area.Left; x < _area.Right; x++)
                {
                    foreach (StaticItem s in _map.StaticsAt(x, y))
                    {
                        if (ids.Contains(s.Id))
                        {
                            _selection.Add(s);
                        }
                    }
                }
            }
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Message?.Invoke(this, $"{_selection.Count} gleiche Statics im Bereich gewählt.");
            return _selection.Count;
        }

        /// <summary>The statics selected now.</summary>
        public IReadOnlyCollection<StaticItem> SelectedStatics => _selection;

        /// <summary>Gives every selected static another id (e.g. its see-through copy) as one undo step; the selection stays.</summary>
        public int ReplaceSelectionIds(Func<ushort, int> newId, string message)
        {
            if (_map == null || _selection.Count == 0)
            {
                Message?.Invoke(this, "Erst Statics wählen (Werkzeug 'Auswählen').");
                return 0;
            }
            var keep = _selection.ToList();
            var changes = new List<StaticChange>();
            foreach (StaticItem s in keep)
            {
                int id = newId(s.Id);
                if (id >= 0 && id != s.Id)
                {
                    changes.Add(MapData.Modify(s, a => a.Id = (ushort)id));
                }
            }
            if (changes.Count == 0)
            {
                Message?.Invoke(this, message + " – nichts zu ändern.");
                return 0;
            }
            _map.Apply(changes, null);
            _selection.Clear();
            foreach (StaticItem s in keep)
            {
                _selection.Add(s);
            }
            Refresh(true);
            MapChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Message?.Invoke(this, $"{message}: {changes.Count} Statics.");
            return changes.Count;
        }

        // ------------------------------------------------------------------ marks of the automation (what was changed where)

        private readonly HashSet<int> _autoMarks = new HashSet<int>();
        private Rectangle _autoScan = Rectangle.Empty;
        private Timer _autoTimer;

        /// <summary>True while a pattern runs through the map step by step.</summary>
        public bool AutoRunning => _autoTimer != null;

        public int AutoMarkCount => _autoMarks.Count;

        public void SetAutoMarks(IEnumerable<int> tiles)
        {
            _autoMarks.Clear();
            if (tiles != null)
            {
                _autoMarks.UnionWith(tiles);
            }
            Invalidate();
        }

        public void ClearAutoMarks() => SetAutoMarks(null);

        private void DrawAutoMarks(Graphics g)
        {
            if (_map == null || (_autoMarks.Count == 0 && _autoScan.IsEmpty))
            {
                return;
            }
            if (_autoMarks.Count > 0)
            {
                using var pen = new Pen(Color.FromArgb(230, 255, 0, 200), 2);
                double reach = (Width + Height) / (Half * _zoom);
                foreach (int i in _autoMarks)
                {
                    int x = i % _map.Width, y = i / _map.Width;
                    if (Math.Abs(x - _camX) + Math.Abs(y - _camY) < reach)
                    {
                        g.DrawPolygon(pen, LandPoly(x, y));
                    }
                }
            }
            if (!_autoScan.IsEmpty)
            {
                using var scan = new Pen(Color.Orange, 3) { DashStyle = DashStyle.Dash };
                g.DrawPolygon(scan, AreaPoly(_autoScan));
            }
        }

        // ------------------------------------------------------------------ coast regions (mixed coast styles)

        private List<(Rectangle area, Color color, string label)> _regionOverlay;

        /// <summary>Areas with their own coast style, drawn as coloured frames with the style name (null = none).</summary>
        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public List<(Rectangle area, Color color, string label)> RegionOverlay
        {
            get => _regionOverlay;
            set
            {
                _regionOverlay = value;
                Invalidate();
            }
        }

        private void DrawRegionOverlay(Graphics g)
        {
            if (_map == null || _regionOverlay == null || _regionOverlay.Count == 0)
            {
                return;
            }
            float px = (float)(1 / Math.Max(0.01, _zoom));
            using var font = new Font("Segoe UI", 9f * px, FontStyle.Bold, GraphicsUnit.Pixel);
            using var back = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
            foreach (var (area, color, label) in _regionOverlay)
            {
                Rectangle r = Rectangle.Intersect(area, new Rectangle(0, 0, _map.Width, _map.Height));
                if (r.IsEmpty)
                {
                    continue;
                }
                PointF[] poly = AreaPoly(r);
                using (var fill = new SolidBrush(Color.FromArgb(38, color)))
                {
                    g.FillPolygon(fill, poly);
                }
                using (var pen = new Pen(color, 2.5f * px))
                {
                    g.DrawPolygon(pen, poly);
                }
                if (!string.IsNullOrEmpty(label))
                {
                    SizeF size = g.MeasureString(label, font);
                    PointF top = poly[0];
                    var box = new RectangleF(top.X - size.Width / 2, top.Y - size.Height - 3 * px, size.Width, size.Height);
                    g.FillRectangle(back, box);
                    using var text = new SolidBrush(color);
                    g.DrawString(label, font, text, box.Location);
                }
            }
        }

        private static int RowOf(StaticChange c) => (c.Before ?? c.After).Y;

        /// <summary>
        /// Applies the changes row band by row band so one can watch the pattern working through the area (orange band, changed
        /// tiles magenta). Everything together is one undo step. 'follow' moves the camera with the band.
        /// </summary>
        public void ApplyStepwise(List<StaticChange> statics, List<LandChange> land, Rectangle area, bool follow, string message, Action done = null)
        {
            if (_map == null || AutoRunning)
            {
                return;
            }
            statics ??= new List<StaticChange>();
            land ??= new List<LandChange>();
            if (statics.Count == 0 && land.Count == 0)
            {
                Message?.Invoke(this, message + " – nichts zu ändern.");
                done?.Invoke();
                return;
            }
            area = Rectangle.Intersect(area, new Rectangle(0, 0, _map.Width, _map.Height));
            int W = _map.Width;
            var staticRows = statics.GroupBy(RowOf).ToDictionary(g => g.Key, g => g.ToList());
            var landRows = land.GroupBy(l => l.Index / W).ToDictionary(g => g.Key, g => g.ToList());
            int band = Math.Max(1, area.Height / 40);
            int row = area.Top;
            _selection.Clear();
            _autoMarks.Clear();
            _map.BeginLand();
            Enabled = false;
            _autoTimer = new Timer { Interval = 35 };
            _autoTimer.Tick += (s, e) =>
            {
                int end = Math.Min(area.Bottom, row + band);
                Point? first = null;
                for (int y = row; y < end; y++)
                {
                    if (staticRows.TryGetValue(y, out var sc))
                    {
                        _map.ApplyStatics(sc);
                        foreach (StaticChange c in sc)
                        {
                            StaticItem it = c.Before ?? c.After;
                            _autoMarks.Add(it.Y * W + it.X);
                            first ??= new Point(it.X, it.Y);
                        }
                    }
                    if (landRows.TryGetValue(y, out var lc))
                    {
                        foreach (LandChange l in lc)
                        {
                            _map.SetLand(l.Index % W, l.Index / W, l.NewId, l.NewZ);
                            _autoMarks.Add(l.Index);
                            first ??= new Point(l.Index % W, l.Index / W);
                        }
                    }
                }
                _autoScan = new Rectangle(area.X, row, area.Width, end - row);
                row = end;
                if (follow && first.HasValue)
                {
                    CenterOn(first.Value.X, first.Value.Y);
                }
                Refresh(true);
                if (row < area.Bottom)
                {
                    return;
                }
                _autoTimer.Stop();
                _autoTimer.Dispose();
                _autoTimer = null;
                _autoScan = Rectangle.Empty;
                _map.EndLand();
                Enabled = true;
                Refresh(true);
                MapChanged?.Invoke(this, EventArgs.Empty);
                SelectionChanged?.Invoke(this, EventArgs.Empty);
                Message?.Invoke(this, message);
                done?.Invoke();
            };
            _autoTimer.Start();
        }
    }
}
