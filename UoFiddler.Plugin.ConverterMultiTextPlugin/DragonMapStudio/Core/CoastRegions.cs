// /***************************************************************************
//  *
//  * Dragon Map Studio – mixed coast styles: areas of the map (a beach, an island …) get their own coast style.
//  *
//  * A region list = a default style + rectangles with a style. Every map cell belongs to exactly one style: the LAST region
//  * that contains it, else the default. Building plans every style over its own rectangle (the default over the whole area)
//  * and keeps only the changes of the cells that belong to that style – so the styles meet at the region borders and
//  * a second build changes nothing. Stored as a small text file next to the map:
//  *   Standard = Caeri-High
//  *   Bereich = 120 340 60 40 OSI-Map0    // x y width height style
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core
{
    /// <summary>One area with its own coast style.</summary>
    public sealed class CoastRegion
    {
        public Rectangle Area { get; set; }
        public string Style { get; set; } = string.Empty;

        public override string ToString() => $"{Style}  ({Area.X}, {Area.Y})  {Area.Width} × {Area.Height}";
    }

    /// <summary>Default style + areas with other styles (mixed coast).</summary>
    public sealed class CoastRegionSet
    {
        public string DefaultStyle { get; set; } = "Caeri-High";
        public List<CoastRegion> Regions { get; } = new List<CoastRegion>();

        /// <summary>A copy moved by (dx, dy); regions outside a map of width × height (0 = no limit) are left out.</summary>
        public CoastRegionSet Shifted(int dx, int dy, int width = 0, int height = 0)
        {
            var set = new CoastRegionSet { DefaultStyle = DefaultStyle };
            foreach (CoastRegion r in Regions)
            {
                Rectangle a = r.Area;
                a.Offset(dx, dy);
                if (width > 0 && height > 0)
                {
                    a = Rectangle.Intersect(a, new Rectangle(0, 0, width, height));
                }
                if (a.Width > 0 && a.Height > 0)
                {
                    set.Regions.Add(new CoastRegion { Area = a, Style = r.Style });
                }
            }
            return set;
        }

        /// <summary>Removes the regions at a map cell (the top one = the one that wins there). Returns the removed region or null.</summary>
        public CoastRegion RemoveAt(int x, int y)
        {
            int i = OwnerAt(x, y);
            if (i < 0)
            {
                return null;
            }
            CoastRegion r = Regions[i];
            Regions.RemoveAt(i);
            return r;
        }

        /// <summary>A fixed, easy to tell apart colour per style name (overlay in the map, list, preview).</summary>
        public static Color ColorOf(string style)
        {
            Color[] palette =
            {
                Color.FromArgb(255, 140, 0), Color.FromArgb(0, 190, 255), Color.FromArgb(255, 60, 160), Color.FromArgb(120, 220, 60),
                Color.FromArgb(180, 110, 255), Color.FromArgb(255, 220, 0), Color.FromArgb(0, 220, 170), Color.FromArgb(255, 90, 70)
            };
            uint h = 2166136261;
            foreach (char c in (style ?? string.Empty).ToLowerInvariant())
            {
                h = (h ^ c) * 16777619;
            }
            return palette[h % (uint)palette.Length];
        }

        /// <summary>Style of a cell: the last region that contains it, else the default.</summary>
        public string StyleAt(int x, int y)
        {
            for (int i = Regions.Count - 1; i >= 0; i--)
            {
                if (Regions[i].Area.Contains(x, y))
                {
                    return Regions[i].Style;
                }
            }
            return DefaultStyle;
        }

        /// <summary>Owner of a cell: index of the last region containing it, −1 = default.</summary>
        public int OwnerAt(int x, int y)
        {
            for (int i = Regions.Count - 1; i >= 0; i--)
            {
                if (Regions[i].Area.Contains(x, y))
                {
                    return i;
                }
            }
            return -1;
        }

        // ------------------------------------------------------------------ file

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("// Küsten-Bereiche (gemischte Küsten-Stile) – Dragon Map Studio / WorldForge.");
            sb.AppendLine("// Standard = Stil für alles außerhalb der Bereiche. Bereich = x y Breite Höhe Stil (der spätere Bereich gewinnt bei Überlappung).");
            sb.AppendLine($"Standard = {DefaultStyle}");
            foreach (CoastRegion r in Regions)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Bereich = {0} {1} {2} {3} {4}", r.Area.X, r.Area.Y, r.Area.Width, r.Area.Height, r.Style));
            }
            return sb.ToString();
        }

        public static CoastRegionSet FromText(string text)
        {
            var set = new CoastRegionSet();
            foreach (string raw in (text ?? string.Empty).Split('\n'))
            {
                string line = raw;
                int c = line.IndexOf("//", StringComparison.Ordinal);
                if (c >= 0)
                {
                    line = line.Substring(0, c);
                }
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (key.Equals("Standard", StringComparison.OrdinalIgnoreCase))
                {
                    if (v.Length > 0)
                    {
                        set.DefaultStyle = v;
                    }
                }
                else if (key.Equals("Bereich", StringComparison.OrdinalIgnoreCase))
                {
                    string[] p = v.Split(new[] { ' ', '\t' }, 5, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 5 && int.TryParse(p[0], out int x) && int.TryParse(p[1], out int y) && int.TryParse(p[2], out int w) && int.TryParse(p[3], out int h) && w > 0 && h > 0)
                    {
                        set.Regions.Add(new CoastRegion { Area = new Rectangle(x, y, w, h), Style = p[4].Trim() });
                    }
                }
            }
            return set;
        }

        public static CoastRegionSet Load(string path)
        {
            try
            {
                return path != null && File.Exists(path) ? FromText(File.ReadAllText(path)) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, ToText(), new UTF8Encoding(true));
        }

        // ------------------------------------------------------------------ building

        /// <summary>
        /// Builds the coast of 'area' with the mixed styles. First the land rings of every style (each on its own cells), then the
        /// coast of every style. The water is detected once with the rules of all styles, and the land height of a water body is
        /// measured with the ring value of the style of each shore cell – so the styles agree on the water and its height.
        /// Every step goes to 'apply' at once (the next step plans on the changed map). Returns the report and the changed cells.
        /// </summary>
        public (string report, HashSet<int> changed) Build(MapData map, Rectangle area, Action<List<StaticChange>, List<LandChange>> apply, bool[] waterCells = null)
        {
            apply ??= map.Apply;
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var changed = new HashSet<int>();
            var lines = new List<string>();
            int W = map.Width;
            var steps = new List<(int owner, Rectangle part, string name, CoastStyle style)>();
            for (int step = -1; step < Regions.Count; step++)
            {
                Rectangle part = step < 0 ? area : Rectangle.Intersect(area, Regions[step].Area);
                string name = step < 0 ? DefaultStyle : Regions[step].Style;
                // the default only matters where a cell of the area is not covered by a region
                if (part.IsEmpty || (step < 0 && Regions.Any(r => r.Area.Contains(area))))
                {
                    continue;
                }
                CoastStyle s = CoastStyle.Load(name);
                if (s == null)
                {
                    lines.Add($"Stil '{name}' nicht gefunden");
                    continue;
                }
                s.Name = name;
                steps.Add((step, part, name, s));
            }
            if (steps.Count == 0)
            {
                return (string.Join(" · ", lines), changed);
            }
            Func<int, int, int> landHeight = LandHeight(map, steps.Select(st => st.style));
            int Index(StaticChange c)
            {
                StaticItem it = c.Before ?? c.After;
                return it.Y * W + it.X;
            }

            // 1) land rings of every style on its own cells (the water as the coast sees it – so a second build changes nothing)
            bool[] ringWater = waterCells ?? CoastBuilder.WaterMask(map, area, steps.Select(st => st.style));
            foreach (var (owner, part, _, s) in steps)
            {
                RingProfile ring = string.IsNullOrWhiteSpace(s.LandRings) ? null : RingProfile.Load(s.LandRings);
                if (ring == null)
                {
                    continue;
                }
                ring.Mode = RingMode.CoastLand;
                var r = ring.Plan(map, part, null, ringWater);
                var rs = r.statics.Where(c => OwnerAt(Index(c) % W, Index(c) / W) == owner).ToList();
                var rl = r.land.Where(l => OwnerAt(l.Index % W, l.Index / W) == owner).ToList();
                apply(rs, rl);
                changed.UnionWith(rl.Select(l => l.Index));
            }

            // 2) the water once (after the rings, as with a single style), then the coast of every style on its own cells
            waterCells ??= CoastBuilder.WaterMask(map, area, steps.Select(st => st.style));
            foreach (var (owner, part, name, s) in steps)
            {
                var plan = CoastBuilder.Plan(map, part, s, waterCells, null, landHeight);
                var st = plan.statics.Where(c => OwnerAt(Index(c) % W, Index(c) / W) == owner).ToList();
                var ld = plan.land.Where(l => OwnerAt(l.Index % W, l.Index / W) == owner).ToList();
                apply(st, ld);
                changed.UnionWith(st.Select(Index));
                changed.UnionWith(ld.Select(l => l.Index));
                lines.Add($"{(owner < 0 ? "Standard" : "Bereich " + (owner + 1))} '{name}': {st.Count} Statics, {ld.Count} Land");
            }
            return (string.Join(" · ", lines), changed);
        }

        /// <summary>Land height before the land rings: the ring value of the style of each cell is added back.</summary>
        private Func<int, int, int> LandHeight(MapData map, IEnumerable<CoastStyle> styles)
        {
            var ringOffset = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (CoastStyle s in styles)
            {
                ringOffset[s.Name ?? string.Empty] = CoastBuilder.RingShoreOffset(s);
            }
            return (x, y) => map.LandZ(x, y) - (ringOffset.TryGetValue(StyleAt(x, y), out int o) ? o : 0);
        }

        /// <summary>Coast check with the style of every cell. Problems by name, positions by name.</summary>
        public (Dictionary<string, int> problems, Dictionary<string, List<Point>> where, int shore, int water) Verify(MapData map, Rectangle area)
        {
            var problems = new Dictionary<string, int>();
            var where = new Dictionary<string, List<Point>>();
            int shore = 0, water = 0;
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var steps = new List<(int owner, Rectangle part, CoastStyle style)>();
            for (int step = -1; step < Regions.Count; step++)
            {
                Rectangle part = step < 0 ? area : Rectangle.Intersect(area, Regions[step].Area);
                string name = step < 0 ? DefaultStyle : Regions[step].Style;
                CoastStyle st = part.IsEmpty ? null : CoastStyle.Load(name);
                if (st != null)
                {
                    st.Name = name;
                    steps.Add((step, part, st));
                }
            }
            if (steps.Count == 0)
            {
                return (problems, where, shore, water);
            }
            bool[] waterCells = steps.Count == 1 ? null : CoastBuilder.WaterMask(map, area, steps.Select(t => t.style));
            Func<int, int, int> landHeight = steps.Count == 1 ? null : LandHeight(map, steps.Select(t => t.style));
            foreach (var (step, part, s) in steps)
            {
                var v = CoastBuilder.Verify(map, part, s, waterCells, landHeight);
                shore += v.shore;
                water += v.water;
                foreach (var kv in v.where)
                {
                    var mine = kv.Value.Where(pt => OwnerAt(pt.X, pt.Y) == step).ToList();
                    if (mine.Count == 0)
                    {
                        continue;
                    }
                    string key = Regions.Count == 0 ? kv.Key : $"{kv.Key} [{s.Name}]";
                    problems[key] = problems.GetValueOrDefault(key) + mine.Count;
                    if (!where.TryGetValue(key, out var list))
                    {
                        where[key] = list = new List<Point>();
                    }
                    list.AddRange(mine);
                }
            }
            return (problems, where, shore, water);
        }
    }
}
