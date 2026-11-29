// /***************************************************************************
//  *
//  * WorldForge – error markers as text: everything about the tiles around a marked spot (built land id / z, statics,
//  * colour / group / colour height, height layer, statics layer, planned coast, WorldForge world) in one file to send.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public static class WfInspect
    {
        /// <summary>Planned coastline of a taken-over map: key y*w+x → (z, static id).</summary>
        public static Dictionary<(int x, int y), (int z, int id)> LoadPlan(string planFile)
        {
            var plan = new Dictionary<(int, int), (int, int)>();
            if (string.IsNullOrEmpty(planFile) || !File.Exists(planFile))
            {
                return plan;
            }
            foreach (string line in File.ReadLines(planFile))
            {
                string[] a = line.Split(' ');
                if (a.Length >= 4 && int.TryParse(a[0], out int x) && int.TryParse(a[1], out int y) && int.TryParse(a[2], out int z) && int.TryParse(a[3], out int id))
                {
                    plan[(x, y)] = (z, id);
                }
            }
            return plan;
        }

        /// <summary>
        /// Text about the area around (cx, cy). Any source may be null. Coordinates are those of the built map;
        /// <paramref name="offset"/> is added for the colour map / layers / plan / world (CGI cut-out of a bigger map).
        /// </summary>
        public static string Describe(string note, int cx, int cy, int radius, MapData built, IndexedMap colours, DragonRuleSet rules,
            StaticsLayer layer, Dictionary<(int x, int y), (int z, int id)> plan, WfWorld world, BuildOptions options, string source,
            (int dx, int dy) offset = default)
        {
            var sb = new StringBuilder();
            sb.AppendLine("==================================================================");
            sb.AppendLine($"Marker {DateTime.Now:yyyy-MM-dd HH:mm:ss}   Stelle {cx + offset.dx},{cy + offset.dy}   Quelle: {source}");
            if (!string.IsNullOrWhiteSpace(note))
            {
                sb.AppendLine("Notiz: " + note.Trim());
            }
            if (options != null)
            {
                sb.AppendLine($"Compiler: Küsten-Stil={options.CoastStyleName} CoastProfile={options.CoastProfile} CoastWaterStatics={options.CoastWaterStatics} SmoothCoast={options.SmoothCoast} " +
                              $"SkipStatic='{options.SkipStaticTransitionGroups}' SkipMap='{options.SkipMapTransitionGroups}' HeightsAfter={options.ExtraHeightsAfterTransitions} " +
                              $"MapTransitions={options.ApplyMapTransitions} StaticTransitions={options.ApplyStaticTransitions} Uneven={options.ApplyUneven} Items={options.ApplyItems}");
            }
            int x0 = cx - radius, x1 = cx + radius, y0 = cy - radius, y1 = cy + radius;

            string Grid(string title, Func<int, int, string> cell, int width)
            {
                var g = new StringBuilder();
                g.AppendLine(title + $"   (Spalten x {x0 + offset.dx}…{x1 + offset.dx}, Zeilen y {y0 + offset.dy}…{y1 + offset.dy}; [ ] = Marker)");
                g.Append("      ");
                for (int x = x0; x <= x1; x++)
                {
                    g.Append(((x + offset.dx) % 1000).ToString().PadLeft(width + 1));
                }
                g.AppendLine();
                for (int y = y0; y <= y1; y++)
                {
                    g.Append(((y + offset.dy) % 10000).ToString().PadLeft(5)).Append(' ');
                    for (int x = x0; x <= x1; x++)
                    {
                        string c = cell(x, y) ?? "-";
                        if (x == cx && y == cy)
                        {
                            c = "[" + c + "]";
                            g.Append(c.PadLeft(width + 1));
                        }
                        else
                        {
                            g.Append(c.PadLeft(width + 1));
                        }
                    }
                    g.AppendLine();
                }
                return g.ToString();
            }

            if (built != null)
            {
                sb.Append(Grid("Gebaut: Land-ID", (x, y) => built.InBounds(x, y) ? built.LandId(x, y).ToString("x4") : null, 6));
                sb.Append(Grid("Gebaut: Land-Z", (x, y) => built.InBounds(x, y) ? built.LandZ(x, y).ToString() : null, 4));
                sb.Append(Grid("Gebaut: Statics je Tile (Anzahl)", (x, y) => built.InBounds(x, y) ? built.StaticsAt(x, y).Count().ToString() : null, 3));
            }
            if (colours != null && rules != null)
            {
                Func<int, int, int> col = (x, y) =>
                {
                    int mx = x + offset.dx, my = y + offset.dy;
                    return colours.InBounds(mx, my) ? colours.Pixels[my * colours.Width + mx] : -1;
                };
                sb.Append(Grid("Farbkarte: Farbe (hex)", (x, y) => col(x, y) < 0 ? null : rules.HexIndex(col(x, y)), 5));
                sb.Append(Grid("Farbkarte: Gruppe (hex)", (x, y) =>
                {
                    int c = col(x, y);
                    return c < 0 || c >= rules.Palette.Count ? null : rules.HexGroup(Math.Max(0, rules.Palette[c].Group));
                }, 5));
                sb.Append(Grid("Farbkarte: Höhe der Farbe", (x, y) =>
                {
                    int c = col(x, y);
                    return c < 0 || c >= rules.Palette.Count ? null : rules.Palette[c].Altitude.ToString();
                }, 4));
            }
            if (layer != null && layer.Heights.Count > 0)
            {
                sb.Append(Grid("Höhen-Ebene (genaue Höhe)", (x, y) => layer.Heights.TryGetValue((x + offset.dx, y + offset.dy), out var h) ? h.z.ToString() : ".", 4));
            }
            if (plan != null && plan.Count > 0)
            {
                sb.Append(Grid("Küsten-Plan: Z", (x, y) => plan.TryGetValue((x + offset.dx, y + offset.dy), out var p) ? p.z.ToString() : ".", 4));
                sb.Append(Grid("Küsten-Plan: Static", (x, y) => plan.TryGetValue((x + offset.dx, y + offset.dy), out var p) ? (p.id == 0 ? "0" : p.id.ToString("x4")) : ".", 5));
            }
            if (world != null)
            {
                sb.Append(Grid("WorldForge: Gelände", (x, y) =>
                {
                    int mx = x + offset.dx, my = y + offset.dy;
                    return world.InBounds(mx, my) ? ShortName(world.Terrain[my * world.Width + mx]) : null;
                }, 3));
                sb.Append(Grid("WorldForge: Höhe", (x, y) =>
                {
                    int mx = x + offset.dx, my = y + offset.dy;
                    return world.InBounds(mx, my) ? ((int)Math.Round(world.Alt[my * world.Width + mx])).ToString() : null;
                }, 4));
                sb.AppendLine("Gelände-Kürzel: " + string.Join(" ", Enumerable.Range(0, WfTerrainInfo.Count).Select(t => $"{ShortName((WfTerrain)t)}={WfTerrainInfo.Name((WfTerrain)t)}")));
            }

            // statics in detail (built and from the layer)
            if (built != null)
            {
                sb.AppendLine("Gebaute Statics (x,y: id@z hue):");
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        if (!built.InBounds(x, y))
                        {
                            continue;
                        }
                        var list = built.StaticsAt(x, y).ToList();
                        if (list.Count > 0)
                        {
                            sb.AppendLine($"  {x + offset.dx},{y + offset.dy}  land {built.LandId(x, y):x4}@{built.LandZ(x, y)}: " +
                                          string.Join("  ", list.Select(s => $"{s.Id:x4}@{s.Z}{(s.Hue != 0 ? " h" + s.Hue : string.Empty)} {Name(s.Id)}")));
                        }
                    }
                }
            }
            if (layer != null)
            {
                var near = layer.Items.Where(s => s.X >= x0 + offset.dx && s.X <= x1 + offset.dx && s.Y >= y0 + offset.dy && s.Y <= y1 + offset.dy).ToList();
                if (near.Count > 0)
                {
                    sb.AppendLine("Statics-Ebene (geplant, x,y: id dz / abs):");
                    foreach (LayerStatic s in near.OrderBy(s => s.Y).ThenBy(s => s.X))
                    {
                        sb.AppendLine($"  {s.X},{s.Y}: {s.Id:x4} {(s.Absolute ? "z " + s.Dz : "dz " + s.Dz)} {Name(s.Id)}");
                    }
                }
            }
            sb.AppendLine();
            return sb.ToString();
        }

        private static string Name(ushort id)
        {
            try
            {
                string n = UoArtCache.ItemName(id);
                return string.IsNullOrWhiteSpace(n) ? string.Empty : "(" + n.Trim() + ")";
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        public static string ShortName(WfTerrain t)
        {
            switch (t)
            {
                case WfTerrain.DeepWater: return "W";
                case WfTerrain.Shelf: return "w";
                case WfTerrain.Beach: return "b";
                case WfTerrain.Grass: return "g";
                case WfTerrain.Forest: return "f";
                case WfTerrain.Jungle: return "j";
                case WfTerrain.Swamp: return "s";
                case WfTerrain.Desert: return "d";
                case WfTerrain.Savanna: return "v";
                case WfTerrain.Prairie: return "p";
                case WfTerrain.Wasteland: return "a";
                case WfTerrain.Rock: return "R";
                case WfTerrain.Snow: return "S";
                case WfTerrain.SnowForest: return "F";
                case WfTerrain.SnowMeadow: return "M";
                case WfTerrain.Lava: return "L";
                case WfTerrain.Dirt: return "e";
                case WfTerrain.Cobble: return "c";
                case WfTerrain.Clearcut: return "l";
                case WfTerrain.Marble: return "m";
                case WfTerrain.Glacier: return "G";
                case WfTerrain.CaveEntrance: return "H";
                case WfTerrain.DungeonFloor: return "D";
                case WfTerrain.Void: return "#";
                default: return "?";
            }
        }
    }
}
