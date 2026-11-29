// /***************************************************************************
//  *
//  * WorldForge – "OSI coast" (high coast) on a finished map (land tiles + statics), after the rules of the owner's notes
//  * (UO-Caeri render, Carmen Schier):
//  *
//  *   land            pure land texture, own height (0)
//  *   coast row       last land row at the water: lowered to the sea bed (−15) → the land in front of it is drawn
//  *                   stretched (the "cliff"); carries the edge piece of the water (179d–17ac) on the water surface (−5)
//  *   sea bed rows    the first water rows become land tiles: brown textures per row (light → brown → dark), all on −15,
//  *                   with full water statics ("44er", 1797–179c) on −5
//  *   last sea row    (the 2nd dark row) also −15: it is drawn stretched from −15 up to the map water on −5
//  *   map water       water tiles on −5, no statics
//  *
//  * With see-through water statics (tiledata Translucent, see WfSeeThrough) the brown sea bed shows through the water.
//  * Used by the quick bar (marked area / whole map, step by step) and by WorldForge (coast mode "OSI", applied by the
//  * compiler as the last step: BuildOptions.PostProcess).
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
using System.IO;
using System.Linq;
using System.Text.Json;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public enum WfOsiCoastRow
    {
        [Description("Auf den Meeresboden (−15): das Land davor wird gestreckt (Cliff)")] Seabed,
        [Description("Nach Richtung wie CentrED (−15 / −9 / −5 / −3)")] CentrEd,
        [Description("Bleibt auf seiner Höhe")] Keep
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfOsiSettings
    {
        [DisplayName("Meeresboden-Z"), Description("Höhe aller braunen Meeresboden-Reihen (OSI: 15 unter Land, also −15).")]
        public int SeabedZ { get; set; } = -15;

        [DisplayName("Wasser-Z"), Description("Höhe der Wasser-Statics und des Kartenwassers (OSI: −5).")]
        public int SurfaceZ { get; set; } = -5;

        [DisplayName("Meeresboden-Reihen"), Description("Reihen zwischen Uferreihe und Kartenwasser, inkl. der letzten (gestreckten) Reihe. OSI: mindestens 3–4. 0 = das ganze Meer wird Meeresboden mit 44er-Wasser, kein Kartenwasser (wie UO-Caeri).")]
        public int Rows { get; set; } = 4;

        [DisplayName("Texturen je Reihe"), Description("Land-IDs je Reihe vom Ufer aus, Reihen mit | getrennt, z. B. '0016-0019 | 0016-0019 | …' (hell → braun → dunkel). Weniger Einträge: der letzte gilt weiter. Mit der Pipette der Schnellleiste nachsehen, welche IDs deine braunen Texturen haben.")]
        public string RowTextures { get; set; } = "0016-0019";

        [DisplayName("Uferreihe"), Description("Höhe der letzten Land-Reihe am Wasser (sie trägt die Randstücke).")]
        public WfOsiCoastRow CoastRow { get; set; } = WfOsiCoastRow.Seabed;

        [DisplayName("Randstücke"), Description("Wasser-Randstücke 179d–17ac auf der Uferreihe (Auswahl nach Richtung wie CentrED).")]
        public bool EdgeStatics { get; set; } = true;

        [DisplayName("44er-Wasser"), Description("Volle Wasser-Statics auf den Meeresboden-Reihen.")]
        public string FullStatics { get; set; } = "1797 1798 1799 179a 179b 179c";

        [DisplayName("Durchsichtige Kopien"), Description("Wenn es durchsichtige Kopien der Wasser-Statics gibt (Schnellleiste ▸ Durchsichtig / 'Wasser-Kopien anlegen'), werden diese gesetzt.")]
        public bool SeeThrough { get; set; } = true;

        [DisplayName("Pflanzen an der Uferreihe weg")]
        public bool ClearPlants { get; set; } = true;

        public override string ToString() => $"Boden {SeabedZ}, Wasser {SurfaceZ}, {Rows} Reihen";

        public static string File => Path.Combine(WfProject.Folder, "osi-kueste.json");

        /// <summary>OSI after Carmen Schier: 4 rows on −15 (light → brown → dark), then map water on −5.</summary>
        public static WfOsiSettings OsiPreset() => new WfOsiSettings();

        /// <summary>Like the UO-Caeri render: the whole sea is sand on −15 with full water statics on −5, no map water.</summary>
        public static WfOsiSettings CaeriPreset() => new WfOsiSettings { Rows = 0, RowTextures = "0016-0019", CoastRow = WfOsiCoastRow.Seabed };

        public static WfOsiSettings LoadOrDefault()
        {
            try
            {
                if (System.IO.File.Exists(File))
                {
                    return JsonSerializer.Deserialize<WfOsiSettings>(System.IO.File.ReadAllText(File)) ?? new WfOsiSettings();
                }
            }
            catch (Exception)
            {
                // default
            }
            return new WfOsiSettings();
        }

        public void Save()
        {
            Directory.CreateDirectory(WfProject.Folder);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this));
        }

        public string ToJson() => JsonSerializer.Serialize(this);

        public static WfOsiSettings FromJson(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<WfOsiSettings>(json) ?? new WfOsiSettings();
            }
            catch (Exception)
            {
                return new WfOsiSettings();
            }
        }
    }

    public static class WfOsiCoast
    {
        [Flags]
        private enum Dir : byte
        {
            None = 0,
            North = 1 << 0,
            Right = 1 << 1,
            East = 1 << 2,
            Down = 1 << 3,
            South = 1 << 4,
            Left = 1 << 5,
            West = 1 << 6,
            Up = 1 << 7
        }

        private static readonly (int dx, int dy, Dir d)[] Around =
        {
            (0, -1, Dir.North), (1, -1, Dir.Right), (1, 0, Dir.East), (1, 1, Dir.Down),
            (0, 1, Dir.South), (-1, 1, Dir.Left), (-1, 0, Dir.West), (-1, -1, Dir.Up)
        };

        /// <summary>Edge pieces of the CentrED# coastline tool: full match, allowed extra directions, ids.</summary>
        private static readonly (Dir full, Dir partial, ushort[] ids)[] Edges =
        {
            (Dir.West, Dir.Left | Dir.Up, new ushort[] { 0x179D, 0x179E }),
            (Dir.South, Dir.Left | Dir.Down, new ushort[] { 0x179F, 0x17A0 }),
            (Dir.North, Dir.Up | Dir.Right, new ushort[] { 0x17A1, 0x17A2 }),
            (Dir.East, Dir.Right | Dir.Down, new ushort[] { 0x17A3, 0x17A4 }),
            (Dir.Left, Dir.None, new ushort[] { 0x17A5 }),
            (Dir.Down, Dir.None, new ushort[] { 0x17A6 }),
            (Dir.Up, Dir.None, new ushort[] { 0x17A7 }),
            (Dir.Right, Dir.None, new ushort[] { 0x17A8 }),
            (Dir.South | Dir.Left | Dir.West, Dir.Down | Dir.Up, new ushort[] { 0x17A9 }),
            (Dir.West | Dir.Up | Dir.North, Dir.Left | Dir.Right, new ushort[] { 0x17AA }),
            (Dir.North | Dir.Right | Dir.East, Dir.Down | Dir.Up, new ushort[] { 0x17AB }),
            (Dir.East | Dir.Down | Dir.South, Dir.Left | Dir.Right, new ushort[] { 0x17AC })
        };

        private static readonly Dir[] SideUpEdge = { Dir.Left | Dir.West, Dir.Right | Dir.North };

        private static bool Has(Dir d, Dir other) => (d & other) >= other;

        private static bool IsWaterLand(ushort id)
        {
            if ((id >= 0xA8 && id <= 0xAB) || id == 0x136 || id == 0x137)
            {
                return true;
            }
            try
            {
                return UoArtCache.LandIsWet(id);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsWaterStatic(ushort id)
        {
            int o = WfSeeThrough.OriginalOfSafe(id);
            return (o >= 0x1796 && o <= 0x17B2) || UoArtCache.ItemIsWet(id);
        }

        private static bool IsPlant(ushort id)
        {
            try
            {
                return UoArtCache.ItemHas(id, Ultima.TileFlag.Foliage) || UoArtCache.ItemHas(id, Ultima.TileFlag.Background) && !UoArtCache.ItemHas(id, Ultima.TileFlag.Wall);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int Hash(int x, int y, int salt)
        {
            unchecked
            {
                int h = x * 73856093 ^ y * 19349663 ^ salt * 83492791;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h & 0x7FFFFFFF;
            }
        }

        /// <summary>Hex ids with ranges: '0016-0019 0071, 0075-0078'.</summary>
        public static List<ushort> ParseRange(string text)
        {
            var list = new List<ushort>();
            foreach (string token in (text ?? string.Empty).Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] ab = token.Split('-');
                ushort a, b;
                if (ab.Length == 2 && HexList.TryParseHex(ab[0].Trim(), out a) && HexList.TryParseHex(ab[1].Trim(), out b))
                {
                    for (int v = Math.Min(a, b); v <= Math.Max(a, b) && list.Count < 4096; v++)
                    {
                        list.Add((ushort)v);
                    }
                }
                else if (HexList.TryParseHex(token.Trim(), out a))
                {
                    list.Add(a);
                }
            }
            return list;
        }

        private static List<ushort[]> RowIds(WfOsiSettings s)
        {
            var rows = new List<ushort[]>();
            foreach (string part in (s.RowTextures ?? string.Empty).Split('|', ';'))
            {
                ushort[] ids = ParseRange(part).ToArray();
                if (ids.Length > 0)
                {
                    rows.Add(ids);
                }
            }
            if (rows.Count == 0)
            {
                rows.Add(new ushort[] { 0x16, 0x17, 0x18, 0x19 });
            }
            return rows;
        }

        private static ushort Translucent(ushort id, WfOsiSettings s) => s.SeeThrough ? (ushort)WfSeeThrough.KnownTwin(id) : id;

        /// <summary>Changes that build the OSI coast in the area (as one undo step).</summary>
        public static (List<StaticChange> statics, List<LandChange> land, int tiles, string report) Plan(MapData map, Rectangle area, WfOsiSettings s)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            // Rows = 0: the whole sea becomes sea bed (UO-Caeri: no map water at all); the rows then only pick the textures
            bool wholeSea = s.Rows <= 0;
            int rows = wholeSea ? Math.Clamp(RowIds(s).Count, 1, 16) : Math.Clamp(s.Rows, 1, 16);
            Rectangle wide = Rectangle.Intersect(Rectangle.Inflate(area, rows + 2, rows + 2), new Rectangle(0, 0, map.Width, map.Height));
            int w = wide.Width, h = wide.Height;
            var water = new bool[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    water[y * w + x] = IsWaterLand(map.LandId(wide.X + x, wide.Y + y));
                }
            }
            bool Water(int x, int y) => wide.Contains(x, y) ? water[(y - wide.Y) * w + x - wide.X] : x >= 0 && y >= 0 && x < map.Width && y < map.Height && IsWaterLand(map.LandId(x, y));
            Dir DirsOf(int x, int y)
            {
                Dir d = Dir.None;
                foreach (var (dx, dy, dir) in Around)
                {
                    if (x + dx < 0 || y + dy < 0 || x + dx >= map.Width || y + dy >= map.Height)
                    {
                        return Dir.None;
                    }
                    if (Water(x + dx, y + dy))
                    {
                        d |= dir;
                    }
                }
                return d;
            }

            // rows of the water from the land (8 neighbours): 1 = next to the land
            var dist = new int[w * h];
            var queue = new Queue<int>();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (!water[y * w + x])
                    {
                        continue;
                    }
                    foreach (var (dx, dy, _) in Around)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && !water[ny * w + nx])
                        {
                            dist[y * w + x] = 1;
                            queue.Enqueue(y * w + x);
                            break;
                        }
                    }
                }
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % w, y = i / w, d = dist[i];
                if (d > rows)
                {
                    continue;
                }
                foreach (var (dx, dy, _) in Around)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && water[ny * w + nx] && dist[ny * w + nx] == 0)
                    {
                        dist[ny * w + nx] = d + 1;
                        queue.Enqueue(ny * w + nx);
                    }
                }
            }

            List<ushort[]> rowIds = RowIds(s);
            List<ushort> full = ParseRange(s.FullStatics);
            if (full.Count == 0)
            {
                full = new List<ushort> { 0x1797, 0x1798, 0x1799, 0x179A, 0x179B, 0x179C };
            }
            var statics = new List<StaticChange>();
            var land = new List<LandChange>();
            int coastTiles = 0, seabedTiles = 0, edgeCount = 0, fullCount = 0;

            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int li = (y - wide.Y) * w + x - wide.X;
                    int i = y * map.Width + x;
                    var here = map.StaticsAt(x, y).ToList();
                    if (!water[li])
                    {
                        // coast row: land with water around
                        Dir dirs = DirsOf(x, y);
                        if (dirs == Dir.None)
                        {
                            continue;
                        }
                        coastTiles++;
                        int z = map.Z[i];
                        if (s.CoastRow == WfOsiCoastRow.Seabed)
                        {
                            z = Math.Min(z, s.SeabedZ);
                        }
                        else if (s.CoastRow == WfOsiCoastRow.CentrEd)
                        {
                            int wz = s.SurfaceZ;
                            if (Has(dirs, Dir.West | Dir.Up | Dir.North) || (!Has(dirs, Dir.Up) && SideUpEdge.Any(e => Has(dirs, e))))
                            {
                                z = wz - 10;
                            }
                            else if (dirs == Dir.Up)
                            {
                                z = wz;
                            }
                            else if (Has(dirs, Dir.Up) || SideUpEdge.Any(e => e == dirs))
                            {
                                z = wz - 4;
                            }
                            else if (dirs == Dir.Left || dirs == Dir.Right)
                            {
                                z = wz + 2;
                            }
                        }
                        if (z != map.Z[i])
                        {
                            land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = map.Tiles[i], NewZ = (sbyte)Math.Clamp(z, -128, 127) });
                        }
                        statics.AddRange(here.Where(st => IsWaterStatic(st.Id) || (s.ClearPlants && IsPlant(st.Id))).Select(MapData.Remove));
                        if (!s.EdgeStatics)
                        {
                            continue;
                        }
                        // the tile above (north west) decides the piece, because of the height difference (as CentrED#)
                        Dir ctx = DirsOf(x - 1, y - 1);
                        bool ctxWater = Water(x - 1, y - 1);
                        if (Has(ctx, Dir.Up) || SideUpEdge.Any(e => e == ctx || e == dirs))
                        {
                            ctx = dirs;
                            ctxWater = false;
                        }
                        ushort id = 0;
                        if (ctxWater)
                        {
                            id = full[Hash(x, y, 61) % full.Count];
                            fullCount++;
                        }
                        else
                        {
                            foreach (var (fullMatch, partial, ids) in Edges)
                            {
                                if (Has(ctx, fullMatch) && (ctx & ~(fullMatch | partial)) == Dir.None)
                                {
                                    id = ids[Hash(x, y, 67) % ids.Length];
                                    edgeCount++;
                                    break;
                                }
                            }
                        }
                        if (id != 0)
                        {
                            statics.Add(MapData.Add(new StaticItem { Id = Translucent(id, s), X = x, Y = y, Z = s.SurfaceZ }));
                        }
                        continue;
                    }
                    int d = dist[li];
                    if (wholeSea || (d >= 1 && d <= rows))
                    {
                        if (d == 0)
                        {
                            d = rows;   // far from the shore: texture of the last row
                        }
                        // sea bed row: brown texture on −15 with full water statics on −5
                        seabedTiles++;
                        ushort[] ids = rowIds[Math.Min(d - 1, rowIds.Count - 1)];
                        ushort tile = ids[Hash(x * 3 + 1, y * 5 + 2, d) % ids.Length];
                        land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = tile, NewZ = (sbyte)Math.Clamp(s.SeabedZ, -128, 127) });
                        statics.AddRange(here.Where(st => IsWaterStatic(st.Id)).Select(MapData.Remove));
                        statics.Add(MapData.Add(new StaticItem { Id = Translucent(full[Hash(x * 31 + 11, y * 17 + 7, 0) % full.Count], s), X = x, Y = y, Z = s.SurfaceZ }));
                        fullCount++;
                    }
                    else if (!wholeSea && d == rows + 1 && map.Z[i] != s.SurfaceZ)
                    {
                        // map water right after the sea bed: on the water line, so the last sea bed row is stretched up to it
                        land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = map.Tiles[i], NewZ = (sbyte)Math.Clamp(s.SurfaceZ, -128, 127) });
                    }
                }
            }
            string report = $"Uferreihe {coastTiles:N0} Tiles, Meeresboden {seabedTiles:N0} Tiles ({(wholeSea ? "ganzes Meer" : rows + " Reihen")} auf {s.SeabedZ}), Randstücke {edgeCount:N0}, 44er {fullCount:N0} (Z {s.SurfaceZ})";
            return (statics, land, coastTiles + seabedTiles, report);
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BuildOptions, WfOsiSettings> Attached =
            new System.Runtime.CompilerServices.ConditionalWeakTable<BuildOptions, WfOsiSettings>();

        /// <summary>The compiler builds the OSI coast as its last step (BuildOptions.PostProcess).</summary>
        public static void Attach(BuildOptions o, WfOsiSettings s)
        {
            Attached.AddOrUpdate(o, s);
            o.PostProcess = (map, log) => log?.Invoke(ApplyAll(map, s));
        }

        /// <summary>The OSI settings attached to the options (null = none).</summary>
        public static WfOsiSettings SettingsOf(BuildOptions o) => Attached.TryGetValue(o, out WfOsiSettings s) ? s : null;

        /// <summary>Builds the coast on the whole map (for the compiler's PostProcess and the automation).</summary>
        public static string ApplyAll(MapData map, WfOsiSettings s)
        {
            var (statics, land, _, report) = Plan(map, new Rectangle(0, 0, map.Width, map.Height), s);
            map.Apply(statics, land);
            return "OSI-Küste: " + report;
        }
    }
}
