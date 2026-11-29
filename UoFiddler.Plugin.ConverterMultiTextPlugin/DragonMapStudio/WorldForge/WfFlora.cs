// /***************************************************************************
//  *
//  * WorldForge – phase 4 "Bewuchs" (plants from the Dragon item files, groves and clearings)
//  * and phase 5 "Höhlen & Dungeons" (cave entrances in the mountains, dungeon area with generated dungeons).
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
using System.Threading;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public static class WfFlora
    {
        /// <summary>The own scatter sets of the studio (brush sets 'Streuen'); set by the studio.</summary>
        public static Func<IEnumerable<ScatterSet>> OwnScatterSets { get; set; }

        /// <summary>'Streu-Set: name' (or the name of an own set) → that set of the studio, else null.</summary>
        public static ScatterSet OwnSet(string itemFile)
        {
            if (string.IsNullOrWhiteSpace(itemFile) || OwnScatterSets == null)
            {
                return null;
            }
            string name = itemFile.Trim();
            if (name.StartsWith("Streu-Set:", StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring("Streu-Set:".Length).Trim();
            }
            try
            {
                return OwnScatterSets().FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private sealed class Prepared
        {
            public WfFloraRule Rule;
            public List<ItemGroupDef> Groups;
            public int[] Cumulative;
            public int Total;
            public bool[] Big;
        }

        public static void Run(WfProject p, WfWorld w, DragonRuleSet rules, CancellationToken cancel)
        {
            WfFloraSettings s = p.Flora;
            if (!s.Enabled || rules == null)
            {
                return;
            }
            var byTerrain = new List<Prepared>[WfTerrainInfo.Count];
            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var noNames = new List<string>();
            Rectangle[] dense = p.Features.Where(f => f.Enabled && f.Kind == WfFeatureKind.Region && f.RegionAction == WfRegionAction.DenseFlora)
                .Select(f => WfRegions.WorldRect(w, f)).ToArray();
            foreach (WfFloraRule r in s.Rules)
            {
                if ((int)r.Terrain >= WfTerrainInfo.Count || r.Density <= 0)
                {
                    continue;
                }
                var groups = new List<ItemGroupDef>();
                if (r.Patterns != null && r.Patterns.Count > 0)
                {
                    foreach (ItemGroupDefLite lite in r.Patterns)
                    {
                        var def = new ItemGroupDef { Frequency = Math.Max(1, lite.Frequency) };
                        foreach (int[] a in lite.Parts.Where(a => a != null && a.Length >= 1))
                        {
                            def.Parts.Add(new ItemPart { Id = (ushort)a[0], Z = a.Length > 1 ? a[1] : 0, Hue = (ushort)(a.Length > 2 ? a[2] : 0), Dx = a.Length > 3 ? a[3] : 0, Dy = a.Length > 4 ? a[4] : 0 });
                        }
                        if (def.Parts.Count > 0)
                        {
                            groups.Add(def);
                        }
                    }
                }
                ScatterSet own = OwnSet(r.ItemFile);
                if (own != null)
                {
                    groups.AddRange(own.Groups.Where(g => g.Parts.Count > 0 && g.Frequency > 0));
                }
                else if (!string.IsNullOrWhiteSpace(r.ItemFile))
                {
                    ItemFile file = rules.ItemFiles.FirstOrDefault(f => string.Equals(Path.GetFileName(f.Path ?? string.Empty), r.ItemFile, StringComparison.OrdinalIgnoreCase));
                    if (file == null || file.Groups.Count == 0)
                    {
                        if (groups.Count == 0 && string.IsNullOrWhiteSpace(r.Names))
                        {
                            missing.Add(r.ItemFile);
                        }
                    }
                    else
                    {
                        groups.AddRange(file.Groups.Where(g => g.Parts.Count > 0 && g.Frequency > 0));
                    }
                }
                if (!string.IsNullOrWhiteSpace(r.Names))
                {
                    List<ushort> found = ByName(r.Names);
                    if (found.Count == 0)
                    {
                        noNames.Add(r.Names);
                    }
                    foreach (ushort id in found)
                    {
                        groups.Add(new ItemGroupDef { Frequency = 1, Parts = { new ItemPart { Id = id } } });
                    }
                }
                if (groups.Count == 0)
                {
                    continue;
                }
                var pr = new Prepared { Rule = r, Groups = groups, Cumulative = new int[groups.Count], Big = new bool[groups.Count] };
                for (int k = 0; k < groups.Count; k++)
                {
                    pr.Total += groups[k].Frequency;
                    pr.Cumulative[k] = pr.Total;
                    pr.Big[k] = groups[k].Parts.Count > 1 || groups[k].Parts.Any(q => SafeHeight(q.Id) >= 12);
                }
                (byTerrain[(int)r.Terrain] ??= new List<Prepared>()).Add(pr);
            }

            int W = w.Width, H = w.Height;
            var occ = new bool[W * H];
            var cluster = new PerlinNoise(p.Seed + 61);
            double cs = Math.Max(4, s.ClusterSize);
            int seed = p.Seed;
            int placed = 0;
            bool full = w.Scale >= 0.999;
            for (int y = 0; y < H; y++)
            {
                if ((y & 63) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                }
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    WfTerrain t = w.Terrain[i];
                    if ((int)t >= WfTerrainInfo.Count || occ[i])
                    {
                        continue;
                    }
                    List<Prepared> list = byTerrain[(int)t];
                    if (list == null)
                    {
                        continue;
                    }
                    WfFlag fl = w.Flags[i];
                    if ((fl & (WfFlag.Road | WfFlag.Building | WfFlag.River | WfFlag.Bridge | WfFlag.Protected)) != 0)
                    {
                        continue;
                    }
                    double townFactor = (fl & WfFlag.Town) != 0 ? s.TownGardens : 1;
                    foreach (Rectangle dr in dense)
                    {
                        if (dr.Contains(x, y))
                        {
                            townFactor *= 2;
                        }
                    }
                    if (townFactor <= 0)
                    {
                        continue;
                    }
                    double cl = Math.Clamp((cluster.Fbm(x / w.Scale / cs, y / w.Scale / cs, 3, 0.5, 2) - 0.5) * 2.6 + 0.5, 0, 1);
                    for (int k = 0; k < list.Count; k++)
                    {
                        Prepared pr = list[k];
                        double density = pr.Rule.Density * s.DensityFactor * townFactor * (1 + pr.Rule.Clustering * (cl * 2 - 1) * 1.4);
                        if (WfMath.Rand01(seed + k * 7, x, y) >= density)
                        {
                            continue;
                        }
                        int pick = WfMath.Hash(seed + 99 + k, x, y) % pr.Total;
                        int g = Array.FindIndex(pr.Cumulative, c => pick < c);
                        ItemGroupDef def = pr.Groups[Math.Max(0, g)];
                        bool big = pr.Big[Math.Max(0, g)];
                        int sp = big ? Math.Max(0, pr.Rule.Spacing) : 0;
                        bool water = WfTerrainInfo.IsWater(pr.Rule.Terrain);
                        if (!Fits(w, occ, x, y, def, sp, water))
                        {
                            continue;
                        }
                        if (full)
                        {
                            foreach (ItemPart part in def.Parts)
                            {
                                w.Statics.Add(pr.Rule.FixedZ.HasValue
                                    ? new LayerStatic { X = x + part.Dx, Y = y + part.Dy, Dz = pr.Rule.FixedZ.Value + part.Z, Absolute = true, Id = part.Id, Hue = part.Hue }
                                    : new LayerStatic { X = x + part.Dx, Y = y + part.Dy, Dz = part.Z, Id = part.Id, Hue = part.Hue });
                            }
                        }
                        foreach (ItemPart part in def.Parts)
                        {
                            int j = (y + part.Dy) * W + x + part.Dx;
                            occ[j] = true;
                            w.Flags[j] |= WfFlag.Planted;
                        }
                        for (int dy = -sp; dy <= sp; dy++)
                        {
                            for (int dx = -sp; dx <= sp; dx++)
                            {
                                if (w.InBounds(x + dx, y + dy))
                                {
                                    occ[(y + dy) * W + x + dx] = true;
                                }
                            }
                        }
                        placed++;
                        break;
                    }
                }
            }
            // areas with an own scatter set of the studio (placed by the user: 'Meine Sets' / region 'Streu-Set setzen')
            foreach (WfFeature f in p.Features.Where(f => f.Enabled && f.Kind == WfFeatureKind.Region && f.RegionAction == WfRegionAction.Scatter))
            {
                ScatterSet set = OwnSet(f.ScatterSet);
                if (set == null)
                {
                    w.AddLog($"Streu-Fläche '{f.Name}': Set '{f.ScatterSet}' nicht gefunden (in Dragon: Pinsel 'Streuen').");
                    continue;
                }
                List<ItemGroupDef> defs = set.Groups.Where(g => g.Parts.Count > 0 && g.Frequency > 0).ToList();
                if (defs.Count == 0)
                {
                    continue;
                }
                int total = defs.Sum(g => g.Frequency);
                Rectangle rect = WfRegions.WorldRect(w, f);
                var rnd = new Random(p.Seed + f.SeedOffset + 977);
                double cx = rect.X + rect.Width / 2.0, cy = rect.Y + rect.Height / 2.0, rx = Math.Max(1, rect.Width / 2.0), ry = Math.Max(1, rect.Height / 2.0);
                int count = 0;
                for (int y = rect.Top; y < rect.Bottom; y++)
                {
                    for (int x = rect.Left; x < rect.Right; x++)
                    {
                        if (!w.InBounds(x, y) || !w.IsLand(y * W + x) || rnd.NextDouble() >= f.ScatterDensity)
                        {
                            continue;
                        }
                        if (f.RegionRound && ((x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry)) > 1)
                        {
                            continue;
                        }
                        int pick = rnd.Next(total);
                        ItemGroupDef def = defs[0];
                        foreach (ItemGroupDef g in defs)
                        {
                            if ((pick -= g.Frequency) < 0)
                            {
                                def = g;
                                break;
                            }
                        }
                        if (!Fits(w, occ, x, y, def, 0, false))
                        {
                            continue;
                        }
                        foreach (ItemPart part in def.Parts)
                        {
                            if (full)
                            {
                                w.Statics.Add(new LayerStatic { X = x + part.Dx, Y = y + part.Dy, Dz = part.Z, Id = part.Id, Hue = part.Hue });
                            }
                            int j = (y + part.Dy) * W + x + part.Dx;
                            occ[j] = true;
                            w.Flags[j] |= WfFlag.Planted;
                        }
                        count++;
                    }
                }
                placed += count;
                w.AddLog($"Streu-Fläche '{f.Name}' ({set.Name}): {count:N0} Teile.");
            }
            w.AddLog($"Bewuchs: {placed:N0} Pflanzen / Deko{(full ? string.Empty : " (Vorschau, nur Markierung)")}" +
                     (missing.Count > 0 ? " – Item-Dateien nicht in den Regeln: " + string.Join(", ", missing) : string.Empty) +
                     (noNames.Count > 0 && full ? " – keine TileData-Teile für: " + string.Join(" | ", noNames) + " (Client-Dateien geladen?)" : string.Empty));
        }

        private static int SafeHeight(ushort id)
        {
            try
            {
                return UoArtCache.ItemHeight(id);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static readonly Dictionary<string, List<ushort>> NameCache = new Dictionary<string, List<ushort>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Statics whose TileData name contains one of the words (whole words; no walls, roofs, doors).</summary>
        public static List<ushort> ByName(string names)
        {
            lock (NameCache)
            {
                if (NameCache.TryGetValue(names, out List<ushort> cached))
                {
                    return cached;
                }
                var words = names.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(q => q.Trim().ToLowerInvariant()).Where(q => q.Length > 0).ToList();
                var list = new List<ushort>();
                int last;
                try
                {
                    last = Math.Min(UoArtCache.MaxItemId, 0xFFFF);
                }
                catch (Exception)
                {
                    last = -1;
                }
                for (int id = 1; id <= last; id++)
                {
                    string name = UoArtCache.ItemName(id).Trim().ToLowerInvariant();
                    if (name.Length == 0)
                    {
                        continue;
                    }
                    bool match = false;
                    foreach (string word in words)
                    {
                        int at = name.IndexOf(word, StringComparison.Ordinal);
                        if (at >= 0 && (at == 0 || !char.IsLetter(name[at - 1])) && (at + word.Length == name.Length || !char.IsLetter(name[at + word.Length]) || name[at + word.Length] == 's'))
                        {
                            match = true;
                            break;
                        }
                    }
                    if (!match || !WfValid.Static((ushort)id) || LooksLikeFloor(id))
                    {
                        continue;
                    }
                    try
                    {
                        if (UoArtCache.ItemHas(id, Ultima.TileFlag.Wall) || UoArtCache.ItemHas(id, Ultima.TileFlag.Roof) || UoArtCache.ItemHas(id, Ultima.TileFlag.Door)
                            || UoArtCache.ItemHas(id, Ultima.TileFlag.Surface) || !UoArtCache.IsValidStatic(id))
                        {
                            continue;
                        }
                    }
                    catch (Exception)
                    {
                        // no tiledata flags: keep it
                    }
                    list.Add((ushort)id);
                }
                NameCache[names] = list;
                return list;
            }
        }

        /// <summary>A static whose picture is a full ground diamond (44 px wide, at most 44 high) – a floor piece, not a plant / stone.</summary>
        private static bool LooksLikeFloor(int id)
        {
            try
            {
                System.Drawing.Bitmap b = UoArtCache.Static(id, 0);
                return b != null && b.Width >= 42 && b.Width <= 46 && b.Height <= 46;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool Fits(WfWorld w, bool[] occ, int x, int y, ItemGroupDef def, int spacing, bool water)
        {
            int W = w.Width;
            foreach (ItemPart part in def.Parts)
            {
                int xx = x + part.Dx, yy = y + part.Dy;
                if (!w.InBounds(xx, yy))
                {
                    return false;
                }
                int j = yy * W + xx;
                if (occ[j] || (water ? w.Terrain[j] != WfTerrain.Shelf && w.Terrain[j] != WfTerrain.DeepWater : !w.IsLand(j))
                    || (w.Flags[j] & (WfFlag.Road | WfFlag.Building | WfFlag.River | WfFlag.Bridge)) != 0)
                {
                    return false;
                }
            }
            for (int dy = -spacing; dy <= spacing; dy++)
            {
                for (int dx = -spacing; dx <= spacing; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (!w.InBounds(xx, yy))
                    {
                        continue;
                    }
                    int j = yy * W + xx;
                    if (occ[j] || (w.Flags[j] & (WfFlag.Road | WfFlag.Building)) != 0)
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }

    internal static class WfDungeons
    {
        public static void Run(WfProject p, WfWorld w, CancellationToken cancel)
        {
            WfDungeonSettings s = p.Dungeons;
            int caves = CaveEntrances(p, w);
            int dungeons = 0;
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (f.Enabled && f.Kind == WfFeatureKind.DungeonArea)
                {
                    cancel.ThrowIfCancellationRequested();
                    dungeons += DungeonArea(p, w, f, p.Seed + fi * 211);
                }
            }
            w.AddLog($"Höhlen & Dungeons: {caves} Höhleneingänge, {dungeons} Dungeons");
        }

        private static int CaveEntrances(WfProject p, WfWorld w)
        {
            int want = p.Dungeons.CaveEntrances;
            if (want <= 0)
            {
                return 0;
            }
            int W = w.Width, H = w.Height;
            var cand = new List<int>();
            for (int y = 1; y < H - 3; y++)
            {
                for (int x = 1; x < W - 3; x++)
                {
                    int i = y * W + x;
                    if (w.Terrain[i] != WfTerrain.Rock || w.Terrain[i + 1] != WfTerrain.Rock || w.Terrain[i + W] != WfTerrain.Rock || w.Terrain[i + W + 1] != WfTerrain.Rock)
                    {
                        continue;
                    }
                    // the mountain side faces south or east: walkable land in front
                    bool south = Walkable(w, i + 2 * W) && Walkable(w, i + 2 * W + 1);
                    bool east = Walkable(w, i + 2) && Walkable(w, i + W + 2);
                    bool back = w.Terrain[i - W] == WfTerrain.Rock && w.Terrain[i - 1] == WfTerrain.Rock;
                    if ((south || east) && back)
                    {
                        cand.Add(i);
                    }
                }
            }
            var rnd = new Random(p.Seed + 71);
            var chosen = new List<int>();
            double minDist = Math.Max(20, Math.Sqrt((double)W * H / Math.Max(1, want)) * 0.5);
            for (int attempt = 0; attempt < want * 60 && chosen.Count < want && cand.Count > 0; attempt++)
            {
                int c = cand[rnd.Next(cand.Count)];
                if (chosen.All(q => Math.Abs(q % W - c % W) + Math.Abs(q / W - c / W) > minDist))
                {
                    chosen.Add(c);
                    foreach (int j in new[] { c, c + 1, c + W, c + W + 1 })
                    {
                        w.Terrain[j] = WfTerrain.CaveEntrance;
                        w.Flags[j] |= WfFlag.Protected;
                    }
                }
            }
            return chosen.Count;
        }

        private static bool Walkable(WfWorld w, int i) =>
            i >= 0 && i < w.Terrain.Length && w.IsLand(i) && !WfTerrainInfo.IsMountain(w.Terrain[i]) && w.Terrain[i] != WfTerrain.Lava
            && w.Terrain[i] != WfTerrain.CaveEntrance;

        private static int DungeonArea(WfProject p, WfWorld w, WfFeature f, int seed)
        {
            WfDungeonSettings s = p.Dungeons;
            Rectangle r = f.Bounds;
            var area = Rectangle.Intersect(new Rectangle((int)(r.X * w.Scale), (int)(r.Y * w.Scale), (int)Math.Ceiling(r.Width * w.Scale), (int)Math.Ceiling(r.Height * w.Scale)),
                new Rectangle(0, 0, w.Width, w.Height));
            if (area.Width < 8 || area.Height < 8)
            {
                return 0;
            }
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = y * w.Width + x;
                    w.Terrain[i] = WfTerrain.Void;
                    w.Alt[i] = s.FloorAltitude;
                    w.Flags[i] = WfFlag.Protected;
                    w.Owner[i] = -1;
                }
            }
            int size = w.S(Math.Max(24, s.DungeonSize), 8);
            int cols = Math.Max(1, area.Width / (size + w.S(8))), rows = Math.Max(1, area.Height / (size + w.S(8)));
            var rnd = new Random(seed);
            int made = 0;
            for (int k = 0; k < Math.Min(f.Dungeons, cols * rows); k++)
            {
                int cx = k % cols, cy = k / cols;
                int ox = area.Left + cx * area.Width / cols + w.S(4), oy = area.Top + cy * area.Height / rows + w.S(4);
                var ds = new DungeonSettings
                {
                    Layout = DungeonLayout.Corridors, Rooms = Math.Max(2, s.Rooms), RoomMin = w.S(s.RoomMin, 3), RoomMax = w.S(s.RoomMax, 4),
                    CorridorWidth = w.S(s.CorridorWidth, 1), Loops = 20, Seed = seed + k
                };
                DungeonPlan plan;
                try
                {
                    plan = Builders.Plan(size, size, ds, new Random(seed + k * 7));
                }
                catch (Exception)
                {
                    continue;
                }
                for (int y = 0; y < plan.H; y++)
                {
                    for (int x = 0; x < plan.W; x++)
                    {
                        int mx = ox + x, my = oy + y;
                        if (plan.Floor(x, y) && area.Contains(mx, my))
                        {
                            int i = my * w.Width + mx;
                            w.Terrain[i] = WfTerrain.DungeonFloor;
                            w.Alt[i] = s.FloorAltitude;
                        }
                    }
                }
                made++;
            }
            return made;
        }
    }
}
