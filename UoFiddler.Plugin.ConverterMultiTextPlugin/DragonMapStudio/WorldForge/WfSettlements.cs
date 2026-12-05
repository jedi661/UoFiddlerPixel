// /***************************************************************************
//  *
//  * WorldForge – phase 3 "Orte & Wege": towns (street grid, plaza, houses from multi.mul, lamps, harbour pier)
//  * and roads between the towns of an island (path search over the terrain, bridges over rivers).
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
using System.Linq;
using System.Threading;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    /// <summary>A house multi with its footprint.</summary>
    public sealed class WfHouse
    {
        public int Id;
        public List<MultiPart> Parts;
        public int MinX, MinY, W, H;
    }

    public static class WfSettlements
    {
        private static List<WfHouse> _houseCache;
        private static string _houseKey;

        /// <summary>Houses from multi.mul (the listed ids, or the classic houses 0x64–0x9F).</summary>
        /// <summary>Houses used instead of multi.mul (tests, or a caller with its own list); null = multi.mul.</summary>
        public static List<WfHouse> OverrideHouses { get; set; }

        public static List<WfHouse> Houses(string idText)
        {
            if (OverrideHouses != null)
            {
                return OverrideHouses;
            }
            string key = idText ?? string.Empty;
            if (_houseCache != null && _houseKey == key)
            {
                return _houseCache;
            }
            var ids = WfProject.ParseIds(idText).Select(i => (int)i).ToList();
            if (ids.Count == 0)
            {
                ids = Enumerable.Range(0x64, 0x9F - 0x64 + 1).ToList();
            }
            var list = new List<WfHouse>();
            foreach (int id in ids)
            {
                List<MultiPart> parts = UoArtCache.Multi(id).Where(q => q.Visible).ToList();
                if (parts.Count < 6)
                {
                    continue;
                }
                int minX = parts.Min(q => q.Dx), minY = parts.Min(q => q.Dy);
                int w = parts.Max(q => q.Dx) - minX + 1, h = parts.Max(q => q.Dy) - minY + 1;
                if (w < 3 || h < 3 || w > 26 || h > 26)
                {
                    continue;
                }
                list.Add(new WfHouse { Id = id, Parts = parts, MinX = minX, MinY = minY, W = w, H = h });
            }
            _houseCache = list;
            _houseKey = key;
            return list;
        }

        /// <summary>Houses of the chosen source (multi.mul, learned templates, folder or all)</summary>
        private static List<WfHouse> AllHouses(WfSettlementSettings s)
        {
            if (OverrideHouses != null)
            {
                return OverrideHouses;
            }

            var list = new List<WfHouse>();
            if (s.HouseSource == WfHouseSource.MultiMul || s.HouseSource == WfHouseSource.Alle)
            {
                list.AddRange(Houses(s.HouseMultis));
            }

            if (s.HouseSource != WfHouseSource.MultiMul)
            {
                list.AddRange(WfMultis.Houses(s.HouseSource));
            }

            return list;
        }

        private static ushort FirstPiece(BridgeKit.Role role)
        {
            try
            {
                List<int> found = BridgeKit.Find(role, 4);
                return found.Count > 0 ? (ushort)found[0] : (ushort)0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        internal static void Run(WfProject p, WfWorld w, CancellationToken cancel)
        {
            WfSettlementSettings s = p.Settlements;
            if (!s.Towns && !s.Roads)
            {
                return;
            }
            bool full = w.Scale >= 0.999;
            List<WfHouse> houses = full && s.Towns ? AllHouses(s) : new List<WfHouse>();
            ushort lamp = full && s.Lamps ? FirstPiece(BridgeKit.Role.Lamp) : (ushort)0;
            ushort deck = full ? FirstPiece(BridgeKit.Role.Deck) : (ushort)0;

            w.Towns.Clear();
            FindTowns(p, w, cancel);
            int houseCount = 0;
            var townId = new short[w.Width * w.Height];
            for (int k = 0; k < w.Towns.Count; k++)
            {
                cancel.ThrowIfCancellationRequested();
                houseCount += BuildTown(p, w, w.Towns[k], (short)(k + 1), townId, houses, lamp, deck, s.Towns);
            }
            int roads = 0, bridges = 0;
            if (s.Roads && w.Towns.Count > 1)
            {
                roads = BuildRoads(p, w, townId, deck, cancel, out bridges);
            }
            string note = full && s.Towns && houses.Count == 0 ? " – keine Häuser gefunden (multi.mul nicht geladen, keine Vorlagen / Dateien oder Liste leer)" : string.Empty;
            w.AddLog($"Orte & Wege: {w.Towns.Count} Städte, {houseCount} Häuser, {roads} Wege, {bridges} Brücken{note}");
            foreach (WfTown t in w.Towns)
            {
                w.AddLog($"  Stadt '{t.Name}' bei {(int)(t.X / w.Scale)},{(int)(t.Y / w.Scale)} – Höhe {t.Alt}, {t.Houses} Häuser{(t.Harbor ? ", Hafen" : string.Empty)}");
            }
        }

        // ------------------------------------------------------------------ places

        private static void FindTowns(WfProject p, WfWorld w, CancellationToken cancel)
        {
            WfSettlementSettings s = p.Settlements;
            int W = w.Width, H = w.Height;
            // explicit towns
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled || f.Kind != WfFeatureKind.Town)
                {
                    continue;
                }
                int x = (int)(f.X * w.Scale), y = (int)(f.Y * w.Scale);
                if (!w.InBounds(x, y))
                {
                    continue;
                }
                w.Towns.Add(new WfTown
                {
                    Name = f.Name, X = x, Y = y, Radius = w.S(Math.Clamp(f.RadiusX, 12, 250), 3), Harbor = f.Harbor, Plaza = f.Plaza,
                    Owner = w.Owner[y * W + x]
                });
            }
            if (!s.Towns)
            {
                return;
            }
            // automatic towns on the land elements
            float[] distSea = w.Distance(i => w.Terrain[i] == WfTerrain.DeepWater && (w.Flags[i] & (WfFlag.River | WfFlag.Lake)) == 0, w.S(120));
            int owners = w.OwnerThemes.Count;
            var count = new int[owners];
            for (int i = 0; i < W * H; i++)
            {
                int o = w.Owner[i];
                if (o >= 0 && o < owners && w.IsLand(i))
                {
                    count[o]++;
                }
            }
            int step = Math.Max(1, w.S(8));
            int radius = w.S(s.TownRadius, 3);
            for (int o = 0; o < owners; o++)
            {
                WfFeature f = o < p.Features.Count ? p.Features[o] : null;
                if (f != null && (f.Kind == WfFeatureKind.Volcano || f.Kind == WfFeatureKind.Atoll))
                {
                    continue;
                }
                double area = count[o] / (w.Scale * w.Scale);
                int want = f != null && f.AutoTowns >= 0 ? f.AutoTowns : area > 300000 ? 2 : area > 90000 ? 1 : 0;
                for (int k = 0; k < want; k++)
                {
                    cancel.ThrowIfCancellationRequested();
                    double best = double.MinValue;
                    int bx = -1, by = -1;
                    for (int y = radius; y < H - radius; y += step)
                    {
                        for (int x = radius; x < W - radius; x += step)
                        {
                            int i = y * W + x;
                            if (w.Owner[i] != o || !w.IsLand(i) || WfTerrainInfo.IsMountain(w.Terrain[i]) || (w.Flags[i] & (WfFlag.River | WfFlag.Protected)) != 0
                                || WfRegions.InNoTownRegion(p, w, x, y))
                            {
                                continue;
                            }
                            double score = Site(w, x, y, radius, o, distSea);
                            foreach (WfTown t in w.Towns)
                            {
                                double dd = Math.Sqrt((t.X - x) * (t.X - x) + (t.Y - y) * (t.Y - y));
                                if (dd < (t.Radius + radius) * 2.2)
                                {
                                    score -= 1000;
                                }
                                else if (t.Owner == o)
                                {
                                    score += Math.Min(dd, w.S(400)) / w.S(400) * 2;
                                }
                            }
                            score += WfMath.Rand01(p.Seed, x, y) * 0.3;
                            if (score > best)
                            {
                                best = score;
                                bx = x;
                                by = y;
                            }
                        }
                    }
                    if (bx < 0 || best < -100)
                    {
                        break;
                    }
                    string name = (f?.Name ?? "Land " + (o + 1)) + (want > 1 ? " " + (k + 1) : string.Empty);
                    w.Towns.Add(new WfTown
                    {
                        Name = "Stadt " + name, X = bx, Y = by, Radius = radius, Owner = o,
                        Harbor = f?.Harbor ?? true, Plaza = f?.Plaza ?? true
                    });
                }
            }
        }

        /// <summary>Score of a town place: much flat land, near the coast (harbour) but not on the beach.</summary>
        private static double Site(WfWorld w, int cx, int cy, int r, int owner, float[] distSea)
        {
            int W = w.Width;
            int land = 0, total = 0, steep = 0;
            float centreAlt = w.Alt[cy * W + cx];
            int st = Math.Max(1, r / 6);
            for (int dy = -r; dy <= r; dy += st)
            {
                for (int dx = -r; dx <= r; dx += st)
                {
                    int x = cx + dx, y = cy + dy;
                    if (!w.InBounds(x, y))
                    {
                        continue;
                    }
                    total++;
                    int i = y * W + x;
                    if (w.IsLand(i) && w.Owner[i] == owner && (w.Flags[i] & WfFlag.River) == 0)
                    {
                        land++;
                        if (Math.Abs(w.Alt[i] - centreAlt) > 8 || WfTerrainInfo.IsMountain(w.Terrain[i]))
                        {
                            steep++;
                        }
                    }
                }
            }
            if (total == 0)
            {
                return double.MinValue;
            }
            double sea = distSea[cy * W + cx] / w.Scale;
            double coast = sea < 15 ? -2 : sea < r / w.Scale * 1.4 ? 1.5 : sea < 160 ? 0.8 : 0;
            return (double)land / total * 4 - (double)steep / total * 6 + coast;
        }

        // ------------------------------------------------------------------ town

        private static int BuildTown(WfProject p, WfWorld w, WfTown town, short id, short[] townId, List<WfHouse> houses, ushort lamp, ushort deck, bool buildHouses)
        {
            WfSettlementSettings s = p.Settlements;
            int W = w.Width, r = town.Radius;
            int x0 = Math.Max(0, town.X - r), x1 = Math.Min(W - 1, town.X + r);
            int y0 = Math.Max(0, town.Y - r), y1 = Math.Min(w.Height - 1, town.Y + r);
            // altitude of the town = median of the land
            var alts = new List<float>();
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * W + x;
                    if (w.IsLand(i))
                    {
                        alts.Add(w.Alt[i]);
                    }
                }
            }
            if (alts.Count == 0)
            {
                return 0;
            }
            alts.Sort();
            int alt = Math.Max(p.Ground.BaseAltitude + 2, (int)alts[alts.Count / 2]);
            town.Alt = alt;
            WfTheme theme = town.Owner >= 0 && town.Owner < w.OwnerThemes.Count ? w.OwnerThemes[town.Owner] : WfTheme.Temperate;
            WfTerrain ground = theme == WfTheme.Desert || theme == WfTheme.Savanna ? WfTerrain.Desert
                : theme == WfTheme.Snow ? WfTerrain.SnowMeadow : theme == WfTheme.Volcanic || theme == WfTheme.Wasteland ? WfTerrain.Wasteland : WfTerrain.Grass;
            int block = w.S(s.BlockSize, 4), street = w.S(s.StreetWidth, 1);
            var noise = new PerlinNoise(p.Seed + id * 17);

            bool InTown(int x, int y)
            {
                int dx = x - town.X, dy = y - town.Y;
                double d = Math.Max(Math.Abs(dx), Math.Abs(dy)) * 0.65 + Math.Sqrt(dx * dx + dy * dy) * 0.35;
                return d <= r * (0.85 + noise.Fbm(x / 9.0, y / 9.0, 2, 0.5, 2) * 0.3);
            }

            // ground, streets, plaza
            int cells = 0;
            int pbx = Floor(town.X - x0, block), pby = Floor(town.Y - y0, block);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * W + x;
                    if (!InTown(x, y) || !w.IsLand(i) || (w.Flags[i] & (WfFlag.River | WfFlag.Protected)) != 0 || Math.Abs(w.Alt[i] - alt) > 14)
                    {
                        continue;
                    }
                    cells++;
                    townId[i] = id;
                    w.Flags[i] |= WfFlag.Town;
                    w.Alt[i] = alt;
                    int lx = x - x0, ly = y - y0;
                    bool isStreet = Mod(lx, block) < street || Mod(ly, block) < street;
                    bool isPlaza = town.Plaza && Floor(lx, block) == pbx && Floor(ly, block) == pby;
                    if (isPlaza)
                    {
                        w.Terrain[i] = WfTerrain.Marble;
                        w.Flags[i] |= WfFlag.Road;
                    }
                    else if (isStreet)
                    {
                        w.Terrain[i] = WfTerrain.Cobble;
                        w.Flags[i] |= WfFlag.Road;
                    }
                    else
                    {
                        w.Terrain[i] = ground;
                    }
                }
            }
            if (cells == 0)
            {
                return 0;
            }

            int placed = 0;
            bool full = w.Scale >= 0.999;
            if (full && buildHouses && houses.Count > 0)
            {
                var rnd = new Random(p.Seed + id * 31);
                for (int by = 0; y0 + by <= y1; by += block)
                {
                    for (int bx = 0; x0 + bx <= x1; bx += block)
                    {
                        // block interior (without streets), 1 tile margin
                        int ix0 = x0 + bx + street + 1, iy0 = y0 + by + street + 1;
                        int ix1 = x0 + bx + block - 2, iy1 = y0 + by + block - 2;
                        // fill the block with houses from the top left corner
                        int cy = iy0;
                        while (cy <= iy1)
                        {
                            int cx = ix0, rowH = 0;
                            while (cx <= ix1)
                            {
                                WfHouse hs = null;
                                for (int attempt = 0; attempt < 6; attempt++)
                                {
                                    WfHouse c = houses[rnd.Next(houses.Count)];
                                    if (cx + c.W - 1 <= ix1 && cy + c.H - 1 <= iy1 && Free(w, townId, id, cx, cy, c.W, c.H))
                                    {
                                        hs = c;
                                        break;
                                    }
                                }
                                if (hs == null)
                                {
                                    cx += 2;
                                    continue;
                                }
                                foreach (MultiPart q in hs.Parts)
                                {
                                    w.Statics.Add(new LayerStatic { X = cx + q.Dx - hs.MinX, Y = cy + q.Dy - hs.MinY, Dz = q.Dz, Id = q.Id });
                                }
                                for (int yy = cy; yy < cy + hs.H; yy++)
                                {
                                    for (int xx = cx; xx < cx + hs.W; xx++)
                                    {
                                        w.Flags[yy * W + xx] |= WfFlag.Building;
                                    }
                                }
                                placed++;
                                rowH = Math.Max(rowH, hs.H);
                                cx += hs.W + 1 + rnd.Next(2);
                            }
                            cy += Math.Max(2, rowH + 1);
                        }
                    }
                }
            }

            if (full && lamp != 0)
            {
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        int i = y * W + x;
                        if (townId[i] == id && Mod(x - x0, block) == street && Mod(y - y0, block) == street && (w.Flags[i] & WfFlag.Building) == 0)
                        {
                            w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = 0, Id = lamp });
                        }
                    }
                }
            }

            if (town.Harbor)
            {
                BuildPier(p, w, town, townId, id, deck);
            }
            town.Houses = placed;
            return placed;
        }

        private static bool Free(WfWorld w, short[] townId, short id, int x0, int y0, int wd, int ht)
        {
            for (int y = y0; y < y0 + ht; y++)
            {
                for (int x = x0; x < x0 + wd; x++)
                {
                    if (!w.InBounds(x, y))
                    {
                        return false;
                    }
                    int i = y * w.Width + x;
                    if (townId[i] != id || (w.Flags[i] & (WfFlag.Road | WfFlag.Building | WfFlag.River)) != 0)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Pier from the town edge straight into the sea (planks as statics on the water).</summary>
        private static void BuildPier(WfProject p, WfWorld w, WfTown town, short[] townId, short id, ushort deck)
        {
            int W = w.Width;
            int best = -1;
            double bestD = double.MaxValue;
            int dirX = 0, dirY = 0;
            int r = town.Radius + w.S(4);
            for (int y = Math.Max(1, town.Y - r); y < Math.Min(w.Height - 1, town.Y + r); y++)
            {
                for (int x = Math.Max(1, town.X - r); x < Math.Min(W - 1, town.X + r); x++)
                {
                    int i = y * W + x;
                    if (townId[i] != id)
                    {
                        continue;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        int dx = k == 0 ? 1 : k == 1 ? -1 : 0, dy = k == 2 ? 1 : k == 3 ? -1 : 0;
                        int j = (y + dy) * W + x + dx;
                        if (w.Terrain[j] == WfTerrain.DeepWater && (w.Flags[j] & (WfFlag.River | WfFlag.Lake)) == 0 || w.Terrain[j] == WfTerrain.Shelf)
                        {
                            double d = Math.Abs(x - town.X) + Math.Abs(y - town.Y);
                            if (d < bestD)
                            {
                                bestD = d;
                                best = i;
                                dirX = dx;
                                dirY = dy;
                            }
                        }
                    }
                }
            }
            if (best < 0)
            {
                town.Harbor = false;
                return;
            }
            int bx = best % W, by = best / W;
            int len = w.S(p.Settlements.PierLength, 2), half = Math.Max(1, w.S(1.5));
            for (int k = 1; k <= len; k++)
            {
                for (int s = -half; s <= half; s++)
                {
                    int x = bx + dirX * k + (dirY != 0 ? s : 0), y = by + dirY * k + (dirX != 0 ? s : 0);
                    if (!w.InBounds(x, y))
                    {
                        continue;
                    }
                    int i = y * W + x;
                    if (!w.IsWater(i))
                    {
                        continue;
                    }
                    w.Flags[i] |= WfFlag.Road | WfFlag.Bridge;
                    if (deck != 0)
                    {
                        w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = town.Alt, Absolute = true, Id = deck });
                    }
                }
            }
        }

        // ------------------------------------------------------------------ roads

        private static int BuildRoads(WfProject p, WfWorld w, short[] townId, ushort deck, CancellationToken cancel, out int bridges)
        {
            WfSettlementSettings s = p.Settlements;
            bridges = 0;
            w.LandComponents(out int[] comp);
            var towns = w.Towns.Select((t, k) => (t, k, c: comp[t.Y * w.Width + t.X])).Where(q => q.c >= 0).ToList();
            int made = 0;
            foreach (var group in towns.GroupBy(q => q.c))
            {
                var list = group.ToList();
                if (list.Count < 2)
                {
                    continue;
                }
                // minimum spanning tree (Prim) over the distances
                var inTree = new HashSet<int> { 0 };
                var edges = new List<(int a, int b)>();
                while (inTree.Count < list.Count)
                {
                    double best = double.MaxValue;
                    (int a, int b) e = (-1, -1);
                    foreach (int a in inTree)
                    {
                        for (int b = 0; b < list.Count; b++)
                        {
                            if (inTree.Contains(b))
                            {
                                continue;
                            }
                            double dx = list[a].t.X - list[b].t.X, dy = list[a].t.Y - list[b].t.Y;
                            double d = dx * dx + dy * dy;
                            if (d < best)
                            {
                                best = d;
                                e = (a, b);
                            }
                        }
                    }
                    inTree.Add(e.b);
                    edges.Add(e);
                }
                foreach ((int a, int b) in edges)
                {
                    cancel.ThrowIfCancellationRequested();
                    WfTown ta = list[a].t, tb = list[b].t;
                    short target = (short)(list[b].k + 1);
                    var region = Rectangle.FromLTRB(Math.Min(ta.X, tb.X), Math.Min(ta.Y, tb.Y), Math.Max(ta.X, tb.X), Math.Max(ta.Y, tb.Y));
                    region.Inflate(w.S(150), w.S(150));
                    int step = Math.Max(1, (int)Math.Round(2 * w.Scale));
                    List<PointF> path = WfPath.Find(w, new Point(ta.X, ta.Y), i => townId[i] == target,
                        (from, to) =>
                        {
                            WfTerrain t = w.Terrain[to];
                            WfFlag fl = w.Flags[to];
                            if (t == WfTerrain.Void || t == WfTerrain.Lava || (fl & WfFlag.Building) != 0)
                            {
                                return -1;
                            }
                            if (WfTerrainInfo.IsWater(t))
                            {
                                if ((fl & WfFlag.Bridge) != 0)
                                {
                                    return 1;
                                }
                                return (fl & WfFlag.River) != 0 && s.Bridges ? 30 : -1;
                            }
                            float slope = Math.Abs(w.Alt[to] - w.Alt[from]);
                            float c = 1 + slope * 3 + (WfTerrainInfo.IsMountain(t) ? 8 : 0) + (t == WfTerrain.Swamp ? 2 : 0);
                            if ((fl & WfFlag.Road) != 0)
                            {
                                c *= 0.35f;
                            }
                            return c;
                        }, region, step, cancel);
                    if (path == null)
                    {
                        continue;
                    }
                    bridges += PaintRoad(p, w, path, deck);
                    made++;
                }
            }
            // gentle slopes along the roads
            w.SmoothAlt(Math.Max(1, w.S(2)), i => (w.Flags[i] & (WfFlag.Road | WfFlag.Town)) == WfFlag.Road && w.IsLand(i));
            return made;
        }

        private static int PaintRoad(WfProject p, WfWorld w, List<PointF> path, ushort deck)
        {
            double r = Math.Max(0.5, p.Settlements.RoadWidth * w.Scale / 2.0);
            int rr = (int)Math.Ceiling(r);
            float lastLand = p.Ground.BaseAltitude;
            bool onBridge = false;
            int bridges = 0;
            foreach (var (px, py, _) in WfPath.Walk(path, 0.6f))
            {
                int ci = (int)py * w.Width + (int)px;
                if (ci >= 0 && ci < w.Alt.Length && w.IsLand(ci))
                {
                    lastLand = w.Alt[ci];
                    onBridge = false;
                }
                for (int dy = -rr; dy <= rr; dy++)
                {
                    for (int dx = -rr; dx <= rr; dx++)
                    {
                        int x = (int)(px + dx), y = (int)(py + dy);
                        if (!w.InBounds(x, y) || dx * dx + dy * dy > r * r + 0.6)
                        {
                            continue;
                        }
                        int i = y * w.Width + x;
                        WfFlag fl = w.Flags[i];
                        if ((fl & (WfFlag.Town | WfFlag.Protected | WfFlag.Building)) != 0)
                        {
                            continue;
                        }
                        if (w.IsWater(i))
                        {
                            if ((fl & WfFlag.River) != 0 && (fl & WfFlag.Bridge) == 0)
                            {
                                w.Flags[i] |= WfFlag.Road | WfFlag.Bridge;
                                if (deck != 0)
                                {
                                    w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = (int)Math.Round(lastLand), Absolute = true, Id = deck });
                                }
                                if (!onBridge)
                                {
                                    bridges++;
                                    onBridge = true;
                                }
                            }
                            continue;
                        }
                        w.Flags[i] |= WfFlag.Road;
                        w.Terrain[i] = WfTerrain.Dirt;
                    }
                }
            }
            return bridges;
        }

        private static int Mod(int a, int b) => ((a % b) + b) % b;

        private static int Floor(int a, int b) => (int)Math.Floor((double)a / b);
    }
}
