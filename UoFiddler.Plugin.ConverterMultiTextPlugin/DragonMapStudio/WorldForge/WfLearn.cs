// /***************************************************************************
//  *
//  * WorldForge – regions (re-roll / clear / sea / land), templates (cut-out pieces of maps), loading UO maps (map#.mul + statics)
//  * and learning a style from a map (plants per terrain with density and groves, height profile of the coast).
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
using System.Threading;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    // ======================================================================== regions

    public static class WfRegions
    {
        /// <summary>Rectangle of a rectangular feature (region, template, dungeon area) in tiles of this world.</summary>
        public static Rectangle WorldRect(WfWorld w, WfFeature f)
        {
            Rectangle r = f.Bounds;
            var wr = new Rectangle((int)Math.Floor(r.X * w.Scale), (int)Math.Floor(r.Y * w.Scale), (int)Math.Ceiling(r.Width * w.Scale), (int)Math.Ceiling(r.Height * w.Scale));
            return Rectangle.Intersect(wr, new Rectangle(0, 0, w.Width, w.Height));
        }

        public static bool InNoTownRegion(WfProject p, WfWorld w, int x, int y)
        {
            foreach (WfFeature f in p.Features)
            {
                if (f.Enabled && f.Kind == WfFeatureKind.Region && f.RegionAction == WfRegionAction.NoTowns && WorldRect(w, f).Contains(x, y))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Regions that work on the finished world: re-roll, clear plants / statics.</summary>
        internal static void ApplyAfter(WfProject p, WfWorld w, Func<WfProject, WfWorld> rebuild, CancellationToken cancel)
        {
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled || f.Kind != WfFeatureKind.Region)
                {
                    continue;
                }
                Rectangle r = WorldRect(w, f);
                if (r.Width <= 0 || r.Height <= 0)
                {
                    continue;
                }
                cancel.ThrowIfCancellationRequested();
                switch (f.RegionAction)
                {
                    case WfRegionAction.ClearFlora:
                    {
                        int removed = w.Statics.RemoveAll(st => r.Contains(st.X, st.Y) && (w.Flags[st.Y * w.Width + st.X] & WfFlag.Planted) != 0
                                                                                      && (w.Flags[st.Y * w.Width + st.X] & WfFlag.Building) == 0);
                        ClearFlag(w, r, WfFlag.Planted);
                        w.AddLog($"Bereich '{f.Name}': {removed:N0} Pflanzen entfernt");
                        break;
                    }
                    case WfRegionAction.ClearStatics:
                    {
                        int removed = w.Statics.RemoveAll(st => r.Contains(st.X, st.Y));
                        ClearFlag(w, r, WfFlag.Planted | WfFlag.Building);
                        w.AddLog($"Bereich '{f.Name}': {removed:N0} Statics entfernt");
                        break;
                    }
                    case WfRegionAction.Reroll:
                        Reroll(p, w, f, r, rebuild);
                        break;
                }
            }
        }

        private static void ClearFlag(WfWorld w, Rectangle r, WfFlag flag)
        {
            for (int y = r.Top; y < r.Bottom; y++)
            {
                for (int x = r.Left; x < r.Right; x++)
                {
                    w.Flags[y * w.Width + x] &= ~flag;
                }
            }
        }

        /// <summary>
        /// The same world with another seed; inside the rectangle the new one is taken where land stays land and water stays water
        /// (the coast does not move), with a soft height seam.
        /// </summary>
        private static void Reroll(WfProject p, WfWorld w, WfFeature f, Rectangle r, Func<WfProject, WfWorld> rebuild)
        {
            WfProject q = p.Clone();
            q.Seed = p.Seed + 7919 * (f.SeedOffset + 1);
            // no other re-roll inside the re-roll
            foreach (WfFeature g in q.Features.Where(g => g.Kind == WfFeatureKind.Region && g.RegionAction == WfRegionAction.Reroll))
            {
                g.Enabled = false;
            }
            WfWorld o = rebuild(q);
            if (o == null || o.Width != w.Width || o.Height != w.Height)
            {
                return;
            }
            int W = w.Width, taken = 0;
            int seam = Math.Max(1, w.S(4));
            for (int y = r.Top; y < r.Bottom; y++)
            {
                for (int x = r.Left; x < r.Right; x++)
                {
                    int i = y * W + x;
                    if (w.IsWater(i) != o.IsWater(i) || (w.Flags[i] & WfFlag.Protected) != 0)
                    {
                        continue;
                    }
                    int edge = Math.Min(Math.Min(x - r.Left, r.Right - 1 - x), Math.Min(y - r.Top, r.Bottom - 1 - y));
                    float k = Math.Min(1f, (edge + 1f) / (seam + 1f));
                    w.Terrain[i] = o.Terrain[i];
                    w.Alt[i] = w.Alt[i] * (1 - k) + o.Alt[i] * k;
                    w.Flags[i] = o.Flags[i];
                    taken++;
                }
            }
            w.Statics.RemoveAll(st => r.Contains(st.X, st.Y));
            w.Statics.AddRange(o.Statics.Where(st => r.Contains(st.X, st.Y)));
            w.AddLog($"Bereich '{f.Name}': neu gewürfelt ({taken:N0} Tiles, Seed {q.Seed})");
        }
    }

    // ======================================================================== templates

    /// <summary>A cut-out piece of a world (terrain class, height, colour, statics) to place into other worlds.</summary>
    public sealed class WfTemplate
    {
        public string Name { get; set; } = "Vorlage";
        public string Source { get; set; } = string.Empty;
        public int Width { get; set; }
        public int Height { get; set; }
        public byte[] Terrain { get; set; }
        public byte[] Alt { get; set; }        // z + 128
        public byte[] Colors { get; set; }     // ushort little endian (colour of WfTerrain.Keep), may be null
        public List<int[]> Statics { get; set; } = new List<int[]>();   // x, y, absolute z, id, hue

        public static string Folder => Path.Combine(WfProject.Folder, "Vorlagen");

        public static WfTemplate FromWorld(WfWorld w, Rectangle r, string name)
        {
            r = Rectangle.Intersect(r, new Rectangle(0, 0, w.Width, w.Height));
            var t = new WfTemplate { Name = name, Width = r.Width, Height = r.Height, Terrain = new byte[r.Width * r.Height], Alt = new byte[r.Width * r.Height] };
            if (w.Original != null)
            {
                t.Colors = new byte[r.Width * r.Height * 2];
            }
            for (int y = 0; y < r.Height; y++)
            {
                for (int x = 0; x < r.Width; x++)
                {
                    int i = (r.Y + y) * w.Width + r.X + x, k = y * r.Width + x;
                    t.Terrain[k] = (byte)w.Terrain[i];
                    t.Alt[k] = (byte)(Math.Clamp((int)Math.Round(w.Alt[i]), -128, 127) + 128);
                    if (t.Colors != null)
                    {
                        t.Colors[k * 2] = (byte)(w.Original[i] & 0xFF);
                        t.Colors[k * 2 + 1] = (byte)(w.Original[i] >> 8);
                    }
                }
            }
            foreach (LayerStatic st in w.Statics)
            {
                if (r.Contains(st.X, st.Y))
                {
                    int z = st.Absolute ? st.Dz : (int)Math.Round(w.Alt[st.Y * w.Width + st.X]) + st.Dz;
                    t.Statics.Add(new[] { st.X - r.X, st.Y - r.Y, z, st.Id, st.Hue });
                }
            }
            return t;
        }

        public string Save()
        {
            Directory.CreateDirectory(Folder);
            string safe = string.Concat((Name ?? "Vorlage").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Path.Combine(Folder, safe + ".wftemplate.json");
            File.WriteAllText(path, JsonSerializer.Serialize(this));
            return path;
        }

        public static WfTemplate Load(string path)
        {
            if (path.EndsWith(".dmstamp.json", StringComparison.OrdinalIgnoreCase))
            {
                return FromColorStamp(path);
            }
            return JsonSerializer.Deserialize<WfTemplate>(File.ReadAllText(path));
        }

        /// <summary>A colour stamp of the map editor (*.dmstamp.json): colours exactly, heights, statics.</summary>
        public static WfTemplate FromColorStamp(string path)
        {
            var list = ColorStampTools.LoadAll(Path.GetDirectoryName(path), null);
            ColorStamp s = list.FirstOrDefault(c => string.Equals(c.File, path, StringComparison.OrdinalIgnoreCase));
            if (s == null)
            {
                return null;
            }
            int n = s.Width * s.Height;
            var t = new WfTemplate
            {
                Name = s.Name, Source = "Farb-Stempel " + Path.GetFileName(path), Width = s.Width, Height = s.Height,
                Terrain = new byte[n], Alt = new byte[n], Colors = new byte[n * 2]
            };
            for (int i = 0; i < n; i++)
            {
                t.Terrain[i] = (byte)WfTerrain.Keep;
                int z = s.BaseAltitude + (s.RelativeAltitudes != null && i < s.RelativeAltitudes.Length ? s.RelativeAltitudes[i] : 0);
                t.Alt[i] = (byte)Math.Clamp(z + 128, 0, 255);
                t.Colors[i * 2] = (byte)(s.Pixels[i] & 0xFF);
                t.Colors[i * 2 + 1] = (byte)(s.Pixels[i] >> 8);
            }
            foreach (LayerStatic st in s.Statics ?? new List<LayerStatic>())
            {
                if (st.X < 0 || st.Y < 0 || st.X >= s.Width || st.Y >= s.Height)
                {
                    continue;
                }
                int ground = t.Alt[st.Y * s.Width + st.X] - 128;
                t.Statics.Add(new[] { st.X, st.Y, st.Absolute ? st.Dz : ground + st.Dz, st.Id, st.Hue });
            }
            return t;
        }

        public static string Resolve(string file)
        {
            if (string.IsNullOrWhiteSpace(file))
            {
                return null;
            }
            if (File.Exists(file))
            {
                return file;
            }
            string inFolder = Path.Combine(Folder, Path.GetFileName(file));
            return File.Exists(inFolder) ? inFolder : null;
        }
    }

    internal static class WfTemplates
    {
        private static readonly Dictionary<string, (DateTime time, WfTemplate t)> Cache = new Dictionary<string, (DateTime, WfTemplate)>(StringComparer.OrdinalIgnoreCase);

        private static WfTemplate Get(string file)
        {
            string path = WfTemplate.Resolve(file);
            if (path == null)
            {
                return null;
            }
            DateTime time = File.GetLastWriteTimeUtc(path);
            lock (Cache)
            {
                if (Cache.TryGetValue(path, out var c) && c.time == time)
                {
                    return c.t;
                }
                WfTemplate t = WfTemplate.Load(path);
                Cache[path] = (time, t);
                return t;
            }
        }

        /// <summary>Places all template features (scaled for previews). Their land is protected from the later phases.</summary>
        public static void PasteAll(WfProject p, WfWorld w, CancellationToken cancel)
        {
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled || f.Kind != WfFeatureKind.Template)
                {
                    continue;
                }
                cancel.ThrowIfCancellationRequested();
                WfTemplate t;
                try
                {
                    t = Get(f.TemplateFile);
                }
                catch (Exception ex)
                {
                    w.AddLog($"Vorlage '{f.Name}': nicht lesbar – {ex.Message}");
                    continue;
                }
                if (t == null)
                {
                    w.AddLog($"Vorlage '{f.Name}': Datei nicht gefunden ({f.TemplateFile})");
                    continue;
                }
                int left = f.X - t.Width / 2, top = f.Y - t.Height / 2;
                int W = w.Width, pasted = 0;
                if (t.Colors != null && w.Original == null)
                {
                    w.Original = new ushort[w.Width * w.Height];
                }
                for (int y = 0; y < w.Height; y++)
                {
                    int ty = (int)(y / w.Scale) - top;
                    if (ty < 0 || ty >= t.Height)
                    {
                        continue;
                    }
                    for (int x = 0; x < W; x++)
                    {
                        int tx = (int)(x / w.Scale) - left;
                        if (tx < 0 || tx >= t.Width)
                        {
                            continue;
                        }
                        int k = ty * t.Width + tx;
                        var terrain = (WfTerrain)t.Terrain[k];
                        bool water = terrain == WfTerrain.DeepWater || terrain == WfTerrain.Shelf || terrain == WfTerrain.Void;
                        if (water && !f.TemplateWater)
                        {
                            continue;
                        }
                        int i = y * W + x;
                        w.Terrain[i] = terrain;
                        w.Alt[i] = t.Alt[k] - 128;
                        if (t.Colors != null)
                        {
                            w.Original[i] = (ushort)(t.Colors[k * 2] | (t.Colors[k * 2 + 1] << 8));
                        }
                        w.Owner[i] = (short)fi;
                        if (f.TemplateStatics)
                        {
                            w.Flags[i] |= WfFlag.Protected;
                        }
                        pasted++;
                    }
                }
                if (f.TemplateStatics && w.Scale >= 0.999)
                {
                    foreach (int[] s in t.Statics)
                    {
                        int x = left + s[0], y = top + s[1];
                        if (w.InBounds(x, y))
                        {
                            var terrain = (WfTerrain)t.Terrain[s[1] * t.Width + s[0]];
                            if (!f.TemplateWater && (terrain == WfTerrain.DeepWater || terrain == WfTerrain.Void))
                            {
                                continue;
                            }
                            w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = s[2], Absolute = true, Id = (ushort)s[3], Hue = (ushort)s[4] });
                        }
                    }
                }
                w.AddLog($"Vorlage '{f.Name}': {t.Width}×{t.Height} eingesetzt ({pasted:N0} Tiles, {t.Statics.Count:N0} Statics)");
            }
        }
    }

    // ======================================================================== UO maps

    /// <summary>A UO map (map#.mul / .uop + staidx / statics) as Dragon colour map, exact heights and statics (cached).</summary>
    public sealed class WfMulMap
    {
        public IndexedMap Map;
        public sbyte[] Z;
        public List<StaticEntry> Statics;
        public string Info;
        public int UnknownIndex = -1;

        private static WfMulMap _cache;
        private static string _cacheKey;

        public static WfMulMap Load(WfProject p, DragonRuleSet rules, IProgress<int> progress, CancellationToken cancel)
        {
            string path = p.MulMapFile;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                throw new FileNotFoundException("UO-Karte nicht gefunden: " + path);
            }
            string key = $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{p.MulX},{p.MulY},{p.MulW},{p.MulH}|{rules.GetHashCode()}";
            if (_cache != null && _cacheKey == key)
            {
                return _cache;
            }
            int number = MulMapIO.GuessMapNumber(path);
            MapSizePreset size = MulMapIO.GuessSize(path, 0, 0, number);
            int w = size.Width, h = size.Height;
            MulMapIO.ReadMap(path, w, h, out ushort[] tiles, out sbyte[] z, number);
            string dir = Path.GetDirectoryName(path) ?? string.Empty;
            string idx = Path.Combine(dir, $"staidx{Math.Max(0, number)}.mul"), sta = Path.Combine(dir, $"statics{Math.Max(0, number)}.mul");
            List<StaticEntry> statics = File.Exists(idx) && File.Exists(sta) ? MulMapIO.ReadStatics(idx, sta, w, h) : new List<StaticEntry>();
            // unknown tiles (transitions …) get a colour of no group: they are guessed from their neighbours later
            int free = rules.FirstFreeIndex();
            ushort unknown = (ushort)(free >= 0 ? free : Math.Max(0, rules.NearestIndex(0, 0)));
            IndexedMap map = MapToBitmapConverter.Convert(rules, tiles, z, w, h, unknown, out long unknownCount, progress, cancel);
            var crop = new Rectangle(Math.Max(0, p.MulX), Math.Max(0, p.MulY), p.MulW > 0 ? p.MulW : w, p.MulH > 0 ? p.MulH : h);
            crop = Rectangle.Intersect(crop, new Rectangle(0, 0, w, h));
            crop.Width -= crop.Width % 8;
            crop.Height -= crop.Height % 8;
            var result = new WfMulMap { UnknownIndex = free >= 0 ? free : -1, Info = $"{Path.GetFileName(path)} ({size.Name}, Karte {number}), {statics.Count:N0} Statics, {unknownCount:N0} unbekannte Tiles" };
            if (crop.Width != w || crop.Height != h)
            {
                result.Map = map.Crop(crop);
                result.Z = new sbyte[crop.Width * crop.Height];
                for (int y = 0; y < crop.Height; y++)
                {
                    Array.Copy(z, (crop.Y + y) * w + crop.X, result.Z, y * crop.Width, crop.Width);
                }
                result.Statics = statics.Where(s => crop.Contains(s.X, s.Y)).Select(s => { s.X -= crop.X; s.Y -= crop.Y; return s; }).ToList();
                result.Info += $", Ausschnitt {crop}";
            }
            else
            {
                result.Map = map;
                result.Z = z;
                result.Statics = statics;
            }
            _cache = result;
            _cacheKey = key;
            return result;
        }

        /// <summary>Exact heights and (optionally) the statics of the map into the world.</summary>
        internal void ApplyTo(WfProject p, WfWorld w)
        {
            int mw = Map.Width, n = w.Width * w.Height;
            var uncertain = new bool[n];
            for (int y = 0; y < w.Height; y++)
            {
                int sy = Math.Min(Map.Height - 1, (int)(y / w.Scale));
                for (int x = 0; x < w.Width; x++)
                {
                    int sx = Math.Min(mw - 1, (int)(x / w.Scale));
                    int i = y * w.Width + x;
                    w.Alt[i] = Z[sy * mw + sx];
                    uncertain[i] = UnknownIndex >= 0 && Map.Pixels[sy * mw + sx] == UnknownIndex;
                }
            }
            // unknown tiles: class of the neighbours (several passes, water if the tile is low)
            for (int pass = 0; pass < 12; pass++)
            {
                int left = 0;
                var src = (WfTerrain[])w.Terrain.Clone();
                for (int i = 0; i < n; i++)
                {
                    if (!uncertain[i] || src[i] != WfTerrain.Keep)
                    {
                        continue;
                    }
                    int x = i % w.Width, y = i / w.Width;
                    var votes = new Dictionary<WfTerrain, int>();
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (w.InBounds(x + dx, y + dy))
                            {
                                WfTerrain t = src[(y + dy) * w.Width + x + dx];
                                if (t != WfTerrain.Keep)
                                {
                                    votes.TryGetValue(t, out int c);
                                    votes[t] = c + 1;
                                }
                            }
                        }
                    }
                    if (votes.Count == 0)
                    {
                        left++;
                        continue;
                    }
                    WfTerrain best = votes.OrderByDescending(kv => kv.Value).First().Key;
                    if (w.Alt[i] <= p.Ground.WaterAltitude && votes.ContainsKey(WfTerrain.DeepWater))
                    {
                        best = WfTerrain.DeepWater;
                    }
                    w.Terrain[i] = best;
                }
                if (left == 0)
                {
                    break;
                }
            }
            // sand / land below the water line = shallow water (like the shelf: sand floor under water statics)
            for (int i = 0; i < n; i++)
            {
                if (w.Terrain[i] == WfTerrain.Keep && uncertain[i])
                {
                    w.Terrain[i] = w.Alt[i] <= p.Ground.WaterAltitude ? WfTerrain.DeepWater : WfTerrain.Grass;
                }
                if (WfTerrainInfo.IsLand(w.Terrain[i]) && !WfTerrainInfo.IsMountain(w.Terrain[i]) && w.Alt[i] <= -3)
                {
                    w.Terrain[i] = WfTerrain.Shelf;
                }
            }
            w.Uncertain = uncertain;
            if (p.KeepMulStatics && w.Scale >= 0.999)
            {
                foreach (StaticEntry s in Statics)
                {
                    w.Statics.Add(new LayerStatic { X = s.X, Y = s.Y, Dz = s.Z, Absolute = true, Id = s.Id, Hue = s.Hue });
                    w.Flags[s.Y * w.Width + s.X] |= WfFlag.Planted;
                }
                w.AddLog($"UO-Karte: {Info}");
            }
        }
    }

    // ======================================================================== learning

    /// <summary>What WorldForge learned from a map.</summary>
    public sealed class WfStyle
    {
        public string Name { get; set; } = "Stil";
        public string Source { get; set; } = string.Empty;
        public List<WfFloraRule> Flora { get; set; } = new List<WfFloraRule>();
        public float[] CoastProfile { get; set; }
        public int BeachWidth { get; set; }
        public string ShelfStatics { get; set; }
        public int? ShelfStaticZ { get; set; }
        public List<string> Report { get; set; } = new List<string>();

        public static string Folder => Path.Combine(WfProject.Folder, "Stile");

        public string Save()
        {
            Directory.CreateDirectory(Folder);
            string safe = string.Concat((Name ?? "Stil").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Path.Combine(Folder, safe + ".wfstyle.json");
            File.WriteAllText(path, JsonSerializer.Serialize(this, WfProject.JsonOptions));
            return path;
        }

        public static WfStyle Load(string path) => JsonSerializer.Deserialize<WfStyle>(File.ReadAllText(path), WfProject.JsonOptions);

        /// <summary>Uses the style in a project: learned plants replace the rules of the same terrain, coast profile and beach width.</summary>
        public void ApplyTo(WfProject p, bool replacePlants)
        {
            if (replacePlants)
            {
                var terrains = new HashSet<WfTerrain>(Flora.Select(r => r.Terrain));
                p.Flora.Rules.RemoveAll(r => terrains.Contains(r.Terrain));
            }
            p.Flora.Rules.AddRange(Flora.Select(r => r.Clone()));
            if (CoastProfile != null && CoastProfile.Length > 0)
            {
                p.Ground.CoastProfile = (float[])CoastProfile.Clone();
            }
            if (BeachWidth > 0)
            {
                p.Ground.BeachWidth = BeachWidth;
            }
            if (!string.IsNullOrWhiteSpace(ShelfStatics))
            {
                p.Water.ShelfStatics = ShelfStatics;
                if (p.Water.ShelfWidth <= 0)
                {
                    p.Water.ShelfWidth = 4;
                }
            }
            if (ShelfStaticZ.HasValue)
            {
                p.Water.ShelfStaticZ = ShelfStaticZ.Value;
            }
        }
    }

    public static class WfLearn
    {
        /// <summary>
        /// Finds towns / building areas (many statics per tile in 16×16 cells, connected) and saves each as a template.
        /// Returns the saved files.
        /// </summary>
        public static List<string> ExtractTowns(WfWorld w, string prefix, int minStatics = 300, int maxTowns = 40)
        {
            const int cell = 16;
            int cw = (w.Width + cell - 1) / cell, ch = (w.Height + cell - 1) / cell;
            var dense = new int[cw * ch];
            var perTile = new Dictionary<int, int>();
            foreach (LayerStatic s in w.Statics)
            {
                if (w.InBounds(s.X, s.Y))
                {
                    int i = s.Y * w.Width + s.X;
                    perTile.TryGetValue(i, out int c);
                    perTile[i] = c + 1;
                }
            }
            // a building tile: 3 or more statics stacked (walls, floors, roofs) – plants are 1–2
            foreach (var kv in perTile)
            {
                if (kv.Value >= 3)
                {
                    dense[(kv.Key / w.Width / cell) * cw + kv.Key % w.Width / cell] += kv.Value;
                }
            }
            var seen = new bool[cw * ch];
            var found = new List<(Rectangle r, int statics)>();
            for (int k = 0; k < dense.Length; k++)
            {
                if (seen[k] || dense[k] < 40)
                {
                    continue;
                }
                var stack = new Stack<int>();
                stack.Push(k);
                seen[k] = true;
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = 0, y1 = 0, sum = 0;
                while (stack.Count > 0)
                {
                    int c = stack.Pop();
                    int cx = c % cw, cy = c / cw;
                    x0 = Math.Min(x0, cx);
                    y0 = Math.Min(y0, cy);
                    x1 = Math.Max(x1, cx);
                    y1 = Math.Max(y1, cy);
                    sum += dense[c];
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= cw || ny >= ch)
                            {
                                continue;
                            }
                            int nk = ny * cw + nx;
                            if (!seen[nk] && dense[nk] >= 40)
                            {
                                seen[nk] = true;
                                stack.Push(nk);
                            }
                        }
                    }
                }
                if (sum >= minStatics)
                {
                    var r = Rectangle.FromLTRB(x0 * cell - 8, y0 * cell - 8, (x1 + 1) * cell + 8, (y1 + 1) * cell + 8);
                    found.Add((Rectangle.Intersect(r, new Rectangle(0, 0, w.Width, w.Height)), sum));
                }
            }
            var files = new List<string>();
            int n = 0;
            foreach (var (r, statics) in found.OrderByDescending(q => q.statics).Take(maxTowns))
            {
                if (r.Width > 600 || r.Height > 600)
                {
                    continue; // whole map parts are no town template
                }
                n++;
                WfTemplate t = WfTemplate.FromWorld(w, r, $"{prefix} Stadt {n} ({r.X},{r.Y})");
                t.Source = prefix;
                files.Add(t.Save());
            }
            return files;
        }

        /// <summary>
        /// Learns from a world with statics (usually a loaded UO map): per terrain class the plants (statics standing alone on a tile,
        /// at most 4 parts, no towns) with frequency, density and grouping; the height of the land by distance to the sea; the beach width.
        /// </summary>
        public static WfStyle Learn(WfWorld w, string name, int maxPatterns = 40)
        {
            int W = w.Width, H = w.Height, n = W * H;
            var style = new WfStyle { Name = name };
            // statics per tile
            var perTile = new Dictionary<int, List<LayerStatic>>();
            foreach (LayerStatic s in w.Statics)
            {
                if (!w.InBounds(s.X, s.Y))
                {
                    continue;
                }
                int i = s.Y * W + s.X;
                if (!perTile.TryGetValue(i, out List<LayerStatic> l))
                {
                    perTile[i] = l = new List<LayerStatic>();
                }
                l.Add(s);
            }
            // water statics (shallow water over sand): wet in the tiledata, or standing on many shallow-water tiles
            var waterIds = new Dictionary<ushort, int>();
            var waterZ = new Dictionary<int, int>();
            int shelfTiles = 0;
            for (int i = 0; i < n; i++)
            {
                if (w.Terrain[i] == WfTerrain.Shelf)
                {
                    shelfTiles++;
                }
            }
            foreach (var kv in perTile)
            {
                if (w.Terrain[kv.Key] != WfTerrain.Shelf && w.Terrain[kv.Key] != WfTerrain.DeepWater)
                {
                    continue;
                }
                foreach (LayerStatic s in kv.Value)
                {
                    waterIds.TryGetValue(s.Id, out int c);
                    waterIds[s.Id] = c + 1;
                }
            }
            var waterSet = new HashSet<ushort>();
            foreach (var kv in waterIds)
            {
                bool wet;
                try
                {
                    wet = UoArtCache.ItemIsWet(kv.Key);
                }
                catch (Exception)
                {
                    wet = false;
                }
                if (wet || kv.Value >= Math.Max(20, shelfTiles / 12))
                {
                    waterSet.Add(kv.Key);
                }
            }
            if (waterSet.Count > 0)
            {
                foreach (var kv in perTile)
                {
                    foreach (LayerStatic s in kv.Value.Where(s => waterSet.Contains(s.Id)))
                    {
                        int z = s.Absolute ? s.Dz : (int)Math.Round(w.Alt[kv.Key]) + s.Dz;
                        waterZ.TryGetValue(z, out int c);
                        waterZ[z] = c + 1;
                    }
                    kv.Value.RemoveAll(s => waterSet.Contains(s.Id));
                }
                var ordered = waterSet.OrderByDescending(id => waterIds[id]).Take(8).ToList();
                // frequency as repetition (the most common id appears more often)
                var list = new List<string>();
                int maxCount = waterIds[ordered[0]];
                foreach (ushort id in ordered)
                {
                    int rep = Math.Clamp((int)Math.Round(4.0 * waterIds[id] / maxCount), 1, 4);
                    for (int k = 0; k < rep; k++)
                    {
                        list.Add(id.ToString("x4"));
                    }
                }
                style.ShelfStatics = string.Join(",", list);
                style.ShelfStaticZ = waterZ.OrderByDescending(kv => kv.Value).First().Key;
                style.Report.Add($"Flachwasser-Statics: {string.Join(", ", ordered.Select(id => $"{id:x4}×{waterIds[id]}"))} auf Z {style.ShelfStaticZ}");
                foreach (int key in perTile.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList())
                {
                    perTile.Remove(key);
                }
            }

            // coast water statics on the land edge (1797–17b2 and anything wet) are coast, not plants
            foreach (var kv in perTile)
            {
                kv.Value.RemoveAll(st =>
                {
                    if (st.Id >= 0x1797 && st.Id <= 0x17B2)
                    {
                        return true;
                    }
                    try
                    {
                        return UoArtCache.ItemIsWet(st.Id);
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                });
            }
            foreach (int key in perTile.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList())
            {
                perTile.Remove(key);
            }

            // tiles near towns / buildings: many statics around → skip
            var busy = new bool[n];
            foreach (var kv in perTile)
            {
                if (kv.Value.Count > 4)
                {
                    int x0 = kv.Key % W, y0 = kv.Key / W;
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            if (w.InBounds(x0 + dx, y0 + dy))
                            {
                                busy[(y0 + dy) * W + x0 + dx] = true;
                            }
                        }
                    }
                }
            }
            var count = new long[WfTerrainInfo.Count];
            var planted = new long[WfTerrainInfo.Count];
            var plantedNb = new long[WfTerrainInfo.Count];
            var patterns = new Dictionary<string, int>[WfTerrainInfo.Count];
            var patternParts = new Dictionary<string, List<int[]>>();
            for (int i = 0; i < n; i++)
            {
                var t = (int)w.Terrain[i];
                if (t >= WfTerrainInfo.Count || busy[i] || (w.Uncertain != null && w.Uncertain[i]))
                {
                    continue;
                }
                var tt = (WfTerrain)t;
                if (tt == WfTerrain.Cobble || tt == WfTerrain.Marble || tt == WfTerrain.Void || tt == WfTerrain.DungeonFloor)
                {
                    continue;
                }
                count[t]++;
                if (!perTile.TryGetValue(i, out List<LayerStatic> list))
                {
                    continue;
                }
                planted[t]++;
                int x = i % W, y = i / W;
                bool nb = false;
                for (int k = 0; k < 4 && !nb; k++)
                {
                    int xx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), yy = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    nb = w.InBounds(xx, yy) && perTile.ContainsKey(yy * W + xx);
                }
                if (nb)
                {
                    plantedNb[t]++;
                }
                float land = w.Alt[i];
                bool water = WfTerrainInfo.IsWater(tt);
                int landZ = (int)Math.Round(land);
                var parts = list.Select(s => (s, z: s.Absolute ? s.Dz : landZ + s.Dz)).OrderBy(q => q.z).ThenBy(q => q.s.Id)
                    .Select(q => new[] { (int)q.s.Id, water ? q.z : q.z - landZ, (int)q.s.Hue, 0, 0 }).ToList();
                string key = string.Join(";", parts.Select(a => $"{a[0]:x4}@{a[1]}h{a[2]}"));
                patterns[t] ??= new Dictionary<string, int>();
                patterns[t].TryGetValue(key, out int c);
                patterns[t][key] = c + 1;
                patternParts[key] = parts;
            }
            for (int t = 0; t < WfTerrainInfo.Count; t++)
            {
                if (count[t] < Math.Min(200, Math.Max(20, n / 50)) || planted[t] == 0 || patterns[t] == null)
                {
                    continue;
                }
                var top = patterns[t].Where(kv => kv.Value >= (n < 40000 ? 1 : 2)).OrderByDescending(kv => kv.Value).Take(maxPatterns).ToList();
                if (top.Count == 0)
                {
                    continue;
                }
                long used = top.Sum(kv => kv.Value);
                double density = (double)used / count[t];
                double d0 = (double)planted[t] / count[t];
                double pNb = (double)plantedNb[t] / planted[t];
                // neighbours planted more often than by chance → groves
                double chance = 1 - Math.Pow(1 - d0, 4);
                double clustering = Math.Clamp((pNb - chance) / Math.Max(0.05, 1 - chance) * 1.5, 0, 1);
                bool water = WfTerrainInfo.IsWater((WfTerrain)t);
                var rule = new WfFloraRule
                {
                    Terrain = (WfTerrain)t, ItemFile = string.Empty, Density = Math.Round(density, 3), Clustering = Math.Round(clustering, 2),
                    Spacing = 0, FixedZ = water ? 0 : (int?)null,
                    Patterns = top.Select(kv => new ItemGroupDefLite { Frequency = kv.Value, Parts = patternParts[kv.Key].Select(a => (int[])a.Clone()).ToList() }).ToList()
                };
                style.Flora.Add(rule);
                style.Report.Add($"{WfTerrainInfo.Name((WfTerrain)t)}: {count[t]:N0} Tiles, Dichte {density:0.###}, Gruppen {clustering:0.##}, {top.Count} Muster (häufigstes {top[0].Key} × {top[0].Value})");
            }

            // coast: height of the land by distance to the sea, beach width
            float[] d = w.Distance(i => w.Terrain[i] == WfTerrain.DeepWater || w.Terrain[i] == WfTerrain.Shelf, 20);
            var sum = new double[16];
            var num = new long[16];
            long beachTiles = 0, beachEdge = 0;
            for (int i = 0; i < n; i++)
            {
                if (!w.IsLand(i) || WfTerrainInfo.IsMountain(w.Terrain[i]))
                {
                    continue;
                }
                int k = (int)Math.Round(d[i]);
                if (k >= 1 && k < 16)
                {
                    sum[k] += w.Alt[i];
                    num[k]++;
                }
                if (w.Terrain[i] == WfTerrain.Beach || w.Terrain[i] == WfTerrain.Desert)
                {
                    if (k >= 1 && k <= 15)
                    {
                        beachTiles++;
                    }
                    if (k == 1)
                    {
                        beachEdge++;
                    }
                }
            }
            if (num[1] > 50)
            {
                var profile = new List<float>();
                float last = float.MinValue;
                for (int k = 1; k < 16 && num[k] > 20; k++)
                {
                    float v = (float)Math.Round(sum[k] / num[k], 1);
                    last = Math.Max(last, v);
                    profile.Add(last);
                }
                style.CoastProfile = profile.ToArray();
                style.Report.Add("Küsten-Profil (Z je Abstand 1, 2, …): " + string.Join(" ", style.CoastProfile.Select(v => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture))));
            }
            if (beachEdge > 0)
            {
                style.BeachWidth = (int)Math.Clamp(Math.Round((double)beachTiles / beachEdge), 1, 15);
                style.Report.Add($"Strand-Breite: ~{style.BeachWidth} Tiles");
            }
            return style;
        }
    }
}
