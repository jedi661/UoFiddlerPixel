// /***************************************************************************
//  *
//  * Dragon Map Studio – CGI view: even height brushes for the WorldForge quick bar (coasts lowered / raised in layers).
//  *   EvenRaise / EvenLower: every tile in the circle changes by exactly 'EvenStep' – once per stroke, so dragging over the
//  *                          same place does not pile up. Holding the mouse still repeats the step for the whole circle.
//  *   EvenLevel:             every tile in the circle gets the height of the tile where the stroke started.
//  * Plants / decoration move with the land, water statics keep their height. The whole stroke is one undo step.
//  * The old brushes (Raise / Lower / Smooth …) are not touched.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;
using System.ComponentModel;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    public partial class IsoMapView
    {
        /// <summary>Z per stroke of the even brushes.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int EvenStep { get; set; } = 1;

        /// <summary>Plants and decoration go up / down with the land (water statics always stay).</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool EvenMoveStatics { get; set; } = true;

        /// <summary>Holding the mouse still repeats the step (every 0.45 s).</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool EvenRepeat { get; set; } = true;

        private Timer _evenTimer;
        private Point _evenCenter;
        private DateTime _evenLast;

        private static bool IsEvenBrush(IsoTool t) => t == IsoTool.EvenRaise || t == IsoTool.EvenLower || t == IsoTool.EvenLevel;

        private static bool IsWaterItem(ushort id) => (id >= 0x1796 && id <= 0x17B2) || UoArtCache.ItemIsWet(id);

        private void ApplyEvenBrush(Point center, int r)
        {
            int step = Math.Max(1, EvenStep);
            var moved = new List<StaticChange>();
            for (int y = center.Y - r; y <= center.Y + r; y++)
            {
                for (int x = center.X - r; x <= center.X + r; x++)
                {
                    if (!_map.InBounds(x, y) || (r > 0 && (x - center.X) * (x - center.X) + (y - center.Y) * (y - center.Y) > r * r + r))
                    {
                        continue;
                    }
                    int i = y * _map.Width + x;
                    if (!_strokeCells.Add(i))
                    {
                        continue;   // this tile already had its step in this stroke / pass
                    }
                    int z = _map.LandZ(x, y);
                    int nz = Tool == IsoTool.EvenRaise ? z + step : Tool == IsoTool.EvenLower ? z - step : _strokeZ;
                    nz = Math.Clamp(nz, -128, 127);
                    if (nz == z)
                    {
                        continue;
                    }
                    _map.SetLand(x, y, _map.LandId(x, y), nz);
                    if (EvenMoveStatics)
                    {
                        int dz = nz - z;
                        moved.AddRange(_map.StaticsAt(x, y).Where(s => !IsWaterItem(s.Id)).ToList()
                            .Select(s => MapData.Modify(s, a => a.Z = Math.Clamp(a.Z + dz, -128, 127))));
                    }
                }
            }
            if (moved.Count > 0)
            {
                _map.ApplyStatics(moved);
            }
            _evenCenter = center;
            _evenLast = DateTime.Now;
            if (EvenRepeat && Tool != IsoTool.EvenLevel && _evenTimer == null)
            {
                _evenTimer = new Timer { Interval = 150 };
                _evenTimer.Tick += EvenTimer_Tick;
                _evenTimer.Start();
            }
            Refresh(true);
        }

        private void EvenTimer_Tick(object sender, EventArgs e)
        {
            if (!_landStroke || !IsEvenBrush(Tool) || (MouseButtons & MouseButtons.Left) == 0 || _map == null)
            {
                _evenTimer.Stop();
                _evenTimer.Dispose();
                _evenTimer = null;
                return;
            }
            // only while the mouse stands still: a new pass over the whole circle
            if ((DateTime.Now - _evenLast).TotalMilliseconds < 450)
            {
                return;
            }
            _strokeCells.Clear();
            ApplyEvenBrush(_evenCenter, Math.Max(0, LandRadius));
        }
    }
}
