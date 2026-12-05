// /***************************************************************************
//  *
//  * WorldForge – runs the phases and turns the world into a Dragon colour map + statics layer.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    [Flags]
    public enum WfPhases
    {
        None = 0,
        Ground = 1,
        Water = 2,
        Settlements = 4,
        Flora = 8,
        Dungeons = 16,
        All = Ground | Water | Settlements | Flora | Dungeons
    }

    public enum WfView
    {
        [System.ComponentModel.Description("Gelände (mit Relief)")] Terrain,
        [System.ComponentModel.Description("Höhe")] Height,
        [System.ComponentModel.Description("Dragon-Farben")] Dragon
    }

    /// <summary>Checks static ids against the client files (art present, tiledata name not "unused"); cached.</summary>
    public static class WfValid
    {
        private static readonly sbyte[] Cache = new sbyte[65536];

        public static void Reset()
        {
            Array.Clear(Cache, 0, Cache.Length);
            _placeholders = null;
        }

        private static HashSet<long> _placeholders;

        /// <summary>Hash of the art picture (size + pixels), 0 = no art.</summary>
        private static long ArtHash(int id)
        {
            Bitmap b = Ultima.Art.GetStatic(id);
            if (b == null)
            {
                return 0;
            }
            lock (b)
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, b.PixelFormat);
                try
                {
                    unchecked
                    {
                        long h = 1469598103934665603L ^ (b.Width * 31L + b.Height);
                        int bytes = Math.Abs(d.Stride) * b.Height;
                        var buf = new byte[bytes];
                        Marshal.Copy(d.Scan0, buf, 0, bytes);
                        for (int k = 0; k < buf.Length; k++)
                        {
                            h = (h ^ buf[k]) * 1099511628211L;
                        }
                        return h;
                    }
                }
                finally
                {
                    b.UnlockBits(d);
                }
            }
        }

        /// <summary>
        /// The client shows ids without real art as one picture ("UNUSED"). That picture is found once: the art that many
        /// ids without a name share. Ids showing it are invalid.
        /// </summary>
        private static bool IsPlaceholder(int id)
        {
            if (_placeholders == null)
            {
                var count = new Dictionary<long, int>();
                int last = Math.Min(UoArtCache.MaxItemId, 0xFFFF), seen = 0;
                for (int k = 1; k <= last && seen < 4000; k++)
                {
                    string n = UoArtCache.ItemName(k).Trim().ToLowerInvariant();
                    if (n.Length > 0 && !n.StartsWith("unused", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    long h = ArtHash(k);
                    if (h == 0)
                    {
                        continue;
                    }
                    seen++;
                    count.TryGetValue(h, out int c);
                    count[h] = c + 1;
                }
                _placeholders = new HashSet<long>(count.Where(kv => kv.Value >= 6).Select(kv => kv.Key));
            }
            return _placeholders.Count > 0 && _placeholders.Contains(ArtHash(id));
        }

        public static bool Static(ushort id)
        {
            sbyte c = Cache[id];
            if (c != 0)
            {
                return c > 0;
            }
            bool ok = id != 0;
            if (ok)
            {
                try
                {
                    string name = UoArtCache.ItemName(id).Trim().ToLowerInvariant();
                    if (name.StartsWith("unused", StringComparison.Ordinal))
                    {
                        ok = false;
                    }
                    else if (UoArtCache.ArtAvailableCached && !UoArtCache.IsValidStatic(id))
                    {
                        ok = false;
                    }
                    else if (UoArtCache.ArtAvailableCached && IsPlaceholder(id))
                    {
                        ok = false;
                    }
                }
                catch (Exception)
                {
                    ok = true;
                }
            }
            Cache[id] = (sbyte)(ok ? 1 : -1);
            return ok;
        }
    }

    /// <summary>Correction run: Dragon's map repair over the colour map of the world; changes go back into the world and are marked.</summary>
    public static class WfFix
    {
        /// <summary>
        /// Slope limit: a land tile may be at most MaxStep (mountains MaxMountainStep) higher than any neighbour – too high tiles are
        /// lowered step by step (peaks stay where the neighbours allow). Water, coast and protected tiles stay.
        /// </summary>
        public static int LimitSlopes(WfProject p, WfWorld w, CancellationToken cancel)
        {
            int W = w.Width, H = w.Height;
            float stepLand = Math.Max(2, p.Fix.MaxStep), stepRock = Math.Max(2, p.Fix.MaxMountainStep);
            var touched = new bool[W * H];
            int count = 0;
            for (int pass = 0; pass < 60; pass++)
            {
                cancel.ThrowIfCancellationRequested();
                int changed = 0;
                for (int y = 1; y < H - 1; y++)
                {
                    for (int x = 1; x < W - 1; x++)
                    {
                        int i = y * W + x;
                        if (!w.IsLand(i) || (w.Flags[i] & WfFlag.Protected) != 0)
                        {
                            continue;
                        }
                        float step = WfTerrainInfo.IsMountain(w.Terrain[i]) ? stepRock : stepLand;
                        float min = float.MaxValue;
                        for (int k = 0; k < 4; k++)
                        {
                            int j = k == 0 ? i - 1 : k == 1 ? i + 1 : k == 2 ? i - W : i + W;
                            if (w.IsLand(j) && (w.CoastRing == null || !w.CoastRing.Contains(j)))
                            {
                                min = Math.Min(min, w.Alt[j]);
                            }
                        }
                        if (min != float.MaxValue && w.Alt[i] > min + step)
                        {
                            w.Alt[i] = min + step;
                            changed++;
                            if (!touched[i])
                            {
                                touched[i] = true;
                                count++;
                            }
                        }
                    }
                }
                if (changed == 0)
                {
                    break;
                }
            }
            return count;
        }

        /// <summary>Water areas of at most <paramref name="max"/> tiles (no river, no lake) become land like their neighbours.</summary>
        public static int RemovePonds(WfWorld w, int max)
        {
            int W = w.Width, H = w.Height, n = W * H, changed = 0;
            var seen = new bool[n];
            var stack = new Stack<int>();
            var cells = new List<int>();
            for (int s = 0; s < n; s++)
            {
                if (seen[s] || !w.IsWater(s))
                {
                    continue;
                }
                cells.Clear();
                stack.Push(s);
                seen[s] = true;
                bool keep = false;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    cells.Add(i);
                    keep |= (w.Flags[i] & (WfFlag.River | WfFlag.Lake)) != 0;
                    int x = i % W, y = i / W;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H)
                        {
                            keep = true;
                            continue;
                        }
                        int j = ny * W + nx;
                        if (!seen[j] && w.IsWater(j))
                        {
                            seen[j] = true;
                            stack.Push(j);
                        }
                    }
                }
                if (keep || cells.Count > max)
                {
                    continue;
                }
                foreach (int i in cells)
                {
                    int x = i % W, y = i / W;
                    var votes = new Dictionary<WfTerrain, int>();
                    float sum = 0;
                    int c = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (!w.InBounds(x + dx, y + dy))
                            {
                                continue;
                            }
                            int j = (y + dy) * W + x + dx;
                            if (!w.IsWater(j))
                            {
                                votes.TryGetValue(w.Terrain[j], out int v);
                                votes[w.Terrain[j]] = v + 1;
                                sum += w.Alt[j];
                                c++;
                            }
                        }
                    }
                    if (c == 0)
                    {
                        continue;
                    }
                    w.Terrain[i] = votes.OrderByDescending(kv => kv.Value).First().Key;
                    w.Alt[i] = sum / c;
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>
        /// Two neighbouring terrain classes without a Dragon transition (e.g. beach / savanna): instead of the 1-tile grass line of the
        /// repair, a natural belt of 2–3 tiles of a class that has transitions to both, with an irregular edge, on the side that is not beach.
        /// </summary>
        public static int BridgeBelts(WfProject p, WfWorld w, DragonRuleSet rules, CancellationToken cancel)
        {
            HashSet<int> pairs = rules.MapTransitionPairs();
            bool Has(int a, int b) => a == b || pairs.Contains(DragonRuleSet.PairKey(a, b)) || pairs.Contains(DragonRuleSet.PairKey(b, a));
            WfTerrain[] bridges = { WfTerrain.Grass, WfTerrain.Dirt, WfTerrain.Prairie, WfTerrain.Wasteland, WfTerrain.Forest, WfTerrain.Desert, WfTerrain.Rock };
            int W = w.Width, H = w.Height, painted = 0;
            var noise = new PerlinNoise(p.Seed + 91);
            var src = (WfTerrain[])w.Terrain.Clone();
            var todo = new List<(int i, WfTerrain bridge)>();
            for (int y = 1; y < H - 1; y++)
            {
                if ((y & 255) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                }
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    WfTerrain a = src[i];
                    if ((int)a >= WfTerrainInfo.Count || !WfTerrainInfo.IsLand(a) || (w.Flags[i] & (WfFlag.Protected | WfFlag.Town | WfFlag.Road)) != 0)
                    {
                        continue;
                    }
                    int ga = p.Groups.GroupOf(a);
                    for (int k = 0; k < 4; k++)
                    {
                        int j = k == 0 ? i + 1 : k == 1 ? i - 1 : k == 2 ? i + W : i - W;
                        WfTerrain b = src[j];
                        if ((int)b >= WfTerrainInfo.Count || !WfTerrainInfo.IsLand(b) || b == a)
                        {
                            continue;
                        }
                        int gb = p.Groups.GroupOf(b);
                        if (Has(ga, gb))
                        {
                            continue;
                        }
                        // paint on this cell unless it is the beach (the beach stays at the water)
                        if (a == WfTerrain.Beach && b != WfTerrain.Beach)
                        {
                            continue;
                        }
                        foreach (WfTerrain c in bridges)
                        {
                            int gc = p.Groups.GroupOf(c);
                            if (Has(gc, ga) && Has(gc, gb) && rules.NearestIndex(gc, 0) >= 0)
                            {
                                todo.Add((i, c));
                                break;
                            }
                        }
                        break;
                    }
                }
            }
            foreach (var (i, c) in todo)
            {
                int x = i % W, y = i / W;
                int r = 1 + (int)(noise.Fbm(x / 9.0, y / 9.0, 2, 0.5, 2) * 3);
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy > r * r + 1 || !w.InBounds(x + dx, y + dy))
                        {
                            continue;
                        }
                        int j = (y + dy) * W + x + dx;
                        WfTerrain t = w.Terrain[j];
                        if (t == c || !WfTerrainInfo.IsLand(t) || t == WfTerrain.Beach || WfTerrainInfo.IsMountain(t) && c != WfTerrain.Rock
                            || (w.Flags[j] & (WfFlag.Protected | WfFlag.Town | WfFlag.Road | WfFlag.Building)) != 0 || (int)t >= WfTerrainInfo.Count)
                        {
                            continue;
                        }
                        w.Terrain[j] = c;
                        painted++;
                    }
                }
            }
            return painted;
        }

        public static void Run(WfProject p, WfWorld w, DragonRuleSet rules, CancellationToken cancel)
        {
            WfFixSettings f = p.Fix;
            int belts = BridgeBelts(p, w, rules, cancel);
            if (belts > 0)
            {
                w.AddLog($"Übergangs-Gürtel: {belts:N0} Tiles (2–3 Tiles breit statt 1-Tile-Brücke, wo Dragon keinen Übergang hat)");
            }
            IndexedMap map = WfForge.ToColorMap(p, w, rules, quiet: true);
            ushort[] before = (ushort[])map.Pixels.Clone();
            var o = new MapFixOptions
            {
                RemoveThin = f.RemoveThin, BridgeMissing = f.BridgeMissing, MountainProfile = f.MountainProfile,
                MountainHeights = RingProfile.Load(f.MountainRingProfile) is RingProfile rp ? string.Join(" ", rp.Values().Select(v => Math.Max(1, v))) : f.MountainHeights,
                LimitSteps = f.LimitSteps, MaxStep = f.MaxStep, MaxMountainStep = f.MaxMountainStep, SurroundRules = f.SurroundRules ?? string.Empty,
                WaterGroup = p.Groups.DeepWater, MountainGroup = p.Groups.Rock, FallbackGroup = p.Groups.Grass,
                SkipGroups = p.Groups.CaveEntrance.ToString("x2")
            };
            MapFixReport report;
            try
            {
                report = MapFixer.Fix(map, rules, o, null, cancel);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                w.AddLog("Korrektur-Lauf: Fehler – " + ex.Message);
                return;
            }
            var group = new int[rules.Palette.Count];
            var alt = new int[rules.Palette.Count];
            for (int k = 0; k < group.Length; k++)
            {
                group[k] = rules.Palette[k].Defined ? rules.Palette[k].Group : -1;
                alt[k] = rules.Palette[k].Altitude;
            }
            var byGroup = new Dictionary<int, WfTerrain>();
            for (int t = WfTerrainInfo.Count - 1; t >= 0; t--)
            {
                byGroup[p.Groups.GroupOf((WfTerrain)t)] = (WfTerrain)t;
            }
            byGroup[p.Groups.DeepWater] = WfTerrain.DeepWater;
            byGroup[p.Groups.Grass] = WfTerrain.Grass;
            // sand is land (beach / desert), never the shelf: a repaired sand tile must not become water
            byGroup[p.Groups.Desert] = WfTerrain.Desert;
            byGroup[p.Groups.Beach] = WfTerrain.Beach;
            w.Fixed = new bool[w.Width * w.Height];
            int changed = 0;
            for (int i = 0; i < before.Length; i++)
            {
                ushort c = map.Pixels[i];
                if (c == before[i])
                {
                    continue;
                }
                changed++;
                w.Fixed[i] = true;
                int g = c < group.Length ? group[c] : -1;
                WfTerrain old = w.Terrain[i];
                if (old == WfTerrain.Keep || p.Groups.GroupOf(old) != g || old == WfTerrain.Shelf && g != p.Groups.DeepWater)
                {
                    if (g >= 0 && byGroup.TryGetValue(g, out WfTerrain nt))
                    {
                        w.Terrain[i] = nt;
                    }
                    else
                    {
                        w.Original ??= new ushort[w.Width * w.Height];
                        w.Original[i] = c;
                        w.Terrain[i] = WfTerrain.Keep;
                    }
                }
                if (c < alt.Length)
                {
                    w.Alt[i] = alt[c];
                }
            }
            int smoothed = LimitSlopes(p, w, cancel);
            if (smoothed > 0)
            {
                w.AddLog($"Korrektur-Lauf: {smoothed:N0} Hang-Tiles geglättet (keine Stufe über {p.Fix.MaxMountainStep} im Berg / {p.Fix.MaxStep} sonst – keine schwarzen Streifen)");
            }
            // plants that now stand in water
            int plants = w.Statics.RemoveAll(st => !st.Absolute && w.InBounds(st.X, st.Y) && w.Fixed[st.Y * w.Width + st.X] && w.IsWater(st.Y * w.Width + st.X));
            w.AddLog($"Korrektur-Lauf: {changed:N0} Tiles korrigiert{(plants > 0 ? $", {plants} Pflanzen aus dem Wasser" : string.Empty)}");
            foreach (MapFixEntry e in report.Entries.Where(e => e.Count > 0))
            {
                string where = e.Samples.Count > 0 ? "  z. B. " + string.Join(", ", e.Samples.Take(4).Select(pt => $"{(int)(pt.X / w.Scale)},{(int)(pt.Y / w.Scale)}")) : string.Empty;
                w.AddLog($"   {e.TitleDe}: {e.Count:N0}{(e.Fixed ? " behoben" : " (nur gemeldet)")}{where}");
            }
        }
    }

    public static class WfForge
    {
        public static readonly (WfPhases phase, string name)[] PhaseNames =
        {
            (WfPhases.Ground, "1 Grund (Formen, Höhen, Themen, Strände)"),
            (WfPhases.Water, "2 Wasser (Flüsse, Seen, Lava, Schelf)"),
            (WfPhases.Settlements, "3 Orte & Wege (Städte, Häuser, Hafen, Wege)"),
            (WfPhases.Flora, "4 Bewuchs (Bäume, Pflanzen)"),
            (WfPhases.Dungeons, "5 Höhlen & Dungeons")
        };

        /// <summary>
        /// Builds the world. <paramref name="scale"/> &lt; 1 = preview (same world, fewer tiles, no statics).
        /// <paramref name="studioMap"/> is needed for <see cref="WfBase.StudioMap"/>.
        /// </summary>
        public static WfWorld Build(WfProject p, DragonRuleSet rules, IndexedMap studioMap, double scale, WfPhases phases,
            IProgress<int> progress, CancellationToken cancel, WfSketchImage sketchImage = null)
        {
            int tw = p.Width, th = p.Height;
            if (p.Base == WfBase.StudioMap && studioMap != null)
            {
                tw = studioMap.Width;
                th = studioMap.Height;
            }
            else if (p.Base == WfBase.MulMap)
            {
                WfMulMap mul = WfMulMap.Load(p, rules, null, cancel);
                tw = mul.Map.Width;
                th = mul.Map.Height;
            }
            scale = Math.Clamp(scale, 0.02, 1);
            int W = Math.Max(8, (int)Math.Round(tw * scale)), H = Math.Max(8, (int)Math.Round(th * scale));
            if (scale >= 0.999)
            {
                W = tw;
                H = th;
                scale = 1;
            }
            var w = new WfWorld(W, H, scale);
            var sw = Stopwatch.StartNew();
            progress?.Report(2);

            // phase 1 always runs (it is the base of everything else)
            if (p.Base == WfBase.StudioMap)
            {
                if (studioMap == null)
                {
                    throw new InvalidOperationException("Grundlage 'Aktuelle Karte' gewählt, aber in Dragon Map Studio ist keine Karte offen.");
                }
                WfGround.FromColorMap(p, w, studioMap, rules);
                WfGround.LandSeaRegions(p, w);
                WfTemplates.PasteAll(p, w, cancel);
            }
            else if (p.Base == WfBase.MulMap)
            {
                WfMulMap mul = WfMulMap.Load(p, rules, null, cancel);
                WfGround.FromColorMap(p, w, mul.Map, rules);
                mul.ApplyTo(p, w);
                WfGround.LandSeaRegions(p, w);
                WfTemplates.PasteAll(p, w, cancel);
            }
            else
            {
                WfSketchImage sketch = null;
                if (p.Base == WfBase.Sketch)
                {
                    sketch = sketchImage;
                    if (sketch == null)
                    {
                        if (string.IsNullOrWhiteSpace(p.SketchFile) || !File.Exists(p.SketchFile))
                        {
                            throw new FileNotFoundException("Skizzen-Bild nicht gefunden: " + p.SketchFile);
                        }
                        using (Bitmap b = LoadBitmap(p.SketchFile))
                        {
                            sketch = WfSketch.FromBitmap(b);
                        }
                    }
                }
                WfGround.Run(p, w, sketch, cancel);
            }
            Stamp(w, "Grund", sw);
            progress?.Report(25);

            if ((phases & WfPhases.Water) != 0)
            {
                WfWater.Run(p, w, rules, cancel);
                Stamp(w, "Wasser", sw);
            }
            progress?.Report(45);
            if (p.Features.Any(f => f.Enabled && f.Kind == WfFeatureKind.Multi))
            {
                // castles / multis first: their ground is levelled and the towns and the flora keep away
                WfMultis.PlaceAll(p, w, cancel);
            }

            if ((phases & WfPhases.Settlements) != 0)
            {
                WfSettlements.Run(p, w, cancel);
                Stamp(w, "Orte & Wege", sw);
            }
            progress?.Report(65);
            if ((phases & WfPhases.Dungeons) != 0)
            {
                WfDungeons.Run(p, w, cancel);
                Stamp(w, "Höhlen & Dungeons", sw);
            }
            progress?.Report(80);
            if ((phases & WfPhases.Flora) != 0)
            {
                WfFlora.Run(p, w, rules, cancel);
                Stamp(w, "Bewuchs", sw);
            }
            if (p.Features.Any(f => f.Enabled && f.Kind == WfFeatureKind.Region))
            {
                WfRegions.ApplyAfter(p, w, q => Build(q, rules, studioMap, scale, phases, null, cancel, sketchImage), cancel);
            }
            // correction run (Dragon repair over the whole world), then the coastline on the final land
            if (p.Fix.Enabled)
            {
                WfFix.Run(p, w, rules, cancel);
            }
            int ponds = WfFix.RemovePonds(w, 4);
            if (ponds > 0)
            {
                w.AddLog($"Mini-Teiche (≤ 4 Tiles, kein Fluss / See) zu Land: {ponds:N0} Tiles – Dragon macht daraus sonst einzelne Übergangs-Kacheln mit Wasser-Static");
            }
            if (p.Water.CoastMode == WfCoastMode.CentrEd || p.Water.CoastMode == WfCoastMode.Gallery)
            {
                WfWater.Coastline(p, w, cancel);
            }
            // no static that the client does not have ("unused" / no art) – from any source
            var bad = new Dictionary<ushort, int>();
            int removed = w.Statics.RemoveAll(st =>
            {
                if (WfValid.Static(st.Id))
                {
                    return false;
                }
                bad.TryGetValue(st.Id, out int c);
                bad[st.Id] = c + 1;
                return true;
            });
            if (removed > 0)
            {
                w.AddLog($"Prüfung: {removed:N0} Statics entfernt, die es im Client nicht gibt (unused / ohne Grafik): " +
                         string.Join(", ", bad.OrderByDescending(kv => kv.Value).Take(12).Select(kv => $"{kv.Key:x4}×{kv.Value}")));
            }
            progress?.Report(100);
            return w;
        }

        private static void Stamp(WfWorld w, string phase, Stopwatch sw)
        {
            w.AddLog($"   ({phase} fertig nach {sw.Elapsed.TotalSeconds:0.0} s)");
        }

        /// <summary>Loads a picture without locking the file.</summary>
        public static Bitmap LoadBitmap(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            using (var ms = new MemoryStream(data))
            using (var img = Image.FromStream(ms))
            {
                return new Bitmap(img);
            }
        }

        // ================================================================== output

        /// <summary>The world as a Dragon colour map (colour = group + altitude of the terrain class).</summary>
        public static IndexedMap ToColorMap(WfProject p, WfWorld w, DragonRuleSet rules, bool quiet = false)
        {
            var map = new IndexedMap(w.Width, w.Height, 0, rules.ColorBits == 16 ? 16 : 8);
            var cache = new Dictionary<int, int[]>();
            int fallbackGroup = p.Groups.Grass;
            var missing = new HashSet<int>();

            int[] Lookup(int group)
            {
                lock (cache)
                {
                    if (!cache.TryGetValue(group, out int[] lk))
                    {
                        lk = new int[256];
                        for (int z = -128; z < 128; z++)
                        {
                            lk[z + 128] = rules.NearestIndex(group, z);
                        }
                        cache[group] = lk;
                        if (lk[128] < 0)
                        {
                            missing.Add(group);
                        }
                    }
                    return lk;
                }
            }

            int[] groupOf = new int[WfTerrainInfo.Count];
            for (int t = 0; t < WfTerrainInfo.Count; t++)
            {
                groupOf[t] = p.Groups.GroupOf((WfTerrain)t);
                Lookup(groupOf[t]);
            }
            int[] fallback = Lookup(fallbackGroup);
            Parallel.For(0, w.Height, y =>
            {
                for (int x = 0; x < w.Width; x++)
                {
                    int i = y * w.Width + x;
                    WfTerrain t = w.Terrain[i];
                    if (t == WfTerrain.Keep && w.Original != null)
                    {
                        map.Pixels[i] = w.Original[i];
                        continue;
                    }
                    int z = Math.Clamp((int)Math.Round(w.Alt[i]), -128, 127) + 128;
                    int idx = (int)t < groupOf.Length ? Lookup(groupOf[(int)t])[z] : -1;
                    if (idx < 0)
                    {
                        idx = fallback[z];
                    }
                    map.Pixels[i] = (ushort)Math.Max(0, idx);
                }
            });
            foreach (int g in quiet ? new HashSet<int>() : missing)
            {
                w.AddLog($"Hinweis: Gruppe {rules.HexGroup(g)} hat keine Farbe in den Regeln – dort wird Gras ({rules.HexGroup(fallbackGroup)}) benutzt.");
            }
            map.Modified = true;
            return map;
        }

        /// <summary>
        /// The statics of the world as a Dragon Map Studio statics layer (the Dragon item rules still add their own plants).
        /// With <paramref name="map"/>: heights that differ from the colour by 2 or more go into the height layer (exact heights).
        /// </summary>
        public static StaticsLayer ToLayer(WfWorld w, IndexedMap map = null, DragonRuleSet rules = null, WfProject p = null)
        {
            var layer = new StaticsLayer();
            layer.Items.AddRange(w.Statics);
            if (map != null && rules != null && (p == null || p.Ground.ExactHeights))
            {
                var alt = new int[rules.Palette.Count];
                for (int k = 0; k < alt.Length; k++)
                {
                    alt[k] = rules.Palette[k].Altitude;
                }
                const int limit = 6_000_000;
                int added = 0;
                for (int i = 0; i < map.Pixels.Length && added < limit; i++)
                {
                    if (!w.IsLand(i) && w.Terrain[i] != WfTerrain.Shelf)
                    {
                        continue;
                    }
                    int c = map.Pixels[i];
                    int z = Math.Clamp((int)Math.Round(w.Alt[i]), -128, 127);
                    if (c < alt.Length && Math.Abs(alt[c] - z) >= 2)
                    {
                        layer.Heights[(i % map.Width, i / map.Width)] = ((sbyte)z, (ushort)c);
                        added++;
                    }
                }
                if (added > 0)
                {
                    w.AddLog($"Höhen-Ebene: {added:N0} Tiles mit genauer Höhe{(added >= limit ? " (Grenze erreicht)" : string.Empty)}");
                }
            }
            layer.Complete = false;
            layer.Modified = true;
            return layer;
        }

        /// <summary>Preview picture of the world (at most <paramref name="maxSize"/> pixels wide / high).</summary>
        public static Bitmap Render(WfWorld w, WfView view, Color[] palette, IndexedMap colorMap, int maxSize, bool showFixes = false)
        {
            int f = Math.Max(1, (int)Math.Ceiling(Math.Max(w.Width, w.Height) / (double)Math.Max(64, maxSize)));
            int bw = Math.Max(1, w.Width / f), bh = Math.Max(1, w.Height / f);
            var px = new int[bw * bh];
            Parallel.For(0, bh, by =>
            {
                for (int bx = 0; bx < bw; bx++)
                {
                    int x = bx * f, y = by * f, i = y * w.Width + x;
                    WfTerrain t = w.Terrain[i];
                    Color c;
                    if (view == WfView.Height)
                    {
                        int v = Math.Clamp((int)((w.Alt[i] + 10) * 2.2), 0, 255);
                        c = w.IsWater(i) ? Color.FromArgb(10, 20, 60 + v / 3) : Color.FromArgb(v, v, v);
                    }
                    else if (view == WfView.Dragon && colorMap != null && palette != null)
                    {
                        int k = colorMap.Pixels[i];
                        c = k < palette.Length ? palette[k] : Color.Magenta;
                    }
                    else
                    {
                        c = t == WfTerrain.Keep ? Color.FromArgb(150, 120, 150) : WfTerrainInfo.Colors[Math.Min((int)t, WfTerrainInfo.Count - 1)];
                        WfFlag fl = w.Flags[i];
                        if ((fl & WfFlag.Building) != 0)
                        {
                            c = Color.FromArgb(150, 60, 40);
                        }
                        else if ((fl & WfFlag.Bridge) != 0)
                        {
                            c = Color.FromArgb(150, 110, 60);
                        }
                        else if ((fl & WfFlag.Planted) != 0 && (t == WfTerrain.Grass || t == WfTerrain.Desert || t == WfTerrain.Savanna || t == WfTerrain.Prairie || t == WfTerrain.SnowMeadow))
                        {
                            c = Blend(c, Color.FromArgb(30, 70, 25), 0.45);
                        }
                        // relief: light from the north west
                        if (!w.IsWater(i) && x >= f && y >= f)
                        {
                            float d = w.Alt[i] - w.Alt[(y - f) * w.Width + x - f];
                            double k = Math.Clamp(1 + d * 0.06 / f, 0.7, 1.3);
                            c = Color.FromArgb(Math.Clamp((int)(c.R * k), 0, 255), Math.Clamp((int)(c.G * k), 0, 255), Math.Clamp((int)(c.B * k), 0, 255));
                        }
                    }
                    if (showFixes)
                    {
                        // anything corrected in this block of pixels → magenta, coastline → cyan
                        bool fixedHere = false, coastHere = false;
                        for (int yy = y; yy < Math.Min(w.Height, y + f) && !fixedHere; yy++)
                        {
                            for (int xx = x; xx < Math.Min(w.Width, x + f); xx++)
                            {
                                int j = yy * w.Width + xx;
                                if (w.Fixed != null && w.Fixed[j])
                                {
                                    fixedHere = true;
                                    break;
                                }
                                coastHere |= w.CoastRing != null && w.CoastRing.Contains(j);
                            }
                        }
                        if (fixedHere)
                        {
                            c = Color.Magenta;
                        }
                        else if (coastHere)
                        {
                            c = Color.Cyan;
                        }
                        else
                        {
                            c = Blend(c, Color.Black, 0.45);
                        }
                    }
                    px[by * bw + bx] = c.ToArgb();
                }
            });
            var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, bw, bh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < bh; y++)
                {
                    Marshal.Copy(px, y * bw, data.Scan0 + y * data.Stride, bw);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }

        private static Color Blend(Color a, Color b, double t) =>
            Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        /// <summary>Writes the legend of the terrain colours as a picture (to paint sketches in any paint program).</summary>
        public static void SaveLegend(string path)
        {
            const int row = 22;
            using (var bmp = new Bitmap(260, row * WfTerrainInfo.Count + 4))
            using (Graphics g = Graphics.FromImage(bmp))
            using (var font = new Font("Segoe UI", 9f))
            {
                g.Clear(Color.White);
                for (int t = 0; t < WfTerrainInfo.Count; t++)
                {
                    using (var b = new SolidBrush(WfTerrainInfo.Colors[t]))
                    {
                        g.FillRectangle(b, 2, 2 + t * row, 40, row - 4);
                    }
                    Color c = WfTerrainInfo.Colors[t];
                    g.DrawString($"{WfTerrainInfo.Name((WfTerrain)t)}  ({c.R},{c.G},{c.B})", font, Brushes.Black, 48, 3 + t * row);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }
}
