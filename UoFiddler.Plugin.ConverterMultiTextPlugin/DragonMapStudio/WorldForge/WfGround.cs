// /***************************************************************************
//  *
//  * WorldForge – phase 1 "Grund": shapes of the world elements, heights, themes, beaches.
//  * Also: sketch / picture import and taking over a Dragon colour map.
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
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    internal static class WfGround
    {
        /// <summary>Spreads fbm noise (mostly 0.3..0.7) to about 0..1.</summary>
        private static double Stretch(double v) => Math.Clamp((v - 0.5) * 2.6 + 0.5, 0, 1);

        private struct Shape
        {
            public int Owner;
            public double Cx, Cy, Rx, Ry, Rot, Rough, Square;
            public WfFeatureKind Kind;
            public bool Center;
            public int Seed;
            public WfFeature F;
        }

        public static void Run(WfProject p, WfWorld w, WfSketchImage sketch, CancellationToken cancel)
        {
            WfGroundSettings g = p.Ground;
            int W = w.Width, H = w.Height, n = W * H;
            double sc = w.Scale;
            int seed = p.Seed;
            var field = new float[n];   // > 0 = land, the larger the further inside
            var centre = new float[n];  // 0 at the coast .. 1 in the middle of the element
            for (int i = 0; i < n; i++)
            {
                field[i] = -1;
                w.Terrain[i] = WfTerrain.DeepWater;
                w.Alt[i] = g.WaterAltitude;
            }

            // themes per owner index (features, then the sketch)
            w.OwnerThemes.Clear();
            foreach (WfFeature f in p.Features)
            {
                w.OwnerThemes.Add(f.Kind == WfFeatureKind.Volcano ? WfTheme.Volcanic : f.Theme);
            }
            int sketchOwner = w.OwnerThemes.Count;
            w.OwnerThemes.Add(p.SketchTheme);

            // ---------------------------------------------------------------- shapes of the land elements
            var shapes = new List<Shape>();
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled || !f.IsLandShape)
                {
                    continue;
                }
                int fs = seed * 31 + fi * 7919 + f.SeedOffset;
                if (f.Kind == WfFeatureKind.Atoll)
                {
                    var rnd = new Random(fs);
                    int count = Math.Max(1, f.AtollIslands);
                    for (int k = 0; k < count; k++)
                    {
                        double a = (k + rnd.NextDouble() * 0.5) / count * Math.PI * 2 + f.Rotation * Math.PI / 180;
                        double rr = Math.Max(f.RadiusX, f.RadiusY) * (0.12 + rnd.NextDouble() * 0.08);
                        shapes.Add(new Shape
                        {
                            Owner = fi, Kind = WfFeatureKind.Island, Seed = fs + k * 13,
                            Cx = f.X + Math.Cos(a) * f.RadiusX * (0.85 + rnd.NextDouble() * 0.15),
                            Cy = f.Y + Math.Sin(a) * f.RadiusY * (0.85 + rnd.NextDouble() * 0.15),
                            Rx = rr * (0.8 + rnd.NextDouble() * 0.5), Ry = rr * (0.7 + rnd.NextDouble() * 0.4), Rot = rnd.NextDouble() * 180,
                            Rough = f.Roughness * 0.6, F = f
                        });
                    }
                    if (f.AtollCenter)
                    {
                        double rr = Math.Max(f.RadiusX, f.RadiusY) * 0.14;
                        shapes.Add(new Shape { Owner = fi, Kind = WfFeatureKind.Island, Seed = fs + 999, Cx = f.X, Cy = f.Y, Rx = rr, Ry = rr, Rough = 0.15, Square = 0.8, Center = true, F = f });
                    }
                    continue;
                }
                shapes.Add(new Shape
                {
                    Owner = fi, Kind = f.Kind, Seed = fs, Cx = f.X, Cy = f.Y, Rx = Math.Max(4, f.RadiusX), Ry = Math.Max(4, f.RadiusY),
                    Rot = f.Rotation, Rough = f.Roughness, Square = f.Squareness, F = f
                });
            }

            var atollCentre = new bool[n];
            foreach (Shape s in shapes)
            {
                cancel.ThrowIfCancellationRequested();
                Shape sh = s;
                var warpA = new PerlinNoise(sh.Seed + 1);
                var warpB = new PerlinNoise(sh.Seed + 2);
                var coast = new PerlinNoise(sh.Seed + 3);
                double rmax = Math.Max(sh.Rx, sh.Ry);
                double margin = rmax * (1.35 + sh.Rough * 0.4) + 4;
                int x0 = Math.Max(0, (int)((sh.Cx - margin) * sc)), x1 = Math.Min(W - 1, (int)((sh.Cx + margin) * sc));
                int y0 = Math.Max(0, (int)((sh.Cy - margin) * sc)), y1 = Math.Min(H - 1, (int)((sh.Cy + margin) * sc));
                if (x0 > x1 || y0 > y1)
                {
                    continue;
                }
                double cos = Math.Cos(sh.Rot * Math.PI / 180), sin = Math.Sin(sh.Rot * Math.PI / 180);
                double warpScale = Math.Max(12, rmax * 0.55);
                double gapDir = sh.F.GapDirection * Math.PI / 180, gapHalf = Math.Clamp(sh.F.GapAngle, 0, 300) * Math.PI / 360;
                double ringW = Math.Clamp(sh.F.RingWidth, 0.1, 0.9);
                Parallel.For(y0, y1 + 1, new ParallelOptions { CancellationToken = cancel }, y =>
                {
                    double wy = y / sc;
                    for (int x = x0; x <= x1; x++)
                    {
                        double wx = x / sc;
                        double dx = wx - sh.Cx, dy = wy - sh.Cy;
                        // domain warp: the outline becomes irregular (bays, capes)
                        double wa = (warpA.Fbm(wx / warpScale, wy / warpScale, 3, 0.5, 2) - 0.5) * 2;
                        double wb = (warpB.Fbm(wx / warpScale, wy / warpScale, 3, 0.5, 2) - 0.5) * 2;
                        dx += wa * rmax * 0.45 * sh.Rough;
                        dy += wb * rmax * 0.45 * sh.Rough;
                        double u = (dx * cos + dy * sin) / sh.Rx, v = (-dx * sin + dy * cos) / sh.Ry;
                        double pw = 2 + sh.Square * 6;
                        double d = sh.Square > 0.01 ? Math.Pow(Math.Pow(Math.Abs(u), pw) + Math.Pow(Math.Abs(v), pw), 1 / pw) : Math.Sqrt(u * u + v * v);
                        // fine coast detail
                        d += (coast.Fbm(wx / 60.0, wy / 60.0, 3, 0.5, 2) - 0.5) * 0.12 * sh.Rough;
                        double f, c;
                        if (sh.Kind == WfFeatureKind.Ring)
                        {
                            double mid = 1 - ringW / 2;
                            double t = Math.Abs(d - mid) / (ringW / 2);
                            f = 1 - t;
                            c = 1 - t;
                            if (gapHalf > 0)
                            {
                                double ang = Math.Atan2(v, u);
                                double diff = Math.Abs(Math.IEEERemainder(ang - gapDir, Math.PI * 2));
                                if (diff < gapHalf)
                                {
                                    f -= (1 - diff / gapHalf) * 2.2;
                                }
                            }
                        }
                        else
                        {
                            f = 1 - d;
                            c = 1 - d;
                        }
                        if (f <= 0)
                        {
                            continue;
                        }
                        int i = y * W + x;
                        if (f > field[i])
                        {
                            field[i] = (float)f;
                            centre[i] = (float)Math.Clamp(c, 0, 1);
                            w.Owner[i] = (short)sh.Owner;
                            atollCentre[i] = sh.Center;
                        }
                    }
                });
            }

            // ---------------------------------------------------------------- sketch
            WfTerrain[] fixedTerrain = null;
            if (sketch != null && p.Base == WfBase.Sketch)
            {
                WfTerrain[] sk = WfSketch.Classify(sketch.Argb, sketch.Width, sketch.Height, p, W, H, cancel);
                if (p.SketchMode == WfSketchMode.Outline)
                {
                    for (int i = 0; i < n; i++)
                    {
                        bool land = sk[i] != WfTerrain.DeepWater && sk[i] != WfTerrain.Void;
                        if (land && field[i] <= 0)
                        {
                            field[i] = 0.5f;
                            w.Owner[i] = (short)sketchOwner;
                        }
                        else if (!land)
                        {
                            field[i] = -1;
                            w.Owner[i] = -1;
                        }
                    }
                }
                else
                {
                    fixedTerrain = sk;
                    for (int i = 0; i < n; i++)
                    {
                        bool land = WfTerrainInfo.IsLand(sk[i]);
                        if (land)
                        {
                            field[i] = Math.Max(field[i], 0.5f);
                            if (w.Owner[i] < 0)
                            {
                                w.Owner[i] = (short)sketchOwner;
                            }
                        }
                        else
                        {
                            field[i] = -1;
                            w.Owner[i] = sk[i] == WfTerrain.Void ? (short)-1 : w.Owner[i];
                        }
                    }
                }
                // centre of sketch land = distance to the water
                float[] dw = w.Distance(i => field[i] <= 0, w.S(90));
                float span = w.S(90);
                for (int i = 0; i < n; i++)
                {
                    if (field[i] > 0 && w.Owner[i] == sketchOwner)
                    {
                        centre[i] = Math.Min(1f, dw[i] / span);
                    }
                }
                w.AddLog($"Skizze: {System.IO.Path.GetFileName(p.SketchFile)} ({WfModelText.KindName(WfFeatureKind.Island)}-Formen aus dem Bild, Art: {p.SketchMode})");
            }

            // ---------------------------------------------------------------- regions: to sea / to land
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled || f.Kind != WfFeatureKind.Region || (f.RegionAction != WfRegionAction.ToSea && f.RegionAction != WfRegionAction.ToLand))
                {
                    continue;
                }
                Rectangle r = WfRegions.WorldRect(w, f);
                var edge = new PerlinNoise(seed + fi * 37);
                for (int y = r.Top; y < r.Bottom; y++)
                {
                    for (int x = r.Left; x < r.Right; x++)
                    {
                        int i = y * W + x;
                        // soft, irregular border instead of a straight rectangle edge
                        double bx = Math.Min(x - r.Left, r.Right - 1 - x), by = Math.Min(y - r.Top, r.Bottom - 1 - y);
                        double border = Math.Min(bx, by) / Math.Max(1.0, w.S(12));
                        if (border < 1 && edge.Fbm(x / sc / 18, y / sc / 18, 3, 0.5, 2) > border + 0.25)
                        {
                            continue;
                        }
                        if (f.RegionAction == WfRegionAction.ToSea)
                        {
                            field[i] = -1;
                            w.Owner[i] = -1;
                        }
                        else if (field[i] <= 0)
                        {
                            field[i] = 0.5f;
                            centre[i] = (float)Math.Clamp(border * 0.5, 0, 1);
                            w.Owner[i] = (short)fi;
                        }
                    }
                }
            }

            // ---------------------------------------------------------------- smooth coastline (no fringes, holes, 1-tile capes)
            if (g.CoastSmooth > 0 && fixedTerrain == null)
            {
                int changedCoast = SmoothCoastline(w, field, centre, w.S(g.CoastSmooth), w.S(g.CoastSmooth) * w.S(g.CoastSmooth) * 4, cancel);
                w.AddLog($"Küstenlinie geglättet: {changedCoast:N0} Tiles (Radius {g.CoastSmooth})");
            }

            // ---------------------------------------------------------------- heights + terrain of land
            var hillNoise = new PerlinNoise(seed + 11);
            var patchNoise = new PerlinNoise(seed + 12);
            var moistNoise = new PerlinNoise(seed + 13);
            var tempNoise = new PerlinNoise(seed + 14);
            var ridgeNoise = new PerlinNoise(seed + 15);
            var rockNoise = new PerlinNoise(seed + 16);
            double hillSize = Math.Max(8, g.HillSize), patch = Math.Max(8, g.PatchSize);

            Parallel.For(0, H, new ParallelOptions { CancellationToken = cancel }, y =>
            {
                double wy = y / sc;
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (field[i] <= 0)
                    {
                        if (fixedTerrain != null)
                        {
                            w.Terrain[i] = fixedTerrain[i] == WfTerrain.Void ? WfTerrain.Void : WfTerrain.DeepWater;
                        }
                        continue;
                    }
                    double wx = x / sc;
                    int o = w.Owner[i];
                    WfFeature f = o >= 0 && o < p.Features.Count ? p.Features[o] : null;
                    double c = centre[i];
                    double hills = (hillNoise.Fbm(wx / hillSize, wy / hillSize, 4, 0.5, 2) - 0.5) * 2 * g.Hills;
                    double alt = g.BaseAltitude + g.InlandRise * WfMath.SmoothStep(0, 0.6, c) + Math.Max(-g.Hills * 0.5, hills) * WfMath.SmoothStep(0, 0.25, c);
                    double mountains = f?.Mountains ?? 0.2;
                    int peak = f?.Peak ?? 70;
                    bool mountain = false;
                    WfTerrain t;

                    if (f != null && f.Kind == WfFeatureKind.Volcano)
                    {
                        // cone with crater
                        double cone = Math.Pow(c, 1.4);
                        alt = g.BaseAltitude + cone * peak;
                        if (c > 0.86)
                        {
                            alt = g.BaseAltitude + peak * 0.72;
                            t = WfTerrain.Lava;
                        }
                        else if (c > 0.42 + (rockNoise.Fbm(wx / 30, wy / 30, 3, 0.5, 2) - 0.5) * 0.25)
                        {
                            t = WfTerrain.Rock;
                            mountain = true;
                        }
                        else
                        {
                            t = WfTerrain.Wasteland;
                        }
                        w.Alt[i] = (float)alt;
                        w.Terrain[i] = t;
                        continue;
                    }

                    // ridged mountains of the element
                    double ms = Math.Max(30, (f != null ? Math.Max(f.RadiusX, f.RadiusY) : 300) * 0.45);
                    double ridge = ridgeNoise.Ridged(wx / ms, wy / ms, 5, 0.5, 2);
                    double score = ridge * WfMath.SmoothStep(0.08, 0.45, c);
                    double thr = 1 - Math.Clamp(mountains, 0, 1) * 0.75;
                    if (mountains > 0.001 && score > thr)
                    {
                        double k = (score - thr) / (1 - thr);
                        alt = Math.Max(alt, g.RockAltitude * 0.7 + k * (peak - g.RockAltitude * 0.7));
                        mountain = alt >= g.RockAltitude;
                    }
                    w.Alt[i] = (float)alt;
                    WfTheme theme = w.EffectiveTheme(i, x, y, tempNoise.Fbm(wx / 600, wy / 600, 2, 0.5, 2), g.NorthCold);
                    if (atollCentre[i])
                    {
                        w.Terrain[i] = WfTerrain.Marble;
                        w.Alt[i] = g.BaseAltitude + 2;
                        w.Flags[i] |= WfFlag.Protected;
                        continue;
                    }
                    if (fixedTerrain != null && fixedTerrain[i] != WfTerrain.DeepWater && fixedTerrain[i] != WfTerrain.Void)
                    {
                        // sketch terrain stays; heights from the class
                        t = fixedTerrain[i];
                        w.Terrain[i] = t;
                        continue;
                    }
                    double pn = Stretch(patchNoise.Fbm(wx / patch, wy / patch, 4, 0.55, 2));
                    double mn = Stretch(moistNoise.Fbm(wx / (patch * 2.3), wy / (patch * 2.3), 3, 0.5, 2));
                    double forest = f?.ForestAmount ?? 0.45;
                    t = ThemeTerrain(theme, pn, mn, forest, mountain);
                    if (mountain)
                    {
                        int snowAlt = theme == WfTheme.Snow ? g.SnowAltitude / 2 : g.SnowAltitude;
                        t = alt >= snowAlt ? WfTerrain.Snow : WfTerrain.Rock;
                        if (theme == WfTheme.Desert && t == WfTerrain.Snow)
                        {
                            t = WfTerrain.Rock;
                        }
                    }
                    w.Terrain[i] = t;
                }
            });

            // sketch heights for fixed classes
            if (fixedTerrain != null)
            {
                float[] dm = w.Distance(i => !WfTerrainInfo.IsMountain(w.Terrain[i]), w.S(40));
                for (int i = 0; i < n; i++)
                {
                    if (WfTerrainInfo.IsMountain(w.Terrain[i]))
                    {
                        w.Alt[i] = Math.Max(w.Alt[i], g.RockAltitude + dm[i] / (float)w.Scale * 2.2f);
                        if (w.Terrain[i] == WfTerrain.Snow)
                        {
                            w.Alt[i] = Math.Max(w.Alt[i], g.SnowAltitude);
                        }
                    }
                    else if (w.Terrain[i] == WfTerrain.Lava)
                    {
                        w.Alt[i] = Math.Max(w.Alt[i], g.BaseAltitude + 2);
                    }
                }
            }

            // ---------------------------------------------------------------- mountain ranges and lakes
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled)
                {
                    continue;
                }
                if (f.Kind == WfFeatureKind.MountainRange)
                {
                    MountainRange(p, w, f, seed + fi * 101, cancel);
                }
                else if (f.Kind == WfFeatureKind.Lake)
                {
                    Lake(p, w, f, seed + fi * 103, cancel);
                }
            }

            // ---------------------------------------------------------------- templates (cut-out pieces of maps)
            WfTemplates.PasteAll(p, w, cancel);

            // ---------------------------------------------------------------- beaches
            float[] distSea = w.Distance(i => w.Terrain[i] == WfTerrain.DeepWater && (w.Flags[i] & WfFlag.Lake) == 0, w.S(g.BeachWidth * 3 + 4));
            var beachNoise = new PerlinNoise(seed + 17);
            Parallel.For(0, H, new ParallelOptions { CancellationToken = cancel }, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    WfTerrain t = w.Terrain[i];
                    if (!WfTerrainInfo.IsLand(t) || (w.Flags[i] & WfFlag.Protected) != 0)
                    {
                        continue;
                    }
                    float d = distSea[i] / (float)w.Scale;
                    // low near the coast so beaches and harbours are flat
                    if (!WfTerrainInfo.IsMountain(t) && t != WfTerrain.Lava)
                    {
                        w.Alt[i] = Math.Min(w.Alt[i], g.BaseAltitude + d * 1.6f);
                    }
                    else if (WfTerrainInfo.IsMountain(t))
                    {
                        // mountains fall off gently towards the sea (no rock walls with steps at the water)
                        w.Alt[i] = Math.Min(w.Alt[i], g.BaseAltitude + d * 4f);
                    }
                    if (fixedTerrain != null && fixedTerrain[i] != WfTerrain.DeepWater)
                    {
                        continue;
                    }
                    if (g.CoastProfile != null && g.CoastProfile.Length > 0 && !WfTerrainInfo.IsMountain(t))
                    {
                        int k = Math.Min(g.CoastProfile.Length - 1, (int)d);
                        if (d < g.CoastProfile.Length)
                        {
                            w.Alt[i] = Math.Min(w.Alt[i], g.CoastProfile[k]);
                        }
                    }
                    double bw = g.BeachWidth * (0.55 + beachNoise.Fbm(x / sc / 40, y / sc / 40, 3, 0.5, 2) * 0.9);
                    if (d <= bw && !WfTerrainInfo.IsMountain(t) && t != WfTerrain.Lava)
                    {
                        WfTheme th = w.ThemeOf(i);
                        w.Terrain[i] = th == WfTheme.Volcanic ? WfTerrain.Wasteland : th == WfTheme.Snow ? WfTerrain.Snow : WfTerrain.Beach;
                        // a beach runs flat into the water (z 0 at the water line, rising slowly)
                        w.Alt[i] = Math.Min(w.Alt[i], (float)Math.Max(0, d * 0.7 - 0.7));
                    }
                }
            });

            if (g.CleanUp)
            {
                w.MajorityFilter(1, i => (w.Flags[i] & WfFlag.Protected) == 0 && w.Terrain[i] != WfTerrain.Lava, cancel);
                w.MajorityFilter(1, i => (w.Flags[i] & WfFlag.Protected) == 0 && w.Terrain[i] != WfTerrain.Lava, cancel);
            }

            // land never below the water
            int landCount = 0;
            for (int i = 0; i < n; i++)
            {
                if (WfTerrainInfo.IsLand(w.Terrain[i]))
                {
                    landCount++;
                    float min = w.Terrain[i] == WfTerrain.Beach ? 0 : g.BaseAltitude;
                    if (w.Alt[i] < min && (w.Flags[i] & WfFlag.Protected) == 0)
                    {
                        w.Alt[i] = min;
                    }
                }
                else if (w.Terrain[i] == WfTerrain.DeepWater)
                {
                    w.Alt[i] = g.WaterAltitude;
                }
            }
            w.AddLog($"Grund: {shapes.Count} Formen, {landCount:N0} Land-Tiles ({100.0 * landCount / n:0.#} %)");
        }

        /// <summary>
        /// Smooths the land/water outline: box filter of the land (radius r) with threshold 0.5, twice; then land pieces and water holes
        /// smaller than <paramref name="minArea"/> tiles go. Returns the number of changed tiles.
        /// </summary>
        private static int SmoothCoastline(WfWorld w, float[] field, float[] centre, int r, int minArea, CancellationToken cancel)
        {
            int W = w.Width, H = w.Height, n = W * H;
            var land = new bool[n];
            for (int i = 0; i < n; i++)
            {
                land[i] = field[i] > 0;
            }
            bool[] orig = (bool[])land.Clone();
            var sat = new int[(W + 1) * (H + 1)];
            for (int pass = 0; pass < 2; pass++)
            {
                cancel.ThrowIfCancellationRequested();
                for (int y = 0; y < H; y++)
                {
                    int row = 0;
                    for (int x = 0; x < W; x++)
                    {
                        row += land[y * W + x] ? 1 : 0;
                        sat[(y + 1) * (W + 1) + x + 1] = sat[y * (W + 1) + x + 1] + row;
                    }
                }
                var next = new bool[n];
                Parallel.For(0, H, y =>
                {
                    int y0 = Math.Max(0, y - r), y1 = Math.Min(H, y + r + 1);
                    for (int x = 0; x < W; x++)
                    {
                        int x0 = Math.Max(0, x - r), x1 = Math.Min(W, x + r + 1);
                        int sum = sat[y1 * (W + 1) + x1] - sat[y0 * (W + 1) + x1] - sat[y1 * (W + 1) + x0] + sat[y0 * (W + 1) + x0];
                        int area = (x1 - x0) * (y1 - y0);
                        next[y * W + x] = sum * 2 > area;
                    }
                });
                land = next;
            }
            // small pieces of land and holes of water
            RemoveSmall(land, W, H, true, minArea);
            RemoveSmall(land, W, H, false, minArea * 2);
            int changed = 0;
            for (int i = 0; i < n; i++)
            {
                if (land[i] == orig[i])
                {
                    continue;
                }
                changed++;
                if (!land[i])
                {
                    field[i] = -1;
                    w.Owner[i] = -1;
                }
                else
                {
                    field[i] = 0.02f;
                    centre[i] = 0;
                    // owner of the nearest land neighbour
                    int x = i % W, y = i / W;
                    for (int k = 1; k <= r + 2 && w.Owner[i] < 0; k++)
                    {
                        foreach (var (dx, dy) in new[] { (k, 0), (-k, 0), (0, k), (0, -k), (k, k), (-k, -k), (k, -k), (-k, k) })
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx >= 0 && yy >= 0 && xx < W && yy < H && w.Owner[yy * W + xx] >= 0)
                            {
                                w.Owner[i] = w.Owner[yy * W + xx];
                                break;
                            }
                        }
                    }
                }
            }
            return changed;
        }

        private static void RemoveSmall(bool[] land, int W, int H, bool value, int minArea)
        {
            var seen = new bool[land.Length];
            var stack = new Stack<int>();
            var cells = new List<int>();
            for (int s = 0; s < land.Length; s++)
            {
                if (seen[s] || land[s] != value)
                {
                    continue;
                }
                cells.Clear();
                stack.Push(s);
                seen[s] = true;
                bool border = false;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    cells.Add(i);
                    int x = i % W, y = i / W;
                    border |= x == 0 || y == 0 || x == W - 1 || y == H - 1;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H)
                        {
                            continue;
                        }
                        int j = ny * W + nx;
                        if (!seen[j] && land[j] == value)
                        {
                            seen[j] = true;
                            stack.Push(j);
                        }
                    }
                }
                if (!border && cells.Count < minArea)
                {
                    foreach (int i in cells)
                    {
                        land[i] = !value;
                    }
                }
            }
        }

        private static WfTerrain ThemeTerrain(WfTheme theme, double pn, double mn, double forest, bool mountain)
        {
            double fthr = 1 - Math.Clamp(forest, 0, 1);
            switch (theme)
            {
                case WfTheme.Jungle:
                    if (mn > 0.8)
                    {
                        return WfTerrain.Swamp;
                    }
                    return pn > fthr * 0.6 ? WfTerrain.Jungle : WfTerrain.Grass;
                case WfTheme.Snow:
                    // Dragon IMod13: snow (07), snow forest (17) and snow meadow (16) have no transitions with each other –
                    // the whole snow land is snow (07); the forests come as plants (snowforest.txt in groves)
                    return WfTerrain.Snow;
                case WfTheme.Desert:
                    if (pn > 0.78)
                    {
                        return WfTerrain.Wasteland;
                    }
                    return mn > 0.85 ? WfTerrain.Dirt : WfTerrain.Desert; // savanna has no transition to desert
                case WfTheme.Swamp:
                    if (mn > 0.42)
                    {
                        return WfTerrain.Swamp;
                    }
                    return pn > fthr ? WfTerrain.Forest : WfTerrain.Grass;
                case WfTheme.Savanna:
                    if (mn < 0.18)
                    {
                        return WfTerrain.Dirt; // desert has no transition to savanna
                    }
                    return pn > 0.62 ? WfTerrain.Prairie : WfTerrain.Savanna;
                case WfTheme.Volcanic:
                    return pn > 0.7 ? WfTerrain.Rock : WfTerrain.Wasteland;
                case WfTheme.Wasteland:
                    return pn > 0.72 ? WfTerrain.Dirt : WfTerrain.Wasteland;
                default:
                    if (pn > fthr)
                    {
                        return WfTerrain.Forest;
                    }
                    if (mn > 0.88)
                    {
                        return WfTerrain.Swamp;
                    }
                    return WfTerrain.Grass; // clearcut has no transition to forest
            }
        }

        private static void MountainRange(WfProject p, WfWorld w, WfFeature f, int seed, CancellationToken cancel)
        {
            WfGroundSettings g = p.Ground;
            double sc = w.Scale;
            double ax = f.X, ay = f.Y, bx = f.X2, by = f.Y2;
            double width = Math.Max(4, f.RadiusX);
            Rectangle r = f.Bounds;
            int x0 = Math.Max(0, (int)(r.Left * sc)), x1 = Math.Min(w.Width - 1, (int)(r.Right * sc));
            int y0 = Math.Max(0, (int)(r.Top * sc)), y1 = Math.Min(w.Height - 1, (int)(r.Bottom * sc));
            var noise = new PerlinNoise(seed);
            var ridge = new PerlinNoise(seed + 1);
            double len2 = (bx - ax) * (bx - ax) + (by - ay) * (by - ay);
            int snowAlt = f.Theme == WfTheme.Snow ? g.SnowAltitude / 2 : g.SnowAltitude;
            Parallel.For(y0, y1 + 1, new ParallelOptions { CancellationToken = cancel }, y =>
            {
                double wy = y / sc;
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * w.Width + x;
                    if (!WfTerrainInfo.IsLand(w.Terrain[i]) || (w.Flags[i] & WfFlag.Protected) != 0)
                    {
                        continue;
                    }
                    double wx = x / sc;
                    double t = len2 < 1 ? 0 : Math.Clamp(((wx - ax) * (bx - ax) + (wy - ay) * (by - ay)) / len2, 0, 1);
                    double px = ax + t * (bx - ax), py = ay + t * (by - ay);
                    double wobble = (noise.Fbm(wx / 60, wy / 60, 3, 0.5, 2) - 0.5) * width * 0.9;
                    double d = (Math.Sqrt((wx - px) * (wx - px) + (wy - py) * (wy - py)) + wobble) / width;
                    double ends = WfMath.SmoothStep(0, 0.12, t) * WfMath.SmoothStep(1, 0.88, t);
                    double k = (1 - d) * (0.55 + 0.45 * ridge.Ridged(wx / 45, wy / 45, 4, 0.5, 2)) * (0.35 + 0.65 * ends);
                    if (k <= 0.12)
                    {
                        continue;
                    }
                    float alt = (float)(g.RockAltitude * 0.8 + k * (f.Peak - g.RockAltitude * 0.8));
                    if (alt <= w.Alt[i])
                    {
                        continue;
                    }
                    w.Alt[i] = alt;
                    if (alt >= g.RockAltitude)
                    {
                        w.Terrain[i] = alt >= snowAlt && f.Theme != WfTheme.Desert ? WfTerrain.Snow : WfTerrain.Rock;
                    }
                }
            });
        }

        private static void Lake(WfProject p, WfWorld w, WfFeature f, int seed, CancellationToken cancel)
        {
            double sc = w.Scale;
            var warp = new PerlinNoise(seed);
            double rmax = Math.Max(f.RadiusX, f.RadiusY);
            Rectangle r = f.Bounds;
            int x0 = Math.Max(0, (int)(r.Left * sc)), x1 = Math.Min(w.Width - 1, (int)(r.Right * sc));
            int y0 = Math.Max(0, (int)(r.Top * sc)), y1 = Math.Min(w.Height - 1, (int)(r.Bottom * sc));
            double cos = Math.Cos(f.Rotation * Math.PI / 180), sin = Math.Sin(f.Rotation * Math.PI / 180);
            Parallel.For(y0, y1 + 1, new ParallelOptions { CancellationToken = cancel }, y =>
            {
                double wy = y / sc;
                for (int x = x0; x <= x1; x++)
                {
                    double wx = x / sc;
                    double dx = wx - f.X + (warp.Fbm(wx / (rmax * 0.6), wy / (rmax * 0.6), 3, 0.5, 2) - 0.5) * rmax * 0.6 * f.Roughness;
                    double dy = wy - f.Y + (warp.Fbm(wx / (rmax * 0.6) + 50, wy / (rmax * 0.6), 3, 0.5, 2) - 0.5) * rmax * 0.6 * f.Roughness;
                    double u = (dx * cos + dy * sin) / Math.Max(2, f.RadiusX), v = (-dx * sin + dy * cos) / Math.Max(2, f.RadiusY);
                    if (u * u + v * v < 1)
                    {
                        int i = y * w.Width + x;
                        w.Terrain[i] = WfTerrain.DeepWater;
                        w.Alt[i] = p.Ground.WaterAltitude;
                        w.Flags[i] |= WfFlag.Lake;
                    }
                }
            });
        }

        /// <summary>Regions 'to sea' / 'to land' for worlds taken over from a colour map or a UO map.</summary>
        public static void LandSeaRegions(WfProject p, WfWorld w)
        {
            for (int fi = 0; fi < p.Features.Count; fi++)
            {
                WfFeature f = p.Features[fi];
                if (!f.Enabled || f.Kind != WfFeatureKind.Region || (f.RegionAction != WfRegionAction.ToSea && f.RegionAction != WfRegionAction.ToLand))
                {
                    continue;
                }
                Rectangle r = WfRegions.WorldRect(w, f);
                WfTerrain land = ThemeTerrain(f.Theme == WfTheme.Auto ? WfTheme.Temperate : f.Theme, 0.3, 0.4, 0, false);
                for (int y = r.Top; y < r.Bottom; y++)
                {
                    for (int x = r.Left; x < r.Right; x++)
                    {
                        int i = y * w.Width + x;
                        if (f.RegionAction == WfRegionAction.ToSea)
                        {
                            w.Terrain[i] = WfTerrain.DeepWater;
                            w.Alt[i] = p.Ground.WaterAltitude;
                            w.Owner[i] = -1;
                        }
                        else if (!w.IsLand(i))
                        {
                            w.Terrain[i] = land;
                            w.Alt[i] = p.Ground.BaseAltitude;
                            w.Owner[i] = (short)fi;
                        }
                    }
                }
            }
        }

        // ==================================================================== Dragon colour map → world

        /// <summary>Takes over a Dragon colour map: groups → terrain classes (unknown groups keep their colour), altitude from the palette.</summary>
        public static void FromColorMap(WfProject p, WfWorld w, IndexedMap map, DragonRuleSet rules)
        {
            int n = w.Width * w.Height;
            var byGroup = new Dictionary<int, WfTerrain>();
            for (int t = WfTerrainInfo.Count - 1; t >= 0; t--)
            {
                byGroup[p.Groups.GroupOf((WfTerrain)t)] = (WfTerrain)t;
            }
            // shelf and beach share the sand group by default: sand = beach
            byGroup[p.Groups.Desert] = WfTerrain.Desert;
            byGroup[p.Groups.DeepWater] = WfTerrain.DeepWater;
            byGroup[p.Groups.Grass] = WfTerrain.Grass;
            w.Original = new ushort[n];
            var group = new int[rules.Palette.Count];
            var alt = new int[rules.Palette.Count];
            for (int k = 0; k < rules.Palette.Count; k++)
            {
                DragonPaletteEntry e = rules.Palette[k];
                group[k] = e.Defined ? e.Group : -1;
                alt[k] = e.Altitude;
            }
            for (int y = 0; y < w.Height; y++)
            {
                int sy = Math.Min(map.Height - 1, (int)(y / w.Scale));
                for (int x = 0; x < w.Width; x++)
                {
                    int sx = Math.Min(map.Width - 1, (int)(x / w.Scale));
                    ushort c = map.Pixels[sy * map.Width + sx];
                    int i = y * w.Width + x;
                    w.Original[i] = c;
                    int gr = c < group.Length ? group[c] : -1;
                    w.Alt[i] = c < alt.Length ? alt[c] : 0;
                    w.Terrain[i] = gr >= 0 && byGroup.TryGetValue(gr, out WfTerrain t) ? t : WfTerrain.Keep;
                }
            }
            // owners = connected land areas (themes from the terrain)
            int count = w.LandComponents(out int[] label);
            w.OwnerThemes.Clear();
            // owner numbers: first the features (regions, templates use them), then the land areas of the map
            foreach (WfFeature f in p.Features)
            {
                w.OwnerThemes.Add(f.Theme);
            }
            int first = w.OwnerThemes.Count;
            var votes = new int[count, 4];
            for (int i = 0; i < n; i++)
            {
                if (label[i] >= 0 && first + label[i] < short.MaxValue)
                {
                    w.Owner[i] = (short)(first + label[i]);
                    WfTerrain t = w.Terrain[i];
                    int v = t == WfTerrain.Jungle ? 1 : t == WfTerrain.Desert ? 2 : t == WfTerrain.Snow || t == WfTerrain.SnowMeadow || t == WfTerrain.SnowForest ? 3 : 0;
                    votes[label[i], v]++;
                }
            }
            for (int k = 0; k < count; k++)
            {
                int best = 0;
                for (int v = 1; v < 4; v++)
                {
                    if (votes[k, v] > votes[k, best])
                    {
                        best = v;
                    }
                }
                w.OwnerThemes.Add(best == 1 ? WfTheme.Jungle : best == 2 ? WfTheme.Desert : best == 3 ? WfTheme.Snow : WfTheme.Temperate);
            }
            w.AddLog($"Grund: Dragon-Karte übernommen ({map.Width}×{map.Height}, {count} Landflächen)");
        }
    }

    // ======================================================================== sketch / picture

    /// <summary>A sketch picture as ARGB pixels.</summary>
    public sealed class WfSketchImage
    {
        public int[] Argb;
        public int Width;
        public int Height;
    }

    public static class WfSketch
    {
        /// <summary>Pixels of a picture (ARGB).</summary>
        public static WfSketchImage FromBitmap(Bitmap bmp)
        {
            int bw = bmp.Width, bh = bmp.Height;
            var px = new int[bw * bh];
            using (var copy = new Bitmap(bw, bh, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.DrawImage(bmp, new Rectangle(0, 0, bw, bh));
                }
                BitmapData d = copy.LockBits(new Rectangle(0, 0, bw, bh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < bh; y++)
                    {
                        Marshal.Copy(d.Scan0 + y * d.Stride, px, y * bw, bw);
                    }
                }
                finally
                {
                    copy.UnlockBits(d);
                }
            }
            return new WfSketchImage { Argb = px, Width = bw, Height = bh };
        }

        /// <summary>Terrain class per tile of a world W×H from ARGB pixels (bw × bh).</summary>
        public static WfTerrain[] Classify(int[] px, int bw, int bh, WfProject p, int W, int H, CancellationToken cancel)
        {
            var result = new WfTerrain[W * H];
            bool iso = p.SketchProjection == WfProjection.Isometric;
            double mw = Math.Max(8, p.SketchMapWidth), mh = Math.Max(8, p.SketchMapHeight);
            // isometric: the picture shows (mw + mh) diamonds across; tile (x, y) is at ((x − y + mh) / (mw + mh), (x + y) / (mw + mh)) × picture width
            double isoScale = bw / (mw + mh);
            Parallel.For(0, H, new ParallelOptions { CancellationToken = cancel }, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int sx, sy;
                    if (iso)
                    {
                        double tx = (double)x / W * mw, ty = (double)y / H * mh;
                        sx = (int)((tx - ty + mh) * isoScale);
                        sy = (int)((tx + ty) * isoScale);
                    }
                    else
                    {
                        sx = (int)((long)x * bw / W);
                        sy = (int)((long)y * bh / H);
                    }
                    WfTerrain t;
                    if (sx < 0 || sy < 0 || sx >= bw || sy >= bh)
                    {
                        t = WfTerrain.DeepWater;
                    }
                    else
                    {
                        int argb = px[sy * bw + sx];
                        t = ClassifyPixel(argb, p.SketchMode);
                    }
                    result[y * W + x] = t;
                }
            });

            // majority filter against noisy pictures
            int r = Math.Max(0, p.SketchSmooth);
            if (r > 0)
            {
                var src = (WfTerrain[])result.Clone();
                Parallel.For(0, H, new ParallelOptions { CancellationToken = cancel }, y =>
                {
                    var counts = new int[WfTerrainInfo.Count];
                    for (int x = 0; x < W; x++)
                    {
                        Array.Clear(counts, 0, counts.Length);
                        int best = (int)src[y * W + x], bestCount = 0;
                        for (int dy = -r; dy <= r; dy++)
                        {
                            int yy = y + dy;
                            if (yy < 0 || yy >= H)
                            {
                                continue;
                            }
                            for (int dx = -r; dx <= r; dx++)
                            {
                                int xx = x + dx;
                                if (xx < 0 || xx >= W)
                                {
                                    continue;
                                }
                                int t = (int)src[yy * W + xx];
                                int c = ++counts[t];
                                if (c > bestCount)
                                {
                                    bestCount = c;
                                    best = t;
                                }
                            }
                        }
                        result[y * W + x] = (WfTerrain)best;
                    }
                });
            }
            return result;
        }

        public static WfTerrain ClassifyPixel(int argb, WfSketchMode mode)
        {
            int a = (argb >> 24) & 255, r = (argb >> 16) & 255, g = (argb >> 8) & 255, b = argb & 255;
            if (a < 128)
            {
                return WfTerrain.DeepWater;
            }
            if (mode == WfSketchMode.TerrainColors)
            {
                int best = 0, bestD = int.MaxValue;
                for (int k = 0; k < WfTerrainInfo.Count; k++)
                {
                    Color c = WfTerrainInfo.Colors[k];
                    int d = (c.R - r) * (c.R - r) + (c.G - g) * (c.G - g) + (c.B - b) * (c.B - b);
                    if (d < bestD)
                    {
                        bestD = d;
                        best = k;
                    }
                }
                return (WfTerrain)best;
            }
            WfTerrain t = Rendered(r, g, b);
            if (mode == WfSketchMode.Outline)
            {
                return t == WfTerrain.DeepWater || t == WfTerrain.Shelf || t == WfTerrain.Void ? t : WfTerrain.Grass;
            }
            return t;
        }

        /// <summary>Recognises the terrain in a rendered UO picture (gallery, screenshot, map image).</summary>
        public static WfTerrain Rendered(int r, int g, int b)
        {
            int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            double v = max / 255.0, s = max == 0 ? 0 : (max - min) / (double)max;
            if (max < 18)
            {
                return WfTerrain.Void;
            }
            // water: blue clearly above red and at least green
            if (b > r + 18 && b >= g - 4)
            {
                return v > 0.55 && s < 0.6 ? WfTerrain.Shelf : WfTerrain.DeepWater;
            }
            if (r > 150 && g < 95 && b < 80 && r > g * 1.8)
            {
                return WfTerrain.Lava;
            }
            if (s < 0.13)
            {
                if (v > 0.78)
                {
                    return WfTerrain.Snow;
                }
                return v > 0.38 ? WfTerrain.Rock : WfTerrain.Wasteland;
            }
            if (g >= r - 6 && g > b)
            {
                // green: dark = trees, light = meadow
                if (v < 0.32)
                {
                    return g > r + 25 ? WfTerrain.Jungle : WfTerrain.Forest;
                }
                return WfTerrain.Grass;
            }
            if (r > g && g > b)
            {
                if (v > 0.6 && s < 0.5)
                {
                    return WfTerrain.Desert;
                }
                if (v > 0.45)
                {
                    return s > 0.5 ? WfTerrain.Dirt : WfTerrain.Desert;
                }
                return WfTerrain.Dirt;
            }
            return WfTerrain.Grass;
        }
    }

    // ======================================================================== random worlds

    public static class WfRandomWorld
    {
        /// <summary>
        /// An archipelago like the "Sundered Sea": big islands with their own theme (jungle + town, snow peaks, desert,
        /// volcano, ring island with harbour, forest, swamp), an atoll with a temple island, many small islands, optional dungeon area.
        /// </summary>
        public static List<WfFeature> Archipelago(int width, int height, int seed, bool dungeonArea)
        {
            var rnd = new Random(seed);
            var list = new List<WfFeature>();
            int seaW = dungeonArea ? (int)(width * 0.78) : width;
            int minSide = Math.Min(seaW, height);
            int big = Math.Clamp((int)Math.Round(seaW * (double)height / (600.0 * 600.0)), 4, 9);
            var themes = new[]
            {
                (WfFeatureKind.Island, WfTheme.Jungle, "Dschungel-Insel"),
                (WfFeatureKind.Island, WfTheme.Temperate, "Gebirgs-Insel"),
                (WfFeatureKind.Ring, WfTheme.Temperate, "Ring-Insel"),
                (WfFeatureKind.Island, WfTheme.Desert, "Wüsten-Insel"),
                (WfFeatureKind.Volcano, WfTheme.Volcanic, "Vulkan-Insel"),
                (WfFeatureKind.Island, WfTheme.Temperate, "Wald-Insel"),
                (WfFeatureKind.Island, WfTheme.Swamp, "Sumpf-Insel"),
                (WfFeatureKind.Island, WfTheme.Savanna, "Savannen-Insel"),
                (WfFeatureKind.Island, WfTheme.Snow, "Schnee-Insel")
            };
            var placed = new List<(double x, double y, double r)>();
            int margin = Math.Max(24, minSide / 26);

            bool TryPlace(double r, out double x, out double y)
            {
                for (int attempt = 0; attempt < 400; attempt++)
                {
                    x = margin + r + rnd.NextDouble() * Math.Max(1, seaW - 2 * (margin + r));
                    y = margin + r + rnd.NextDouble() * Math.Max(1, height - 2 * (margin + r));
                    bool ok = true;
                    foreach (var q in placed)
                    {
                        double dx = q.x - x, dy = q.y - y;
                        if (dx * dx + dy * dy < (q.r + r + margin) * (q.r + r + margin))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok)
                    {
                        placed.Add((x, y, r));
                        return true;
                    }
                }
                x = y = 0;
                return false;
            }

            // atoll first (in the middle of the sea)
            {
                double r = minSide * 0.11;
                double x = seaW / 2.0 + (rnd.NextDouble() - 0.5) * seaW * 0.1, y = height / 2.0 + (rnd.NextDouble() - 0.5) * height * 0.1;
                placed.Add((x, y, r * 1.2));
                list.Add(new WfFeature
                {
                    Name = "Atoll", Kind = WfFeatureKind.Atoll, Theme = WfTheme.Jungle, X = (int)x, Y = (int)y, RadiusX = (int)r, RadiusY = (int)r,
                    AtollIslands = 9 + rnd.Next(5), Roughness = 0.5, Mountains = 0, AutoTowns = 0, Rivers = 0, ForestAmount = 0.6
                });
            }

            for (int k = 0; k < big; k++)
            {
                var th = themes[k % themes.Length];
                double r = minSide * (0.12 + rnd.NextDouble() * 0.06) * (th.Item1 == WfFeatureKind.Volcano ? 0.65 : 1);
                double x = 0, y = 0;
                bool ok = false;
                for (int shrink = 0; shrink < 4 && !ok; shrink++)
                {
                    ok = TryPlace(r * 1.05, out x, out y);
                    if (!ok)
                    {
                        r *= 0.85;
                    }
                }
                if (!ok)
                {
                    continue;
                }
                var f = new WfFeature
                {
                    Name = th.Item3, Kind = th.Item1, Theme = th.Item2, X = (int)x, Y = (int)y,
                    RadiusX = (int)(r * (0.85 + rnd.NextDouble() * 0.35)), RadiusY = (int)(r * (0.7 + rnd.NextDouble() * 0.3)),
                    Rotation = rnd.Next(180), Roughness = 0.55 + rnd.NextDouble() * 0.3, SeedOffset = rnd.Next(1000)
                };
                switch (th.Item2)
                {
                    case WfTheme.Jungle:
                        f.Mountains = 0.18;
                        f.Peak = 55;
                        f.ForestAmount = 0.7;
                        f.AutoTowns = 2;
                        break;
                    case WfTheme.Desert:
                        f.Mountains = 0.2;
                        f.Peak = 60;
                        f.AutoTowns = 1;
                        f.Rivers = 0;
                        break;
                    case WfTheme.Volcanic:
                        f.Peak = 80;
                        f.Rivers = 0;
                        f.AutoTowns = 0;
                        break;
                    case WfTheme.Snow:
                        f.Mountains = 0.35;
                        f.Peak = 80;
                        break;
                    default:
                        f.Mountains = 0.12;
                        f.ForestAmount = 0.5;
                        break;
                }
                if (th.Item1 == WfFeatureKind.Ring)
                {
                    f.Squareness = 0;
                    f.RadiusY = f.RadiusX;
                    f.GapDirection = rnd.Next(360);
                    f.GapAngle = 50 + rnd.Next(40);
                    f.Mountains = 0.3;
                    f.Peak = 50;
                    f.AutoTowns = 1;
                    f.Rivers = 0;
                }
                list.Add(f);
                if (th.Item3 == "Gebirgs-Insel")
                {
                    // snow-capped range across the island (like the north island of the video)
                    double a = f.Rotation * Math.PI / 180;
                    list.Add(new WfFeature
                    {
                        Name = "Schneegipfel", Kind = WfFeatureKind.MountainRange, Theme = WfTheme.Temperate,
                        X = (int)(x - Math.Cos(a) * f.RadiusX * 0.55), Y = (int)(y - Math.Sin(a) * f.RadiusY * 0.55),
                        X2 = (int)(x + Math.Cos(a) * f.RadiusX * 0.35), Y2 = (int)(y + Math.Sin(a) * f.RadiusY * 0.35),
                        RadiusX = (int)Math.Max(12, r * 0.22), Peak = 95
                    });
                    f.AutoTowns = 2;
                }
            }

            int small = Math.Clamp((int)(seaW * (double)height / (190.0 * 190.0)), 8, 60);
            var smallThemes = new[] { WfTheme.Jungle, WfTheme.Temperate, WfTheme.Temperate, WfTheme.Savanna, WfTheme.Desert, WfTheme.Snow };
            for (int k = 0; k < small; k++)
            {
                double r = minSide * (0.012 + rnd.NextDouble() * 0.025);
                if (!TryPlace(r, out double x, out double y))
                {
                    continue;
                }
                WfTheme t = smallThemes[rnd.Next(smallThemes.Length)];
                list.Add(new WfFeature
                {
                    Name = "Eiland " + (k + 1), Kind = WfFeatureKind.Island, Theme = t, X = (int)x, Y = (int)y,
                    RadiusX = (int)Math.Max(6, r * (0.8 + rnd.NextDouble() * 0.4)), RadiusY = (int)Math.Max(5, r * (0.6 + rnd.NextDouble() * 0.4)),
                    Rotation = rnd.Next(180), Roughness = 0.4, Mountains = rnd.NextDouble() < 0.3 ? 0.4 : 0, Peak = 40, AutoTowns = 0, Rivers = 0,
                    SeedOffset = rnd.Next(1000)
                });
            }

            if (dungeonArea)
            {
                int dx0 = seaW + 16;
                list.Add(new WfFeature
                {
                    Name = "Dungeons", Kind = WfFeatureKind.DungeonArea, X = (dx0 + width) / 2, Y = height / 2,
                    RadiusX = Math.Max(16, (width - dx0) / 2 - 8), RadiusY = height / 2 - 8, Dungeons = 6
                });
            }
            return list;
        }
    }
}
