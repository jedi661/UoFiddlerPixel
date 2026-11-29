// /***************************************************************************
//  *
//  * WorldForge – the world in memory: terrain class, height and flags per tile, statics, log.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    [Flags]
    public enum WfFlag : byte
    {
        None = 0,
        River = 1,
        Road = 2,
        Town = 4,
        Building = 8,
        Bridge = 16,
        Protected = 32,
        Planted = 64,
        Lake = 128
    }

    /// <summary>The world of one run (full size or a smaller preview of the same world).</summary>
    public sealed class WfWorld
    {
        public WfWorld(int width, int height, double scale)
        {
            Width = width;
            Height = height;
            Scale = scale;
            int n = width * height;
            Terrain = new WfTerrain[n];
            Alt = new float[n];
            Flags = new WfFlag[n];
            Owner = new short[n];
            for (int i = 0; i < n; i++)
            {
                Owner[i] = -1;
            }
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>Tiles of this world per tile of the target map (1 = full size, 0.25 = preview).</summary>
        public double Scale { get; }

        public WfTerrain[] Terrain { get; }
        public float[] Alt { get; }
        public WfFlag[] Flags { get; }

        /// <summary>Index of the feature (land element) a tile belongs to, −1 = none.</summary>
        public short[] Owner { get; }

        /// <summary>Theme per feature index (filled by the ground phase, also for sketch land).</summary>
        public List<WfTheme> OwnerThemes { get; } = new List<WfTheme>();

        /// <summary>Colour index of a Dragon map for <see cref="WfTerrain.Keep"/>.</summary>
        public ushort[] Original { get; set; }

        public List<LayerStatic> Statics { get; } = new List<LayerStatic>();

        /// <summary>Tiles whose class was guessed (unknown tiles of a loaded UO map) – not used for learning.</summary>
        public bool[] Uncertain { get; set; }

        /// <summary>Tiles corrected by the correction run (shown with 'Korrekturen zeigen').</summary>
        public bool[] Fixed { get; set; }

        /// <summary>Land tiles of the coastline (lowered, water static on top) – kept by the correction run.</summary>
        public HashSet<int> CoastRing { get; set; }

        /// <summary>Town places found / built (centre, radius, altitude) – for roads and the log.</summary>
        public List<WfTown> Towns { get; } = new List<WfTown>();

        public List<string> Log { get; } = new List<string>();

        public int Index(int x, int y) => y * Width + x;

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        /// <summary>Converts a length of the target map into tiles of this world (at least <paramref name="min"/>).</summary>
        public int S(double tiles, int min = 1) => Math.Max(min, (int)Math.Round(tiles * Scale));

        public bool IsWater(int i) => WfTerrainInfo.IsWater(Terrain[i]);

        public bool IsLand(int i) => Terrain[i] == WfTerrain.Keep ? Alt[i] > -3 : WfTerrainInfo.IsLand(Terrain[i]);

        public void AddLog(string line)
        {
            lock (Log)
            {
                Log.Add(line);
            }
        }

        public WfTheme ThemeOf(int i)
        {
            int o = Owner[i];
            return o >= 0 && o < OwnerThemes.Count ? OwnerThemes[o] : WfTheme.Temperate;
        }

        public WfTheme EffectiveTheme(int i, int x, int y, double temperatureNoise, bool northCold)
        {
            WfTheme t = ThemeOf(i);
            if (t != WfTheme.Auto)
            {
                return t;
            }
            // climate: latitude + noise + height
            double lat = northCold ? (double)y / Height : 1 - (double)y / Height;
            double temp = lat * 0.75 + temperatureNoise * 0.35 - Math.Max(0, Alt[i] - 20) / 140.0;
            if (temp < 0.22)
            {
                return WfTheme.Snow;
            }
            if (temp > 0.78)
            {
                return temperatureNoise > 0.55 ? WfTheme.Desert : WfTheme.Savanna;
            }
            if (temp > 0.6)
            {
                return WfTheme.Jungle;
            }
            return WfTheme.Temperate;
        }

        /// <summary>
        /// Distance (in tiles, Chebyshev-ish 3-4 chamfer / 3) of every tile to the nearest tile where <paramref name="source"/> is true,
        /// limited to <paramref name="max"/>.
        /// </summary>
        public float[] Distance(Func<int, bool> source, int max)
        {
            int w = Width, h = Height, n = w * h;
            var d = new float[n];
            float inf = max + 1;
            for (int i = 0; i < n; i++)
            {
                d[i] = source(i) ? 0 : inf;
            }
            const float a = 1f, b = 1.4142f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float v = d[i];
                    if (v == 0)
                    {
                        continue;
                    }
                    if (x > 0) { v = Math.Min(v, d[i - 1] + a); }
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - w] + a);
                        if (x > 0) { v = Math.Min(v, d[i - w - 1] + b); }
                        if (x < w - 1) { v = Math.Min(v, d[i - w + 1] + b); }
                    }
                    d[i] = v;
                }
            }
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    float v = d[i];
                    if (v == 0)
                    {
                        continue;
                    }
                    if (x < w - 1) { v = Math.Min(v, d[i + 1] + a); }
                    if (y < h - 1)
                    {
                        v = Math.Min(v, d[i + w] + a);
                        if (x < w - 1) { v = Math.Min(v, d[i + w + 1] + b); }
                        if (x > 0) { v = Math.Min(v, d[i + w - 1] + b); }
                    }
                    d[i] = Math.Min(v, inf);
                }
            }
            return d;
        }

        /// <summary>Labels of connected land areas (8-neighbourhood), −1 = water. Returns the number of areas.</summary>
        public int LandComponents(out int[] label)
        {
            int w = Width, h = Height, n = w * h;
            label = new int[n];
            for (int i = 0; i < n; i++)
            {
                label[i] = -1;
            }
            int count = 0;
            var stack = new Stack<int>();
            for (int s = 0; s < n; s++)
            {
                if (label[s] >= 0 || !IsLand(s))
                {
                    continue;
                }
                label[s] = count;
                stack.Push(s);
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    int x = i % w, y = i / w;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= w || ny >= h)
                            {
                                continue;
                            }
                            int j = ny * w + nx;
                            if (label[j] < 0 && IsLand(j))
                            {
                                label[j] = count;
                                stack.Push(j);
                            }
                        }
                    }
                }
                count++;
            }
            return count;
        }

        /// <summary>Majority filter of the terrain classes (removes single tiles and 1-tile strips).</summary>
        public void MajorityFilter(int radius, Func<int, bool> canChange, CancellationToken cancel)
        {
            if (radius <= 0)
            {
                return;
            }
            int w = Width, h = Height;
            var src = (WfTerrain[])Terrain.Clone();
            Parallel.For(0, h, new ParallelOptions { CancellationToken = cancel }, y =>
            {
                var counts = new int[WfTerrainInfo.Count];
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (src[i] == WfTerrain.Keep || !canChange(i))
                    {
                        continue;
                    }
                    Array.Clear(counts, 0, counts.Length);
                    int best = (int)src[i], bestCount = 0;
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h)
                        {
                            continue;
                        }
                        for (int dx = -radius; dx <= radius; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= w)
                            {
                                continue;
                            }
                            int t = (int)src[yy * w + xx];
                            if (t >= counts.Length)
                            {
                                continue;
                            }
                            int c = ++counts[t];
                            if (c > bestCount)
                            {
                                bestCount = c;
                                best = t;
                            }
                        }
                    }
                    // water and land do not swap here (the coast stays where the shape put it)
                    if (WfTerrainInfo.IsWater((WfTerrain)best) == WfTerrainInfo.IsWater(src[i]) && counts[(int)src[i]] * 2 < bestCount)
                    {
                        Terrain[i] = (WfTerrain)best;
                    }
                }
            });
        }

        /// <summary>Box blur of the altitude (radius r) where <paramref name="mask"/> is true.</summary>
        public void SmoothAlt(int r, Func<int, bool> mask)
        {
            if (r <= 0)
            {
                return;
            }
            int w = Width, h = Height;
            var src = (float[])Alt.Clone();
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (!mask(i))
                    {
                        continue;
                    }
                    double sum = 0;
                    int c = 0;
                    for (int dy = -r; dy <= r; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h)
                        {
                            continue;
                        }
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= w)
                            {
                                continue;
                            }
                            int j = yy * w + xx;
                            if (IsLand(j))
                            {
                                sum += src[j];
                                c++;
                            }
                        }
                    }
                    if (c > 0)
                    {
                        Alt[i] = (float)(sum / c);
                    }
                }
            });
        }
    }

    public sealed class WfTown
    {
        public string Name;
        public int X;
        public int Y;
        public int Radius;
        public int Alt;
        public bool Harbor;
        public bool Plaza;
        public int Owner;
        public int Houses;
    }

    /// <summary>Small helpers shared by the phases.</summary>
    internal static class WfMath
    {
        public static double SmoothStep(double e0, double e1, double v)
        {
            double t = Math.Clamp((v - e0) / (e1 - e0), 0, 1);
            return t * t * (3 - 2 * t);
        }

        public static int Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u + (uint)c * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)(h ^ (h >> 16)) & 0x7FFFFFFF;
            }
        }

        public static double Rand01(int a, int b, int c) => Hash(a, b, c) / (double)int.MaxValue;
    }
}
