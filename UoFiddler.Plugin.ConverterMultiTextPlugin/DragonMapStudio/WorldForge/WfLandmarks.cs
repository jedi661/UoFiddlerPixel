// /***************************************************************************
//  *
//  * WorldForge – terrain builds for the CGI view:
//  *   · Bergpfad: a path from a low to a high point with switchbacks ("Serpentinen") so it is never steeper than the chosen slope;
//  *     even slope along the curve, cut into the hill, railings where the ground beside drops away.
//  *   · Hängebrücke: a bridge from rim to rim of a gorge that sags in the middle, no pillars, posts at both ends.
//  *   · Geländer: railings along every drop in the marked area (upper edge of a step of at least 'Höhe').
//  *   · Wasserfall: at every step of a river in the marked area (water above, at least 'Fallhöhe' lower below) a column of
//  *     waterfall statics, foam at the foot and a small pool.
//  *   · Zeltlager: tents (Sammelkasten pieces) round a camp fire, crates and barrels, a palisade with a gate → a piece for 'Multi setzen'.
//  * Item ids can be given (hex); empty = found in the tiledata by name (waterfall, foam, campfire, crate, barrel, palisade, railing).
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfPathOptions
    {
        [Category("Bergpfad"), DisplayName("Breite (Tiles)")]
        public int Width { get; set; } = 2;

        [Category("Bergpfad"), DisplayName("Steigung (Z je Tile)"), Description("Wie steil der Pfad höchstens ist. 1 = bequem, 2 = steil, 3 = sehr steil.")]
        public double MaxSlope { get; set; } = 1.2;

        [Category("Bergpfad"), DisplayName("Kehren-Breite (Tiles)"), Description("Wie weit eine Serpentine zur Seite ausholt.")]
        public int Swing { get; set; } = 14;

        [Category("Bergpfad"), DisplayName("Weg-Tiles (hex)"), Description("Leer = Land-Tiles aus dem Reiter Land.")]
        public string Tiles { get; set; } = string.Empty;

        [Category("Bergpfad"), DisplayName("Bankett (Tiles)")]
        public int Shoulder { get; set; } = 2;

        [Category("Geländer"), DisplayName("Geländer an Abhängen")]
        public bool Rails { get; set; } = true;

        [Category("Geländer"), DisplayName("Abhang ab Höhe"), Description("So viel tiefer muss der Boden neben dem Pfad sein.")]
        public int RailDrop { get; set; } = 8;

        [Category("Geländer"), DisplayName("Geländer West–Ost (hex)"), Description("Leer = aus der TileData (railing).")]
        public string RailX { get; set; } = string.Empty;

        [Category("Geländer"), DisplayName("Geländer Nord–Süd (hex)")]
        public string RailY { get; set; } = string.Empty;
    }

    public sealed class WfRopeBridgeOptions
    {
        [Category("Hängebrücke"), DisplayName("Breite (Tiles)")]
        public int Width { get; set; } = 2;

        [Category("Hängebrücke"), DisplayName("Durchhang (Z)"), Description("So viel tiefer liegt die Mitte als die Enden.")]
        public int Sag { get; set; } = 4;

        [Category("Hängebrücke"), DisplayName("Geländer / Seile")]
        public bool Railings { get; set; } = true;

        [Category("Hängebrücke"), DisplayName("Pfosten an den Enden (hex)"), Description("Leer = aus der TileData (post).")]
        public string Post { get; set; } = string.Empty;

        [Category("Hängebrücke"), DisplayName("Pfosten-Höhe (Stück)")]
        public int PostStack { get; set; } = 2;
    }

    public sealed class WfWaterfallOptions
    {
        [Category("Wasserfall"), DisplayName("Fallhöhe ab (Z)"), Description("So viel tiefer muss das Wasser unter der Stufe sein.")]
        public int MinDrop { get; set; } = 5;

        [Category("Wasserfall"), DisplayName("Fall nach Süden (hex)"), Description("Wasserfall-Statics, die nach Süden fallen (Fläche West–Ost). Leer = TileData 'waterfall'.")]
        public string FallSouth { get; set; } = string.Empty;

        [Category("Wasserfall"), DisplayName("Fall nach Osten (hex)"), Description("Wasserfall-Statics, die nach Osten fallen (Fläche Nord–Süd).")]
        public string FallEast { get; set; } = string.Empty;

        [Category("Wasserfall"), DisplayName("Stück-Höhe (Z)"), Description("Abstand der gestapelten Stücke; 0 = Höhe aus der TileData.")]
        public int PieceHeight { get; set; }

        [Category("Fuß"), DisplayName("Gischt (hex)"), Description("Leer = TileData 'foam' / 'splash'. 0 = keine.")]
        public string Foam { get; set; } = string.Empty;

        [Category("Fuß"), DisplayName("Becken"), Description("Die Felder vor dem Fuß werden Wasser (Land-Tile 'Becken-Tile').")]
        public bool Pool { get; set; } = true;

        [Category("Fuß"), DisplayName("Becken-Tile (hex)")]
        public string PoolTile { get; set; } = "0xA8";
    }

    public sealed class WfCampOptions
    {
        [Category("Zeltlager"), DisplayName("Zelte")]
        public int Tents { get; set; } = 5;

        [Category("Zeltlager"), DisplayName("Radius (Tiles)")]
        public int Radius { get; set; } = 10;

        [Category("Zeltlager"), DisplayName("Zelt (Sammelkasten)"), Description("Name eines Bauteils; leer = alle Bauteile der Kategorie 'Zelte' abwechselnd.")]
        public string TentPiece { get; set; } = string.Empty;

        [Category("Zeltlager"), DisplayName("Lagerfeuer (hex)"), Description("Leer = TileData 'campfire'. 0 = keins.")]
        public string Campfire { get; set; } = string.Empty;

        [Category("Zeltlager"), DisplayName("Kisten / Fässer (hex)"), Description("Leer = TileData 'crate', 'barrel'.")]
        public string Deco { get; set; } = string.Empty;

        [Category("Zeltlager"), DisplayName("Anzahl Kisten / Fässer")]
        public int DecoCount { get; set; } = 8;

        [Category("Palisade"), DisplayName("Palisade")]
        public bool Palisade { get; set; } = true;

        [Category("Palisade"), DisplayName("Palisade West–Ost (hex)"), Description("Leer = TileData 'palisade'.")]
        public string PalisadeX { get; set; } = string.Empty;

        [Category("Palisade"), DisplayName("Palisade Nord–Süd (hex)")]
        public string PalisadeY { get; set; } = string.Empty;

        [Category("Palisade"), DisplayName("Tor-Breite")]
        public int Gate { get; set; } = 3;

        [Category("Zeltlager"), DisplayName("Zufall (Seed)")]
        public int Seed { get; set; } = 1;
    }

    public static class WfLandmarks
    {
        private static readonly Dictionary<string, List<ushort>> _byName = new Dictionary<string, List<ushort>>();

        /// <summary>Items whose tiledata name contains one of the words (cached).</summary>
        public static List<ushort> ItemsNamed(params string[] words)
        {
            string key = string.Join("|", words);
            lock (_byName)
            {
                if (_byName.TryGetValue(key, out List<ushort> c))
                {
                    return c;
                }
            }
            var list = new List<ushort>();
            int max = Math.Min(UoArtCache.MaxItemId, 0xFFFF);
            for (int id = 2; id <= max; id++)
            {
                string n = UoArtCache.ItemName(id);
                if (!string.IsNullOrEmpty(n) && words.Any(w => n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    list.Add((ushort)id);
                }
            }
            lock (_byName)
            {
                _byName[key] = list;
            }
            return list;
        }

        private static ushort[] Ids(string text, Func<ushort[]> auto)
        {
            if (text != null && text.Trim() == "0")
            {
                return Array.Empty<ushort>();
            }
            ushort[] l = HexList.Parse(text);
            return l.Length > 0 ? l : auto();
        }

        /// <summary>Pieces with a direction: west – east (dir > 0) or north – south (dir &lt; 0).</summary>
        private static ushort[] Oriented(IEnumerable<ushort> ids, int dir) => ids.Where(i => Math.Sign(BridgeKit.Orientation(i)) == dir).Take(4).ToArray();

        // ------------------------------------------------------------------ mountain path

        /// <summary>The control points of a path from a to b with switchbacks (low end first).</summary>
        public static List<Point> Switchbacks(MapData map, Point a, Point b, WfPathOptions o, out string info)
        {
            if (map.LandZ(a.X, a.Y) > map.LandZ(b.X, b.Y))
            {
                (a, b) = (b, a);
            }
            double h = map.LandZ(b.X, b.Y) - map.LandZ(a.X, a.Y);
            double d = Math.Max(1, Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2)));
            double need = h / Math.Max(0.2, o.MaxSlope);
            var pts = new List<Point> { a };
            if (need <= d * 1.05)
            {
                pts.Add(b);
                info = $"gerade, {d:0} Tiles, Höhe {h:0} (Steigung {h / d:0.0})";
                return pts;
            }
            double lateral = Math.Sqrt(need * need - d * d);
            int legs = Math.Max(2, (int)Math.Ceiling(lateral / Math.Max(3, o.Swing)));
            double swing = Math.Min(o.Swing, lateral / legs);
            double ux = (b.X - a.X) / d, uy = (b.Y - a.Y) / d, vx = -uy, vy = ux;
            for (int i = 1; i < legs; i++)
            {
                double f = d * i / legs, side = (i % 2 == 1 ? 1 : -1) * swing / 2;
                int x = (int)Math.Round(a.X + ux * f + vx * side), y = (int)Math.Round(a.Y + uy * f + vy * side);
                pts.Add(new Point(Math.Clamp(x, 0, map.Width - 1), Math.Clamp(y, 0, map.Height - 1)));
            }
            pts.Add(b);
            info = $"{legs} Kehren, Luftlinie {d:0} Tiles, Höhe {h:0}, Weglänge etwa {need:0} Tiles";
            return pts;
        }

        /// <summary>Builds the mountain path (inside BeginLand / EndLand of the caller). Returns the report.</summary>
        public static string MountainPath(MapData map, Point a, Point b, WfPathOptions o, ushort[] landTiles, Random rnd)
        {
            List<Point> pts = Switchbacks(map, a, b, o, out string info);
            ushort[] tiles = HexList.Parse(o.Tiles);
            if (tiles.Length == 0)
            {
                tiles = landTiles;
            }
            var settings = new RoadSettings { Width = Math.Max(1, o.Width), FollowTerrain = false, Smoothing = 2, Shoulder = Math.Max(0, o.Shoulder), Transitions = false };
            Rectangle box = CgiBrushes.Road(map, pts, settings, tiles, rnd);
            int rails = 0;
            if (o.Rails)
            {
                rails = RailsAlong(map, Dense(pts), o.Width, o.RailDrop, o.RailX, o.RailY);
            }
            return $"Bergpfad: {info}, {rails} Geländer-Stück(e)" + (box.IsEmpty ? " – nichts gebaut" : string.Empty);
        }

        /// <summary>All cells on the straight lines between the points.</summary>
        private static List<Point> Dense(List<Point> pts)
        {
            var r = new List<Point>();
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Point p = pts[i], q = pts[i + 1];
                int n = Math.Max(Math.Abs(q.X - p.X), Math.Abs(q.Y - p.Y));
                for (int k = 0; k <= n; k++)
                {
                    var c = new Point(p.X + (int)Math.Round((q.X - p.X) * (double)k / Math.Max(1, n)), p.Y + (int)Math.Round((q.Y - p.Y) * (double)k / Math.Max(1, n)));
                    if (r.Count == 0 || r[r.Count - 1] != c)
                    {
                        r.Add(c);
                    }
                }
            }
            return r;
        }

        /// <summary>Railings on the edge cells of a path where the ground beside drops at least 'drop'.</summary>
        private static int RailsAlong(MapData map, List<Point> path, int width, int drop, string railX, string railY)
        {
            List<ushort> rails = BridgeKit.Find(BridgeKit.Role.Rail, 80).Select(i => (ushort)i).ToList();
            ushort[] rx = Ids(railX, () => Oriented(rails, 1)), ry = Ids(railY, () => Oriented(rails, -1));
            if (rx.Length == 0 && ry.Length == 0)
            {
                return 0;
            }
            var add = new List<StaticChange>();
            var done = new HashSet<Point>();
            int off = width / 2;
            for (int i = 1; i + 1 < path.Count; i++)
            {
                int dx = Math.Sign(path[i + 1].X - path[i - 1].X), dy = Math.Sign(path[i + 1].Y - path[i - 1].Y);
                bool alongX = Math.Abs(path[i + 1].X - path[i - 1].X) >= Math.Abs(path[i + 1].Y - path[i - 1].Y);
                foreach (int side in new[] { 1, -1 })
                {
                    // edge cell of the path and the cell beyond it
                    int ex = path[i].X + (alongX ? 0 : side * off), ey = path[i].Y + (alongX ? side * off : 0);
                    int bx = ex + (alongX ? 0 : side), by = ey + (alongX ? side : 0);
                    if (!map.InBounds(ex, ey) || !map.InBounds(bx, by) || !done.Add(new Point(ex, ey)))
                    {
                        continue;
                    }
                    int z = map.LandZ(ex, ey);
                    if (z - map.LandZ(bx, by) < drop)
                    {
                        continue;
                    }
                    ushort[] set = alongX ? (rx.Length > 0 ? rx : ry) : (ry.Length > 0 ? ry : rx);
                    add.Add(MapData.Add(new StaticItem { Id = set[(ex + ey) % set.Length], X = ex, Y = ey, Z = z }));
                }
            }
            map.ApplyStatics(add);
            return add.Count;
        }

        /// <summary>Railings along every drop in the area (both directions).</summary>
        public static string RailsInArea(MapData map, Rectangle area, int drop, string railX, string railY)
        {
            List<ushort> rails = BridgeKit.Find(BridgeKit.Role.Rail, 80).Select(i => (ushort)i).ToList();
            ushort[] rx = Ids(railX, () => Oriented(rails, 1)), ry = Ids(railY, () => Oriented(rails, -1));
            if (rx.Length == 0 && ry.Length == 0)
            {
                return "Geländer: keine Geländer-Teile gefunden – IDs eintragen.";
            }
            var add = new List<StaticChange>();
            for (int y = Math.Max(0, area.Top); y < Math.Min(map.Height, area.Bottom); y++)
            {
                for (int x = Math.Max(0, area.Left); x < Math.Min(map.Width, area.Right); x++)
                {
                    if (WfRoadBuilder.IsWater(map, x, y))
                    {
                        continue;
                    }
                    int z = map.LandZ(x, y);
                    // drop to the south or north: a west – east railing; to the east or west: north – south
                    bool ns = (map.InBounds(x, y + 1) && z - map.LandZ(x, y + 1) >= drop) || (map.InBounds(x, y - 1) && z - map.LandZ(x, y - 1) >= drop);
                    bool ew = (map.InBounds(x + 1, y) && z - map.LandZ(x + 1, y) >= drop) || (map.InBounds(x - 1, y) && z - map.LandZ(x - 1, y) >= drop);
                    if (!ns && !ew)
                    {
                        continue;
                    }
                    ushort[] set = ns ? (rx.Length > 0 ? rx : ry) : (ry.Length > 0 ? ry : rx);
                    add.Add(MapData.Add(new StaticItem { Id = set[(x + y) % set.Length], X = x, Y = y, Z = z }));
                }
            }
            map.ApplyStatics(add);
            return $"Geländer: {add.Count} Stück(e) an Abhängen ab {drop} Z.";
        }

        // ------------------------------------------------------------------ rope bridge

        public static string RopeBridge(MapData map, Point a, Point b, BridgeTemplate plan, WfRopeBridgeOptions o, Random rnd)
        {
            if (plan == null || (plan.PartsX.Count == 0 && plan.PartsY.Count == 0))
            {
                return "Hängebrücke: kein Brücken-Plan (Brücken-Designer oder TileData).";
            }
            string pillar = plan.Pillar;
            plan.Pillar = string.Empty;
            List<StaticChange> changes;
            try
            {
                var s = new BridgeSettings { Width = Math.Max(1, o.Width), Arch = -Math.Abs(o.Sag), Railings = o.Railings, Stairs = false, ArchStairs = false, PillarEvery = 1000 };
                changes = BridgeKit.Build(map, a, b, plan, s, rnd);
            }
            finally
            {
                plan.Pillar = pillar;
            }
            // posts at both ends (beside the deck)
            ushort[] post = Ids(o.Post, () => BridgeKit.Find(BridgeKit.Role.Post, 20).Where(i => BridgeKit.Orientation(i) == 0).Select(i => (ushort)i).Take(1).ToArray());
            int posts = 0;
            if (post.Length > 0)
            {
                bool alongX = Math.Abs(b.X - a.X) >= Math.Abs(b.Y - a.Y);
                Point end = alongX ? new Point(b.X, a.Y) : new Point(a.X, b.Y);
                int h = Math.Max(5, UoArtCache.ItemHeight(post[0]));
                foreach (Point p in new[] { a, end })
                {
                    foreach (int side in new[] { -1, Math.Max(1, o.Width) })
                    {
                        int x = p.X + (alongX ? 0 : side), y = p.Y + (alongX ? side : 0);
                        if (!map.InBounds(x, y))
                        {
                            continue;
                        }
                        int z = map.LandZ(x, y);
                        for (int k = 0; k < Math.Max(1, o.PostStack); k++)
                        {
                            changes.Add(MapData.Add(new StaticItem { Id = post[0], X = x, Y = y, Z = Math.Clamp(z + k * h, -128, 127) }));
                            posts++;
                        }
                    }
                }
            }
            map.ApplyStatics(changes);
            return $"Hängebrücke: {changes.Count - posts} Teile, {posts} Pfosten, Durchhang {o.Sag}.";
        }

        // ------------------------------------------------------------------ waterfall

        public static string Waterfalls(MapData map, Rectangle area, WfWaterfallOptions o)
        {
            List<ushort> falls = ItemsNamed("waterfall");
            ushort[] south = Ids(o.FallSouth, () => Oriented(falls, 1).Length > 0 ? Oriented(falls, 1) : falls.Take(2).ToArray());
            ushort[] east = Ids(o.FallEast, () => Oriented(falls, -1).Length > 0 ? Oriented(falls, -1) : falls.Take(2).ToArray());
            if (south.Length == 0 && east.Length == 0)
            {
                return "Wasserfall: keine Wasserfall-Statics gefunden – IDs eintragen (Fall nach Süden / Osten).";
            }
            ushort[] foam = Ids(o.Foam, () => ItemsNamed("foam", "splash").Take(3).ToArray());
            ushort[] pool = HexList.Parse(o.PoolTile);
            var add = new List<StaticChange>();
            int columns = 0;
            for (int y = Math.Max(1, area.Top); y < Math.Min(map.Height - 1, area.Bottom); y++)
            {
                for (int x = Math.Max(1, area.Left); x < Math.Min(map.Width - 1, area.Right); x++)
                {
                    if (!WfRoadBuilder.IsWater(map, x, y))
                    {
                        continue;
                    }
                    int low = WaterLevel(map, x, y);
                    // water above in the north (falls to the south) or in the west (falls to the east)
                    foreach ((int ux, int uy, ushort[] set, int fx, int fy) in new[] { (x, y - 1, south, 0, 1), (x - 1, y, east, 1, 0) })
                    {
                        if (set.Length == 0 || !WfRoadBuilder.IsWater(map, ux, uy))
                        {
                            continue;
                        }
                        int high = WaterLevel(map, ux, uy);
                        if (high - low < o.MinDrop)
                        {
                            continue;
                        }
                        int step = o.PieceHeight > 0 ? o.PieceHeight : Math.Max(4, UoArtCache.ItemHeight(set[0]));
                        for (int z = low, k = 0; z < high && k < 40; z += step, k++)
                        {
                            add.Add(MapData.Add(new StaticItem { Id = set[k % set.Length], X = x, Y = y, Z = z }));
                        }
                        columns++;
                        int px = x + fx, py = y + fy;
                        if (foam.Length > 0 && map.InBounds(px, py))
                        {
                            add.Add(MapData.Add(new StaticItem { Id = foam[(x + y) % foam.Length], X = px, Y = py, Z = low }));
                        }
                        if (o.Pool && pool.Length > 0)
                        {
                            for (int k = 1; k <= 2; k++)
                            {
                                foreach (int side in new[] { -1, 0, 1 })
                                {
                                    int cx = x + fx * k + (fx == 0 ? side : 0), cy = y + fy * k + (fy == 0 ? side : 0);
                                    if (map.InBounds(cx, cy) && !WfRoadBuilder.IsWater(map, cx, cy) && Math.Abs(map.LandZ(cx, cy) - low) <= 6)
                                    {
                                        map.SetLand(cx, cy, pool[0], Math.Min(map.LandZ(cx, cy), low));
                                    }
                                }
                            }
                        }
                    }
                }
            }
            map.ApplyStatics(add);
            return columns == 0
                ? $"Wasserfall: keine Stufe im Bereich (Wasser oben, mindestens {o.MinDrop} Z tiefer darunter, nach Süden oder Osten)."
                : $"Wasserfall: {columns} Spalte(n), {add.Count} Statics.";
        }

        /// <summary>Height of the water surface of a cell: the highest wet static, else the land.</summary>
        private static int WaterLevel(MapData map, int x, int y)
        {
            int z = map.LandZ(x, y);
            var wet = map.StaticsAt(x, y).Where(s => UoArtCache.ItemIsWet(s.Id)).ToList();
            return wet.Count > 0 ? Math.Max(z, wet.Max(s => s.Z)) : z;
        }

        // ------------------------------------------------------------------ tent camp

        /// <summary>The camp as parts (middle = 0, 0) and an anchor 'Tor' at the gate.</summary>
        public static (List<MultiPart> parts, List<WfAnchor> anchors, string report) Camp(WfCampOptions o)
        {
            var rnd = new Random(o.Seed);
            var parts = new List<MultiPart>();
            var anchors = new List<WfAnchor>();
            var notes = new List<string>();
            List<WfPiece> tents = string.IsNullOrWhiteSpace(o.TentPiece)
                ? WfLibrary.Pieces().Where(p => string.Equals(p.Category, "Zelte", StringComparison.OrdinalIgnoreCase)).ToList()
                : WfLibrary.Pieces().Where(p => string.Equals(p.Name, o.TentPiece.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            var tentParts = tents.Select(t => WfLibrary.Load(t, out _)).Where(l => l.Count > 0).ToList();
            var used = new HashSet<(int, int)>();
            int r = Math.Max(4, o.Radius);
            if (tentParts.Count == 0)
            {
                notes.Add("keine Zelte im Sammelkasten (Kategorie 'Zelte')");
            }
            else
            {
                for (int i = 0; i < Math.Max(1, o.Tents); i++)
                {
                    double ang = 2 * Math.PI * i / Math.Max(1, o.Tents) - Math.PI / 2 + 0.3;
                    int cx = (int)Math.Round(Math.Cos(ang) * r), cy = (int)Math.Round(Math.Sin(ang) * r);
                    List<MultiPart> tp = tentParts[i % tentParts.Count];
                    foreach (MultiPart q in tp)
                    {
                        parts.Add(new MultiPart { Id = q.Id, Dx = cx + q.Dx, Dy = cy + q.Dy, Dz = q.Dz, Hue = q.Hue, Visible = true });
                        used.Add((cx + q.Dx, cy + q.Dy));
                    }
                }
                notes.Add($"{o.Tents} Zelt(e) aus {string.Join(", ", tents.Select(t => t.Name))}");
            }
            ushort[] fire = Ids(o.Campfire, () => ItemsNamed("campfire", "camp fire").Take(1).ToArray());
            if (fire.Length > 0)
            {
                parts.Add(new MultiPart { Id = fire[0], Dx = 0, Dy = 0, Dz = 0, Visible = true });
                used.Add((0, 0));
            }
            ushort[] deco = Ids(o.Deco, () => ItemsNamed("crate", "barrel").Take(6).ToArray());
            int placed = 0;
            for (int k = 0; k < o.DecoCount * 20 && placed < o.DecoCount && deco.Length > 0; k++)
            {
                int x = rnd.Next(-r + 1, r), y = rnd.Next(-r + 1, r);
                if (Math.Abs(x) + Math.Abs(y) < 3 || used.Contains((x, y)) || x * x + y * y > (r + 2) * (r + 2))
                {
                    continue;
                }
                used.Add((x, y));
                parts.Add(new MultiPart { Id = deco[rnd.Next(deco.Length)], Dx = x, Dy = y, Dz = 0, Visible = true });
                placed++;
            }
            if (o.Palisade)
            {
                List<ushort> pal = ItemsNamed("palisade");
                ushort[] px = Ids(o.PalisadeX, () => Oriented(pal, 1)), py = Ids(o.PalisadeY, () => Oriented(pal, -1));
                if (px.Length == 0 && py.Length == 0)
                {
                    notes.Add("Palisade: keine Teile gefunden – IDs eintragen");
                }
                else
                {
                    int e = r + 6, gate = Math.Max(1, o.Gate);
                    for (int i = -e; i <= e; i++)
                    {
                        bool inGate = Math.Abs(i) <= gate / 2;
                        // north and south (west – east pieces), gate in the south
                        parts.Add(new MultiPart { Id = (px.Length > 0 ? px : py)[Math.Abs(i) % (px.Length > 0 ? px.Length : py.Length)], Dx = i, Dy = -e, Visible = true });
                        if (!inGate)
                        {
                            parts.Add(new MultiPart { Id = (px.Length > 0 ? px : py)[Math.Abs(i) % (px.Length > 0 ? px.Length : py.Length)], Dx = i, Dy = e, Visible = true });
                        }
                        // west and east (north – south pieces)
                        if (i > -e && i < e)
                        {
                            ushort[] set = py.Length > 0 ? py : px;
                            parts.Add(new MultiPart { Id = set[Math.Abs(i) % set.Length], Dx = -e, Dy = i, Visible = true });
                            parts.Add(new MultiPart { Id = set[Math.Abs(i) % set.Length], Dx = e, Dy = i, Visible = true });
                        }
                    }
                    anchors.Add(new WfAnchor { Kind = "Tor", X = 0, Y = e, Z = 0, Dir = "S" });
                    notes.Add($"Palisade {2 * e + 1}×{2 * e + 1}, Tor {gate} breit im Süden");
                }
            }
            return (parts, anchors, string.Join(" · ", notes));
        }
    }
}
