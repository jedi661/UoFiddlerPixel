// /***************************************************************************
//  *
//  * WorldForge – road network of a CGI map: nodes (towns, crossings, gates …) and roads between them, each road with a style
//  * (Erdweg, Pflaster, Holzsteg or own: land tiles, width, edge tiles, lamps). "Bauen" searches a path over the terrain for
//  * every road (gentle slopes, around steep places and buildings, rivers are crossed by bridges), lays the road along it
//  * (CgiBrushes.Road: smooth curve, smoothed height, shoulder), puts lamps beside it and builds a bridge over every water
//  * crossing (BridgeKit with the bridge plan of the CGI view, or a Sammelkasten bridge with two anchors 'Ufer').
//  * Stored next to the map: map<N>.wegenetz.json (map in memory: WorldForge\wegenetz-<W>x<H>.json).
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
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public enum WfRoadKind
    {
        [Description("Land-Tiles (Erdweg, Pflaster)")]
        Land,

        [Description("Holzsteg (Bretter als Statics)")]
        Boardwalk
    }

    /// <summary>How a road looks.</summary>
    public sealed class WfRoadStyle
    {
        [Category("Stil"), DisplayName("Name")]
        public string Name { get; set; } = "Erdweg";

        [Category("Stil"), DisplayName("Art")]
        public WfRoadKind Kind { get; set; } = WfRoadKind.Land;

        [Category("Stil"), DisplayName("Weg-Tiles (hex)"), Description("Land-Tiles des Wegs (Art Land) bzw. Bretter-Statics (Holzsteg). Leer = automatisch aus der TileData nach dem Namen ('Suchname').")]
        public string Tiles { get; set; } = string.Empty;

        [Category("Stil"), DisplayName("Suchname"), Description("Name in der TileData, wenn 'Weg-Tiles' leer ist (z. B. dirt, cobblestones).")]
        public string SearchName { get; set; } = "dirt";

        [Category("Stil"), DisplayName("Breite (Tiles)")]
        public int Width { get; set; } = 3;

        [Category("Rand"), DisplayName("Rand-Tiles (hex)"), Description("Land-Tiles für einen Streifen neben dem Weg (leer = kein Rand).")]
        public string EdgeTiles { get; set; } = string.Empty;

        [Category("Laternen"), DisplayName("Laterne (hex)"), Description("Static der Laterne. Leer = automatisch (TileData: lamp post). 0 = keine.")]
        public string Lamp { get; set; } = "0";

        [Category("Laternen"), DisplayName("Abstand (Tiles)")]
        public int LampEvery { get; set; } = 12;

        [Category("Höhe"), DisplayName("Glättung (Tiles)")]
        public int Smoothing { get; set; } = 6;

        [Category("Höhe"), DisplayName("Bankett (Tiles)")]
        public int Shoulder { get; set; } = 1;

        [Category("Brücken"), DisplayName("Brücke aus dem Sammelkasten"), Description("Name eines Sammelkasten-Bauteils mit zwei Andockpunkten 'Ufer' (Länge passt nicht = Brücken-Baukasten). Leer = Brücken-Baukasten der CGI-Ansicht.")]
        public string BridgePiece { get; set; } = string.Empty;

        public override string ToString() => Name;

        public WfRoadStyle Clone() => (WfRoadStyle)MemberwiseClone();

        public static List<WfRoadStyle> BuiltIn() => new List<WfRoadStyle>
        {
            new WfRoadStyle { Name = "Erdweg", SearchName = "dirt", Width = 3, Lamp = "0" },
            new WfRoadStyle { Name = "Pflaster", SearchName = "cobblestones", Width = 4, Lamp = string.Empty, LampEvery = 10 },
            new WfRoadStyle { Name = "Pfad (schmal)", SearchName = "dirt", Width = 1, Shoulder = 0, Lamp = "0" },
            new WfRoadStyle { Name = "Holzsteg", Kind = WfRoadKind.Boardwalk, SearchName = string.Empty, Width = 2, Lamp = "0", Shoulder = 0 }
        };
    }

    public sealed class WfRoadNode
    {
        public int Id { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public sealed class WfRoadEdge
    {
        public int A { get; set; }
        public int B { get; set; }
        public string Style { get; set; } = "Erdweg";

        /// <summary>Built since the last change of its nodes / style.</summary>
        public bool Built { get; set; }
    }

    public sealed class WfRoadNet
    {
        public List<WfRoadNode> Nodes { get; set; } = new List<WfRoadNode>();
        public List<WfRoadEdge> Edges { get; set; } = new List<WfRoadEdge>();
        public List<WfRoadStyle> Styles { get; set; } = WfRoadStyle.BuiltIn();

        /// <summary>Undo count of the map right after the last build of the network (to take it back before building again).</summary>
        [JsonIgnore]
        public int BuiltAtUndo { get; set; } = -1;

        public WfRoadNode Node(int id) => Nodes.FirstOrDefault(n => n.Id == id);

        public WfRoadStyle StyleOf(WfRoadEdge e) => Styles.FirstOrDefault(s => s.Name == e.Style) ?? Styles.FirstOrDefault() ?? new WfRoadStyle();

        public WfRoadNode AddNode(int x, int y)
        {
            var n = new WfRoadNode { Id = Nodes.Count == 0 ? 1 : Nodes.Max(q => q.Id) + 1, X = x, Y = y };
            Nodes.Add(n);
            return n;
        }

        public void RemoveNode(WfRoadNode n)
        {
            Nodes.Remove(n);
            Edges.RemoveAll(e => e.A == n.Id || e.B == n.Id);
        }

        public WfRoadEdge Connect(WfRoadNode a, WfRoadNode b, string style)
        {
            if (a == null || b == null || a.Id == b.Id)
            {
                return null;
            }
            WfRoadEdge e = Edges.FirstOrDefault(q => (q.A == a.Id && q.B == b.Id) || (q.A == b.Id && q.B == a.Id));
            if (e == null)
            {
                e = new WfRoadEdge { A = a.Id, B = b.Id, Style = style };
                Edges.Add(e);
            }
            return e;
        }

        /// <summary>A node was moved: its roads must be built again.</summary>
        public void Touch(WfRoadNode n)
        {
            foreach (WfRoadEdge e in Edges.Where(e => e.A == n.Id || e.B == n.Id))
            {
                e.Built = false;
            }
        }

        // ------------------------------------------------------------------ file

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

        public static string FileFor(MapData map) => map.Folder != null
            ? Path.Combine(map.Folder, $"map{map.MapNumber}.wegenetz.json")
            : Path.Combine(WfProject.Folder, $"wegenetz-{map.Width}x{map.Height}.json");

        public static WfRoadNet Load(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    WfRoadNet n = JsonSerializer.Deserialize<WfRoadNet>(File.ReadAllText(file), Json);
                    if (n != null)
                    {
                        n.Styles ??= WfRoadStyle.BuiltIn();
                        foreach (WfRoadStyle s in WfRoadStyle.BuiltIn().Where(b => n.Styles.All(x => x.Name != b.Name)))
                        {
                            n.Styles.Add(s);
                        }
                        return n;
                    }
                }
            }
            catch (Exception)
            {
                // unreadable: a new network
            }
            return new WfRoadNet();
        }

        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
        }
    }

    /// <summary>Path search and building of the road network on a MapData.</summary>
    public static class WfRoadBuilder
    {
        public static bool IsWater(MapData map, int x, int y)
        {
            ushort id = map.LandId(x, y);
            if ((id >= 0xA8 && id <= 0xAB) || (id >= 0x136 && id <= 0x137) || UoArtCache.LandIsWet(id))
            {
                return true;
            }
            int z = map.LandZ(x, y);
            return map.StaticsAt(x, y).Any(s => s.Z >= z - 2 && UoArtCache.ItemIsWet(s.Id));
        }

        private static bool Blocked(MapData map, int x, int y)
        {
            int z = map.LandZ(x, y);
            return map.StaticsAt(x, y).Any(s => s.Z < z + 16 && s.Z + UoArtCache.ItemHeight(s.Id) > z + 2 && UoArtCache.ItemHas(s.Id, Ultima.TileFlag.Impassable) && !UoArtCache.ItemIsWet(s.Id));
        }

        /// <summary>
        /// Path from a to b over the terrain (8 directions): steps cost their length, height changes cost extra (steep = much),
        /// water costs more (it becomes a bridge), impassable statics are avoided. Empty = no path.
        /// </summary>
        public static List<Point> FindPath(MapData map, Point a, Point b, int margin = 64, int maxNodes = 600000)
        {
            var box = Rectangle.FromLTRB(Math.Max(0, Math.Min(a.X, b.X) - margin), Math.Max(0, Math.Min(a.Y, b.Y) - margin),
                Math.Min(map.Width, Math.Max(a.X, b.X) + margin + 1), Math.Min(map.Height, Math.Max(a.Y, b.Y) + margin + 1));
            int w = box.Width, h = box.Height;
            if (w <= 0 || h <= 0 || !box.Contains(a) || !box.Contains(b))
            {
                return new List<Point>();
            }
            var cost = new float[w * h];
            var from = new int[w * h];
            Array.Fill(cost, float.MaxValue);
            Array.Fill(from, -1);
            var water = new sbyte[w * h]; // 0 = unknown, 1 = water, 2 = land, 3 = blocked
            int Idx(int x, int y) => (y - box.Y) * w + x - box.X;
            sbyte Kind(int x, int y)
            {
                int i = Idx(x, y);
                if (water[i] == 0)
                {
                    water[i] = IsWater(map, x, y) ? (sbyte)1 : Blocked(map, x, y) ? (sbyte)3 : (sbyte)2;
                }
                return water[i];
            }
            var open = new PriorityQueue<int, float>();
            int start = Idx(a.X, a.Y), goal = Idx(b.X, b.Y);
            cost[start] = 0;
            open.Enqueue(start, 0);
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dy = { 0, 0, 1, -1, 1, -1, 1, -1 };
            int visited = 0;
            while (open.Count > 0 && visited++ < maxNodes)
            {
                int cur = open.Dequeue();
                if (cur == goal)
                {
                    break;
                }
                int cx = cur % w + box.X, cy = cur / w + box.Y;
                int cz = map.LandZ(cx, cy);
                bool curWater = Kind(cx, cy) == 1;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + dx[k], ny = cy + dy[k];
                    if (nx < box.Left || ny < box.Top || nx >= box.Right || ny >= box.Bottom)
                    {
                        continue;
                    }
                    sbyte kind = Kind(nx, ny);
                    if (kind == 3)
                    {
                        continue;
                    }
                    float step = k < 4 ? 1f : 1.41f;
                    if (kind == 1)
                    {
                        // water: a bridge – straight crossings are cheaper than running along the river
                        step *= curWater ? 2.5f : 6f;
                        if (k >= 4)
                        {
                            step *= 3f;
                        }
                    }
                    else
                    {
                        int dz = Math.Abs(map.LandZ(nx, ny) - cz);
                        step += dz <= 2 ? dz * 0.15f : dz <= 6 ? dz * 0.8f : dz * 4f;
                    }
                    int ni = Idx(nx, ny);
                    float c = cost[cur] + step;
                    if (c < cost[ni])
                    {
                        cost[ni] = c;
                        from[ni] = cur;
                        float hx = Math.Abs(nx - b.X), hy = Math.Abs(ny - b.Y);
                        open.Enqueue(ni, c + Math.Max(hx, hy) + 0.41f * Math.Min(hx, hy));
                    }
                }
            }
            if (from[goal] < 0 && goal != start)
            {
                return new List<Point>();
            }
            var path = new List<Point>();
            for (int i = goal; i >= 0; i = from[i])
            {
                path.Add(new Point(i % w + box.X, i / w + box.Y));
                if (i == start)
                {
                    break;
                }
            }
            path.Reverse();
            return path;
        }

        /// <summary>Land ids for a style: its list, else the largest group (same texture) of land tiles with the search name.</summary>
        public static ushort[] TilesOf(WfRoadStyle s, ushort[] fallback)
        {
            ushort[] list = HexList.Parse(s.Tiles);
            if (list.Length > 0)
            {
                return list;
            }
            if (s.Kind == WfRoadKind.Boardwalk)
            {
                return BridgeKit.Find(BridgeKit.Role.Deck, 8).Select(i => (ushort)i).Take(4).ToArray();
            }
            if (!string.IsNullOrWhiteSpace(s.SearchName))
            {
                var found = new List<(ushort id, int tex)>();
                for (int id = 1; id < 0x4000; id++)
                {
                    if (string.Equals(UoArtCache.LandName(id).Trim(), s.SearchName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(((ushort)id, UoArtCache.LandTextureId(id)));
                    }
                }
                var group = found.Where(f => f.tex > 0).GroupBy(f => f.tex).OrderByDescending(g => g.Count()).FirstOrDefault();
                if (group != null)
                {
                    return group.Select(f => f.id).Take(8).ToArray();
                }
                if (found.Count > 0)
                {
                    return found.Select(f => f.id).Take(4).ToArray();
                }
            }
            return fallback ?? Array.Empty<ushort>();
        }

        private static ushort LampOf(WfRoadStyle s)
        {
            if (s.Lamp == null || s.Lamp.Trim() == "0")
            {
                return 0;
            }
            ushort[] l = HexList.Parse(s.Lamp);
            if (l.Length > 0)
            {
                return l[0];
            }
            return (ushort)(BridgeKit.Find(BridgeKit.Role.Lamp, 4).FirstOrDefault());
        }

        /// <summary>Every 'step'-th point of the path plus the last (control points for the smooth curve).</summary>
        private static List<Point> Thin(List<Point> path, int step)
        {
            var r = new List<Point>();
            for (int i = 0; i < path.Count; i += step)
            {
                r.Add(path[i]);
            }
            if (path.Count > 0 && r[r.Count - 1] != path[path.Count - 1])
            {
                r.Add(path[path.Count - 1]);
            }
            return r;
        }

        /// <summary>
        /// Builds the roads (only the ones not built yet, or all). Runs inside map.BeginLand / EndLand of the caller (one undo step).
        /// 'bridgePlan' = the bridge plan of the CGI view. Returns the report; 'area' = changed area.
        /// </summary>
        public static string Build(MapData map, WfRoadNet net, IEnumerable<WfRoadEdge> edges, BridgeTemplate bridgePlan, BridgeSettings bridge,
            ushort[] fallbackTiles, LandTransitionEngine transitions, Random rnd, out Rectangle area)
        {
            area = Rectangle.Empty;
            var report = new List<string>();
            int roads = 0, bridges = 0, lamps = 0, cells = 0;
            foreach (WfRoadEdge e in edges.ToList())
            {
                WfRoadNode na = net.Node(e.A), nb = net.Node(e.B);
                if (na == null || nb == null)
                {
                    continue;
                }
                WfRoadStyle st = net.StyleOf(e);
                List<Point> path = FindPath(map, new Point(na.X, na.Y), new Point(nb.X, nb.Y));
                if (path.Count < 2)
                {
                    report.Add($"Weg {na.Id}–{nb.Id}: kein Weg gefunden (zu steil / versperrt?).");
                    continue;
                }
                cells += path.Count;
                // split into land runs and water runs
                var runs = new List<(bool water, List<Point> pts)>();
                foreach (Point p in path)
                {
                    bool w = IsWater(map, p.X, p.Y);
                    if (runs.Count == 0 || runs[runs.Count - 1].water != w)
                    {
                        runs.Add((w, new List<Point>()));
                    }
                    runs[runs.Count - 1].pts.Add(p);
                }
                ushort[] tiles = TilesOf(st, fallbackTiles);
                ushort lamp = LampOf(st);
                int sinceLamp = st.LampEvery / 2;
                for (int r = 0; r < runs.Count; r++)
                {
                    (bool water, List<Point> pts) = runs[r];
                    if (water)
                    {
                        // bridge from the last land cell before to the first land cell after the water
                        Point a = r > 0 ? runs[r - 1].pts[runs[r - 1].pts.Count - 1] : pts[0];
                        Point b = r + 1 < runs.Count ? runs[r + 1].pts[0] : pts[pts.Count - 1];
                        if (PlaceBridge(map, a, b, st, bridgePlan, bridge, rnd))
                        {
                            bridges++;
                        }
                        area = Union(area, Rectangle.FromLTRB(Math.Min(a.X, b.X) - 3, Math.Min(a.Y, b.Y) - 3, Math.Max(a.X, b.X) + 4, Math.Max(a.Y, b.Y) + 4));
                        continue;
                    }
                    if (pts.Count < 2)
                    {
                        continue;
                    }
                    Rectangle box;
                    if (st.Kind == WfRoadKind.Boardwalk)
                    {
                        box = Boardwalk(map, pts, st, tiles, rnd);
                    }
                    else
                    {
                        var o = new RoadSettings { Width = Math.Max(1, st.Width), Tiles = string.Empty, FollowTerrain = true, Smoothing = st.Smoothing, Shoulder = st.Shoulder, Transitions = false };
                        if (tiles.Length > 0)
                        {
                            // the road must not run into the water beside it (the bridge carries it there)
                            List<(int i, ushort id, sbyte z)> wet = WaterAround(map, pts, st.Width + st.Shoulder + 2);
                            box = CgiBrushes.Road(map, Thin(pts, 5), o, tiles, rnd);
                            foreach ((int i, ushort id, sbyte z) in wet)
                            {
                                if (map.Tiles[i] != id || map.Z[i] != z)
                                {
                                    map.SetLand(i % map.Width, i / map.Width, id, z);
                                }
                            }
                            ushort[] edge = HexList.Parse(st.EdgeTiles);
                            if (edge.Length > 0)
                            {
                                Edge(map, pts, st.Width, edge, rnd);
                            }
                        }
                        else
                        {
                            box = Rectangle.Empty;
                            report.Add($"Stil '{st.Name}': keine Weg-Tiles gefunden – 'Weg-Tiles (hex)' eintragen.");
                        }
                    }
                    area = Union(area, box);
                    if (lamp != 0 && st.LampEvery > 0)
                    {
                        for (int i = 1; i < pts.Count - 1; i++)
                        {
                            if (++sinceLamp < st.LampEvery)
                            {
                                continue;
                            }
                            sinceLamp = 0;
                            int ddx = pts[i + 1].X - pts[i - 1].X, ddy = pts[i + 1].Y - pts[i - 1].Y;
                            // to the right of the direction, beside the road
                            int off = st.Width / 2 + 1;
                            int lx = pts[i].X + Math.Sign(-ddy) * off, ly = pts[i].Y + Math.Sign(ddx) * off;
                            if (map.InBounds(lx, ly) && !IsWater(map, lx, ly))
                            {
                                map.ApplyStatics(new List<StaticChange> { MapData.Add(new StaticItem { Id = lamp, X = lx, Y = ly, Z = map.LandZ(lx, ly) }) });
                                lamps++;
                            }
                        }
                    }
                }
                e.Built = true;
                roads++;
            }
            if (transitions != null && !area.IsEmpty)
            {
                transitions.Apply(map, Rectangle.Inflate(area, 1, 1), rnd);
            }
            report.Insert(0, $"{roads} Weg(e) gebaut ({cells} Felder), {bridges} Brücke(n), {lamps} Laterne(n)");
            return string.Join(" · ", report);
        }

        private static List<(int i, ushort id, sbyte z)> WaterAround(MapData map, List<Point> pts, int r)
        {
            var list = new List<(int, ushort, sbyte)>();
            var box = Rectangle.FromLTRB(Math.Max(0, pts.Min(p => p.X) - r), Math.Max(0, pts.Min(p => p.Y) - r), Math.Min(map.Width, pts.Max(p => p.X) + r + 1), Math.Min(map.Height, pts.Max(p => p.Y) + r + 1));
            for (int y = box.Top; y < box.Bottom; y++)
            {
                for (int x = box.Left; x < box.Right; x++)
                {
                    if (IsWater(map, x, y))
                    {
                        int i = y * map.Width + x;
                        list.Add((i, map.Tiles[i], map.Z[i]));
                    }
                }
            }
            return list;
        }

        private static Rectangle Union(Rectangle a, Rectangle b) => a.IsEmpty ? b : b.IsEmpty ? a : Rectangle.Union(a, b);

        /// <summary>Planks as statics on the land along the path (land stays).</summary>
        private static Rectangle Boardwalk(MapData map, List<Point> pts, WfRoadStyle st, ushort[] planks, Random rnd)
        {
            if (planks.Length == 0)
            {
                return Rectangle.Empty;
            }
            var done = new HashSet<Point>();
            var add = new List<StaticChange>();
            int r = Math.Max(0, (st.Width - 1) / 2);
            foreach (Point p in pts)
            {
                for (int oy = -r; oy <= r + (st.Width % 2 == 0 ? 1 : 0); oy++)
                {
                    for (int ox = -r; ox <= r + (st.Width % 2 == 0 ? 1 : 0); ox++)
                    {
                        var c = new Point(p.X + ox, p.Y + oy);
                        if (map.InBounds(c.X, c.Y) && done.Add(c))
                        {
                            add.Add(MapData.Add(new StaticItem { Id = planks[rnd.Next(planks.Length)], X = c.X, Y = c.Y, Z = map.LandZ(c.X, c.Y) }));
                        }
                    }
                }
            }
            map.ApplyStatics(add);
            return done.Count == 0 ? Rectangle.Empty : Rectangle.FromLTRB(done.Min(q => q.X), done.Min(q => q.Y), done.Max(q => q.X) + 1, done.Max(q => q.Y) + 1);
        }

        /// <summary>Edge tiles in the cells right beside the road.</summary>
        private static void Edge(MapData map, List<Point> pts, int width, ushort[] edge, Random rnd)
        {
            var road = new HashSet<Point>();
            int r = width / 2;
            foreach (Point p in pts)
            {
                for (int oy = -r; oy <= r; oy++)
                {
                    for (int ox = -r; ox <= r; ox++)
                    {
                        road.Add(new Point(p.X + ox, p.Y + oy));
                    }
                }
            }
            var done = new HashSet<Point>();
            foreach (Point p in road)
            {
                foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                {
                    var c = new Point(p.X + d.X, p.Y + d.Y);
                    if (!road.Contains(c) && map.InBounds(c.X, c.Y) && done.Add(c) && !IsWater(map, c.X, c.Y))
                    {
                        map.SetLand(c.X, c.Y, edge[rnd.Next(edge.Length)], map.LandZ(c.X, c.Y));
                    }
                }
            }
        }

        /// <summary>A bridge from a to b: the Sammelkasten bridge of the style if its length fits, else the bridge kit.</summary>
        private static bool PlaceBridge(MapData map, Point a, Point b, WfRoadStyle st, BridgeTemplate plan, BridgeSettings bridge, Random rnd)
        {
            if (!string.IsNullOrWhiteSpace(st.BridgePiece))
            {
                WfPiece piece = WfLibrary.Pieces().FirstOrDefault(p => string.Equals(p.Name, st.BridgePiece.Trim(), StringComparison.OrdinalIgnoreCase));
                if (piece != null && PlacePieceBridge(map, a, b, piece))
                {
                    return true;
                }
            }
            if (plan == null || (plan.PartsX.Count == 0 && plan.PartsY.Count == 0))
            {
                return false;
            }
            List<StaticChange> changes = BridgeKit.Build(map, a, b, plan, bridge ?? new BridgeSettings(), rnd);
            map.ApplyStatics(changes);
            return changes.Count > 0;
        }

        /// <summary>
        /// A Sammelkasten bridge with two anchors 'Ufer': used when the crossing runs along the line of its anchors and its
        /// length between the anchors is at least the water width (the middle of the bridge over the middle of the water).
        /// </summary>
        private static bool PlacePieceBridge(MapData map, Point a, Point b, WfPiece piece)
        {
            (List<MultiPart> parts, List<WfAnchor> anchors) = WfLibrary.LoadFull(piece, out _);
            List<WfAnchor> banks = anchors.Where(q => q.Kind == "Ufer").ToList();
            if (parts.Count == 0 || banks.Count < 2)
            {
                return false;
            }
            WfAnchor p = banks[0], q = banks[1];
            bool pieceAlongX = Math.Abs(q.X - p.X) >= Math.Abs(q.Y - p.Y);
            bool crossAlongX = Math.Abs(b.X - a.X) >= Math.Abs(b.Y - a.Y);
            int span = Math.Max(Math.Abs(q.X - p.X), Math.Abs(q.Y - p.Y));
            int need = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
            if (pieceAlongX != crossAlongX || span < need)
            {
                return false;
            }
            // middle of the anchors over the middle of the crossing, height = the higher bank
            int mx = (a.X + b.X) / 2 - (p.X + q.X) / 2, my = (a.Y + b.Y) / 2 - (p.Y + q.Y) / 2;
            int z = Math.Max(map.LandZ(a.X, a.Y), map.LandZ(b.X, b.Y)) - Math.Min(p.Z, q.Z);
            var add = parts.Select(m => new StaticItem { Id = m.Id, X = mx + m.Dx, Y = my + m.Dy, Z = Math.Clamp(z + m.Dz, -128, 127), Hue = m.Hue })
                .Where(s => map.InBounds(s.X, s.Y)).Select(MapData.Add).ToList();
            map.ApplyStatics(add);
            return add.Count > 0;
        }
    }
}
