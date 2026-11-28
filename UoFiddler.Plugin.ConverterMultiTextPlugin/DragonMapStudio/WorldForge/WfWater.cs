// /***************************************************************************
//  *
//  * WorldForge – phase 2 "Wasser": rivers from the mountains to the sea, mountain lakes, lava streams, sea shelf.
//  * Also the path search (Dijkstra on a coarse grid) used by rivers and roads.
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
    /// <summary>Shortest path on a coarse grid (cell = <c>step</c> tiles of the world).</summary>
    internal static class WfPath
    {
        /// <param name="cost">cost of entering world tile (to) from (from); &lt; 0 = blocked</param>
        public static List<PointF> Find(WfWorld w, Point start, Func<int, bool> isTarget, Func<int, int, float> cost, Rectangle region, int step, CancellationToken cancel)
        {
            step = Math.Max(1, step);
            region = Rectangle.Intersect(region, new Rectangle(0, 0, w.Width, w.Height));
            int gw = Math.Max(1, region.Width / step), gh = Math.Max(1, region.Height / step);
            int gn = gw * gh;
            var dist = new float[gn];
            var prev = new int[gn];
            for (int k = 0; k < gn; k++)
            {
                dist[k] = float.MaxValue;
                prev[k] = -1;
            }
            int sx = Math.Clamp((start.X - region.X) / step, 0, gw - 1), sy = Math.Clamp((start.Y - region.Y) / step, 0, gh - 1);
            int s = sy * gw + sx;
            dist[s] = 0;
            var queue = new PriorityQueue<int, float>();
            queue.Enqueue(s, 0);
            int found = -1;
            int[] ox = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] oy = { 0, 0, 1, -1, 1, -1, 1, -1 };
            int pops = 0;
            while (queue.TryDequeue(out int cur, out float d))
            {
                if (d > dist[cur])
                {
                    continue;
                }
                if ((++pops & 4095) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                }
                int cx = cur % gw, cy = cur / gw;
                int wi = WorldIndex(w, region, step, cx, cy);
                if (cur != s && isTarget(wi))
                {
                    found = cur;
                    break;
                }
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + ox[k], ny = cy + oy[k];
                    if (nx < 0 || ny < 0 || nx >= gw || ny >= gh)
                    {
                        continue;
                    }
                    int nb = ny * gw + nx;
                    float c = cost(wi, WorldIndex(w, region, step, nx, ny));
                    if (c < 0)
                    {
                        continue;
                    }
                    float nd = d + c * (k >= 4 ? 1.4142f : 1f);
                    if (nd < dist[nb])
                    {
                        dist[nb] = nd;
                        prev[nb] = cur;
                        queue.Enqueue(nb, nd);
                    }
                }
            }
            if (found < 0)
            {
                return null;
            }
            var path = new List<PointF>();
            for (int k = found; k >= 0; k = prev[k])
            {
                path.Add(new PointF(region.X + (k % gw) * step + step / 2f, region.Y + (k / gw) * step + step / 2f));
            }
            path.Reverse();
            return Smooth(path, 3);
        }

        private static int WorldIndex(WfWorld w, Rectangle region, int step, int cx, int cy)
        {
            int x = Math.Min(w.Width - 1, region.X + cx * step + step / 2), y = Math.Min(w.Height - 1, region.Y + cy * step + step / 2);
            return y * w.Width + x;
        }

        /// <summary>Chaikin corner cutting (keeps the ends).</summary>
        public static List<PointF> Smooth(List<PointF> pts, int iterations)
        {
            for (int it = 0; it < iterations && pts.Count > 2; it++)
            {
                var o = new List<PointF> { pts[0] };
                for (int k = 0; k < pts.Count - 1; k++)
                {
                    PointF a = pts[k], b = pts[k + 1];
                    o.Add(new PointF(a.X * 0.75f + b.X * 0.25f, a.Y * 0.75f + b.Y * 0.25f));
                    o.Add(new PointF(a.X * 0.25f + b.X * 0.75f, a.Y * 0.25f + b.Y * 0.75f));
                }
                o.Add(pts[pts.Count - 1]);
                pts = o;
            }
            return pts;
        }

        /// <summary>Points every <paramref name="spacing"/> tiles along the path, with the position 0..1.</summary>
        public static IEnumerable<(float x, float y, float t)> Walk(List<PointF> pts, float spacing)
        {
            double total = 0;
            for (int k = 1; k < pts.Count; k++)
            {
                total += Dist(pts[k - 1], pts[k]);
            }
            if (total <= 0)
            {
                yield return (pts[0].X, pts[0].Y, 0);
                yield break;
            }
            double run = 0;
            for (int k = 1; k < pts.Count; k++)
            {
                PointF a = pts[k - 1], b = pts[k];
                double len = Dist(a, b);
                int steps = Math.Max(1, (int)Math.Ceiling(len / spacing));
                for (int j = 0; j < steps; j++)
                {
                    double f = (double)j / steps;
                    yield return ((float)(a.X + (b.X - a.X) * f), (float)(a.Y + (b.Y - a.Y) * f), (float)((run + len * f) / total));
                }
                run += len;
            }
            PointF e = pts[pts.Count - 1];
            yield return (e.X, e.Y, 1);
        }

        private static double Dist(PointF a, PointF b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }

    internal static class WfWater
    {
        public static void Run(WfProject p, WfWorld w, DragonRuleSet rules, CancellationToken cancel)
        {
            WfWaterSettings s = p.Water;
            int rivers = 0, lava = 0;
            if (s.Rivers)
            {
                rivers = Rivers(p, w, cancel, out lava);
            }
            int shelf = s.ShelfWidth > 0 ? Shelf(p, w, rules, cancel) : 0;
            w.AddLog($"Wasser: {rivers} Flüsse, {lava} Lava-Ströme, {shelf:N0} Schelf-Tiles");
        }

        private static int Rivers(WfProject p, WfWorld w, CancellationToken cancel, out int lavaStreams)
        {
            WfWaterSettings s = p.Water;
            WfGroundSettings g = p.Ground;
            int W = w.Width, H = w.Height, n = W * H;
            lavaStreams = 0;
            // cells and bounds per owner
            int owners = w.OwnerThemes.Count;
            var count = new int[owners];
            var bounds = new Rectangle[owners];
            var maxAlt = new float[owners];
            for (int i = 0; i < n; i++)
            {
                int o = w.Owner[i];
                if (o < 0 || o >= owners || !w.IsLand(i))
                {
                    continue;
                }
                int x = i % W, y = i / W;
                bounds[o] = count[o] == 0 ? new Rectangle(x, y, 1, 1) : Rectangle.Union(bounds[o], new Rectangle(x, y, 1, 1));
                count[o]++;
                maxAlt[o] = Math.Max(maxAlt[o], w.Alt[i]);
            }
            var noise = new PerlinNoise(p.Seed + 41);
            int made = 0;
            for (int o = 0; o < owners; o++)
            {
                if (count[o] == 0)
                {
                    continue;
                }
                WfFeature f = o < p.Features.Count ? p.Features[o] : null;
                WfTheme theme = w.OwnerThemes[o];
                bool volcano = f != null && f.Kind == WfFeatureKind.Volcano;
                double area = count[o] / (w.Scale * w.Scale);
                int want;
                if (volcano)
                {
                    want = f.Rivers >= 0 ? f.Rivers : 2;
                }
                else if (f != null && f.Rivers >= 0)
                {
                    want = f.Rivers;
                }
                else
                {
                    want = theme == WfTheme.Desert || theme == WfTheme.Volcanic || theme == WfTheme.Wasteland ? 0 : (int)Math.Clamp(area / 55000, 0, 4);
                }
                if (want <= 0)
                {
                    continue;
                }
                var rnd = new Random(p.Seed * 13 + o * 977);
                // source candidates: the highest land of the element (but not the volcano crater)
                float thr = maxAlt[o] * (volcano ? 0.55f : 0.6f);
                var cand = new List<int>();
                Rectangle b = bounds[o];
                for (int y = b.Top; y < b.Bottom; y++)
                {
                    for (int x = b.Left; x < b.Right; x++)
                    {
                        int i = y * W + x;
                        if (w.Owner[i] == o && w.IsLand(i) && w.Alt[i] >= thr && (volcano ? w.Terrain[i] != WfTerrain.Lava : true))
                        {
                            cand.Add(i);
                        }
                    }
                }
                if (cand.Count == 0)
                {
                    continue;
                }
                var sources = new List<int>();
                double minDist = Math.Max(b.Width, b.Height) / (want + 1.0);
                for (int attempt = 0; attempt < 200 && sources.Count < want; attempt++)
                {
                    int c = cand[rnd.Next(cand.Count)];
                    if (sources.All(q => Math.Abs(q % W - c % W) + Math.Abs(q / W - c / W) > minDist))
                    {
                        sources.Add(c);
                    }
                }
                Rectangle region = Rectangle.Inflate(b, w.S(60), w.S(60));
                int step = Math.Max(1, (int)Math.Round(3 * w.Scale));
                foreach (int src in sources)
                {
                    cancel.ThrowIfCancellationRequested();
                    Point start = new Point(src % W, src / W);
                    double meander = Math.Clamp(s.Meander, 0, 1);
                    List<PointF> path = WfPath.Find(w, start,
                        i => w.Terrain[i] == WfTerrain.DeepWater || (w.Flags[i] & WfFlag.River) != 0,
                        (from, to) =>
                        {
                            if (w.Terrain[to] == WfTerrain.Void)
                            {
                                return -1;
                            }
                            float up = Math.Max(0, w.Alt[to] - w.Alt[from]);
                            double nz = noise.Fbm((to % W) / w.Scale / 35.0, (to / W) / w.Scale / 35.0, 3, 0.5, 2);
                            return (float)(1 + up * 6 + nz * meander * 6 + (WfTerrainInfo.IsMountain(w.Terrain[to]) ? 2 : 0));
                        }, region, step, cancel);
                    if (path == null || path.Count < 3)
                    {
                        continue;
                    }
                    if (volcano)
                    {
                        PaintLava(p, w, path);
                        lavaStreams++;
                    }
                    else
                    {
                        PaintRiver(p, w, path, theme);
                        made++;
                    }
                }
            }
            if (made > 0)
            {
                // flatten the land next to the rivers (no cliffs at the banks)
                float[] d = w.Distance(i => (w.Flags[i] & WfFlag.River) != 0, w.S(10));
                for (int i = 0; i < n; i++)
                {
                    if (d[i] > 0 && d[i] <= w.S(10) && w.IsLand(i) && !WfTerrainInfo.IsMountain(w.Terrain[i]) && (w.Flags[i] & WfFlag.Protected) == 0)
                    {
                        w.Alt[i] = Math.Min(w.Alt[i], g.BaseAltitude + d[i] / (float)w.Scale * 1.3f);
                    }
                }
            }
            return made;
        }

        private static void PaintRiver(WfProject p, WfWorld w, List<PointF> path, WfTheme theme)
        {
            WfWaterSettings s = p.Water;
            WfGroundSettings g = p.Ground;
            float spacing = 0.7f;
            bool first = true;
            foreach (var (px, py, t) in WfPath.Walk(path, spacing))
            {
                double width = (s.RiverWidthStart + (s.RiverWidthEnd - s.RiverWidthStart) * t) * w.Scale;
                double r = Math.Max(0.5, width / 2);
                double bank = r + Math.Max(0, s.BankWidth) * w.Scale;
                if (first && s.SourceLakes)
                {
                    r = Math.Max(r, 4 * w.Scale);
                    bank = r + Math.Max(1, s.BankWidth) * w.Scale;
                    first = false;
                }
                int rr = (int)Math.Ceiling(bank);
                for (int dy = -rr; dy <= rr; dy++)
                {
                    for (int dx = -rr; dx <= rr; dx++)
                    {
                        int x = (int)(px + dx), y = (int)(py + dy);
                        if (!w.InBounds(x, y))
                        {
                            continue;
                        }
                        double dd = Math.Sqrt((x + 0.5 - px) * (x + 0.5 - px) + (y + 0.5 - py) * (y + 0.5 - py));
                        int i = y * w.Width + x;
                        if ((w.Flags[i] & WfFlag.Protected) != 0 || w.Terrain[i] == WfTerrain.Void)
                        {
                            continue;
                        }
                        if (dd <= r)
                        {
                            w.Terrain[i] = WfTerrain.DeepWater;
                            w.Alt[i] = g.WaterAltitude;
                            w.Flags[i] |= WfFlag.River;
                        }
                        else if (dd <= bank && w.IsLand(i) && (w.Flags[i] & WfFlag.River) == 0)
                        {
                            if (!WfTerrainInfo.IsMountain(w.Terrain[i]))
                            {
                                w.Terrain[i] = theme == WfTheme.Snow ? WfTerrain.SnowMeadow : WfTerrain.Beach;
                            }
                            w.Alt[i] = Math.Min(w.Alt[i], g.BaseAltitude);
                        }
                    }
                }
            }
        }

        private static void PaintLava(WfProject p, WfWorld w, List<PointF> path)
        {
            foreach (var (px, py, t) in WfPath.Walk(path, 0.7f))
            {
                double r = Math.Max(0.6, (1.6 - t * 0.6) * w.Scale);
                int rr = (int)Math.Ceiling(r);
                for (int dy = -rr; dy <= rr; dy++)
                {
                    for (int dx = -rr; dx <= rr; dx++)
                    {
                        int x = (int)(px + dx), y = (int)(py + dy);
                        if (!w.InBounds(x, y) || dx * dx + dy * dy > r * r + 0.5)
                        {
                            continue;
                        }
                        int i = y * w.Width + x;
                        if (w.IsLand(i))
                        {
                            w.Terrain[i] = WfTerrain.Lava;
                            w.Flags[i] |= WfFlag.River;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Shallow water in front of sandy coasts (like the gallery / the video): sand floor below the water line, water statics on top,
        /// a soft, wavy outer edge. The first ring of deep water gets water statics too, so the shore transition tiles below do not show.
        /// </summary>
        private static int Shelf(WfProject p, WfWorld w, DragonRuleSet rules, CancellationToken cancel)
        {
            WfWaterSettings s = p.Water;
            int W = w.Width, H = w.Height, n = W * H;
            float max = w.S(s.ShelfWidth);
            bool full = w.Scale >= 0.999;
            float[] dBeach = w.Distance(i => s.ShelfOnlyBeach
                ? w.Terrain[i] == WfTerrain.Beach || w.Terrain[i] == WfTerrain.Desert
                : w.IsLand(i) && !WfTerrainInfo.IsMountain(w.Terrain[i]) && w.Terrain[i] != WfTerrain.Lava, (int)(max * 2) + 2);
            float[] dLand = w.Distance(i => w.IsLand(i), (int)(max * 2) + 2);
            var noise = new PerlinNoise(p.Seed + 51);
            var detail = new PerlinNoise(p.Seed + 53);
            List<ushort> ids = WfProject.ParseIds(s.ShelfStatics);
            int count = 0;
            var shelf = new bool[n];
            for (int y = 0; y < H; y++)
            {
                if ((y & 127) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                }
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (w.Terrain[i] != WfTerrain.DeepWater || (w.Flags[i] & WfFlag.River) != 0 || dLand[i] <= 0)
                    {
                        continue;
                    }
                    // a beach close by, not only a rock coast; width wanders along the coast, fine waves on the edge
                    double lim = max * (0.35 + noise.Fbm(x / w.Scale / 45, y / w.Scale / 45, 3, 0.5, 2) * 1.3)
                                 + (detail.Fbm(x / w.Scale / 6, y / w.Scale / 6, 2, 0.5, 2) - 0.5) * 1.6 * w.Scale;
                    if (dBeach[i] <= lim && dLand[i] <= lim + 1)
                    {
                        shelf[i] = true;
                    }
                }
            }
            // no single shelf tiles / holes
            for (int pass = 0; pass < 2; pass++)
            {
                var copy = (bool[])shelf.Clone();
                for (int y = 1; y < H - 1; y++)
                {
                    for (int x = 1; x < W - 1; x++)
                    {
                        int i = y * W + x;
                        if (w.Terrain[i] != WfTerrain.DeepWater || (w.Flags[i] & WfFlag.River) != 0)
                        {
                            continue;
                        }
                        int c = 0;
                        for (int k = 0; k < 8; k++)
                        {
                            if (copy[i + Off8(k, W)])
                            {
                                c++;
                            }
                        }
                        if (!copy[i] && c >= 5)
                        {
                            shelf[i] = true;
                        }
                        else if (copy[i] && c <= 1)
                        {
                            shelf[i] = false;
                        }
                    }
                }
            }
            var covered = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!shelf[i])
                {
                    continue;
                }
                w.Terrain[i] = WfTerrain.Shelf;
                w.Alt[i] = s.ShelfFloorZ;
                count++;
                covered[i] = true;
            }
            if (s.ShelfCoverEdge)
            {
                for (int y = 1; y < H - 1; y++)
                {
                    for (int x = 1; x < W - 1; x++)
                    {
                        int i = y * W + x;
                        if (!shelf[i])
                        {
                            continue;
                        }
                        for (int k = 0; k < 8; k++)
                        {
                            int j = i + Off8(k, W);
                            if (w.Terrain[j] == WfTerrain.DeepWater && (w.Flags[j] & WfFlag.River) == 0)
                            {
                                covered[j] = true;
                            }
                        }
                    }
                }
            }
            ids = ids.Where(WfValid.Static).ToList();
            if (full && ids.Count > 0)
            {
                // edges like Dragon: the water transition of the rules (Water2x.txt …) by the 8 neighbours (NW N NE E SE S SW W),
                // A = water (shelf or sea), B = land; inside the shelf the plain water statics
                Dictionary<byte, ushort[]> edges = WaterEdges(rules, p.Groups.DeepWater);
                int[] ox = { -1, 0, 1, 1, 1, 0, -1, -1 }, oy = { -1, -1, -1, 0, 1, 1, 1, 0 };
                int edgeCount = 0;
                for (int i = 0; i < n; i++)
                {
                    if (!covered[i])
                    {
                        continue;
                    }
                    int x = i % W, y = i / W;
                    byte mask = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        int xx = x + ox[k], yy = y + oy[k];
                        if (w.InBounds(xx, yy))
                        {
                            int j = yy * W + xx;
                            if (!WfTerrainInfo.IsWater(w.Terrain[j]) && w.Terrain[j] != WfTerrain.Void)
                            {
                                mask |= (byte)(1 << k);
                            }
                        }
                    }
                    ushort id;
                    if (mask != 0 && edges.TryGetValue(mask, out ushort[] e) && e.Length > 0)
                    {
                        id = e[WfMath.Hash(p.Seed + 5, x, y) % e.Length];
                        edgeCount++;
                    }
                    else
                    {
                        id = ids[WfMath.Hash(p.Seed, x, y) % ids.Count];
                    }
                    w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = s.ShelfStaticZ, Absolute = true, Id = id });
                }
                w.AddLog($"Schelf: {edgeCount:N0} Ufer-Kanten aus den Dragon-Wasser-Übergängen ({edges.Count} Masken)");
            }
            else if (full)
            {
                w.AddLog("Schelf: keine gültigen Wasser-Statics (Liste prüfen) – nur der Boden.");
            }
            return count;
        }

        /// <summary>Mask → water edge statics from the static transition rules of the water group (as Dragon builds coasts).</summary>
        private static Dictionary<byte, ushort[]> WaterEdges(DragonRuleSet rules, int waterGroup)
        {
            var map = new Dictionary<byte, ushort[]>();
            if (rules == null)
            {
                return map;
            }
            foreach (TransitionRule r in rules.Transitions.Where(t => t.Enabled && t.Layer == TransitionLayer.Static && t.GroupA == waterGroup).OrderBy(t => t.ScriptSet == 2 ? 0 : 1))
            {
                TransitionFile f = rules.FindTransitionFile(r.File);
                if (f == null)
                {
                    continue;
                }
                foreach (TransitionPattern tp in f.Patterns)
                {
                    ushort[] ids = tp.GetTileIds().Where(id => id != 0 && WfValid.Static(id)).ToArray();
                    if (ids.Length > 0 && !map.ContainsKey(tp.Mask))
                    {
                        map[tp.Mask] = ids;
                    }
                }
            }
            return map;
        }

        private static int Off8(int k, int w)
        {
            switch (k)
            {
                case 0: return -w - 1;
                case 1: return -w;
                case 2: return -w + 1;
                case 3: return -1;
                case 4: return 1;
                case 5: return w - 1;
                case 6: return w;
                default: return w + 1;
            }
        }
    }
}
