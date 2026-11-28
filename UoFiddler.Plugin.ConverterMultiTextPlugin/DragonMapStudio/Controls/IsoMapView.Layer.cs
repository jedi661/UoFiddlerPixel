/***************************************************************************
 *
 *  * Dragon Map Studio – cellar level ("Keller-Ebene"): a flat building level below the map at a fixed height.
 *  *  While it is on, the mouse hits the tiles of THIS level (not the surface), "Static setzen", walls, stairs,
 *  *  multis and motifs are placed on it, everything below the ground is drawn on top, and a grid of the level shows
 *  *  where one builds. The surface textures can be switched off on their own ("Texturen"). Typical: entrance on the
 *  *  map (Höhleneingang / NoDraw 0002 = walkable), then the cave itself on the level below.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    /// <summary>Copy with distance for "Static setzen" / "Wand": none, west – east (x), north – south (y).</summary>
    public enum PlaceCopyAxis
    {
        Off,
        WestEast,
        NorthSouth
    }

    public partial class IsoMapView
    {
        /// <summary>"Kopie mit Abstand": every placed static / wall is set again this many fields away.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PlaceCopyAxis CopyAxis { get; set; }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CopyDistance { get; set; } = 4;

        /// <summary>Copies on both sides (− and +), e.g. the two walls of a passage around the clicked middle.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CopyBothSides { get; set; }

        /// <summary>A staircase on the cellar level ended on this height (the studio offers it as a new level).</summary>
        public event Action<int> StairLevelReached;

        /// <summary>The added statics again at the copy distance (west – east or north – south, one or both sides).</summary>
        private List<StaticChange> WithCopies(List<StaticChange> changes)
        {
            if (CopyAxis == PlaceCopyAxis.Off || CopyDistance == 0 || changes == null)
            {
                return changes;
            }
            int dx = CopyAxis == PlaceCopyAxis.WestEast ? CopyDistance : 0, dy = CopyAxis == PlaceCopyAxis.NorthSouth ? CopyDistance : 0;
            int[] sides = CopyBothSides ? new[] { -1, 1 } : new[] { 1 };
            var result = new List<StaticChange>(changes);
            foreach (StaticChange c in changes.Where(c => c.Before == null && c.After != null))
            {
                foreach (int s in sides)
                {
                    int x = c.After.X + s * dx, y = c.After.Y + s * dy;
                    if (_map.InBounds(x, y))
                    {
                        result.Add(MapData.Add(new StaticItem { Id = c.After.Id, Hue = c.After.Hue, X = x, Y = y, Z = c.After.Z }));
                    }
                }
            }
            return result;
        }

        /// <summary>After a staircase on the cellar level: the height where it ends (top of the highest / lowest piece).</summary>
        private void NoteStairLevel(List<StaticChange> changes, bool down)
        {
            if (!_layerMode || StairLevelReached == null)
            {
                return;
            }
            var added = changes.Where(c => c.After != null && c.Before == null).Select(c => c.After).ToList();
            if (added.Count == 0)
            {
                return;
            }
            int z = down ? added.Min(s => s.Z) : added.Max(s => s.Z + Math.Max(0, UoArtCache.StackHeight(s.Id)));
            if (z != _layerZ)
            {
                StairLevelReached(Math.Clamp(z, -128, 127));
            }
        }
        private bool _layerMode;
        private int _layerZ = -40;

        /// <summary>Building on the flat cellar level <see cref="LayerZ"/> (mouse, placing, grid).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool LayerMode
        {
            get => _layerMode;
            set
            {
                _layerMode = value;
                Refresh(true);
            }
        }

        /// <summary>Absolute height of the cellar level.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int LayerZ
        {
            get => _layerZ;
            set
            {
                _layerZ = Math.Clamp(value, -128, 127);
                Invalidate();
            }
        }

        /// <summary>Statics below the ground get a purple dotted frame (they are drawn over the land so they can be seen).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool MarkBelow { get; set; } = true;

        /// <summary>
        /// A second view (region window "Andere Ebene") takes over what the main view would place: item, hue, stacking,
        /// Z +, brushes, wall / stair / bridge sets, motif and stair model lookup.
        /// </summary>
        public void CopyToolFrom(IsoMapView other)
        {
            if (other == null || other == this)
            {
                return;
            }
            PlaceId = other.PlaceId;
            PlaceHue = other.PlaceHue;
            StackOnStatics = other.StackOnStatics;
            ZOffset = other.ZOffset;
            BrushSettings = other.BrushSettings;
            WallSet = other.WallSet;
            StairSet = other.StairSet;
            BridgeSet = other.BridgeSet;
            FindMotif = other.FindMotif;
            FindStairModel = other.FindStairModel;
            CaveIsMountain = other.CaveIsMountain;
            CopyAxis = other.CopyAxis;
            CopyDistance = other.CopyDistance;
            CopyBothSides = other.CopyBothSides;
        }

        /// <summary>Grid of the cellar level (thin lines on the level).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool LayerGrid { get; set; } = true;

        /// <summary>Ground for multis / templates: the cellar level while it is on, else the land.</summary>
        private int GroundAt(int x, int y) => _layerMode ? _layerZ : _map.LandZ(x, y);

        /// <summary>Statics below the ground are drawn on top (under-map view or cellar level).</summary>
        private bool ShowBelow => UnderView || _layerMode;

        /// <summary>Height for placing on the cellar level: the level, or on top of the cave statics there (stacking).</summary>
        private int LayerPlaceZ(int x, int y)
        {
            int z = _layerZ;
            if (StackOnStatics && _map.InBounds(x, y))
            {
                int ground = _map.LandZ(x, y);
                foreach (StaticItem s in _map.StaticsAt(x, y).Where(s => s.Z >= _layerZ - 2 && s.Z < ground))
                {
                    z = Math.Max(z, s.Z + Math.Max(0, UoArtCache.StackHeight(s.Id)));
                }
            }
            return Math.Clamp(z + ZOffset, -128, 127);
        }

        /// <summary>Scene point of the corner (x, y) on the cellar level.</summary>
        private PointF LayerCorner(int x, int y)
        {
            PointF t = TileTop(x, y);
            return new PointF(t.X, t.Y - _layerZ * ZStep);
        }

        /// <summary>The grid of the level and the tile under the mouse on it.</summary>
        private void DrawLayerPlane(Graphics g)
        {
            if (!_layerMode || _map == null || _topDown)
            {
                return;
            }
            if (LayerGrid)
            {
                RectangleF v = ViewRect;
                int x0 = Math.Max(0, (int)v.Left - 4), x1 = Math.Min(_map.Width, (int)v.Right + 4);
                int y0 = Math.Max(0, (int)v.Top - 4), y1 = Math.Min(_map.Height, (int)v.Bottom + 4);
                if ((x1 - x0) + (y1 - y0) < 700)
                {
                    using var pen = new Pen(Color.FromArgb(80, 34, 211, 238), 1f);
                    for (int x = x0; x <= x1; x++)
                    {
                        g.DrawLine(pen, LayerCorner(x, y0), LayerCorner(x, y1));
                    }
                    for (int y = y0; y <= y1; y++)
                    {
                        g.DrawLine(pen, LayerCorner(x0, y), LayerCorner(x1, y));
                    }
                }
            }
            if (_map.InBounds(_hover.X, _hover.Y))
            {
                PointF[] poly = { LayerCorner(_hover.X, _hover.Y), LayerCorner(_hover.X + 1, _hover.Y), LayerCorner(_hover.X + 1, _hover.Y + 1), LayerCorner(_hover.X, _hover.Y + 1) };
                using var fill = new SolidBrush(Color.FromArgb(70, 34, 211, 238));
                using var edge = new Pen(Color.FromArgb(230, 34, 211, 238), 2f);
                g.FillPolygon(fill, poly);
                g.DrawPolygon(edge, poly);
                using var font = new Font("Segoe UI", 8f, FontStyle.Bold);
                using var text = new SolidBrush(Color.FromArgb(34, 211, 238));
                g.DrawString(L.T("Keller-Ebene") + $" z {_layerZ}" + (LayerPlaceZ(_hover.X, _hover.Y) != _layerZ ? $" → {LayerPlaceZ(_hover.X, _hover.Y)}" : string.Empty), font, text, poly[1].X + 4, poly[1].Y - 6);
            }
        }
    }
}
