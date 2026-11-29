// /***************************************************************************
//  *
//  * WorldForge – correction patterns: remember an area, correct it by hand, learn what was changed per situation
//  * (water around, ground, the relevant statics), and apply the same correction wherever the same situation appears.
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
using System.Text.Json;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    /// <summary>State of one tile (for the "before" snapshot).</summary>
    public sealed class WfTileState
    {
        public ushort Land;
        public int Z;
        public List<(ushort id, int z, ushort hue)> Statics = new List<(ushort, int, ushort)>();
    }

    /// <summary>One learned correction: in this situation the land moves by LandDz and the relevant statics become Statics.</summary>
    public sealed class WfCorrectionRule
    {
        public string Key { get; set; }
        public int LandDz { get; set; }

        /// <summary>New land tile (texture) or -1 = the land tile stays.</summary>
        public int NewLand { get; set; } = -1;
        public List<int[]> Statics { get; set; } = new List<int[]>();   // id, z above the (old) land, hue
        public int Count { get; set; }
    }

    public sealed class WfCorrectionPattern
    {
        public string Name { get; set; } = "Korrektur";
        public string Source { get; set; } = string.Empty;
        public DateTime Created { get; set; } = DateTime.Now;

        /// <summary>Static ids the corrections are about (changed in the learning area); other statics (trees …) are left alone.</summary>
        public List<int> RelevantIds { get; set; } = new List<int>();

        public List<WfCorrectionRule> Rules { get; set; } = new List<WfCorrectionRule>();

        public static string Folder => Path.Combine(WfProject.Folder, "Korrekturen");

        public string Save()
        {
            Directory.CreateDirectory(Folder);
            string safe = string.Concat((Name ?? "Korrektur").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Path.Combine(Folder, safe + ".wfkorrektur.json");
            File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = false }));
            return path;
        }

        public static WfCorrectionPattern Load(string path) => JsonSerializer.Deserialize<WfCorrectionPattern>(File.ReadAllText(path));

        public static List<string> All()
        {
            Directory.CreateDirectory(Folder);
            return Directory.GetFiles(Folder, "*.wfkorrektur.json").OrderBy(f => f).ToList();
        }
    }

    public static class WfCorrection
    {
        private static readonly int[] Dx = { -1, 0, 1, 1, 1, 0, -1, -1 };
        private static readonly int[] Dy = { -1, -1, -1, 0, 1, 1, 1, 0 };

        public static Dictionary<int, WfTileState> Snapshot(MapData map, Rectangle area)
        {
            var snap = new Dictionary<int, WfTileState>();
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            // one tile of margin: the situation needs the neighbours
            Rectangle wide = Rectangle.Intersect(Rectangle.Inflate(area, 1, 1), new Rectangle(0, 0, map.Width, map.Height));
            for (int y = wide.Top; y < wide.Bottom; y++)
            {
                for (int x = wide.Left; x < wide.Right; x++)
                {
                    var t = new WfTileState { Land = map.LandId(x, y), Z = map.LandZ(x, y) };
                    foreach (StaticItem s in map.StaticsAt(x, y))
                    {
                        t.Statics.Add((s.Id, s.Z, s.Hue));
                    }
                    snap[y * map.Width + x] = t;
                }
            }
            return snap;
        }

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

        private static bool IsWaterStatic(ushort id) => id >= 0x1797 && id <= 0x17B2;

        /// <summary>Kind of ground: water / the land id group of 4 (sand 0016–0019 are one kind) – coarse enough to repeat.</summary>
        internal static string GroundOf(ushort land) => IsWaterLand(land) ? "W" : (land / 4).ToString("x3");

        /// <summary>Exact situation (ground kind, water around, statics with height) or coarse (land / water, water around, static ids).</summary>
        private static string Key(Func<int, int, WfTileState> at, int x, int y, HashSet<int> relevant, bool coarse = false)
        {
            WfTileState t = at(x, y);
            if (t == null)
            {
                return null;
            }
            int mask = 0;
            for (int k = 0; k < 8; k++)
            {
                WfTileState n = at(x + Dx[k], y + Dy[k]);
                if (n != null && (IsWaterLand(n.Land) || n.Statics.Any(s => IsWaterStatic(s.id))))
                {
                    mask |= 1 << k;
                }
            }
            if (coarse)
            {
                string ids = string.Join(",", t.Statics.Where(s => relevant.Contains(s.id)).Select(s => s.id).Distinct().OrderBy(i => i).Select(i => i.ToString("x4")));
                return $"~{(IsWaterLand(t.Land) ? "W" : "L")}|{mask:x2}|{ids}";
            }
            string st = string.Join(",", t.Statics.Where(s => relevant.Contains(s.id)).OrderBy(s => s.id).ThenBy(s => s.z)
                .Select(s => $"{s.id:x4}@{s.z - t.Z}"));
            return $"{GroundOf(t.Land)}|{mask:x2}|{st}";
        }

        /// <summary>Compares the snapshot with the map now and learns, per situation, what was changed.</summary>
        public static WfCorrectionPattern Learn(Dictionary<int, WfTileState> before, MapData map, Rectangle area, string name, out string report)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            int W = map.Width;
            var pattern = new WfCorrectionPattern { Name = name };
            var changedTiles = new List<(int x, int y, WfTileState now)>();
            var relevant = new HashSet<int>();
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    if (!before.TryGetValue(y * W + x, out WfTileState old))
                    {
                        continue;
                    }
                    var now = new WfTileState { Land = map.LandId(x, y), Z = map.LandZ(x, y) };
                    foreach (StaticItem s in map.StaticsAt(x, y))
                    {
                        now.Statics.Add((s.Id, s.Z, s.Hue));
                    }
                    var a = old.Statics.OrderBy(s => s.id).ThenBy(s => s.z).ToList();
                    var b = now.Statics.OrderBy(s => s.id).ThenBy(s => s.z).ToList();
                    bool same = now.Z == old.Z && now.Land == old.Land && a.SequenceEqual(b);
                    if (same)
                    {
                        continue;
                    }
                    changedTiles.Add((x, y, now));
                    foreach (var s in a.Except(b).Concat(b.Except(a)))
                    {
                        relevant.Add(s.id);
                    }
                }
            }
            WfTileState Before(int x, int y) => before.TryGetValue(y * W + x, out WfTileState t) ? t : null;
            if (relevant.Count == 0)
            {
                // only land changed (height / texture): the statics that stood on those tiles tell the situation apart
                foreach (var (x, y, _) in changedTiles)
                {
                    foreach (var st in Before(x, y)?.Statics ?? new List<(ushort, int, ushort)>())
                    {
                        relevant.Add(st.Item1);
                    }
                }
            }
            pattern.RelevantIds = relevant.OrderBy(i => i).ToList();
            var votes = new Dictionary<string, Dictionary<string, (WfCorrectionRule rule, int count)>>();
            foreach (var (x, y, now) in changedTiles)
            foreach (bool coarse in new[] { false, true })
            {
                string key = Key(Before, x, y, relevant, coarse);
                if (key == null)
                {
                    continue;
                }
                WfTileState old = Before(x, y);
                var rule = new WfCorrectionRule
                {
                    Key = key, LandDz = now.Z - old.Z, NewLand = now.Land != old.Land ? now.Land : -1,
                    Statics = now.Statics.Where(s => relevant.Contains(s.id)).OrderBy(s => s.id).ThenBy(s => s.z).Select(s => new[] { (int)s.id, s.z - old.Z, (int)s.hue }).ToList()
                };
                string value = rule.LandDz + ";" + rule.NewLand + ";" + string.Join(",", rule.Statics.Select(q => $"{q[0]}@{q[1]}h{q[2]}"));
                if (!votes.TryGetValue(key, out var byValue))
                {
                    votes[key] = byValue = new Dictionary<string, (WfCorrectionRule, int)>();
                }
                byValue.TryGetValue(value, out var e);
                byValue[value] = (e.rule ?? rule, e.count + 1);
            }
            foreach (var kv in votes)
            {
                var best = kv.Value.Values.OrderByDescending(v => v.count).First();
                best.rule.Count = best.count;
                pattern.Rules.Add(best.rule);
            }
            report = $"{changedTiles.Count} geänderte Tiles, {pattern.Rules.Count(r => !r.Key.StartsWith("~"))} genaue + {pattern.Rules.Count(r => r.Key.StartsWith("~"))} grobe Lagen, Statics: {string.Join(" ", pattern.RelevantIds.Select(i => i.ToString("x4")))}";
            return pattern;
        }

        /// <summary>Changes (as one undo step) that apply the pattern to every tile of the area with a known situation.</summary>
        public static (List<StaticChange> statics, List<LandChange> land, int tiles) Plan(WfCorrectionPattern p, MapData map, Rectangle area, bool useCoarse = true)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var relevant = new HashSet<int>(p.RelevantIds);
            var rules = p.Rules.GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Count).First());
            var snap = Snapshot(map, area);
            int W = map.Width;
            WfTileState At(int x, int y) => snap.TryGetValue(y * W + x, out WfTileState t) ? t : null;
            var statics = new List<StaticChange>();
            var land = new List<LandChange>();
            int tiles = 0;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    string key = Key(At, x, y, relevant);
                    if (key == null)
                    {
                        continue;
                    }
                    if (!rules.TryGetValue(key, out WfCorrectionRule r) && (!useCoarse || !rules.TryGetValue(Key(At, x, y, relevant, true), out r)))
                    {
                        continue;
                    }
                    int i = y * W + x;
                    int z0 = map.LandZ(x, y);
                    var current = map.StaticsAt(x, y).Where(s => relevant.Contains(s.Id)).ToList();
                    var wanted = r.Statics.Select(q => (id: (ushort)q[0], z: z0 + q[1], hue: (ushort)q[2])).ToList();
                    bool newLand = r.NewLand >= 0 && map.Tiles[y * W + x] != r.NewLand;
                    bool same = r.LandDz == 0 && !newLand && current.Count == wanted.Count
                                && current.OrderBy(s => s.Id).ThenBy(s => s.Z).Select(s => (s.Id, s.Z, s.Hue)).SequenceEqual(wanted.OrderBy(s => s.id).ThenBy(s => s.z));
                    if (same)
                    {
                        continue;
                    }
                    tiles++;
                    if (r.LandDz != 0 || newLand)
                    {
                        land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = newLand ? (ushort)r.NewLand : map.Tiles[i], NewZ = (sbyte)Math.Clamp(z0 + r.LandDz, -128, 127) });
                    }
                    bool staticsSame = current.Count == wanted.Count
                                       && current.OrderBy(s => s.Id).ThenBy(s => s.Z).Select(s => (s.Id, s.Z, s.Hue)).SequenceEqual(wanted.OrderBy(s => s.id).ThenBy(s => s.z));
                    if (!staticsSame)
                    {
                        statics.AddRange(current.Select(MapData.Remove));
                        foreach (var (id, z, hue) in wanted)
                        {
                            statics.Add(MapData.Add(new StaticItem { Id = id, X = x, Y = y, Z = Math.Clamp(z, -128, 127), Hue = hue }));
                        }
                    }
                }
            }
            return (statics, land, tiles);
        }
    }
}
