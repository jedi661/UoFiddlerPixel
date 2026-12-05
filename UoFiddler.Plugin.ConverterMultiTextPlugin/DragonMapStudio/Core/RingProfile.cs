// /***************************************************************************
//  *
//  * Dragon Map Studio – ring profile: heights in rings around an edge, defined in a file (DragonData\Ringprofile\*.txt).
//  *   Coast (land)  : rings on the land from the water inwards – the coast sinks like a wedge towards the sea
//  *                   (ring 1 = the row at the water, ring 2 the row behind it …).
//  *   Coast (sea)   : rings on the sea bed from the shore outwards (sea bed falling in steps).
//  *   Region        : rings inside the region from its edge inwards – a mountain rising from the grass height,
//  *                   a plateau, a crater (negative values) …
//  * The region is the drawn mask (lasso / magic wand), else the marked rectangle; optionally only cells with given textures.
//  * The height of a ring = reference + its value; the reference is the most common height just outside the rings (coast: the
//  * land behind the last ring; region: the land around the region) or a fixed height.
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
    public enum RingMode
    {
        [Description("Küste – Land: Ringe vom Wasser ins Land (Keil zum Meer)")] CoastLand,
        [Description("Küste – Meer: Ringe vom Ufer hinaus aufs Meer (Meeresboden in Stufen)")] CoastSea,
        [Description("Region: Ringe vom Rand der Region nach innen (Berg, Plateau, Krater)")] Region
    }

    public enum RingApply
    {
        [Description("Setzen: jede Kachel bekommt genau die Ring-Höhe")] Set,
        [Description("Nur senken: höher liegende Kacheln kommen herunter (Küsten-Keil)")] LowerOnly,
        [Description("Nur heben: tiefer liegende Kacheln kommen herauf (Berg)")] RaiseOnly
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class RingProfile
    {
        [Category("1 Profil"), DisplayName("Name")] public string Name { get; set; } = "Kueste-Keil";
        [Category("1 Profil"), DisplayName("Beschreibung")] public string Note { get; set; } = "Küste fällt in 4 Ringen zum Meer ab.";

        [Category("2 Ringe"), DisplayName("Art"), Description("Wo die Ringe liegen.")] public RingMode Mode { get; set; } = RingMode.CoastLand;

        [Category("2 Ringe"), DisplayName("Anzahl Ringe"), Description("Wird nur benutzt, wenn 'Höhen je Ring' leer ist: so viele Ringe, jeder um 'Stufe je Ring' anders.")]
        public int Rings { get; set; } = 4;

        [Category("2 Ringe"), DisplayName("Stufe je Ring"), Description("Höhen-Unterschied von Ring zu Ring (Küste: z. B. 2 → Ring 1 = −8, Ring 2 = −6 … ; Berg: z. B. 5 → +5, +10, …).")]
        public int Step { get; set; } = 2;

        [Category("2 Ringe"), DisplayName("Reihen je Ring"), Description("Wie viele Reihen (Kacheln) breit ein Ring ist.")]
        public int RowsPerRing { get; set; } = 1;

        [Category("2 Ringe"), DisplayName("Höhen je Ring"), Description("Frei: Wert je Ring vom Rand aus, mit Leerzeichen, z. B. '-8 -6 -4 -2' (Küste) oder '4 9 15 22 30' (Berg). '3x-2' = dreimal −2. Leer = Anzahl × Stufe.")]
        public string Heights { get; set; } = string.Empty;

        [Category("3 Höhe"), DisplayName("Bezug"), Description("Leer = die häufigste Höhe gleich hinter den Ringen (Küste: das Land dahinter; Region: das Land um die Region). Eine Zahl = feste Höhe.")]
        public string Reference { get; set; } = string.Empty;

        [Category("3 Höhe"), DisplayName("Anwenden"), Description("Setzen / nur senken / nur heben.")] public RingApply Apply { get; set; } = RingApply.LowerOnly;

        [Category("3 Höhe"), DisplayName("Statics mitnehmen"), Description("Pflanzen, Deko und Bauten gehen mit dem Land (Wasser-Statics bleiben).")] public bool MoveStatics { get; set; } = true;

        [Category("4 Region"), DisplayName("Nur Texturen"), Description("Leer = alle Kacheln der Auswahl. Sonst nur Kacheln mit diesen Land-IDs (z. B. Fels 022c-023c für Berge, Sand 0016-0019 für Strand); Bereiche mit '-'.")]
        public string Textures { get; set; } = string.Empty;

        public override string ToString() => $"{Name}: {Mode}, {string.Join(" ", Values())}";

        /// <summary>Reference height of the last Plan (the coast builder keeps the water there).</summary>
        [Browsable(false)]
        public int LastReference { get; private set; }

        /// <summary>Value of every ring from the edge (ring 1 first).</summary>
        public List<int> Values()
        {
            var list = new List<int>();
            foreach (string token in (Heights ?? string.Empty).Split(new[] { ' ', ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] rep = token.Split('x', 'X', '*');
                if (rep.Length == 2 && int.TryParse(rep[0], out int count) && int.TryParse(rep[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                {
                    list.AddRange(Enumerable.Repeat(v, Math.Clamp(count, 0, 200)));
                }
                else if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int one))
                {
                    list.Add(one);
                }
            }
            if (list.Count == 0)
            {
                int n = Math.Clamp(Rings, 0, 200);
                for (int k = 0; k < n; k++)
                {
                    // coast: deepest at the water (ring 1), back to 0 inland; region: rising inwards
                    list.Add(Mode == RingMode.Region ? (k + 1) * Step : -(n - k) * Step);
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ files

        public static string Folder => StudioPaths.DataFolder == null ? null : Path.Combine(StudioPaths.DataFolder, "Ringprofile");

        private static IEnumerable<PropertyInfo> Props => typeof(RingProfile).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite);

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("// Ring-Profil für Dragon Map Studio / WorldForge: Höhen in Ringen um eine Kante. Schlüssel = Wert.");
            foreach (PropertyInfo p in Props)
            {
                string label = p.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
                sb.AppendLine($"{p.Name} = {Convert.ToString(p.GetValue(this), CultureInfo.InvariantCulture)}" + (label != null ? $"    // {label}" : string.Empty));
            }
            return sb.ToString();
        }

        public static RingProfile FromText(string text)
        {
            var r = new RingProfile();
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
                    p.SetValue(r, p.PropertyType == typeof(string) ? v : p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, v, true) : Convert.ChangeType(v, p.PropertyType, CultureInfo.InvariantCulture));
                }
                catch (Exception)
                {
                    // keep the default
                }
            }
            return r;
        }

        public static List<string> Names()
        {
            string f = Folder;
            return f == null || !Directory.Exists(f) ? new List<string>() : Directory.GetFiles(f, "*.txt").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToList();
        }

        public static RingProfile Load(string name)
        {
            string f = Folder == null || string.IsNullOrWhiteSpace(name) ? null : Path.Combine(Folder, name + ".txt");
            return f == null || !File.Exists(f) ? null : FromText(File.ReadAllText(f));
        }

        public string Save()
        {
            string folder = Folder ?? throw new InvalidOperationException("DragonData-Ordner nicht gefunden.");
            Directory.CreateDirectory(folder);
            string safe = string.Concat((Name ?? "Ringprofil").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ' ' ? '_' : ch));
            string path = Path.Combine(folder, safe + ".txt");
            File.WriteAllText(path, ToText(), new UTF8Encoding(true));
            return path;
        }

        // ------------------------------------------------------------------ apply

        private static readonly (int dx, int dy)[] Around = { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) };

        private static bool IsWaterLand(ushort id)
        {
            if ((id >= 0xA8 && id <= 0xAB) || id == 0x136 || id == 0x137)
            {
                return true;
            }
            try
            {
                return UoArtCache.LandIsWet(id);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsWaterItem(ushort id)
        {
            if (id >= 0x1796 && id <= 0x17B2)
            {
                return true;
            }
            try
            {
                return UoArtCache.ItemIsWet(id);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Water cell: water land tile or a water static above the ground (sea bed).</summary>
        public static bool IsWaterCell(MapData map, int x, int y)
        {
            if (IsWaterLand(map.LandId(x, y)))
            {
                return true;
            }
            int z = map.LandZ(x, y);
            return map.StaticsAt(x, y).Any(st => st.Z > z && IsWaterItem(st.Id));
        }

        /// <summary>
        /// Changes for the rings inside 'area' (only cells of 'mask' when given). One undo step.
        /// 'waterCells' (map sized): the water as the coast builder sees it – after a build the shore cells carry edge pieces of
        /// the water and would count as water, the rings would move one row inland with every new build.
        /// </summary>
        public (List<StaticChange> statics, List<LandChange> land, int tiles, string report) Plan(MapData map, Rectangle area, HashSet<int> mask = null, bool[] waterCells = null)
        {
            int W = map.Width, H = map.Height;
            area = Rectangle.Intersect(area, new Rectangle(0, 0, W, H));
            List<int> values = Values();
            int perRing = Math.Max(1, RowsPerRing);
            int reach = values.Count * perRing;
            var statics = new List<StaticChange>();
            var land = new List<LandChange>();
            if (values.Count == 0 || area.IsEmpty)
            {
                return (statics, land, 0, "keine Ringe");
            }
            HashSet<ushort> textures = string.IsNullOrWhiteSpace(Textures) ? null : new HashSet<ushort>(CoastBuilder.ParseRange(Textures));
            Rectangle wide = Rectangle.Intersect(Rectangle.Inflate(area, reach + 2, reach + 2), new Rectangle(0, 0, W, H));
            int w = wide.Width, h = wide.Height;

            // inside = the cells the rings are measured in; the edge is where inside meets outside
            var water = new bool[w * h];
            var inside = new bool[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int mx = wide.X + x, my = wide.Y + y, i = y * w + x;
                    water[i] = waterCells != null ? waterCells[my * W + mx] : IsWaterCell(map, mx, my);
                    bool sel = (mask == null || mask.Contains(my * W + mx)) && (textures == null || textures.Contains(map.LandId(mx, my)));
                    inside[i] = Mode == RingMode.CoastLand ? !water[i] && sel : Mode == RingMode.CoastSea ? water[i] && sel : sel && area.Contains(mx, my);
                }
            }
            bool Edge(int i)
            {
                int x = i % w, y = i / w;
                foreach (var (dx, dy) in Around)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                    {
                        continue;
                    }
                    int n = ny * w + nx;
                    bool other = Mode == RingMode.CoastLand ? water[n] : Mode == RingMode.CoastSea ? !water[n] : !inside[n];
                    if (other)
                    {
                        return true;
                    }
                }
                return false;
            }
            var dist = new int[w * h];
            var queue = new Queue<int>();
            for (int i = 0; i < w * h; i++)
            {
                if (inside[i] && Edge(i))
                {
                    dist[i] = 1;
                    queue.Enqueue(i);
                }
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % w, y = i / w;
                if (dist[i] > reach)
                {
                    continue;
                }
                foreach (var (dx, dy) in Around)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && inside[ny * w + nx] && dist[ny * w + nx] == 0)
                    {
                        dist[ny * w + nx] = dist[i] + 1;
                        queue.Enqueue(ny * w + nx);
                    }
                }
            }

            // reference: fixed, or the most common height just behind the last ring (coast) / around the region
            int? fixedRef = int.TryParse(Reference?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fr) ? fr : (int?)null;
            int refZ = fixedRef ?? 0;
            if (fixedRef == null)
            {
                var count = new Dictionary<int, int>();
                for (int i = 0; i < w * h; i++)
                {
                    int x = i % w, y = i / w;
                    bool take = Mode == RingMode.Region
                        ? !inside[i] && !water[i] && Around.Any(d => x + d.dx >= 0 && y + d.dy >= 0 && x + d.dx < w && y + d.dy < h && inside[(y + d.dy) * w + x + d.dx])
                        : Mode == RingMode.CoastLand ? inside[i] && dist[i] == reach + 1
                        : !inside[i] && !water[i];
                    if (take && area.Contains(wide.X + x, wide.Y + y))
                    {
                        int z = map.LandZ(wide.X + x, wide.Y + y);
                        count.TryGetValue(z, out int c);
                        count[z] = c + 1;
                    }
                }
                refZ = count.Count == 0 ? 0 : count.OrderByDescending(k => k.Value).ThenBy(k => k.Key).First().Key;
            }
            LastReference = refZ;

            int changed = 0;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    int li = (y - wide.Y) * w + x - wide.X;
                    int d = dist[li];
                    if (!inside[li] || d == 0 || d > reach)
                    {
                        continue;
                    }
                    int target = refZ + values[(d - 1) / perRing];
                    int i = y * W + x;
                    int z = map.Z[i];
                    int nz = Apply == RingApply.LowerOnly ? Math.Min(z, target) : Apply == RingApply.RaiseOnly ? Math.Max(z, target) : target;
                    nz = Math.Clamp(nz, -128, 127);
                    if (nz == z)
                    {
                        continue;
                    }
                    land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = map.Tiles[i], NewZ = (sbyte)nz });
                    changed++;
                    if (MoveStatics)
                    {
                        int dz = nz - z;
                        statics.AddRange(map.StaticsAt(x, y).Where(st => !IsWaterItem(st.Id)).ToList().Select(st => MapData.Modify(st, a => a.Z = Math.Clamp(a.Z + dz, -128, 127))));
                    }
                }
            }
            string report = $"Ring-Profil '{Name}' ({Mode}): {values.Count} Ringe à {perRing} Reihe(n), Bezug {refZ}{(fixedRef == null ? " (gemessen)" : string.Empty)}, Werte {string.Join(" ", values)} → {changed:N0} Kacheln";
            return (statics, land, changed, report);
        }
    }
}
