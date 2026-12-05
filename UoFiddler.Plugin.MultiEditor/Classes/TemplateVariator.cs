/***************************************************************************
 *
 * MultiEditor – build new multis after the pattern of existing ones ("Nach Vorlage bauen")
 *   TemplateLibrary:  learned templates (any multi: house, castle, fortress, ship …), stored in plugins/MultiEditorTemplates.json
 *   TemplateVariator: · finds the sections that repeat along X and along Y (window axes, halls, pillar rows …)
 *                       and stretches or shrinks the multi by repeating / dropping them – the parts stay exactly as in the template,
 *                     · finds floors that are mixed by chance (e.g. cobble 0x050F-0x0514) and mixes them anew,
 *                     · turns the multi by 90° (wall pairs X ↔ Y from the learned styles),
 *                     · gives the layout of one template the parts of another (walls, windows, floors, roofs by their role).
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Ultima;
using UoFiddler.Controls.Classes;

namespace UoFiddler.Plugin.MultiEditor.Classes
{
    public sealed class MultiTemplate
    {
        public string Name { get; set; } = "Vorlage";
        public string Source { get; set; } = string.Empty;
        public DateTime Learned { get; set; } = DateTime.Now;
        public List<ImportTile> Tiles { get; set; } = new List<ImportTile>();

        public override string ToString()
        {
            return $"{Name}  ({Tiles.Count} {L.T("Teile", "parts")})";
        }
    }

    public sealed class TemplateLibrary
    {
        public List<MultiTemplate> Templates { get; set; } = new List<MultiTemplate>();

        private static TemplateLibrary _instance;

        public static TemplateLibrary Instance => _instance ??= Load();

        private static string FilePath => Path.Combine(Options.AppDataPath ?? AppContext.BaseDirectory, "plugins", "MultiEditorTemplates.json");

        private static TemplateLibrary Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    return JsonSerializer.Deserialize<TemplateLibrary>(File.ReadAllText(FilePath)) ?? new TemplateLibrary();
                }
            }
            catch
            {
                // ignore
            }

            return new TemplateLibrary();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
            }
            catch
            {
                // ignore
            }
        }
    }

    public sealed class VariatorOptions
    {
        /// <summary>Width of the result (0 = as the template)</summary>
        public int Width { get; set; }

        /// <summary>Depth of the result (0 = as the template)</summary>
        public int Depth { get; set; }

        /// <summary>Mix the floors that are mixed by chance anew</summary>
        public bool RerollFloors { get; set; } = true;

        /// <summary>Quarter turns clockwise</summary>
        public int Rotation { get; set; }

        public int Seed { get; set; } = 1;

        /// <summary>Own number of repeats per section (key RepeatZone.Key) – these sections do not follow width / depth</summary>
        public Dictionary<string, int> CountsX { get; set; } = new Dictionary<string, int>();

        public Dictionary<string, int> CountsY { get; set; } = new Dictionary<string, int>();

        /// <summary>Sections that must never be stretched or shrunk</summary>
        public HashSet<string> LockedX { get; set; } = new HashSet<string>();

        public HashSet<string> LockedY { get; set; } = new HashSet<string>();
    }

    public enum AttachSide
    {
        East,
        South,
        West,
        North
    }

    public enum AttachAlign
    {
        Start,
        Middle,
        End
    }

    /// <summary>A section [Start, Start + Period * Count) that repeats Count times</summary>
    public sealed class RepeatZone
    {
        public int Start { get; set; }
        public int Period { get; set; }
        public int Count { get; set; }

        /// <summary>How much of a period equals the next one (1 = exactly the same)</summary>
        public double Ratio { get; set; }

        /// <summary>Cells (line, other axis, z) of the first period that repeat in the next one – only these are copied</summary>
        internal HashSet<(int, int, int)> Periodic { get; set; } = new HashSet<(int, int, int)>();

        /// <summary>Cells that are filled in both periods but differently (e.g. battlements 0x02D0 / 0x02D6) – copies alternate them</summary>
        internal HashSet<(int, int, int)> Alternate { get; set; } = new HashSet<(int, int, int)>();

        public int End => Start + (Period * Count);

        /// <summary>Stable name of the section (start and period in the template)</summary>
        public string Key => $"{Start}:{Period}";

        public override string ToString()
        {
            return $"{Start}–{End - 1}: {Count}×{Period} ({Ratio:P0})";
        }
    }

    public sealed class TemplateAnalysis
    {
        public int Width { get; set; }
        public int Depth { get; set; }
        public int MinZ { get; set; }
        public int MaxZ { get; set; }
        public List<RepeatZone> ZonesX { get; } = new List<RepeatZone>();
        public List<RepeatZone> ZonesY { get; } = new List<RepeatZone>();

        /// <summary>Floors mixed by chance: id → the ids of its group</summary>
        public Dictionary<int, int[]> MixedFloors { get; } = new Dictionary<int, int[]>();

        public int MinWidth => Width - ZonesX.Where(z => z.Ratio >= TemplateVariator.ShrinkRatio).Sum(z => (z.Count - 1) * z.Period);
        public int MinDepth => Depth - ZonesY.Where(z => z.Ratio >= TemplateVariator.ShrinkRatio).Sum(z => (z.Count - 1) * z.Period);

        public string Describe()
        {
            var sb = new StringBuilder();
            int stepX = ZonesX.Count > 0 ? ZonesX.Min(z => z.Period) : 0, stepY = ZonesY.Count > 0 ? ZonesY.Min(z => z.Period) : 0;
            sb.Append(L.T($"{Width}×{Depth} Felder, z {MinZ}..{MaxZ}. ", $"{Width}×{Depth} cells, z {MinZ}..{MaxZ}. "));
            sb.Append(ZonesX.Count == 0 ? L.T("Entlang X nichts Wiederholtes", "Nothing repeats along X") : L.T($"Entlang X {ZonesX.Count} Abschnitte ({string.Join(", ", ZonesX)})", $"Along X {ZonesX.Count} sections ({string.Join(", ", ZonesX)})"));
            sb.Append(" · ");
            sb.Append(ZonesY.Count == 0 ? L.T("entlang Y nichts Wiederholtes", "nothing repeats along Y") : L.T($"entlang Y {ZonesY.Count} Abschnitte ({string.Join(", ", ZonesY)})", $"along Y {ZonesY.Count} sections ({string.Join(", ", ZonesY)})"));
            sb.Append(L.T($". Kleinste Größe {MinWidth}×{MinDepth}, wächst in Schritten von {stepX} / {stepY}.", $". Smallest size {MinWidth}×{MinDepth}, grows in steps of {stepX} / {stepY}."));
            var groups = MixedFloors.Values.Select(g => string.Join(",", g.Select(i => $"0x{i:X4}"))).Distinct().ToList();
            if (groups.Count > 0)
            {
                sb.Append(L.T($" Zufalls-Böden: {string.Join(" | ", groups)}.", $" Floors mixed by chance: {string.Join(" | ", groups)}."));
            }

            return sb.ToString();
        }
    }

    public static class TemplateVariator
    {
        private static int Height(int id) => CastleStyle.Height(id);

        /// <summary>Tiles moved so that the smallest x / y is 0 (the multi center marker 0x1 is dropped)</summary>
        public static List<ImportTile> Normalize(IEnumerable<ImportTile> tiles)
        {
            List<ImportTile> list = tiles.Where(t => t.Id > 1).Select(t => t.Clone()).ToList();
            if (list.Count == 0)
            {
                return list;
            }

            int minX = list.Min(t => t.X), minY = list.Min(t => t.Y);
            foreach (ImportTile t in list)
            {
                t.X -= minX;
                t.Y -= minY;
            }

            return list;
        }

        public static TemplateAnalysis Analyze(IList<ImportTile> source)
        {
            List<ImportTile> tiles = Normalize(source);
            var a = new TemplateAnalysis();
            if (tiles.Count == 0)
            {
                return a;
            }

            a.Width = tiles.Max(t => t.X) + 1;
            a.Depth = tiles.Max(t => t.Y) + 1;
            a.MinZ = tiles.Min(t => t.Z);
            a.MaxZ = tiles.Max(t => t.Z);
            FindMixedFloors(tiles, a.MixedFloors);

            int Cls(int id) => a.MixedFloors.TryGetValue(id, out int[] g) ? g[0] : id;

            // content of every cell (x, y, z) as a key; mixed floors count as one
            var cellsX = new Dictionary<int, Dictionary<(int, int), string>>();
            var cellsY = new Dictionary<int, Dictionary<(int, int), string>>();
            foreach (var g in tiles.GroupBy(t => (t.X, t.Y, t.Z)))
            {
                string key = string.Join("+", g.Select(t => Cls(t.Id)).OrderBy(v => v));
                (cellsX.TryGetValue(g.Key.X, out var cx) ? cx : cellsX[g.Key.X] = new Dictionary<(int, int), string>())[(g.Key.Y, g.Key.Z)] = key;
                (cellsY.TryGetValue(g.Key.Y, out var cy) ? cy : cellsY[g.Key.Y] = new Dictionary<(int, int), string>())[(g.Key.X, g.Key.Z)] = key;
            }

            a.ZonesX.AddRange(FindZones(cellsX, a.Width));
            a.ZonesY.AddRange(FindZones(cellsY, a.Depth));
            return a;
        }

        /// <summary>
        /// Floors mixed by chance: flat ids close to each other (±8) that lie next to each other in both directions
        /// (carpet borders or patterns lie in lines and are not mixed)
        /// </summary>
        private static void FindMixedFloors(List<ImportTile> tiles, Dictionary<int, int[]> result)
        {
            var flat = tiles.Where(t => Height(t.Id) == 0 && !CastleStyle.IsRoof(t.Id)).ToList();
            var at = new Dictionary<(int, int, int), int>();
            foreach (ImportTile t in flat)
            {
                at[(t.X, t.Y, t.Z)] = t.Id;
            }

            var pair = new Dictionary<(int, int), int>();
            var mixedBoth = new Dictionary<int, int>();
            var count = flat.GroupBy(t => (int)t.Id).ToDictionary(g => g.Key, g => g.Count());
            foreach (ImportTile t in flat)
            {
                bool xMix = false, yMix = false;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (!at.TryGetValue((t.X + dx, t.Y + dy, t.Z), out int n) || n == t.Id || Math.Abs(n - t.Id) > 8)
                    {
                        continue;
                    }

                    if (dx != 0)
                    {
                        xMix = true;
                    }
                    else
                    {
                        yMix = true;
                    }

                    var key = (Math.Min(n, (int)t.Id), Math.Max(n, (int)t.Id));
                    pair[key] = pair.TryGetValue(key, out int c) ? c + 1 : 1;
                }

                if (xMix && yMix)
                {
                    mixedBoth[t.Id] = mixedBoth.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                }
            }

            // members: mixed in both directions in at least 30 % of their places
            var members = count.Where(p => p.Value >= 3 && mixedBoth.TryGetValue(p.Key, out int m) && m * 10 >= p.Value * 3).Select(p => p.Key).ToHashSet();
            var parent = members.ToDictionary(i => i, i => i);
            int Find(int i)
            {
                while (parent[i] != i)
                {
                    i = parent[i] = parent[parent[i]];
                }

                return i;
            }

            foreach (var p in pair.Where(p => p.Value >= 3 && members.Contains(p.Key.Item1) && members.Contains(p.Key.Item2)))
            {
                parent[Find(p.Key.Item1)] = Find(p.Key.Item2);
            }

            foreach (var group in members.GroupBy(Find).Where(g => g.Count() >= 2))
            {
                int[] ids = group.OrderBy(i => i).ToArray();
                foreach (int id in ids)
                {
                    result[id] = ids;
                }
            }
        }

        /// <summary>A period must equal the next one at least this much to be repeated</summary>
        public const double RepeatRatio = 0.75;

        /// <summary>Only periods that are (nearly) the same may be dropped – otherwise unique parts would get lost</summary>
        public const double ShrinkRatio = 0.95;

        private static (int match, int total) Compare(Dictionary<int, Dictionary<(int, int), string>> lines, int a, int b, int p)
        {
            int match = 0, total = 0;
            for (int d = 0; d < p; ++d)
            {
                lines.TryGetValue(a + d, out var la);
                lines.TryGetValue(b + d, out var lb);
                la ??= new Dictionary<(int, int), string>();
                lb ??= new Dictionary<(int, int), string>();
                foreach (var kv in la)
                {
                    total++;
                    if (lb.TryGetValue(kv.Key, out string v) && v == kv.Value)
                    {
                        match++;
                    }
                }

                total += lb.Keys.Count(k => !la.ContainsKey(k));
            }

            return (match, total);
        }

        /// <summary>
        /// Sections that repeat: a period [c, c+p) that mostly equals the next one. The best ones are taken without overlap;
        /// a section may repeat more than twice. Empty lines are never a section.
        /// </summary>
        private static List<RepeatZone> FindZones(Dictionary<int, Dictionary<(int, int), string>> lines, int length)
        {
            var cand = new List<RepeatZone>();
            for (int p = 1; p <= Math.Min(12, length / 2); ++p)
            {
                for (int c = 0; c + (2 * p) <= length; ++c)
                {
                    (int m, int t) = Compare(lines, c, c + p, p);
                    if (t < 2 * p)
                    {
                        continue;
                    }

                    double r = m / (double)t;
                    if (r >= RepeatRatio)
                    {
                        cand.Add(new RepeatZone { Start = c, Period = p, Count = 2, Ratio = r });
                    }
                }
            }

            var zones = new List<RepeatZone>();
            var taken = new bool[length];
            foreach (RepeatZone z in cand.OrderByDescending(z => Math.Round(z.Ratio, 2)).ThenBy(z => z.Period).ThenBy(z => z.Start))
            {
                if (zones.Count >= 10)
                {
                    break;
                }

                bool free = true;
                for (int k = z.Start; k < z.End && free; ++k)
                {
                    free = !taken[k];
                }

                if (!free)
                {
                    continue;
                }

                // further periods of the same kind
                while (z.End + z.Period <= length)
                {
                    bool more = true;
                    for (int k = z.End; k < z.End + z.Period && more; ++k)
                    {
                        more = !taken[k];
                    }

                    (int m, int t) = Compare(lines, z.End - z.Period, z.End, z.Period);
                    if (!more || t == 0 || m / (double)t < z.Ratio - 0.05)
                    {
                        break;
                    }

                    z.Count++;
                }

                for (int d = 0; d < z.Period; ++d)
                {
                    if (!lines.TryGetValue(z.Start + d, out var la) || !lines.TryGetValue(z.Start + z.Period + d, out var lb))
                    {
                        continue;
                    }

                    foreach (var kv in la)
                    {
                        if (lb.TryGetValue(kv.Key, out string v))
                        {
                            (v == kv.Value ? z.Periodic : z.Alternate).Add((z.Start + d, kv.Key.Item1, kv.Key.Item2));
                        }
                    }
                }

                zones.Add(z);
                for (int k = z.Start; k < z.End; ++k)
                {
                    taken[k] = true;
                }
            }

            return zones.OrderBy(z => z.Start).ToList();
        }

        /// <summary>
        /// The new order of source lines: (source line, zone of a copy or null). Copies only carry the repeating part.
        /// </summary>
        private static List<(int src, RepeatZone copy, int k)> Stretch(int length, List<RepeatZone> zones, int target,
            IDictionary<string, int> fixedCounts = null, ICollection<string> locked = null)
        {
            var counts = zones.Select(z => z.Count).ToArray();
            var manual = new bool[zones.Count];
            int current = length;
            for (int k = 0; k < zones.Count; ++k)
            {
                if (fixedCounts != null && fixedCounts.TryGetValue(zones[k].Key, out int c) && c >= 1)
                {
                    current += (c - counts[k]) * zones[k].Period;
                    counts[k] = c;
                    manual[k] = true;
                }
                else if (locked != null && locked.Contains(zones[k].Key))
                {
                    manual[k] = true;
                }
            }

            if (zones.Count > 0 && target > 0)
            {
                int guard = 0;
                while (current < target && guard++ < 10000)
                {
                    int diff = target - current;

                    // the most regular zone whose period still fits; ties: fewest copies so far, then the larger period
                    int best = -1;
                    for (int k = 0; k < zones.Count; ++k)
                    {
                        if (manual[k] || zones[k].Period > diff)
                        {
                            continue;
                        }

                        if (best < 0)
                        {
                            best = k;
                            continue;
                        }

                        int addedK = (counts[k] - zones[k].Count) * zones[k].Period, addedB = (counts[best] - zones[best].Count) * zones[best].Period;
                        if (addedK < addedB || (addedK == addedB && zones[k].Ratio > zones[best].Ratio))
                        {
                            best = k;
                        }
                    }

                    if (best < 0)
                    {
                        break;
                    }

                    counts[best]++;
                    current += zones[best].Period;
                }

                guard = 0;
                while (current > target && guard++ < 10000)
                {
                    int best = -1;
                    for (int k = 0; k < zones.Count; ++k)
                    {
                        if (!manual[k] && counts[k] > 1 && zones[k].Ratio >= ShrinkRatio && zones[k].Period <= current - target + (zones[k].Period / 2) &&
                            (best < 0 || counts[k] > counts[best]))
                        {
                            best = k;
                        }
                    }

                    if (best < 0)
                    {
                        break;
                    }

                    counts[best]--;
                    current -= zones[best].Period;
                }
            }

            var order = new List<(int, RepeatZone, int)>(Math.Max(current, 1));
            int i = 0;
            while (i < length)
            {
                int zi = zones.FindIndex(z => z.Start == i);
                if (zi < 0)
                {
                    order.Add((i++, null, 0));
                    continue;
                }

                RepeatZone z = zones[zi];
                for (int k = 0; k < counts[zi]; ++k)
                {
                    for (int d = 0; d < z.Period; ++d)
                    {
                        // the original periods as they are, added ones as copies of the repeating part of the first period
                        order.Add(k < z.Count ? (z.Start + (k * z.Period) + d, null, 0) : (z.Start + d, z, k));
                    }
                }

                i = z.End;
            }

            return order;
        }

        /// <summary>
        /// A new multi after the pattern of the template
        /// </summary>
        public static List<ImportTile> Generate(IList<ImportTile> source, VariatorOptions o, List<string> notes)
        {
            List<ImportTile> tiles = Normalize(source);
            if (tiles.Count == 0)
            {
                return tiles;
            }

            TemplateAnalysis a = Analyze(tiles);
            var rnd = new Random(o.Seed);
            List<(int src, RepeatZone copy, int k)> cols = Stretch(a.Width, a.ZonesX, o.Width > 0 ? o.Width : a.Width, o.CountsX, o.LockedX);
            List<(int src, RepeatZone copy, int k)> rows = Stretch(a.Depth, a.ZonesY, o.Depth > 0 ? o.Depth : a.Depth, o.CountsY, o.LockedY);

            var byCell = tiles.GroupBy(t => (t.X, t.Y)).ToDictionary(g => g.Key, g => g.ToList());
            var result = new List<ImportTile>();
            for (int nx = 0; nx < cols.Count; ++nx)
            {
                for (int ny = 0; ny < rows.Count; ++ny)
                {
                    (int sx, RepeatZone zx, int kx) = cols[nx];
                    (int sy, RepeatZone zy, int ky) = rows[ny];
                    byCell.TryGetValue((sx, sy), out List<ImportTile> cell);
                    IEnumerable<ImportTile> pick = cell ?? Enumerable.Empty<ImportTile>();

                    // in an added copy only what repeats (walls along the stretch, floors, rhythm) – not the unique parts;
                    // parts that alternate between the periods are taken in turn from the first and the second period
                    if (zx != null)
                    {
                        byCell.TryGetValue((sx + zx.Period, sy), out List<ImportTile> next);
                        bool odd = (kx - zx.Count) % 2 == 0;
                        pick = pick.Where(t => zx.Periodic.Contains((sx, sy, t.Z)) || (!odd && zx.Alternate.Contains((sx, sy, t.Z))))
                                       .Concat((next ?? new List<ImportTile>()).Where(t => odd && zx.Alternate.Contains((sx, sy, t.Z))));
                    }

                    if (zy != null)
                    {
                        byCell.TryGetValue((sx, sy + zy.Period), out List<ImportTile> next);
                        bool odd = (ky - zy.Count) % 2 == 0;
                        pick = pick.Where(t => zy.Periodic.Contains((sy, sx, t.Z)) || (!odd && zy.Alternate.Contains((sy, sx, t.Z))))
                                       .Concat((next ?? new List<ImportTile>()).Where(t => odd && zy.Alternate.Contains((sy, sx, t.Z))));
                    }

                    foreach (ImportTile t in pick)
                    {
                        ImportTile c = t.Clone();
                        c.X = nx;
                        c.Y = ny;
                        if (o.RerollFloors && a.MixedFloors.TryGetValue(c.Id, out int[] group))
                        {
                            c.Id = (ushort)group[rnd.Next(group.Length)];
                        }

                        result.Add(c);
                    }
                }
            }

            for (int r = 0; r < ((o.Rotation % 4) + 4) % 4; ++r)
            {
                result = StructureBuilder.RotateCw(result, StyleKnowledge.Instance.GetRotationSwapMap());
            }

            result = Normalize(result);
            if (notes != null)
            {
                int w = result.Count > 0 ? result.Max(t => t.X) + 1 : 0, d = result.Count > 0 ? result.Max(t => t.Y) + 1 : 0;
                notes.Add(L.T($"Vorlage {a.Width}×{a.Depth} → neu {w}×{d}, {result.Count} Teile.", $"Template {a.Width}×{a.Depth} → new {w}×{d}, {result.Count} parts."));
                if (o.Width > 0 && Math.Abs(cols.Count - o.Width) > 0)
                {
                    string sx = string.Join("/", a.ZonesX.Select(z => z.Period).Distinct());
                    notes.Add(L.T($"Breite {o.Width} nicht genau erreichbar – {cols.Count} (Abschnitte wiederholen sich in Schritten von {sx}).", $"Width {o.Width} cannot be reached exactly – {cols.Count} (sections repeat in steps of {sx})."));
                }

                if (o.Depth > 0 && Math.Abs(rows.Count - o.Depth) > 0)
                {
                    string sy = string.Join("/", a.ZonesY.Select(z => z.Period).Distinct());
                    notes.Add(L.T($"Tiefe {o.Depth} nicht genau erreichbar – {rows.Count} (Schritte {sy}).", $"Depth {o.Depth} cannot be reached exactly – {rows.Count} (steps {sy})."));
                }
            }

            return result;
        }

        /// <summary>
        /// Puts a second multi next to the first: on a side, aligned at the start, middle or end of that side, with a gap
        /// (negative = overlapping, e.g. -1 to share a wall line). Where both have a part at the same cell and height, the first wins.
        /// </summary>
        public static List<ImportTile> Attach(IList<ImportTile> first, IList<ImportTile> second, AttachSide side, AttachAlign align, int gap, List<string> notes)
        {
            List<ImportTile> a = Normalize(first), b = Normalize(second);
            if (a.Count == 0 || b.Count == 0)
            {
                return a.Count > 0 ? a : b;
            }

            int aw = a.Max(t => t.X) + 1, ad = a.Max(t => t.Y) + 1, bw = b.Max(t => t.X) + 1, bd = b.Max(t => t.Y) + 1;
            int Along(int lenA, int lenB) => align switch
            {
                AttachAlign.Middle => (lenA - lenB) / 2,
                AttachAlign.End => lenA - lenB,
                _ => 0
            };

            (int dx, int dy) = side switch
            {
                AttachSide.East => (aw + gap, Along(ad, bd)),
                AttachSide.West => (-bw - gap, Along(ad, bd)),
                AttachSide.South => (Along(aw, bw), ad + gap),
                _ => (Along(aw, bw), -bd - gap)
            };

            var used = new HashSet<(int, int, int)>(a.Select(t => (t.X, t.Y, t.Z)));
            int added = 0;
            foreach (ImportTile t in b)
            {
                var key = (t.X + dx, t.Y + dy, t.Z);
                if (used.Contains(key))
                {
                    continue;
                }

                ImportTile c = t.Clone();
                c.X += dx;
                c.Y += dy;
                a.Add(c);
                used.Add(key);
                added++;
            }

            List<ImportTile> result = Normalize(a);
            notes?.Add(L.T($"Angebaut: {added} Teile ({b.Count - added} doppelte weggelassen), zusammen {result.Max(t => t.X) + 1}×{result.Max(t => t.Y) + 1}.",
                $"Attached: {added} parts ({b.Count - added} duplicates left out), together {result.Max(t => t.X) + 1}×{result.Max(t => t.Y) + 1}."));
            return result;
        }

        /// <summary>
        /// The layout of one template with the parts of another: ids of the same role (wall X / Y, corner, window, floor, roof sides …)
        /// are matched by how often they are used; mixed floors become the other's mixed floor; decoration stays.
        /// </summary>
        public static List<ImportTile> Restyle(IList<ImportTile> layout, IList<ImportTile> parts, int seed, List<string> notes)
        {
            StyleKnowledge k = StyleKnowledge.Instance;
            List<ImportTile> result = Normalize(layout);
            List<ImportTile> donor = Normalize(parts);
            if (result.Count == 0 || donor.Count == 0)
            {
                return result;
            }

            var mixedA = new Dictionary<int, int[]>();
            var mixedB = new Dictionary<int, int[]>();
            FindMixedFloors(result, mixedA);
            FindMixedFloors(donor, mixedB);

            Dictionary<TileRole, List<int>> Ranked(List<ImportTile> list, Dictionary<int, int[]> mixed) =>
                list.Where(t => !mixed.ContainsKey(t.Id))
                    .GroupBy(t => (int)t.Id)
                    .Select(g => (id: g.Key, n: g.Count(), role: k.GetRole(g.Key)))
                    .Where(v => v.role != TileRole.None)
                    .GroupBy(v => v.role)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.n).Select(v => v.id).ToList());

            Dictionary<TileRole, List<int>> ra = Ranked(result, mixedA);
            Dictionary<TileRole, List<int>> rb = Ranked(donor, mixedB);
            var map = new Dictionary<int, int>();
            foreach (var kv in ra)
            {
                if (!rb.TryGetValue(kv.Key, out List<int> target) || target.Count == 0)
                {
                    continue;
                }

                for (int i = 0; i < kv.Value.Count; ++i)
                {
                    map[kv.Value[i]] = target[Math.Min(i, target.Count - 1)];
                }
            }

            // floors mixed by chance → the donor's biggest mixed floor (or its most used floor)
            int[] donorMix = mixedB.Values.OrderByDescending(g => donor.Count(t => g.Contains(t.Id))).FirstOrDefault();
            int donorFloor = rb.TryGetValue(TileRole.Floor, out List<int> fl) && fl.Count > 0 ? fl[0] : 0;
            var rnd = new Random(seed);
            int changed = 0;
            foreach (ImportTile t in result)
            {
                if (mixedA.ContainsKey(t.Id))
                {
                    if (donorMix != null)
                    {
                        t.Id = (ushort)donorMix[rnd.Next(donorMix.Length)];
                        changed++;
                    }
                    else if (donorFloor > 0)
                    {
                        t.Id = (ushort)donorFloor;
                        changed++;
                    }
                }
                else if (map.TryGetValue(t.Id, out int to) && to != t.Id)
                {
                    t.Id = (ushort)to;
                    changed++;
                }
            }

            string mixText = donorMix != null ? string.Join(",", donorMix.Select(i => $"0x{i:X4}")) : null;
            int mapped = map.Count(p => p.Key != p.Value);
            notes?.Add(L.T($"{changed} Teile umgestellt ({mapped} IDs nach Rolle zugeordnet{(mixText != null ? ", Zufalls-Boden " + mixText : string.Empty)}).", $"{changed} parts changed ({mapped} ids matched by role{(mixText != null ? ", mixed floor " + mixText : string.Empty)})."));
            notes?.Add(L.T("Rollen kommen aus dem gelernten Wissen (Reiter „Rollen“ im Hausbau-Generator) – je mehr gelernt, desto besser die Zuordnung.", "Roles come from the learned knowledge (tab \"Roles\" in the house generator) – the more learned, the better the matching."));
            return result;
        }
    }
}
