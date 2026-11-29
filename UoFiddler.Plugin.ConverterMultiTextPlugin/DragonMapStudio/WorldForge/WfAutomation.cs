// /***************************************************************************
//  *
//  * WorldForge – automation for the quick bar:
//  *   · population patterns ("Besetzung"): which statics stand on which ground how dense / how clustered,
//  *     learned from a marked area and placed again in another area (forest, bushes, rocks, seaweed …),
//  *   · the list of patterns (corrections + populations), which of them WorldForge applies after every build,
//  *   · export of all patterns with a readable overview (to send them),
//  *   · see-through statics: a single static gets a copy of its graphic with the tiledata flag Translucent.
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
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using Ultima;
using UoFiddler.Plugin.ConverterMultiTextPlugin.Class.UoStudio;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    /// <summary>One set of statics that stands on a tile (id, z above the land, hue) and how often it was seen.</summary>
    public sealed class WfCombo
    {
        public List<int[]> Statics { get; set; } = new List<int[]>();
        public int Count { get; set; }
    }

    /// <summary>Population of one ground kind: chance of a tile being occupied (by occupied neighbours west + north: 0, 1, 2) and the sets.</summary>
    public sealed class WfPopulationRule
    {
        public string Ground { get; set; }
        public int Tiles { get; set; }
        public double[] Chance { get; set; } = new double[3];
        public List<WfCombo> Combos { get; set; } = new List<WfCombo>();
    }

    public sealed class WfPopulationPattern
    {
        public string Name { get; set; } = "Besetzung";
        public string Source { get; set; } = string.Empty;
        public DateTime Created { get; set; } = DateTime.Now;

        /// <summary>All static ids of the pattern ('replace' removes only these before placing).</summary>
        public List<int> Ids { get; set; } = new List<int>();

        public List<WfPopulationRule> Rules { get; set; } = new List<WfPopulationRule>();

        public static string Folder => Path.Combine(WfProject.Folder, "Besetzung");

        public string Save()
        {
            Directory.CreateDirectory(Folder);
            string safe = string.Concat((Name ?? "Besetzung").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Path.Combine(Folder, safe + ".wfbesetzung.json");
            File.WriteAllText(path, JsonSerializer.Serialize(this));
            return path;
        }

        public static WfPopulationPattern Load(string path) => JsonSerializer.Deserialize<WfPopulationPattern>(File.ReadAllText(path));

        public static List<string> All()
        {
            Directory.CreateDirectory(Folder);
            return Directory.GetFiles(Folder, "*.wfbesetzung.json").OrderBy(f => f).ToList();
        }
    }

    public static class WfPopulation
    {
        private static bool IsWaterStatic(int id) => id >= 0x1797 && id <= 0x17B2;

        private static List<StaticItem> Plants(MapData map, int x, int y) => map.StaticsAt(x, y).Where(s => !IsWaterStatic(s.Id)).ToList();

        /// <summary>Learns, per ground kind of the area, how dense and how clustered the statics stand and which sets occur.</summary>
        public static WfPopulationPattern Learn(MapData map, Rectangle area, string name, out string report)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var p = new WfPopulationPattern { Name = name };
            var tiles = new Dictionary<string, int[]>();      // ground → tiles by k
            var occ = new Dictionary<string, int[]>();        // ground → occupied by k
            var combos = new Dictionary<string, Dictionary<string, WfCombo>>();
            var ids = new HashSet<int>();
            bool Occupied(int x, int y) => area.Contains(x, y) && Plants(map, x, y).Count > 0;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    string g = WfCorrection.GroundOf(map.LandId(x, y));
                    int k = (Occupied(x - 1, y) ? 1 : 0) + (Occupied(x, y - 1) ? 1 : 0);
                    if (!tiles.TryGetValue(g, out int[] t))
                    {
                        tiles[g] = t = new int[3];
                        occ[g] = new int[3];
                        combos[g] = new Dictionary<string, WfCombo>();
                    }
                    t[k]++;
                    List<StaticItem> plants = Plants(map, x, y);
                    if (plants.Count == 0)
                    {
                        continue;
                    }
                    occ[g][k]++;
                    int z0 = map.LandZ(x, y);
                    var set = plants.OrderBy(s => s.Id).ThenBy(s => s.Z).Select(s => new[] { (int)s.Id, s.Z - z0, (int)s.Hue }).ToList();
                    string key = string.Join(",", set.Select(q => $"{q[0]}@{q[1]}h{q[2]}"));
                    if (!combos[g].TryGetValue(key, out WfCombo c))
                    {
                        combos[g][key] = c = new WfCombo { Statics = set };
                    }
                    c.Count++;
                    foreach (StaticItem s in plants)
                    {
                        ids.Add(s.Id);
                    }
                }
            }
            foreach (var kv in tiles)
            {
                int all = kv.Value.Sum();
                int[] o = occ[kv.Key];
                if (all < 8 || o.Sum() == 0)
                {
                    continue;
                }
                var rule = new WfPopulationRule { Ground = kv.Key, Tiles = all };
                double mean = (double)o.Sum() / all;
                for (int k = 0; k < 3; k++)
                {
                    // few samples: lean towards the mean of the ground
                    rule.Chance[k] = (o[k] + mean * 4) / (kv.Value[k] + 4.0);
                }
                rule.Combos = combos[kv.Key].Values.OrderByDescending(c => c.Count).Take(60).ToList();
                p.Rules.Add(rule);
            }
            p.Ids = ids.OrderBy(i => i).ToList();
            report = $"{p.Rules.Count} Böden, {p.Rules.Sum(r => r.Combos.Count)} Static-Sätze, " +
                     string.Join(", ", p.Rules.OrderByDescending(r => r.Tiles).Take(6).Select(r => $"{r.Ground}: {r.Chance.Average() * 100:0}%"));
            return p;
        }

        /// <summary>Places the learned statics on empty tiles of the same ground ('replace': first removes statics of the pattern).</summary>
        public static (List<StaticChange> statics, int tiles) Plan(WfPopulationPattern p, MapData map, Rectangle area, int seed, bool replace)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var rules = p.Rules.ToDictionary(r => r.Ground);
            var ids = new HashSet<int>(p.Ids);
            var rng = new Random(seed);
            var statics = new List<StaticChange>();
            var occupied = new bool[area.Width * area.Height];
            int tiles = 0;
            bool Occ(int x, int y) => area.Contains(x, y) && occupied[(y - area.Y) * area.Width + x - area.X];
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = (y - area.Y) * area.Width + x - area.X;
                    List<StaticItem> plants = Plants(map, x, y);
                    bool known = rules.TryGetValue(WfCorrection.GroundOf(map.LandId(x, y)), out WfPopulationRule r);
                    var removed = new List<StaticItem>();
                    if (known && replace)
                    {
                        removed = plants.Where(s => ids.Contains(s.Id)).ToList();
                        plants = plants.Except(removed).ToList();
                    }
                    if (!known || plants.Count > 0)
                    {
                        occupied[i] = plants.Count > 0;
                        continue;
                    }
                    int k = (Occ(x - 1, y) ? 1 : 0) + (Occ(x, y - 1) ? 1 : 0);
                    bool place = rng.NextDouble() < r.Chance[k] && r.Combos.Count > 0;
                    if (place)
                    {
                        int total = r.Combos.Sum(c => c.Count), pick = rng.Next(total);
                        WfCombo combo = r.Combos[0];
                        foreach (WfCombo c in r.Combos)
                        {
                            if ((pick -= c.Count) < 0)
                            {
                                combo = c;
                                break;
                            }
                        }
                        int z0 = map.LandZ(x, y);
                        bool same = removed.Count == combo.Statics.Count &&
                                    removed.OrderBy(s => s.Id).ThenBy(s => s.Z).Select(s => (s.Id, s.Z - z0)).SequenceEqual(combo.Statics.Select(q => ((ushort)q[0], q[1])));
                        if (!same)
                        {
                            statics.AddRange(removed.Select(MapData.Remove));
                            foreach (int[] q in combo.Statics)
                            {
                                statics.Add(MapData.Add(new StaticItem { Id = (ushort)q[0], X = x, Y = y, Z = Math.Clamp(z0 + q[1], -128, 127), Hue = (ushort)q[2] }));
                            }
                            tiles++;
                        }
                        occupied[i] = true;
                    }
                    else if (removed.Count > 0)
                    {
                        statics.AddRange(removed.Select(MapData.Remove));
                        tiles++;
                    }
                }
            }
            return (statics, tiles);
        }
    }

    public enum WfAutoKind
    {
        Correction,
        Population,
        HeightProfile,
        RingProfile
    }

    /// <summary>One pattern file in the quick bar list.</summary>
    public sealed class WfAutoItem
    {
        public string File { get; set; }
        public WfAutoKind Kind { get; set; }
        public bool Active { get; set; }

        public string Name => Path.GetFileName(File).Replace(".wfkorrektur.json", string.Empty).Replace(".wfbesetzung.json", string.Empty).Replace(".wfhoehen.json", string.Empty).Replace(".txt", string.Empty);

        public string KindText => Kind == WfAutoKind.Population ? "Besetzung" : Kind == WfAutoKind.HeightProfile ? "Höhenprofil" : Kind == WfAutoKind.RingProfile ? "Ring-Profil" : "Korrektur";

        public override string ToString() => (Active ? "✔ " : "   ") + KindText + " · " + Name;
    }

    /// <summary>Height of one ground kind in one row from the shore (+1, +2 … on land; −1, −2 … under water statics).</summary>
    public sealed class WfHeightRow
    {
        public string Ground { get; set; }
        public int Distance { get; set; }
        public int Z { get; set; }
        public int Count { get; set; }
    }

    /// <summary>Coast in layers: the height per row from the shore line, learned from a hand-made example.</summary>
    public sealed class WfHeightPattern
    {
        public string Name { get; set; } = "Höhenprofil";
        public string Source { get; set; } = string.Empty;
        public DateTime Created { get; set; } = DateTime.Now;
        public int MaxDistance { get; set; }
        public List<WfHeightRow> Rows { get; set; } = new List<WfHeightRow>();

        public static string Folder => Path.Combine(WfProject.Folder, "Hoehenprofile");

        public string Save(string folder = null)
        {
            folder ??= Folder;
            Directory.CreateDirectory(folder);
            string safe = string.Concat((Name ?? "Hoehenprofil").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Path.Combine(folder, safe + ".wfhoehen.json");
            File.WriteAllText(path, JsonSerializer.Serialize(this));
            return path;
        }

        public static WfHeightPattern Load(string path) => JsonSerializer.Deserialize<WfHeightPattern>(File.ReadAllText(path));

        public static List<string> All()
        {
            Directory.CreateDirectory(Folder);
            return Directory.GetFiles(Folder, "*.wfhoehen.json").OrderBy(f => f).ToList();
        }
    }

    public static class WfHeightProfile
    {
        private const int Reach = 16;

        private static bool WaterItem(int id) => id >= 0x1796 && id <= 0x17B2;

        /// <summary>0 = land, 1 = shallow (land under water statics), 2 = deep (water land tile).</summary>
        private static int Kind(MapData map, int x, int y)
        {
            ushort land = map.LandId(x, y);
            if (WfCorrection.GroundOf(land) == "W")
            {
                return 2;
            }
            return map.StaticsAt(x, y).Any(s => WaterItem(s.Id)) ? 1 : 0;
        }

        /// <summary>Signed distance to the shore line: land +1 … +Reach, under water statics −1 … −Reach, 0 = too far / deep water.</summary>
        public static int[] Distances(MapData map, Rectangle area)
        {
            Rectangle wide = Rectangle.Intersect(Rectangle.Inflate(area, Reach + 1, Reach + 1), new Rectangle(0, 0, map.Width, map.Height));
            int w = wide.Width, h = wide.Height;
            var kind = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    kind[y * w + x] = Kind(map, wide.X + x, wide.Y + y);
                }
            }
            var dist = new int[w * h];
            var queue = new Queue<int>();
            // seeds: tiles next to the other side (land next to water / water next to land), 8 neighbours
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool land = kind[y * w + x] == 0;
                    bool edge = false;
                    for (int dy = -1; dy <= 1 && !edge; dy++)
                    {
                        for (int dx = -1; dx <= 1 && !edge; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if ((dx != 0 || dy != 0) && nx >= 0 && ny >= 0 && nx < w && ny < h && (kind[ny * w + nx] == 0) != land)
                            {
                                edge = true;
                            }
                        }
                    }
                    if (edge)
                    {
                        dist[y * w + x] = land ? 1 : -1;
                        queue.Enqueue(y * w + x);
                    }
                }
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % w, y = i / w, d = dist[i];
                if (Math.Abs(d) >= Reach)
                {
                    continue;
                }
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                        {
                            continue;
                        }
                        int n = ny * w + nx;
                        if (dist[n] != 0 || (kind[n] == 0) != (d > 0))
                        {
                            continue;
                        }
                        dist[n] = d > 0 ? d + 1 : d - 1;
                        queue.Enqueue(n);
                    }
                }
            }
            var result = new int[area.Width * area.Height];
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = (y - wide.Y) * w + x - wide.X;
                    result[(y - area.Y) * area.Width + x - area.X] = kind[i] == 2 ? 0 : dist[i];
                }
            }
            return result;
        }

        private static int Median(List<int> v)
        {
            v.Sort();
            return v[v.Count / 2];
        }

        /// <summary>Learns the height per ground kind and row from the shore (median) from a hand-made coast.</summary>
        public static WfHeightPattern Learn(MapData map, Rectangle area, string name, out string report)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            int[] d = Distances(map, area);
            var byKey = new Dictionary<(string g, int d), List<int>>();
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int dist = d[(y - area.Y) * area.Width + x - area.X];
                    if (dist == 0)
                    {
                        continue;
                    }
                    int z = map.LandZ(x, y);
                    foreach (string g in new[] { WfCorrection.GroundOf(map.LandId(x, y)), "*" })
                    {
                        if (!byKey.TryGetValue((g, dist), out List<int> list))
                        {
                            byKey[(g, dist)] = list = new List<int>();
                        }
                        list.Add(z);
                    }
                }
            }
            var p = new WfHeightPattern { Name = name };
            foreach (var kv in byKey.Where(k => k.Value.Count >= 3).OrderBy(k => k.Key.g).ThenBy(k => k.Key.d))
            {
                p.Rows.Add(new WfHeightRow { Ground = kv.Key.g, Distance = kv.Key.d, Z = Median(kv.Value), Count = kv.Value.Count });
            }
            p.MaxDistance = p.Rows.Count == 0 ? 0 : p.Rows.Max(r => Math.Abs(r.Distance));
            var all = p.Rows.Where(r => r.Ground == "*").OrderBy(r => r.Distance).ToList();
            report = $"{p.Rows.Count} Reihen (bis {p.MaxDistance} vom Ufer). Alle Böden: " + string.Join("  ", all.Select(r => $"{r.Distance:+0;-0}:{r.Z}"));
            return p;
        }

        /// <summary>Sets the land heights of the area row by row like the profile; plants go with the land, water statics stay.</summary>
        public static (List<StaticChange> statics, List<LandChange> land, int tiles) Plan(WfHeightPattern p, MapData map, Rectangle area)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var rows = p.Rows.ToDictionary(r => (r.Ground, r.Distance), r => r.Z);
            int[] d = Distances(map, area);
            var statics = new List<StaticChange>();
            var land = new List<LandChange>();
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int dist = d[(y - area.Y) * area.Width + x - area.X];
                    if (dist == 0)
                    {
                        continue;
                    }
                    if (!rows.TryGetValue((WfCorrection.GroundOf(map.LandId(x, y)), dist), out int z) && !rows.TryGetValue(("*", dist), out z))
                    {
                        continue;
                    }
                    int i = y * map.Width + x;
                    int old = map.Z[i];
                    if (old == z)
                    {
                        continue;
                    }
                    land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = map.Tiles[i], NewZ = (sbyte)Math.Clamp(z, -128, 127) });
                    int dz = z - old;
                    statics.AddRange(map.StaticsAt(x, y).Where(s => !WaterItem(s.Id) && !UoArtCache.ItemIsWet(s.Id)).ToList()
                        .Select(s => MapData.Modify(s, a => a.Z = Math.Clamp(a.Z + dz, -128, 127))));
                }
            }
            return (statics, land, land.Count);
        }
    }

    public static class WfAutomation
    {
        private static string ActiveFile => Path.Combine(WfProject.Folder, "automatik-aktiv.txt");

        private static HashSet<string> ActiveNames()
        {
            try
            {
                return File.Exists(ActiveFile)
                    ? new HashSet<string>(File.ReadAllLines(ActiveFile).Select(l => l.Trim()).Where(l => l.Length > 0), StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        public static List<WfAutoItem> All()
        {
            HashSet<string> active = ActiveNames();
            return WfCorrectionPattern.All().Select(f => new WfAutoItem { File = f, Kind = WfAutoKind.Correction })
                .Concat(WfPopulationPattern.All().Select(f => new WfAutoItem { File = f, Kind = WfAutoKind.Population }))
                .Concat(WfHeightPattern.All().Select(f => new WfAutoItem { File = f, Kind = WfAutoKind.HeightProfile }))
                .Concat(Core.RingProfile.Names().Select(n => new WfAutoItem { File = Path.Combine(Core.RingProfile.Folder, n + ".txt"), Kind = WfAutoKind.RingProfile }))
                .Select(i =>
                {
                    i.Active = active.Contains(Path.GetFileName(i.File));
                    return i;
                }).ToList();
        }

        public static void SetActive(WfAutoItem item, bool on)
        {
            HashSet<string> active = ActiveNames();
            string name = Path.GetFileName(item.File);
            if (on)
            {
                active.Add(name);
            }
            else
            {
                active.Remove(name);
            }
            Directory.CreateDirectory(WfProject.Folder);
            File.WriteAllLines(ActiveFile, active.OrderBy(n => n));
            item.Active = on;
        }

        /// <summary>Changes of one pattern for the area (as one undo step).</summary>
        public static (List<StaticChange> statics, List<LandChange> land, int tiles, string name) Plan(WfAutoItem item, MapData map, Rectangle area, int seed)
        {
            if (item.Kind == WfAutoKind.Population)
            {
                WfPopulationPattern p = WfPopulationPattern.Load(item.File);
                var (statics, tiles) = WfPopulation.Plan(p, map, area, seed, false);
                return (statics, new List<LandChange>(), tiles, p.Name);
            }
            if (item.Kind == WfAutoKind.HeightProfile)
            {
                WfHeightPattern h = WfHeightPattern.Load(item.File);
                var (hs, hl, ht) = WfHeightProfile.Plan(h, map, area);
                return (hs, hl, ht, h.Name);
            }
            if (item.Kind == WfAutoKind.RingProfile)
            {
                Core.RingProfile r = Core.RingProfile.FromText(File.ReadAllText(item.File));
                var (rs, rl, rt, _) = r.Plan(map, area);
                return (rs, rl, rt, r.Name);
            }
            WfCorrectionPattern c = WfCorrectionPattern.Load(item.File);
            var (s, l, t) = WfCorrection.Plan(c, map, area);
            return (s, l, t, c.Name);
        }

        /// <summary>Applies all patterns marked 'use with WorldForge' one after another; returns the changed tiles.</summary>
        public static HashSet<int> ApplyActive(MapData map, Rectangle area, int seed, Action<string> log)
        {
            var changed = new HashSet<int>();
            foreach (WfAutoItem item in All().Where(i => i.Active))
            {
                try
                {
                    var (statics, land, tiles, name) = Plan(item, map, area, seed);
                    map.Apply(statics, land);
                    foreach (StaticChange c in statics)
                    {
                        StaticItem s = c.Before ?? c.After;
                        changed.Add(s.Y * map.Width + s.X);
                    }
                    foreach (LandChange l in land)
                    {
                        changed.Add(l.Index);
                    }
                    log?.Invoke($"Automatik '{name}': {tiles} Tiles angepasst.");
                }
                catch (Exception ex)
                {
                    log?.Invoke($"Automatik '{item.Name}' übersprungen: {ex.Message}");
                }
            }
            return changed;
        }

        /// <summary>Readable text of a pattern (for the export and to check what was learned).</summary>
        public static string Describe(WfAutoItem item)
        {
            var sb = new StringBuilder();
            if (item.Kind == WfAutoKind.RingProfile)
            {
                sb.AppendLine("RING-PROFIL " + Path.GetFileName(item.File));
                sb.AppendLine(File.ReadAllText(item.File));
            }
            else if (item.Kind == WfAutoKind.HeightProfile)
            {
                WfHeightPattern h = WfHeightPattern.Load(item.File);
                sb.AppendLine($"HÖHENPROFIL '{h.Name}'  ({h.Created:yyyy-MM-dd HH:mm}, {h.Source})");
                sb.AppendLine("  Reihe vom Ufer: +1 = erste Land-Reihe, −1 = erste Reihe unter Wasser-Statics → Höhe (Median, Anzahl Tiles)");
                foreach (var g in h.Rows.GroupBy(r => r.Ground).OrderBy(g => g.Key == "*" ? "" : g.Key))
                {
                    sb.AppendLine($"  Boden {(g.Key == "*" ? "alle" : g.Key)}: " + string.Join("  ", g.OrderBy(r => r.Distance).Select(r => $"{r.Distance:+0;-0}→{r.Z} ({r.Count})")));
                }
            }
            else if (item.Kind == WfAutoKind.Population)
            {
                WfPopulationPattern p = WfPopulationPattern.Load(item.File);
                sb.AppendLine($"BESETZUNG '{p.Name}'  ({p.Created:yyyy-MM-dd HH:mm}, {p.Source})");
                foreach (WfPopulationRule r in p.Rules.OrderByDescending(r => r.Tiles))
                {
                    sb.AppendLine($"  Boden {r.Ground}: {r.Tiles} Tiles, belegt {r.Chance[0] * 100:0}% / {r.Chance[1] * 100:0}% / {r.Chance[2] * 100:0}% (0/1/2 belegte Nachbarn)");
                    foreach (WfCombo c in r.Combos.Take(12))
                    {
                        sb.AppendLine($"     {c.Count,5}×  " + string.Join("  ", c.Statics.Select(q => $"{q[0]:x4}{(q[1] != 0 ? $"@{q[1]:+0;-0}" : string.Empty)}{(q[2] != 0 ? $" h{q[2]}" : string.Empty)}")));
                    }
                }
            }
            else
            {
                WfCorrectionPattern p = WfCorrectionPattern.Load(item.File);
                sb.AppendLine($"KORREKTUR '{p.Name}'  ({p.Created:yyyy-MM-dd HH:mm}, {p.Source})");
                sb.AppendLine("  betroffene Statics: " + string.Join(" ", p.RelevantIds.Select(i => i.ToString("x4"))));
                sb.AppendLine("  Lage = Boden | Wasser-Richtungen (Bits NW N NO O SO S SW W) | Statics@Höhe über Land  →  Änderung");
                foreach (WfCorrectionRule r in p.Rules.OrderByDescending(r => r.Count))
                {
                    string to = (r.LandDz != 0 ? $"Land {r.LandDz:+0;-0} " : string.Empty) + (r.NewLand >= 0 ? $"Textur {r.NewLand:x4} " : string.Empty) +
                                "Statics " + (r.Statics.Count == 0 ? "keine" : string.Join(" ", r.Statics.Select(q => $"{q[0]:x4}@{q[1]:+0;-0}")));
                    sb.AppendLine($"  {r.Count,4}×  {r.Key,-40} → {to}");
                }
            }
            return sb.ToString();
        }

        /// <summary>ZIP with all patterns, the active list, the quick bar settings and an overview text.</summary>
        public static string Export()
        {
            string folder = Path.Combine(WfProject.Folder, "Export");
            Directory.CreateDirectory(folder);
            string zip = Path.Combine(folder, $"automatik_{DateTime.Now:yyyyMMdd_HHmmss}.zip");
            var overview = new StringBuilder();
            overview.AppendLine($"WorldForge – Automatik-Muster {DateTime.Now:yyyy-MM-dd HH:mm}");
            overview.AppendLine();
            using (ZipArchive z = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                foreach (WfAutoItem item in All())
                {
                    z.CreateEntryFromFile(item.File, (item.Kind == WfAutoKind.Population ? "Besetzung/" : item.Kind == WfAutoKind.HeightProfile ? "Hoehenprofile/" : item.Kind == WfAutoKind.RingProfile ? "Ringprofile/" : "Korrekturen/") + Path.GetFileName(item.File));
                    try
                    {
                        overview.AppendLine((item.Active ? "[bei WorldForge aktiv] " : string.Empty) + Describe(item));
                    }
                    catch (Exception ex)
                    {
                        overview.AppendLine($"{item.Name}: nicht lesbar ({ex.Message})");
                    }
                }
                foreach (string f in new[] { ActiveFile, Path.Combine(WfProject.Folder, "schnellleiste.json"), WfSeeThrough.MapFile })
                {
                    if (File.Exists(f))
                    {
                        z.CreateEntryFromFile(f, Path.GetFileName(f));
                    }
                }
                ZipArchiveEntry e = z.CreateEntry("uebersicht.txt");
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(true)))
                {
                    w.Write(overview.ToString());
                }
            }
            return zip;
        }
    }

    /// <summary>
    /// See-through single statics. The client draws an item see-through only when its tiledata has the flag Translucent – for
    /// every copy of that id. So a single static gets a "twin": a free item id with the same graphic and tiledata plus Translucent.
    /// </summary>
    public static class WfSeeThrough
    {
        public static string MapFile => Path.Combine(WfProject.Folder, "durchsichtig.json");

        private static readonly object Sync = new object();

        private static Dictionary<int, int> _twins;

        private static Dictionary<int, int> Twins
        {
            get
            {
                if (_twins == null)
                {
                    try
                    {
                        _twins = File.Exists(MapFile) ? JsonSerializer.Deserialize<Dictionary<int, int>>(File.ReadAllText(MapFile)) : null;
                    }
                    catch (Exception)
                    {
                        _twins = null;
                    }
                    _twins ??= new Dictionary<int, int>();
                }
                return _twins;
            }
        }

        private static void SaveMap()
        {
            Directory.CreateDirectory(WfProject.Folder);
            File.WriteAllText(MapFile, JsonSerializer.Serialize(Twins));
        }

        /// <summary>True when art / tiledata were changed and still have to be saved.</summary>
        public static bool Unsaved { get; private set; }

        private static bool Usable(int id) => id >= 0 && id < TileData.ItemTable.Length && Art.IsValidStatic(id);

        /// <summary>The see-through id for 'id' (itself when it is already see-through); creates a twin when needed.</summary>
        public static int TwinOf(int id, out string note)
        {
            note = null;
            if (UoArtCache.IsTranslucent(id))
            {
                return id;
            }
            if (Twins.TryGetValue(id, out int known) && Usable(known) && UoArtCache.IsTranslucent(known))
            {
                return known;
            }
            Bitmap art = Art.GetStatic(id);
            if (art == null)
            {
                note = $"{id:x4}: keine Grafik.";
                return -1;
            }
            int top = Math.Min(Math.Min(Art.GetMaxItemId(), TileData.ItemTable.Length - 1), 0xFFFF);
            int free = -1;
            var used = new HashSet<int>(Twins.Values);
            for (int i = top; i > 0x1000; i--)
            {
                if (!used.Contains(i) && !Art.IsValidStatic(i) && string.IsNullOrWhiteSpace(TileData.ItemTable[i].Name))
                {
                    free = i;
                    break;
                }
            }
            if (free < 0)
            {
                note = "Kein freier Platz in Art / TileData für eine durchsichtige Kopie.";
                return -1;
            }
            Art.ReplaceStatic(free, new Bitmap(art));
            ItemData d = TileData.ItemTable[id];
            d.Flags |= TileFlag.Translucent;
            string name = (d.Name ?? string.Empty).Trim();
            d.Name = (name.Length > 0 ? name : "water") + " translucent";
            if (d.Name.Length > 20)
            {
                d.Name = d.Name.Substring(0, 20);
            }
            TileData.ItemTable[free] = d;
            StudioUi.MarkChanged("Art");
            StudioUi.MarkChanged("TileData");
            // only the pictures of the new copy – clearing everything would also throw away the pictures the CGI view draws right now
            UoArtCache.Forget(free, id);
            Twins[id] = free;
            SaveMap();
            CoastBuilder.ClearCache();
            Unsaved = true;
            note = $"Durchsichtige Kopie {id:x4} → {free:x4} angelegt (Art + TileData, noch nicht gespeichert).";
            return free;
        }

        /// <summary>The see-through twin of 'id' if one was made already (never creates one – safe in a build), else 'id'.</summary>
        public static int KnownTwin(int id)
        {
            try
            {
                lock (Sync)
                {
                    return Twins.TryGetValue(id, out int t) && Usable(t) ? t : id;
                }
            }
            catch (Exception)
            {
                return id;
            }
        }

        /// <summary>Like OriginalOf, but never throws.</summary>
        public static int OriginalOfSafe(int id)
        {
            try
            {
                lock (Sync)
                {
                    return OriginalOf(id);
                }
            }
            catch (Exception)
            {
                return id;
            }
        }

        /// <summary>Makes see-through twins for all ids (e.g. all water statics 1797–17ac); returns how many are new.</summary>
        public static int EnsureTwins(IEnumerable<int> ids, List<string> notes)
        {
            int made = 0;
            foreach (int id in ids)
            {
                bool had = UoArtCache.IsTranslucent(id) || (Twins.TryGetValue(id, out int t) && Usable(t));
                int twin = TwinOf(id, out string note);
                if (twin >= 0 && !had)
                {
                    made++;
                }
                if (note != null && twin < 0)
                {
                    notes?.Add(note);
                }
            }
            return made;
        }

        /// <summary>The original id of a twin (or the id itself).</summary>
        public static int OriginalOf(int id)
        {
            foreach (var kv in Twins)
            {
                if (kv.Value == id)
                {
                    return kv.Key;
                }
            }
            return id;
        }

        /// <summary>Writes art.mul / artidx.mul and tiledata.mul into the UO Fiddler output folder.</summary>
        public static string SaveFiles()
        {
            string path = StudioUi.OutputPath;
            Art.Save(path);
            TileData.SaveTileData(Path.Combine(path, "tiledata.mul"));
            StudioUi.ResetChanged("Art");
            StudioUi.ResetChanged("TileData");
            Unsaved = false;
            return path;
        }
    }
}
