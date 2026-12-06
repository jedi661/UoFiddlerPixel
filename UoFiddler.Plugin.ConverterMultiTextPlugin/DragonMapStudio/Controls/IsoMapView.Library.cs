// /***************************************************************************
//  *
//  * Dragon Map Studio – CGI view: pieces of the Sammelkasten (WorldForge\Sammelkasten, DragonData\Sammelkasten) are placed
//  * with the tool 'Multi setzen': the middle of the piece at the click, heights relative to the ground there, optionally
//  * the land under the piece levelled to that height (one undo step with the statics).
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
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    /// <summary>
    /// An edit layer over the CGI view (e.g. the road network): gets the mouse first (true = handled) and draws over the map.
    /// The graphics of Paint are in view coordinates; 'px' is one screen pixel.
    /// </summary>
    public interface IIsoEditLayer
    {
        bool MouseDown(Point tile, MouseEventArgs e);

        bool MouseMove(Point tile, MouseEventArgs e);

        bool MouseUp(Point tile, MouseEventArgs e);

        void Paint(Graphics g, IsoMapView view, float px);
    }

    public partial class IsoMapView
    {
        private string _pieceName;

        /// <summary>Level the land under a placed Sammelkasten piece to the height at the click.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool PieceLevelGround { get; set; } = true;

        private IIsoEditLayer _editLayer;

        /// <summary>The edit layer that gets the mouse first (null = none).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IIsoEditLayer EditLayer
        {
            get => _editLayer;
            set
            {
                _editLayer = value;
                Invalidate();
            }
        }

        /// <summary>The diamond of a cell in view coordinates (for edit layers).</summary>
        public PointF[] CellPoly(int x, int y) => LandPoly(x, y);

        /// <summary>The middle of a cell in view coordinates.</summary>
        public PointF CellMiddle(int x, int y)
        {
            PointF[] p = LandPoly(x, y);
            return new PointF((p[0].X + p[2].X) / 2, (p[0].Y + p[2].Y) / 2);
        }

        /// <summary>The marked area as polygon in view coordinates.</summary>
        public PointF[] RectPoly(Rectangle r) => AreaPoly(r);

        /// <summary>The piece of the tool 'Multi setzen' (null = the multi.mul number of the tab Multis).</summary>
        public string PieceName => _pieceName;

        /// <summary>Uses a Sammelkasten piece for the tool 'Multi setzen' (parts centred on the click).</summary>
        public void SetPiece(List<MultiPart> parts, string name)
        {
            _multiParts = parts ?? new List<MultiPart>();
            _multiId = -2;
            _pieceName = name;
            Invalidate();
        }

        /// <summary>Puts the parts with their middle at (x, y) like a click with 'Multi setzen' (the piece stays on the tool).</summary>
        public void PlacePieceAt(List<MultiPart> parts, string name, int x, int y)
        {
            if (_map == null)
            {
                return;
            }
            SetPiece(parts, name);
            PlaceMulti(x, y);
        }

        /// <summary>Land changes that level the footprint of the piece (cells with a part at most 2 over the ground) to 'z'.</summary>
        private List<LandChange> PieceGround(int x, int y, int z)
        {
            var land = new List<LandChange>();
            var done = new HashSet<int>();
            sbyte nz = (sbyte)Math.Clamp(z, -128, 127);
            // only cells where a part stands on the ground (a bridge deck over a river leaves the river bed alone)
            foreach (MultiPart m in _multiParts.Where(m => (m.Visible || MultiInvisibleParts) && m.Dz <= 2))
            {
                int cx = x + m.Dx, cy = y + m.Dy;
                if (!_map.InBounds(cx, cy))
                {
                    continue;
                }
                int i = cy * _map.Width + cx;
                if (!done.Add(i) || _map.Z[i] == nz)
                {
                    continue;
                }
                land.Add(new LandChange { Index = i, OldId = _map.Tiles[i], OldZ = _map.Z[i], NewId = _map.Tiles[i], NewZ = nz });
            }
            return land;
        }
    }
}
