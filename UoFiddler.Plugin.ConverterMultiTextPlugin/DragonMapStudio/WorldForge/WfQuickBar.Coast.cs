// /***************************************************************************
//  *
//  * WorldForge – quick bar: coast regions (mixed coast styles). The region list belongs to the shown CGI map and is stored
//  * next to its MUL files (map<N>.kuesten-bereiche.txt) or, for a map built in memory, in the WorldForge folder.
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
using System.IO;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public partial class WfQuickBar
    {
        private CoastRegionSet _regions;
        private MapData _regionsMap;
        private bool _showRegions = true;
        private WfCoastRegionsForm _regionsForm;

        private static string RegionFile(MapData map) => map.Folder != null
            ? Path.Combine(map.Folder, $"map{map.MapNumber}.kuesten-bereiche.txt")
            : Path.Combine(WfProject.Folder, $"kuesten-bereiche-{map.Width}x{map.Height}.txt");

        /// <summary>The region list of the shown map (loaded once per map; null = no map).</summary>
        private CoastRegionSet Regions()
        {
            MapData map = View.MapShown;
            if (map == null)
            {
                return null;
            }
            if (!ReferenceEquals(map, _regionsMap) || _regions == null)
            {
                _regionsMap = map;
                _regions = CoastRegionSet.Load(RegionFile(map));
                if (_regions != null && _regions.Regions.Count > 0)
                {
                    // the map brings its own default style
                    _coastStyle = _regions.DefaultStyle;
                }
                _regions ??= new CoastRegionSet { DefaultStyle = _coastStyle };
                ShowRegionFrames();
            }
            return _regions;
        }

        private void SaveRegions()
        {
            if (_regions == null || _regionsMap == null)
            {
                return;
            }
            try
            {
                string file = RegionFile(_regionsMap);
                if (_regions.Regions.Count > 0 || File.Exists(file))
                {
                    _regions.Save(file);
                }
            }
            catch (Exception ex)
            {
                Say("Küsten-Bereiche nicht gespeichert: " + ex.Message);
            }
        }

        private void ShowRegionFrames()
        {
            View.RegionOverlay = _showRegions && _regions != null && ReferenceEquals(_regionsMap, View.MapShown) && _regions.Regions.Count > 0
                ? _regions.Regions.Select((r, i) => (r.Area, CoastRegionSet.ColorOf(r.Style), $"{i + 1}: {r.Style}")).ToList()
                : null;
        }

        /// <summary>The default style changed in the style dialog: it is also the default of the regions of this map.</summary>
        private void DefaultStyleChanged()
        {
            CoastRegionSet set = Regions();
            if (set != null && set.DefaultStyle != _coastStyle)
            {
                set.DefaultStyle = _coastStyle;
                SaveRegions();
            }
            _regionsForm?.Fill();
        }

        /// <summary>The marked area: drawn region (bounding box) or the rectangle; null = nothing marked.</summary>
        private Rectangle? Marked()
        {
            MapData map = View.MapShown;
            if (map == null)
            {
                return null;
            }
            Rectangle r = Selection(map, out bool whole);
            return whole ? (Rectangle?)null : r;
        }

        private void CoastRegions()
        {
            if (View.MapShown == null)
            {
                Say("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            Regions();
            if (_regionsForm == null || _regionsForm.IsDisposed)
            {
                _regionsForm = new WfCoastRegionsForm(new WfCoastRegionsForm.Host
                {
                    Regions = Regions,
                    Marked = Marked,
                    Changed = () =>
                    {
                        if (_regions != null)
                        {
                            _coastStyle = _regions.DefaultStyle;
                            SavePlacement();
                        }
                        SaveRegions();
                        ShowRegionFrames();
                    },
                    FramesShown = _showRegions,
                    ShowFrames = on =>
                    {
                        _showRegions = on;
                        ShowRegionFrames();
                        SavePlacement();
                    },
                    JumpTo = r =>
                    {
                        View.CenterOn(r.X + r.Width / 2.0, r.Y + r.Height / 2.0);
                        View.Focus();
                    },
                    Build = area => BuildCoast(area, area == null),
                    Check = CoastCheck,
                    Say = Say
                });
                _regionsForm.Show(this);
            }
            else
            {
                _regionsForm.Fill();
                _regionsForm.Activate();
            }
        }

        /// <summary>
        /// Coast with mixed styles: every region with its style, the rest with the default. One undo step for everything.
        /// 'area' null = the selection (or the whole map); 'wholeMap' = the whole map without asking.
        /// </summary>
        private void BuildCoast(Rectangle? only, bool wholeMap)
        {
            MapData map = View.MapShown;
            CoastRegionSet set = Regions();
            if (map == null || set == null)
            {
                Say("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            Rectangle area = only ?? (wholeMap ? new Rectangle(0, 0, map.Width, map.Height) : Selection(map, out _));
            set.DefaultStyle = _coastStyle;
            Cursor = Cursors.WaitCursor;
            string report;
            HashSet<int> changed;
            map.BeginLand();
            try
            {
                (report, changed) = set.Build(map, area, (statics, land) =>
                {
                    map.ApplyStatics(statics);
                    foreach (LandChange l in land)
                    {
                        map.SetLand(l.Index % map.Width, l.Index / map.Width, l.NewId, l.NewZ);
                    }
                });
            }
            finally
            {
                map.EndLand();
                Cursor = Cursors.Default;
            }
            string message = $"Küste ({set.Regions.Count} Bereich(e) + Standard '{set.DefaultStyle}'): {report}. Strg+Z nimmt alles zurück.";
            View.MapChangedOutside(message);
            View.SetAutoMarks(changed);
            ShowRegionFrames();
            Say(message);
        }
    }
}
