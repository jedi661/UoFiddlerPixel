// /***************************************************************************
//  *
//  * WorldForge – self test: picks typical spots (coasts in 8 directions, river mouth, town, mountain, snow coast),
//  * builds each with the real compiler, checks the result (tiles under the coast, heights, water statics, sea floor …),
//  * renders the CGI view to PNG with the client art, fetches gallery pictures to compare and packs everything into a ZIP.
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
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfSpot
    {
        public string Name;
        public int X;
        public int Y;
    }

    public static class WfSelfCheck
    {
        /// <summary>Typical spots of a built world (full scale).</summary>
        public static List<WfSpot> PickSpots(WfWorld w, int seed)
        {
            var spots = new List<WfSpot>();
            int W = w.Width, H = w.Height;
            var rnd = new Random(seed);
            HashSet<int> ring = Ring(w);
            if (ring.Count > 0)
            {
                // coast tiles by the direction of the water (8 sectors), the straightest stretch of each
                string[] names = { "Küste Osten", "Küste Südosten", "Küste Süden", "Küste Südwesten", "Küste Westen", "Küste Nordwesten", "Küste Norden", "Küste Nordosten" };
                var bySector = new List<int>[8];
                foreach (int i in ring)
                {
                    int x = i % W, y = i / W;
                    if (x < 40 || y < 40 || x > W - 40 || y > H - 40)
                    {
                        continue;
                    }
                    double vx = 0, vy = 0;
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            if (w.IsWater((y + dy) * W + x + dx))
                            {
                                vx += dx;
                                vy += dy;
                            }
                        }
                    }
                    if (Math.Abs(vx) + Math.Abs(vy) < 4)
                    {
                        continue;
                    }
                    int sector = (int)Math.Round(Math.Atan2(vy, vx) / (Math.PI / 4));
                    sector = ((sector % 8) + 8) % 8;
                    (bySector[sector] ??= new List<int>()).Add(i);
                }
                for (int s = 0; s < 8; s++)
                {
                    if (bySector[s] == null || bySector[s].Count == 0)
                    {
                        continue;
                    }
                    // prefer a beach in the middle of a long stretch, away from the other spots
                    int pick = bySector[s].Where(i => Far(spots, i % W, i / W, 120)).OrderBy(_ => rnd.Next()).Take(400)
                        .OrderByDescending(i => CountRing(w, ring, i, 4)).FirstOrDefault(-1);
                    if (pick >= 0)
                    {
                        spots.Add(new WfSpot { Name = names[s], X = pick % W, Y = pick / W });
                    }
                }
                // a bay (concave coast) and a cape (convex)
                int bay = ring.Where(i => Inside(w, i) && Far(spots, i % W, i / W, 80)).OrderByDescending(i => WaterAround(w, i, 6)).FirstOrDefault(-1);
                if (bay >= 0)
                {
                    spots.Add(new WfSpot { Name = "Landzunge", X = bay % W, Y = bay / W });
                }
                int cove = ring.Where(i => Inside(w, i) && Far(spots, i % W, i / W, 80)).OrderBy(i => WaterAround(w, i, 6)).FirstOrDefault(-1);
                if (cove >= 0)
                {
                    spots.Add(new WfSpot { Name = "Bucht", X = cove % W, Y = cove / W });
                }
                int snow = ring.Where(i => Inside(w, i) && Near(w, i, WfTerrain.Snow) && Far(spots, i % W, i / W, 80)).FirstOrDefault(-1);
                if (snow >= 0)
                {
                    spots.Add(new WfSpot { Name = "Schnee-Küste", X = snow % W, Y = snow / W });
                }
            }
            // a lake / pond inland (water on another height: the coast must look the same, only higher)
            int lake = ring.Where(i => Inside(w, i) && Far(spots, i % W, i / W, 60) && w.Alt[i] > 4).OrderByDescending(i => w.Alt[i]).FirstOrDefault(-1);
            if (lake >= 0)
            {
                spots.Add(new WfSpot { Name = "Ufer auf Höhe", X = lake % W, Y = lake / W });
            }
            for (int i = 0; i < W * H; i += 7)
            {
                if ((w.Flags[i] & WfFlag.River) != 0 && Inside(w, i) && WaterAround(w, i, 4) > 30 && Near(w, i, WfTerrain.Beach))
                {
                    spots.Add(new WfSpot { Name = "Flussmündung", X = i % W, Y = i / W });
                    break;
                }
            }
            if (w.Towns.Count > 0)
            {
                WfTown t = w.Towns[0];
                spots.Add(new WfSpot { Name = "Stadt " + t.Name, X = t.X, Y = t.Y });
            }
            int peak = -1;
            float best = float.MinValue;
            for (int i = 0; i < W * H; i += 3)
            {
                if (WfTerrainInfo.IsMountain(w.Terrain[i]) && w.Alt[i] > best && Inside(w, i))
                {
                    best = w.Alt[i];
                    peak = i;
                }
            }
            if (peak >= 0)
            {
                spots.Add(new WfSpot { Name = "Berg", X = peak % W, Y = peak / W });
            }
            return spots;
        }

        private static bool Far(List<WfSpot> spots, int x, int y, int d) => spots.All(q => Math.Abs(q.X - x) + Math.Abs(q.Y - y) > d);

        private static bool Inside(WfWorld w, int i) => i % w.Width > 40 && i / w.Width > 40 && i % w.Width < w.Width - 40 && i / w.Width < w.Height - 40;

        /// <summary>Land cells next to water (the shore of the coast builder; the old CentrED ring if there is one).</summary>
        public static HashSet<int> Ring(WfWorld w)
        {
            if (w.CoastRing != null && w.CoastRing.Count > 0)
            {
                return w.CoastRing;
            }
            var ring = new HashSet<int>();
            int W = w.Width, H = w.Height;
            for (int y = 1; y < H - 1; y++)
            {
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    if (!w.IsLand(i))
                    {
                        continue;
                    }
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (w.IsWater((y + dy) * W + x + dx))
                            {
                                ring.Add(i);
                                dy = 2;
                                break;
                            }
                        }
                    }
                }
            }
            return ring;
        }

        private static int CountRing(WfWorld w, HashSet<int> ring, int i, int r)
        {
            int c = 0, x = i % w.Width, y = i / w.Width;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (w.InBounds(x + dx, y + dy) && ring.Contains((y + dy) * w.Width + x + dx))
                    {
                        c++;
                    }
                }
            }
            return c;
        }

        private static int WaterAround(WfWorld w, int i, int r)
        {
            int c = 0, x = i % w.Width, y = i / w.Width;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (w.InBounds(x + dx, y + dy) && w.IsWater((y + dy) * w.Width + x + dx))
                    {
                        c++;
                    }
                }
            }
            return c;
        }

        private static bool Near(WfWorld w, int i, WfTerrain t)
        {
            int x = i % w.Width, y = i / w.Width;
            for (int dy = -3; dy <= 3; dy++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    if (w.InBounds(x + dx, y + dy) && w.Terrain[(y + dy) * w.Width + x + dx] == t)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Checks of one built cut-out against the plan; returns lines for the report and counts problems.</summary>
        public static List<string> CheckCut(MapData data, Rectangle crop, Dictionary<(int x, int y), (int z, int id)> plan, WfWorld w, DragonRuleSet rules, out int problems, BuildOptions options = null)
        {
            var lines = new List<string>();
            problems = 0;
            if (options != null && CoastStyleNameConverter.IsNew(options.CoastStyleName))
            {
                // coast builder: every shore / water cell against the rules of the style (cut edge left out: the coast there is cut off)
                CoastStyle style = CoastStyle.Load(options.CoastStyleName);
                if (style == null)
                {
                    lines.Add($"  Küsten-Stil '{options.CoastStyleName}' nicht gefunden.");
                    problems++;
                    return lines;
                }
                var inner = Rectangle.Inflate(new Rectangle(0, 0, data.Width, data.Height), -3, -3);
                var v = CoastBuilder.Verify(data, inner, style);
                problems = v.problems.Values.Sum();
                lines.Add($"  Küste (Stil '{style.Name}'): Uferkacheln {v.shore}, Meer-Kacheln {v.water} – " +
                          (v.problems.Count == 0 ? "alles nach den Regeln" : string.Join(", ", v.problems.OrderByDescending(kv => kv.Value).Select(kv =>
                              $"{kv.Key} ×{kv.Value} (z. B. {string.Join(" ", v.where[kv.Key].Take(4).Select(pt => $"{pt.X + crop.X},{pt.Y + crop.Y}"))})"))));
                int floorTiles = 0;
                for (int i = 0; i < data.Tiles.Length; i++)
                {
                    floorTiles += data.Tiles[i] == 0x0064 ? 1 : 0;
                }
                if (floorTiles > 0)
                {
                    lines.Add($"  Meeresgrund 0064 (Dragon-Platzhalter): {floorTiles}");
                    problems += floorTiles;
                }
                return lines;
            }
            var sandIds = new HashSet<ushort>();
            foreach (DragonPaletteEntry e in rules.Palette.Where(e => e.Defined && e.Group == 0x05))
            {
                foreach (ushort id in e.GetTileIds())
                {
                    sandIds.Add(id);
                }
            }
            int ring = 0, zBad = 0, staticMissing = 0, hidden = 0, notSand = 0, floor = 0;
            var notSandIds = new Dictionary<ushort, int>();
            for (int y = 0; y < data.Height; y++)
            {
                for (int x = 0; x < data.Width; x++)
                {
                    ushort land = data.LandId(x, y);
                    int z = data.LandZ(x, y);
                    if (land == 0x0064)
                    {
                        floor++;
                    }
                    if (plan == null || !plan.TryGetValue((x + crop.X, y + crop.Y), out var p))
                    {
                        continue;
                    }
                    ring++;
                    if (z != p.z)
                    {
                        zBad++;
                    }
                    var st = data.StaticsAt(x, y).ToList();
                    if (p.id != 0 && !st.Any(s => s.Id == p.id))
                    {
                        staticMissing++;
                    }
                    if (st.Any(s => s.Id >= 0x1797 && s.Id <= 0x17B2 && s.Z < z))
                    {
                        hidden++;
                    }
                    WfTerrain t = w.Terrain[(y + crop.Y) * w.Width + x + crop.X];
                    if ((t == WfTerrain.Beach || t == WfTerrain.Desert) && sandIds.Count > 0 && !sandIds.Contains(land))
                    {
                        notSand++;
                        notSandIds.TryGetValue(land, out int c);
                        notSandIds[land] = c + 1;
                    }
                }
            }
            problems = zBad + staticMissing + hidden + notSand + floor;
            lines.Add($"  Küsten-Tiles {ring}: Höhe falsch {zBad}, Wasser-Static fehlt {staticMissing}, Static unter dem Land {hidden}, " +
                      $"Sand-Küste mit anderer Kachel {notSand}{(notSandIds.Count > 0 ? " (" + string.Join(" ", notSandIds.OrderByDescending(kv => kv.Value).Take(6).Select(kv => $"{kv.Key:x4}×{kv.Value}")) + ")" : string.Empty)}, " +
                      $"Meeresgrund 0064 {floor}");
            return lines;
        }

        /// <summary>Whole-world checks: single tiles, ponds, steps, neighbours without a Dragon transition.</summary>
        public static List<string> CheckWorld(WfWorld w, IndexedMap map, DragonRuleSet rules)
        {
            var lines = new List<string>();
            int W = w.Width, H = w.Height;
            int singles = 0, steps = 0;
            for (int y = 1; y < H - 1; y++)
            {
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    WfTerrain t = w.Terrain[i];
                    if (w.Terrain[i - 1] != t && w.Terrain[i + 1] != t && w.Terrain[i - W] != t && w.Terrain[i + W] != t)
                    {
                        singles++;
                    }
                    bool coast = w.CoastRing != null && (w.CoastRing.Contains(i) || w.CoastRing.Contains(i + 1) || w.CoastRing.Contains(i + W));
                    if (!coast && w.IsLand(i) && w.IsLand(i + 1) && Math.Abs(w.Alt[i] - w.Alt[i + 1]) > 12)
                    {
                        steps++;
                    }
                }
            }
            var pairs = rules.MapTransitionPairs();
            var miss = new Dictionary<string, int>();
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W - 1; x++)
                {
                    int a = rules.Palette[map.Pixels[y * W + x]].Group, b = rules.Palette[map.Pixels[y * W + x + 1]].Group;
                    if (a != b && a >= 0 && b >= 0 && !pairs.Contains(DragonRuleSet.PairKey(a, b)) && !pairs.Contains(DragonRuleSet.PairKey(b, a)))
                    {
                        string k = rules.GroupName(a) + " / " + rules.GroupName(b);
                        miss.TryGetValue(k, out int c);
                        miss[k] = c + 1;
                    }
                }
            }
            lines.Add($"Einzel-Kacheln: {singles:N0}, Stufen > 12 außerhalb der Küste: {steps:N0}");
            lines.Add("Nachbarn ohne Dragon-Übergang: " + (miss.Count == 0 ? "keine" : string.Join(", ", miss.OrderByDescending(kv => kv.Value).Take(10).Select(kv => $"{kv.Key} ×{kv.Value}"))));
            return lines;
        }

        /// <summary>Renders a built cut-out like the CGI view (client art) – call on the UI thread.</summary>
        public static Bitmap RenderCgi(MapData data, double cx, double cy, int width, int height, int zoomSteps)
        {
            using (var view = new IsoMapView { Width = width, Height = height })
            {
                view.SetMap(data);
                for (int k = 0; k < Math.Abs(zoomSteps); k++)
                {
                    view.ZoomStep(Math.Sign(zoomSteps));
                }
                view.CenterOn(cx, cy);
                var bmp = new Bitmap(width, height);
                view.DrawToBitmap(bmp, new Rectangle(0, 0, width, height));
                return bmp;
            }
        }

        /// <summary>Coast pictures of the gallery ("Sundered Sea") to compare – level 9 tiles, 3×3 stitched. Failures are skipped.</summary>
        public static async Task<List<string>> FetchGallery(string folder, CancellationToken cancel, List<string> errors = null)
        {
            var files = new List<string>();
            // spots on the overview (level 3 pixels) with beach + shallow water
            var spots = new (string name, int px, int py)[]
            {
                ("galerie_kueste_west", 178, 470), ("galerie_kueste_nordost", 775, 335), ("galerie_hafen", 300, 660), ("galerie_insel", 440, 168)
            };
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    // the gallery (Cloudflare) refuses requests without a browser-like user agent (403)
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) WorldForge-Selbsttest");
                    foreach (var (name, px, py) in spots)
                    {
                        int cx = px * 64 / 256, cy = py * 64 / 256;
                        using (var bmp = new Bitmap(768, 768))
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.Black);
                            int ok = 0;
                            for (int dy = 0; dy < 3; dy++)
                            {
                                for (int dx = 0; dx < 3; dx++)
                                {
                                    try
                                    {
                                        byte[] data = await http.GetByteArrayAsync($"https://gallery.centredwizard.workers.dev/tiles/9/{cx - 1 + dx}_{cy - 1 + dy}.jpg", cancel);
                                        using (var ms = new MemoryStream(data))
                                        using (Image img = Image.FromStream(ms))
                                        {
                                            g.DrawImage(img, dx * 256, dy * 256, 256, 256);
                                            ok++;
                                        }
                                    }
                                    catch (Exception ex) when (!cancel.IsCancellationRequested)
                                    {
                                        if (errors != null && errors.Count < 3)
                                        {
                                            errors.Add(ex.Message);
                                        }
                                    }
                                }
                            }
                            if (ok > 0)
                            {
                                string f = Path.Combine(folder, name + ".png");
                                bmp.Save(f, ImageFormat.Png);
                                files.Add(f);
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (!cancel.IsCancellationRequested)
            {
                errors?.Add(ex.Message);
            }
            return files;
        }

        public static string Pack(string folder)
        {
            string zip = folder.TrimEnd('\\', '/') + ".zip";
            if (File.Exists(zip))
            {
                File.Delete(zip);
            }
            ZipFile.CreateFromDirectory(folder, zip);
            return zip;
        }
    }
}
