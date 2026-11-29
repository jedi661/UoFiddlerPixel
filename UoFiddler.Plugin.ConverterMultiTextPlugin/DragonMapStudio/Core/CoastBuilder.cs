// /***************************************************************************
//  *
//  * Dragon Map Studio – coast builder after the logic of UO-Caeri (src/Bmp/B2MRender.cs: PickSlot, PickItem, BuildHeights),
//  * driven by coast style files (DragonData\Kuesten\*.txt) so further coast forms are just new files.
//  *
//  * The logic (heights are always RELATIVE to the land of the coast, so it works on every z level):
//  *   shore cell  = the ring at the water that carries the land/water transition tile (Dragon: land cell next to water).
//  *                 Height by the corner model: a cell is drawn between the corners z(x,y), z(x+1,y), z(x,y+1), z(x+1,y+1);
//  *                 the shore cell keeps the land height when land lies west, north or north-west of it, else it goes down
//  *                 to the sea bed – so the shore tile is ALWAYS stretched (the "cliff"), the land stays flat.
//  *                 It carries exactly one edge piece of the water and never a full one:
//  *                   no straight land neighbour  → tip (land only diagonal, order SO, SW, NW, NO)
//  *                   two straight neighbours at a corner → corner (S+O, S+W, N+W, N+O)
//  *                   else → edge (order S, W, N, O), two variants by hash
//  *                 High coast: the small corner pieces move to (x+1, y+1) with z + 11 when that cell is water, so they are
//  *                 drawn after their neighbours (11 × 4 = 44 pixels higher = the same place on screen).
//  *   water cell  = sea bed (land − 15, texture per row from the shore) with a full water piece (land − 5);
//  *                 with 'Rows' > 0 only that many rows, then map water on the water line.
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core
{
    public enum CoastShoreHeight
    {
        [Description("Ecken-Modell wie Caeri: Land-Höhe, wenn Land im W / N / NW liegt, sonst Meeresboden (Uferkachel immer gestreckt)")] Corners,
        [Description("Immer auf den Meeresboden")] Seabed,
        [Description("Immer auf Land-Höhe")] Land
    }

    /// <summary>A coast form: heights relative to the land, rows, textures and the pieces per situation.</summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public class CoastStyle
    {
        [Category("1 Stil"), DisplayName("Name")] public string Name { get; set; } = "Caeri-High";
        [Category("1 Stil"), DisplayName("Beschreibung")] public string Note { get; set; } = "Wie UO-Caeri (High-Küste): ganzes Meer Meeresboden mit 44er-Wasser.";

        [Category("2 Höhen (relativ zum Land)"), DisplayName("Meeresboden"), Description("So viel unter dem Land liegt der Meeresboden (Caeri / OSI: −15).")]
        public int SeabedDepth { get; set; } = -15;

        [Category("2 Höhen (relativ zum Land)"), DisplayName("Wasserfläche"), Description("So viel unter dem Land liegen die Wasser-Statics und das Kartenwasser (−5).")]
        public int SurfaceDepth { get; set; } = -5;

        [Category("2 Höhen (relativ zum Land)"), DisplayName("Uferkachel"), Description("Höhe der Uferkachel (trägt das Randstück).")]
        public CoastShoreHeight ShoreHeight { get; set; } = CoastShoreHeight.Corners;

        [Category("2 Höhen (relativ zum Land)"), DisplayName("Eck-Versatz (Z)"), Description("High-Küste: Eck-Items rücken auf (x+1, y+1) mit Z + diesem Wert, wenn dort Wasser ist (Caeri: 11). 0 = aus.")]
        public int CornerShift { get; set; } = 11;

        [Category("3 Meeresboden"), DisplayName("Reihen"), Description("0 = das ganze Meer wird Meeresboden mit 44er-Wasser (Caeri). > 0 = so viele Reihen, danach Kartenwasser (OSI nach Carmen: 4).")]
        public int Rows { get; set; }

        [Category("3 Meeresboden"), DisplayName("Texturen je Reihe"), Description("Land-IDs je Reihe vom Ufer aus, Reihen mit | getrennt, Bereiche erlaubt: '0016-0019 | 0071-0074 | …'. Der letzte Eintrag gilt weiter.")]
        public string RowTextures { get; set; } = "0016-0019";

        [Category("3 Meeresboden"), DisplayName("Kartenwasser-Tiles"), Description("Nur bei Reihen > 0: Tiles für das Kartenwasser danach.")]
        public string MapWater { get; set; } = "00a8-00ab";

        [Category("4 Wasser-Statics"), DisplayName("Mitte (44er)")] public string Full { get; set; } = "1797 1798 1799 179a 179b 179c";
        [Category("4 Wasser-Statics"), DisplayName("Kante: Land im Norden")] public string EdgeN { get; set; } = "179f 17a0";
        [Category("4 Wasser-Statics"), DisplayName("Kante: Land im Westen")] public string EdgeW { get; set; } = "17a3 17a4";
        [Category("4 Wasser-Statics"), DisplayName("Kante: Land im Süden")] public string EdgeS { get; set; } = "17a1 17a2";
        [Category("4 Wasser-Statics"), DisplayName("Kante: Land im Osten")] public string EdgeO { get; set; } = "179d 179e";
        [Category("4 Wasser-Statics"), DisplayName("Spitze: Land nur NW")] public string TipNW { get; set; } = "17ac";
        [Category("4 Wasser-Statics"), DisplayName("Spitze: Land nur SW")] public string TipSW { get; set; } = "17ab";
        [Category("4 Wasser-Statics"), DisplayName("Spitze: Land nur SO")] public string TipSO { get; set; } = "17aa";
        [Category("4 Wasser-Statics"), DisplayName("Spitze: Land nur NO")] public string TipNO { get; set; } = "17a9";
        [Category("4 Wasser-Statics"), DisplayName("Ecke: Land S + W")] public string CornerSW { get; set; } = "17a8";
        [Category("4 Wasser-Statics"), DisplayName("Ecke: Land S + O")] public string CornerSO { get; set; } = "17a7";
        [Category("4 Wasser-Statics"), DisplayName("Ecke: Land N + W")] public string CornerNW { get; set; } = "17a6";
        [Category("4 Wasser-Statics"), DisplayName("Ecke: Land N + O")] public string CornerNO { get; set; } = "17a5";

        [Category("2 Höhen (relativ zum Land)"), DisplayName("Land-Ringe"), Description("Name eines Ring-Profils (DragonData\\Ringprofile), das VOR der Küste angewendet wird: das Land fällt in Ringen zum Meer ab (Keil). Leer = keins.")]
        [TypeConverter(typeof(RingProfileNameConverter))]
        public string LandRings { get; set; } = string.Empty;

        [Category("2 Höhen (relativ zum Land)"), DisplayName("Grundhöhe"), Description("Leer = gemessen (häufigste Land-Höhe am Ufer je Gewässer; mit Land-Ringen: das Land hinter dem letzten Ring). Eine Zahl = feste Land-Höhe für alle Gewässer (z. B. 0).")]
        public string BaseHeight { get; set; } = string.Empty;

        [Category("5 Sonstiges"), DisplayName("Uferkachel freiräumen"), Description("Pflanzen und Deko (Steine, Treibholz, Muscheln …) auf der gestreckten Uferkachel entfernen – sie trägt nur ihr Randstück (wie Caeri). Bauten (Stege, Brücken, Mauern, Böden) bleiben.")] public bool ClearPlants { get; set; } = true;
        [Category("5 Sonstiges"), DisplayName("Durchsichtige Kopien"), Description("Wenn es durchsichtige Kopien der Wasser-Statics gibt (Schnellleiste ▸ Wasser-Kopien anlegen), diese setzen.")] public bool SeeThrough { get; set; } = true;

        public override string ToString() => $"{Name}: Boden {SeabedDepth}, Wasser {SurfaceDepth}, {(Rows <= 0 ? "ganzes Meer" : Rows + " Reihen")}";

        // ------------------------------------------------------------------ style files (key = value)

        public static string Folder => StudioPaths.DataFolder == null ? null : Path.Combine(StudioPaths.DataFolder, "Kuesten");

        private static IEnumerable<PropertyInfo> Props => typeof(CoastStyle).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite);

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("// Küsten-Stil für Dragon Map Studio / WorldForge (Küsten-Baukasten nach UO-Caeri). Höhen relativ zum Land.");
            sb.AppendLine("// Schlüssel = Wert. IDs hex, Listen mit Leerzeichen, Bereiche mit '-', Reihen mit '|'.");
            foreach (PropertyInfo p in Props)
            {
                string label = p.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
                sb.AppendLine($"{p.Name} = {Convert.ToString(p.GetValue(this), CultureInfo.InvariantCulture)}" + (label != null ? $"    // {label}" : string.Empty));
            }
            return sb.ToString();
        }

        public static T FromText<T>(string text) where T : CoastStyle, new()
        {
            var s = new T();
            var props = Props.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw;
                int c = line.IndexOf("//", StringComparison.Ordinal);
                if (c >= 0)
                {
                    line = line.Substring(0, c);
                }
                int eq = line.IndexOf('=');
                if (eq <= 0 || !props.TryGetValue(line.Substring(0, eq).Trim(), out PropertyInfo p))
                {
                    continue;
                }
                string v = line.Substring(eq + 1).Trim();
                try
                {
                    object value = p.PropertyType == typeof(string) ? v
                        : p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, v, true)
                        : Convert.ChangeType(v, p.PropertyType, CultureInfo.InvariantCulture);
                    p.SetValue(s, value);
                }
                catch (Exception)
                {
                    // keep the default
                }
            }
            return s;
        }

        public void CopyTo(CoastStyle other)
        {
            foreach (PropertyInfo p in Props)
            {
                p.SetValue(other, p.GetValue(this));
            }
        }

        public static List<string> Names()
        {
            string f = Folder;
            return f == null || !Directory.Exists(f) ? new List<string>() : Directory.GetFiles(f, "*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToList();
        }

        public static CoastStyle Load(string name) => Load<CoastStyle>(name);

        public static T Load<T>(string name) where T : CoastStyle, new()
        {
            string f = Folder == null ? null : Path.Combine(Folder, name + ".txt");
            if (f == null || !File.Exists(f))
            {
                return null;
            }
            T s = FromText<T>(File.ReadAllText(f));
            if (string.IsNullOrWhiteSpace(s.Name))
            {
                s.Name = name;
            }
            return s;
        }

        public string Save()
        {
            string folder = Folder ?? throw new InvalidOperationException("DragonData-Ordner nicht gefunden.");
            Directory.CreateDirectory(folder);
            string safe = string.Concat((Name ?? "Kueste").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ' ' ? '_' : ch));
            string path = Path.Combine(folder, safe + ".txt");
            File.WriteAllText(path, ToText(), new UTF8Encoding(true));
            return path;
        }
    }

    /// <summary>Drop-down of the coast styles (DragonData\Kuesten) plus the old Dragon coast.</summary>
    public sealed class CoastStyleNameConverter : StringConverter
    {
        public const string OldDragon = "Dragon (alt)";

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;

        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => false;

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context) =>
            new StandardValuesCollection(CoastStyle.Names().Concat(new[] { OldDragon }).ToList());

        /// <summary>True when the name means the new coast builder (not empty, not the old Dragon coast).</summary>
        public static bool IsNew(string name) => !string.IsNullOrWhiteSpace(name) && !name.StartsWith("Dragon", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Drop-down of the ring profiles (DragonData\\Ringprofile).</summary>
    public sealed class RingProfileNameConverter : StringConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;

        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => false;

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context) => new StandardValuesCollection(new[] { string.Empty }.Concat(RingProfile.Names()).ToList());
    }

    /// <summary>Builds a coast style on a finished map (land tiles + statics).</summary>
    public static class CoastBuilder
    {
        /// <summary>Optional: see-through copy of a water static (set by WorldForge); null = none.</summary>
        public static Func<ushort, ushort> Translucent { get; set; }

        /// <summary>Optional: original id of a see-through copy (so copies are recognised as water).</summary>
        public static Func<ushort, ushort> Original { get; set; }

        private static readonly (int dx, int dy)[] Around = { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) };

        public static List<ushort> ParseRange(string text)
        {
            var list = new List<ushort>();
            foreach (string token in (text ?? string.Empty).Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] ab = token.Split('-');
                if (ab.Length == 2 && HexList.TryParseHex(ab[0].Trim(), out ushort a) && HexList.TryParseHex(ab[1].Trim(), out ushort b))
                {
                    for (int v = Math.Min(a, b); v <= Math.Max(a, b) && list.Count < 4096; v++)
                    {
                        list.Add((ushort)v);
                    }
                }
                else if (HexList.TryParseHex(token.Trim(), out ushort one))
                {
                    list.Add(one);
                }
            }
            return list;
        }

        // properties per id, asked once (the coast touches millions of cells): 0 = not yet, 1 = yes, 2 = no
        private static readonly byte[] WetLandCache = new byte[0x10000];
        private static readonly byte[] WaterItemCache = new byte[0x10000];
        private static readonly byte[] DecoCache = new byte[0x10000];

        /// <summary>Forget the cached tile properties (after art / tiledata changed, e.g. new see-through copies).</summary>
        public static void ClearCache()
        {
            Array.Clear(WetLandCache, 0, WetLandCache.Length);
            Array.Clear(WaterItemCache, 0, WaterItemCache.Length);
            Array.Clear(DecoCache, 0, DecoCache.Length);
            Array.Fill(OrigCache, -1);
            Array.Fill(TwinCache, -1);
        }

        private static bool IsWaterLand(ushort id)
        {
            byte c = WetLandCache[id];
            if (c != 0)
            {
                return c == 1;
            }
            bool wet = (id >= 0xA8 && id <= 0xAB) || id == 0x136 || id == 0x137;
            if (!wet)
            {
                try
                {
                    wet = UoArtCache.LandIsWet(id);
                }
                catch (Exception)
                {
                    wet = false;
                }
            }
            WetLandCache[id] = wet ? (byte)1 : (byte)2;
            return wet;
        }

        private static readonly int[] OrigCache = NewIdCache();
        private static readonly int[] TwinCache = NewIdCache();

        private static int[] NewIdCache()
        {
            var a = new int[0x10000];
            Array.Fill(a, -1);
            return a;
        }

        private static ushort Orig(ushort id)
        {
            int c = OrigCache[id];
            if (c >= 0)
            {
                return (ushort)c;
            }
            ushort o;
            try
            {
                o = Original?.Invoke(id) ?? id;
            }
            catch (Exception)
            {
                o = id;
            }
            OrigCache[id] = o;
            return o;
        }

        private static ushort Twin(ushort id)
        {
            int c = TwinCache[id];
            if (c >= 0)
            {
                return (ushort)c;
            }
            ushort t;
            try
            {
                t = Translucent?.Invoke(id) ?? id;
            }
            catch (Exception)
            {
                t = id;
            }
            TwinCache[id] = t;
            return t;
        }

        private static bool IsWaterItem(ushort id)
        {
            byte c = WaterItemCache[id];
            if (c != 0)
            {
                return c == 1;
            }
            ushort o = Orig(id);
            bool wet = o >= 0x1796 && o <= 0x17B2;
            if (!wet)
            {
                try
                {
                    wet = UoArtCache.ItemIsWet(id);
                }
                catch (Exception)
                {
                    wet = false;
                }
            }
            WaterItemCache[id] = wet ? (byte)1 : (byte)2;
            return wet;
        }

        private static bool IsFullItem(ushort id, HashSet<ushort> full) => full.Contains(Orig(id));

        /// <summary>
        /// Sea bed with water over it: a full water piece ABOVE the ground. Puddles of the Dragon item files (water statics lying on the
        /// ground, e.g. in jungle.txt) are decoration, not sea.
        /// </summary>
        private static bool IsSeaCell(MapData map, Dictionary<int, List<StaticItem>> index, int x, int y, HashSet<ushort> full)
        {
            if (!index.TryGetValue(y * map.Width + x, out List<StaticItem> list))
            {
                return false;
            }
            int z = map.LandZ(x, y);
            foreach (StaticItem st in list)
            {
                if (st.Z > z && IsFullItem(st.Id, full))
                {
                    return true;
                }
            }
            return false;
        }

        private static readonly List<StaticItem> NoStatics = new List<StaticItem>();

        /// <summary>The statics of a rectangle by cell (one pass instead of a search per cell).</summary>
        private static Dictionary<int, List<StaticItem>> Index(MapData map, Rectangle r)
        {
            r = Rectangle.Intersect(r, new Rectangle(0, 0, map.Width, map.Height));
            var index = new Dictionary<int, List<StaticItem>>();
            void Add(StaticItem st)
            {
                int k = st.Y * map.Width + st.X;
                if (!index.TryGetValue(k, out List<StaticItem> l))
                {
                    index[k] = l = new List<StaticItem>(2);
                }
                l.Add(st);
            }
            if ((long)r.Width * r.Height * 16 < (long)map.Width * map.Height)
            {
                for (int y = r.Top; y < r.Bottom; y++)
                {
                    for (int x = r.Left; x < r.Right; x++)
                    {
                        foreach (StaticItem st in map.StaticsAt(x, y))
                        {
                            Add(st);
                        }
                    }
                }
            }
            else
            {
                foreach (StaticItem st in map.AllStatics())
                {
                    if (r.Contains(st.X, st.Y))
                    {
                        Add(st);
                    }
                }
            }
            return index;
        }

        /// <summary>Plants and loose decoration (not a building part: no surface, wall, door, roof, bridge, window).</summary>
        private static bool IsDeco(ushort id)
        {
            byte c = DecoCache[id];
            if (c != 0)
            {
                return c == 1;
            }
            bool deco;
            try
            {
                const Ultima.TileFlag built = Ultima.TileFlag.Surface | Ultima.TileFlag.Wall | Ultima.TileFlag.Door | Ultima.TileFlag.Roof | Ultima.TileFlag.Bridge | Ultima.TileFlag.Window;
                deco = !UoArtCache.ItemHas(id, built);
            }
            catch (Exception)
            {
                deco = false;
            }
            DecoCache[id] = deco ? (byte)1 : (byte)2;
            return deco;
        }

        private static uint Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return h ^ (h >> 16);
            }
        }

        private enum Cell : byte
        {
            Land,
            Shore,
            Water
        }

        /// <summary>
        /// Changes that build the coast style in the area (one undo step). 'waterCells' (whole map, optional) says which cells
        /// are water (the compiler knows it from the groups); without it water = water land tiles or full water statics.
        /// </summary>
        public static (List<StaticChange> statics, List<LandChange> land, int tiles, string report) Plan(MapData map, Rectangle area, CoastStyle s, bool[] waterCells = null, int? baseOverride = null)
        {
            if (baseOverride == null && int.TryParse(s.BaseHeight?.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int fixedBase))
            {
                baseOverride = fixedBase;
            }
            // with land rings the land right behind the shore was lowered by a known value: the water stays at the land height before
            int ringOffset = RingShoreOffset(s);
            int W = map.Width, H = map.Height;
            area = Rectangle.Intersect(area, new Rectangle(0, 0, W, H));
            List<ushort[]> rowIds = (s.RowTextures ?? string.Empty).Split('|').Select(p => ParseRange(p).ToArray()).Where(a => a.Length > 0).ToList();
            if (rowIds.Count == 0)
            {
                rowIds.Add(new ushort[] { 0x16, 0x17, 0x18, 0x19 });
            }
            bool wholeSea = s.Rows <= 0;
            int rows = wholeSea ? rowIds.Count : Math.Clamp(s.Rows, 1, 32);
            int margin = Math.Max(rows, 4) + 3;
            Rectangle wide = Rectangle.Intersect(Rectangle.Inflate(area, margin, margin), new Rectangle(0, 0, W, H));
            int w = wide.Width, h = wide.Height;
            var full = new HashSet<ushort>(ParseRange(s.Full));
            ushort[] fullIds = ParseRange(s.Full).ToArray();
            if (fullIds.Length == 0)
            {
                fullIds = new ushort[] { 0x1797, 0x1798, 0x1799, 0x179A, 0x179B, 0x179C };
                full.UnionWith(fullIds);
            }
            ushort[] mapWater = ParseRange(s.MapWater).ToArray();
            if (mapWater.Length == 0)
            {
                mapWater = new ushort[] { 0xA8, 0xA9, 0xAA, 0xAB };
            }

            // 1) cells: water / shore / land
            Dictionary<int, List<StaticItem>> index = Index(map, wide);
            var cell = new Cell[w * h];
            bool WaterAt(int x, int y)
            {
                int i = y * W + x;
                if (waterCells != null)
                {
                    return waterCells[i];
                }
                return IsWaterLand(map.Tiles[i]) || IsSeaCell(map, index, x, y, full);
            }
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    cell[y * w + x] = WaterAt(wide.X + x, wide.Y + y) ? Cell.Water : Cell.Land;
                }
            }
            Cell At(int x, int y) => x < wide.Left || y < wide.Top || x >= wide.Right || y >= wide.Bottom ? Cell.Water : cell[(y - wide.Y) * w + x - wide.X];
            var shoreList = new List<int>();
            for (int y = wide.Top; y < wide.Bottom; y++)
            {
                for (int x = wide.Left; x < wide.Right; x++)
                {
                    if (At(x, y) != Cell.Land)
                    {
                        continue;
                    }
                    foreach (var (dx, dy) in Around)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < W && ny < H && At(nx, ny) == Cell.Water)
                        {
                            shoreList.Add((y - wide.Y) * w + x - wide.X);
                            break;
                        }
                    }
                }
            }
            foreach (int i in shoreList)
            {
                cell[i] = Cell.Shore;
            }
            bool IsLand(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && At(x, y) == Cell.Land;
            // a thin tongue (shore cells without real land around) is sea – as with Caeri, where such cells are water from the start;
            // so the rows of the sea bed are counted from the real shore (the same before and after the build)
            shoreList.RemoveAll(i =>
            {
                int x = wide.X + i % w, y = wide.Y + i / w;
                if (Around.Any(d => IsLand(x + d.dx, y + d.dy)))
                {
                    return false;
                }
                cell[i] = Cell.Water;
                return true;
            });

            // 2) water bodies and their land height (most common height of the land at their shore)
            var body = new int[w * h];
            var bodyBase = new List<int> { 0 };
            var queue = new Queue<int>();
            for (int start = 0; start < w * h; start++)
            {
                if (cell[start] != Cell.Water || body[start] != 0)
                {
                    continue;
                }
                int id = bodyBase.Count;
                var heights = new Dictionary<int, int>();
                body[start] = id;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    int x = i % w, y = i / w;
                    foreach (var (dx, dy) in Around)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                        {
                            continue;
                        }
                        int n = ny * w + nx;
                        if (cell[n] == Cell.Water && body[n] == 0)
                        {
                            body[n] = id;
                            queue.Enqueue(n);
                        }
                        else if (cell[n] == Cell.Shore)
                        {
                            // land behind this shore cell
                            foreach (var (ex, ey) in Around)
                            {
                                int lx = wide.X + nx + ex, ly = wide.Y + ny + ey;
                                if (IsLand(lx, ly))
                                {
                                    int lz = map.LandZ(lx, ly) - ringOffset;
                                    heights.TryGetValue(lz, out int c);
                                    heights[lz] = c + 1;
                                }
                            }
                        }
                    }
                }
                bodyBase.Add(baseOverride ?? (heights.Count > 0 ? heights.OrderByDescending(k => k.Value).ThenBy(k => k.Key).First().Key : map.LandZ(wide.X + start % w, wide.Y + start / w) - s.SurfaceDepth));
            }

            // 3) rows of the water from the shore
            var dist = new int[w * h];
            foreach (int i in shoreList)
            {
                queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % w, y = i / w, d = dist[i];
                if (d > rows)
                {
                    continue;
                }
                foreach (var (dx, dy) in Around)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && cell[ny * w + nx] == Cell.Water && dist[ny * w + nx] == 0)
                    {
                        dist[ny * w + nx] = d + 1;
                        queue.Enqueue(ny * w + nx);
                    }
                }
            }

            int BodyOfShore(int x, int y)
            {
                foreach (var (dx, dy) in Around)
                {
                    int nx = x + dx - wide.X, ny = y + dy - wide.Y;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && body[ny * w + nx] > 0)
                    {
                        return body[ny * w + nx];
                    }
                }
                return 0;
            }

            var parsed = new Dictionary<string, ushort[]>();
            ushort Pick(string list, int x, int y, uint salt)
            {
                if (!parsed.TryGetValue(list ?? string.Empty, out ushort[] ids))
                {
                    parsed[list ?? string.Empty] = ids = ParseRange(list).ToArray();
                }
                if (ids.Length == 0)
                {
                    return 0;
                }
                ushort id = ids[(int)(Hash(x * 7 + 3 + (int)salt, y * 13 + 5) % (uint)ids.Length)];
                return s.SeeThrough && Translucent != null ? Twin(id) : id;
            }

            var statics = new List<StaticChange>();
            var land = new List<LandChange>();
            var late = new List<StaticItem>();   // shifted corners: placed after the removal of the old water statics
            int shoreTiles = 0, waterTiles = 0, edges = 0, tips = 0, corners = 0, shifted = 0, fulls = 0;

            void SetLand(int x, int y, ushort tile, int z)
            {
                int i = y * W + x;
                sbyte nz = (sbyte)Math.Clamp(z, -128, 127);
                if (map.Tiles[i] != tile || map.Z[i] != nz)
                {
                    land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = tile, NewZ = nz });
                }
            }

            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int li = (y - wide.Y) * w + x - wide.X;
                    Cell c = cell[li];
                    if (c == Cell.Land)
                    {
                        continue;
                    }
                    List<StaticItem> here = index.TryGetValue(y * W + x, out List<StaticItem> hl) ? hl : NoStatics;
                    if (c == Cell.Shore)
                    {
                        int b = BodyOfShore(x, y);
                        int baseZ = b > 0 ? bodyBase[b] : baseOverride ?? map.LandZ(x, y);
                        // land height right at this cell: the land west / north / north-west (corner model), else any land around
                        int localZ = baseZ;
                        bool upLand = false;
                        foreach (var (dx, dy) in new[] { (-1, 0), (0, -1), (-1, -1) })
                        {
                            if (IsLand(x + dx, y + dy))
                            {
                                localZ = upLand ? Math.Max(localZ, map.LandZ(x + dx, y + dy)) : map.LandZ(x + dx, y + dy);
                                upLand = true;
                            }
                        }
                        int z = s.ShoreHeight == CoastShoreHeight.Land || (s.ShoreHeight == CoastShoreHeight.Corners && upLand) ? localZ : baseZ + s.SeabedDepth;
                        SetLand(x, y, map.Tiles[y * W + x], z);
                        statics.AddRange(here.Where(st => IsWaterItem(st.Id) || (s.ClearPlants && IsDeco(st.Id))).Select(MapData.Remove));
                        shoreTiles++;

                        // the piece by the straight land neighbours (Caeri PickSlot)
                        bool n = IsLand(x, y - 1), e = IsLand(x + 1, y), so = IsLand(x, y + 1), we = IsLand(x - 1, y);
                        int cnt = (n ? 1 : 0) + (e ? 1 : 0) + (so ? 1 : 0) + (we ? 1 : 0);
                        string list = null;
                        bool corner = false;
                        if (cnt == 0)
                        {
                            list = IsLand(x + 1, y + 1) ? s.TipSO : IsLand(x - 1, y + 1) ? s.TipSW : IsLand(x - 1, y - 1) ? s.TipNW : IsLand(x + 1, y - 1) ? s.TipNO : null;
                            if (list != null)
                            {
                                tips++;
                            }
                        }
                        else
                        {
                            if (cnt == 2)
                            {
                                list = so && e ? s.CornerSO : so && we ? s.CornerSW : n && we ? s.CornerNW : n && e ? s.CornerNO : null;
                                corner = list != null;
                            }
                            if (list == null)
                            {
                                list = so ? s.EdgeS : we ? s.EdgeW : n ? s.EdgeN : s.EdgeO;
                                edges++;
                            }
                            else
                            {
                                corners++;
                            }
                        }
                        int surface = baseZ + s.SurfaceDepth;
                        if (list == null)
                        {
                            // no real land around (a thin tongue of shore cells): it becomes sea bed like the water
                            land.RemoveAll(l => l.Index == y * W + x);
                            ushort[] first = rowIds[0];
                            SetLand(x, y, first[Hash(x * 3 + 1, y * 5 + 2) % (uint)first.Length], baseZ + s.SeabedDepth);
                            statics.Add(MapData.Add(new StaticItem { Id = Pick(s.Full, x * 31 + 11, y * 17 + 7, 1), X = x, Y = y, Z = surface }));
                            fulls++;
                            continue;
                        }
                        ushort piece = Pick(list, x, y, 0);
                        if (piece == 0)
                        {
                            continue;
                        }
                        if (corner && s.CornerShift != 0 && x + 1 < W && y + 1 < H && At(x + 1, y + 1) == Cell.Water)
                        {
                            late.Add(new StaticItem { Id = piece, X = x + 1, Y = y + 1, Z = surface + s.CornerShift });
                            shifted++;
                        }
                        else
                        {
                            statics.Add(MapData.Add(new StaticItem { Id = piece, X = x, Y = y, Z = surface }));
                        }
                        continue;
                    }

                    // water cell
                    int bb = body[li] > 0 ? bodyBase[body[li]] : baseOverride ?? map.LandZ(x, y) - s.SurfaceDepth;
                    int d = dist[li];
                    statics.AddRange(here.Where(st => IsWaterItem(st.Id)).Select(MapData.Remove));
                    if (!wholeSea && (d == 0 || d > rows))
                    {
                        // map water after the sea bed rows
                        ushort cur = map.Tiles[y * W + x];
                        ushort tile = IsWaterLand(cur) ? cur : mapWater[Hash(x, y) % (uint)mapWater.Length];
                        SetLand(x, y, tile, bb + s.SurfaceDepth);
                        continue;
                    }
                    ushort[] ids = rowIds[Math.Min(Math.Max(d, 1) - 1, rowIds.Count - 1)];
                    ushort ground = ids[Hash(x * 3 + 1, y * 5 + 2) % (uint)ids.Length];
                    SetLand(x, y, ground, bb + s.SeabedDepth);
                    statics.Add(MapData.Add(new StaticItem { Id = Pick(s.Full, x * 31 + 11, y * 17 + 7, 1), X = x, Y = y, Z = bb + s.SurfaceDepth }));
                    waterTiles++;
                    fulls++;
                }
            }
            statics.AddRange(late.Select(MapData.Add));
            string report = $"Stil '{s.Name}': Ufer {shoreTiles:N0}, Meer {waterTiles:N0} Tiles ({(wholeSea ? "ganzes Meer" : rows + " Reihen")}), Kanten {edges:N0}, Ecken {corners:N0} (davon {shifted:N0} versetzt Z+{s.CornerShift}), Spitzen {tips:N0}, Mitte {fulls:N0}";
            return (statics, land, shoreTiles + waterTiles, report);
        }

        /// <summary>
        /// Checks a built coast against the style: plans the coast again on the map as it is and compares every shore / water cell
        /// (height, texture, water statics) – a correct coast gives no difference. Also: decoration on shore cells, water statics on land.
        /// </summary>
        public static (Dictionary<string, int> problems, Dictionary<string, List<Point>> where, int shore, int water) Verify(MapData map, Rectangle area, CoastStyle s)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            var problems = new Dictionary<string, int>();
            var where = new Dictionary<string, List<Point>>();
            void Add(string what, int x, int y)
            {
                problems.TryGetValue(what, out int c);
                problems[what] = c + 1;
                if (!where.TryGetValue(what, out var l))
                {
                    where[what] = l = new List<Point>();
                }
                if (l.Count < 400)
                {
                    l.Add(new Point(x, y));
                }
            }
            var full = new HashSet<ushort>(ParseRange(s.Full));
            if (full.Count == 0)
            {
                full.UnionWith(new ushort[] { 0x1797, 0x1798, 0x1799, 0x179A, 0x179B, 0x179C });
            }
            int W = map.Width;
            Rectangle around = Rectangle.Intersect(Rectangle.Inflate(area, 2, 2), new Rectangle(0, 0, map.Width, map.Height));
            Dictionary<int, List<StaticItem>> index = Index(map, around);
            var waterMask = new bool[around.Width * around.Height];
            for (int y = around.Top; y < around.Bottom; y++)
            {
                for (int x = around.Left; x < around.Right; x++)
                {
                    waterMask[(y - around.Y) * around.Width + x - around.X] = IsWaterLand(map.Tiles[y * W + x]) || IsSeaCell(map, index, x, y, full);
                }
            }
            bool Water(int x, int y) => !around.Contains(x, y) || waterMask[(y - around.Y) * around.Width + x - around.X];
            // plan one cell wider: a corner piece can move in from a shore cell just outside the area (x+1, y+1)
            var (statics, land, _, _) = Plan(map, Rectangle.Inflate(area, 1, 1), s);
            var wantLand = land.ToDictionary(l => l.Index);
            var removed = new Dictionary<int, List<StaticItem>>();
            var added = new Dictionary<int, List<StaticItem>>();
            foreach (StaticChange c in statics)
            {
                StaticItem it = c.After ?? c.Before;
                var dict = c.After != null ? added : removed;
                int k = it.Y * W + it.X;
                if (!dict.TryGetValue(k, out var l))
                {
                    dict[k] = l = new List<StaticItem>();
                }
                l.Add(it);
            }
            int shore = 0, water = 0;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = y * W + x;
                    bool isWater = Water(x, y);
                    bool isShore = !isWater && Around.Any(d => Water(x + d.dx, y + d.dy));
                    List<StaticItem> here = index.TryGetValue(i, out List<StaticItem> hl) ? hl : NoStatics;
                    if (!isWater && !isShore)
                    {
                        int lz = map.LandZ(x, y);
                        if (here.Any(st => IsWaterItem(st.Id) && st.Z < lz))
                        {
                            Add("Wasser-Static unter dem Land (alte Küste)", x, y);
                        }
                        continue;
                    }
                    if (isShore)
                    {
                        shore++;
                    }
                    else
                    {
                        water++;
                    }
                    string kind = isShore ? "Uferkachel" : "Meer";
                    if (wantLand.TryGetValue(i, out LandChange lc))
                    {
                        if (lc.NewZ != lc.OldZ)
                        {
                            Add($"{kind}: Höhe ({(isShore ? "Ecken-Modell" : "Meeresboden / Wasser")})", x, y);
                        }
                        if (lc.NewId != lc.OldId)
                        {
                            Add($"{kind}: Textur", x, y);
                        }
                    }
                    var have = here.Where(st => IsWaterItem(st.Id)).Select(st => (st.Id, st.Z)).OrderBy(v => v).ToList();
                    var want = (added.TryGetValue(i, out var a) ? a : new List<StaticItem>()).Where(st => IsWaterItem(st.Id)).Select(st => (st.Id, st.Z)).OrderBy(v => v).ToList();
                    if (!have.SequenceEqual(want))
                    {
                        Add(have.Count == 0 ? $"{kind}: Wasser-Static fehlt" : want.Count == 0 ? $"{kind}: Wasser-Static zu viel" :
                            have.Count != want.Count ? $"{kind}: Anzahl Wasser-Statics" : $"{kind}: falsches Randstück / falsche Höhe", x, y);
                    }
                    if (isShore && s.ClearPlants && here.Any(st => !IsWaterItem(st.Id) && IsDeco(st.Id)))
                    {
                        Add("Uferkachel: Deko / Pflanze darauf", x, y);
                    }
                }
            }
            return (problems, where, shore, water);
        }

        /// <summary>Text grid around a point: land height / tile and the water static of every cell (for reports).</summary>
        public static string Grid(MapData map, int cx, int cy, int r, string title)
        {
            var sb = new StringBuilder();
            sb.AppendLine(title + $" – um ({cx}, {cy}); je Zelle: Land-Z / Wasser-Static (letzte 2 Hex) @ Z, '.' = keins");
            for (int y = cy - r; y <= cy + r; y++)
            {
                sb.Append($"{y,5}: ");
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= map.Width || y >= map.Height)
                    {
                        continue;
                    }
                    var ws = map.StaticsAt(x, y).Where(st => IsWaterItem(st.Id)).ToList();
                    string w = ws.Count == 0 ? "." : string.Join("+", ws.Select(st => $"{Orig(st.Id) & 0xFF:x2}@{st.Z}"));
                    sb.Append($"{map.LandZ(x, y),4}/{w,-9}");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>Value of the land ring right behind the shore cell (ring 2 from the water; 0 without land rings).</summary>
        public static int RingShoreOffset(CoastStyle s)
        {
            RingProfile ring = string.IsNullOrWhiteSpace(s.LandRings) ? null : RingProfile.Load(s.LandRings);
            if (ring == null)
            {
                return 0;
            }
            List<int> values = ring.Values();
            int idx = 1 / Math.Max(1, ring.RowsPerRing);
            return idx < values.Count ? values[idx] : 0;
        }

        /// <summary>Land rings of the style first (wedge), then the coast. Returns the report lines.</summary>
        public static string Build(MapData map, Rectangle area, CoastStyle s, bool[] waterCells = null, HashSet<int> mask = null)
        {
            string ringReport = string.Empty;
            RingProfile ring = string.IsNullOrWhiteSpace(s.LandRings) ? null : RingProfile.Load(s.LandRings);
            if (ring != null)
            {
                ring.Mode = RingMode.CoastLand;
                var r = ring.Plan(map, area, mask);
                map.Apply(r.statics, r.land);
                ringReport = r.report + " · ";
            }
            else if (!string.IsNullOrWhiteSpace(s.LandRings))
            {
                ringReport = $"Ring-Profil '{s.LandRings}' nicht gefunden · ";
            }
            var (statics, land, _, report) = Plan(map, area, s, waterCells);
            map.Apply(statics, land);
            return ringReport + report;
        }

        /// <summary>The whole map (compiler step).</summary>
        public static string ApplyAll(MapData map, CoastStyle s, bool[] waterCells = null) => "Küste: " + Build(map, new Rectangle(0, 0, map.Width, map.Height), s, waterCells);
    }
}
