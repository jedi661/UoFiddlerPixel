/***************************************************************************
 *
 * MultiEditor – castle construction kit ("Burg-Baukasten")
 *   CastleStyle:   the building parts (walls, windows, floors, battlements, stairs, roofs, entrance steps)
 *                  – defaults taken from the classic castle multis 0x4C / 0x54, or learned from any multi
 *   CastleOptions: size of the curtain wall, towers, gatehouse, keep
 *   CastleBuilder: builds the castle from these parts (cell coordinates from 0,0, X east, Y south)
 *
 * Structure seen in the classic castles:
 *   foundation 0x0750 (height 5) at z 0 under everything, walls start at z 5,
 *   one storey = 22 (walls 0x0080 at z 5, 27, 49 …), windows 0x008D in north/south walls, 0x008F in west/east walls,
 *   floors 0x07BE inside, flat roof 0x0584, on the outer line a ring of battlements:
 *   NW 0x02CE, NE 0x02D4, SW 0x02D1, SE 0x02CF, north 0x02D0/0x02D6, south 0x02D7/0x02D2, west 0x02D8/0x02D3, east 0x02D5/0x02D9,
 *   stairs 0x0751 (rising to the north) / 0x0753 (rising to the south) in steps of 5 on blocks 0x0750,
 *   gable roof 0x0597 (west slope) / 0x0596 (east slope) / 0x0595 (ridge), 3 higher per cell,
 *   entrance steps 0x0764 0x0768 0x075E (upper row) and 0x075B 0x0751 0x075A (lower row).
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ultima;
using UoFiddler.Controls.Classes;

namespace UoFiddler.Plugin.MultiEditor.Classes
{
    /// <summary>
    /// Shows tile ids as hex (0x0080) in the property grid and accepts hex or decimal input
    /// </summary>
    public sealed class HexIdConverter : Int32Converter
    {
        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is int i)
            {
                return i > 0 ? $"0x{i:X4}" : "0 (keins)";
            }

            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                s = s.Trim();
                int space = s.IndexOf(' ');
                if (space > 0)
                {
                    s = s.Substring(0, space);
                }

                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    return int.Parse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                }

                return int.Parse(s, CultureInfo.InvariantCulture);
            }

            return base.ConvertFrom(context, culture, value);
        }
    }

    public enum CastlePart
    {
        Foundation,
        Courtyard,
        Wall,
        Window,
        Floor,
        Walk,
        Roof,
        Battlement,
        Stair,
        Gable,
        Entrance,
        Gate
    }

    public sealed class CastleStyle
    {
        private const string CatBase = "1 Grund";
        private const string CatWall = "2 Mauern / Böden";
        private const string CatCren = "3 Zinnen";
        private const string CatStair = "4 Treppen";
        private const string CatRoof = "5 Dach";
        private const string CatEntry = "6 Eingang";
        private const string CatExtra = "7 Besonderheiten";

        [Category(CatBase), DisplayName("Name")]
        [En("1 Base", "Name")]
        public string Name { get; set; } = "Standard (Burg 0x54 / 0x4C)";

        [Category(CatBase), DisplayName("Fundament"), Description("Liegt bei z 0 unter allem (Hof, Mauern, Türme)."), TypeConverter(typeof(HexIdConverter))]
        [En("1 Base", "Foundation", "Lies at z 0 under everything (courtyard, walls, towers).")]
        public int Foundation { get; set; } = 0x0750;

        [Category(CatBase), DisplayName("Fundament-Höhe"), Description("Darauf beginnen die Mauern (klassisch 5).")]
        [En("1 Base", "Foundation height", "The walls start on top of it (classic 5).")]
        public int FoundationHeight { get; set; } = 5;

        [Category(CatBase), DisplayName("Stockwerk-Höhe"), Description("Abstand der Stockwerke (klassisch 22: Mauern bei z 5, 27, 49 …).")]
        [En("1 Base", "Storey height", "Distance of the storeys (classic 22: walls at z 5, 27, 49 …).")]
        public int StoreyHeight { get; set; } = 22;

        [Category(CatBase), DisplayName("Hof-Boden"), Description("Boden im offenen Hof bei z 0 (gleich Fundament = durchgehend)."), TypeConverter(typeof(HexIdConverter))]
        [En("1 Base", "Courtyard floor", "Floor of the open courtyard at z 0 (same as foundation = continuous).")]
        public int Courtyard { get; set; } = 0x0750;

        [Category(CatWall), DisplayName("Mauer"), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Wall")]
        public int Wall { get; set; } = 0x0080;

        [Category(CatWall), DisplayName("Fenster in Nord-/Süd-Mauer"), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Window in north / south wall")]
        public int WindowNS { get; set; } = 0x008D;

        [Category(CatWall), DisplayName("Fenster in West-/Ost-Mauer"), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Window in west / east wall")]
        public int WindowWE { get; set; } = 0x008F;

        [Category(CatWall), DisplayName("Boden innen"), Description("Böden der oberen Stockwerke in Türmen und Burgfried."), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Inner floor", "Floors of the upper storeys in towers and keep.")]
        public int Floor { get; set; } = 0x07BE;

        [Category(CatWall), DisplayName("Wehrgang-Boden"), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Wall walk floor")]
        public int WalkFloor { get; set; } = 0x0584;

        [Category(CatWall), DisplayName("Flachdach"), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Flat roof")]
        public int RoofFlat { get; set; } = 0x0584;

        [Category(CatCren), DisplayName("Ecke NW"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "Corner NW")]
        public int CrenelNW { get; set; } = 0x02CE;

        [Category(CatCren), DisplayName("Ecke NO"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "Corner NE")]
        public int CrenelNE { get; set; } = 0x02D4;

        [Category(CatCren), DisplayName("Ecke SW"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "Corner SW")]
        public int CrenelSW { get; set; } = 0x02D1;

        [Category(CatCren), DisplayName("Ecke SO"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "Corner SE")]
        public int CrenelSE { get; set; } = 0x02CF;

        [Category(CatCren), DisplayName("Nord 1"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "North 1")]
        public int CrenelN1 { get; set; } = 0x02D0;

        [Category(CatCren), DisplayName("Nord 2"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "North 2")]
        public int CrenelN2 { get; set; } = 0x02D6;

        [Category(CatCren), DisplayName("Süd 1"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "South 1")]
        public int CrenelS1 { get; set; } = 0x02D7;

        [Category(CatCren), DisplayName("Süd 2"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "South 2")]
        public int CrenelS2 { get; set; } = 0x02D2;

        [Category(CatCren), DisplayName("West 1"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "West 1")]
        public int CrenelW1 { get; set; } = 0x02D8;

        [Category(CatCren), DisplayName("West 2"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "West 2")]
        public int CrenelW2 { get; set; } = 0x02D3;

        [Category(CatCren), DisplayName("Ost 1"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "East 1")]
        public int CrenelE1 { get; set; } = 0x02D5;

        [Category(CatCren), DisplayName("Ost 2"), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "East 2")]
        public int CrenelE2 { get; set; } = 0x02D9;

        [Category(CatStair), DisplayName("Treppe steigt nach Norden"), TypeConverter(typeof(HexIdConverter))]
        [En("4 Stairs", "Stair rising to the north")]
        public int StairNorth { get; set; } = 0x0751;

        [Category(CatStair), DisplayName("Treppe steigt nach Süden"), TypeConverter(typeof(HexIdConverter))]
        [En("4 Stairs", "Stair rising to the south")]
        public int StairSouth { get; set; } = 0x0753;

        [Category(CatStair), DisplayName("Treppen-Block (darunter)"), Description("0 = Stufen ohne Unterbau."), TypeConverter(typeof(HexIdConverter))]
        [En("4 Stairs", "Stair block (below)", "0 = steps without blocks below.")]
        public int StairBlock { get; set; } = 0x0750;

        [Category(CatStair), DisplayName("Stufen-Höhe")]
        [En("4 Stairs", "Step height")]
        public int StepHeight { get; set; } = 5;

        [Category(CatRoof), DisplayName("Giebel West-Seite"), Description("Steigt nach Osten."), TypeConverter(typeof(HexIdConverter))]
        [En("5 Roof", "Gable west side", "Rises to the east.")]
        public int GableWest { get; set; } = 0x0597;

        [Category(CatRoof), DisplayName("Giebel Ost-Seite"), Description("Steigt nach Westen."), TypeConverter(typeof(HexIdConverter))]
        [En("5 Roof", "Gable east side", "Rises to the west.")]
        public int GableEast { get; set; } = 0x0596;

        [Category(CatRoof), DisplayName("First"), TypeConverter(typeof(HexIdConverter))]
        [En("5 Roof", "Ridge")]
        public int GableRidge { get; set; } = 0x0595;

        [Category(CatRoof), DisplayName("Giebel-Steigung"), Description("Höher je Feld (klassisch 3).")]
        [En("5 Roof", "Gable rise", "Higher per cell (classic 3).")]
        public int GableStep { get; set; } = 3;

        [Category(CatEntry), DisplayName("Obere Stufe links"), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Upper step left")]
        public int EntryUpperLeft { get; set; } = 0x0764;

        [Category(CatEntry), DisplayName("Obere Stufe Mitte"), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Upper step middle")]
        public int EntryUpperMid { get; set; } = 0x0768;

        [Category(CatEntry), DisplayName("Obere Stufe rechts"), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Upper step right")]
        public int EntryUpperRight { get; set; } = 0x075E;

        [Category(CatEntry), DisplayName("Untere Stufe links"), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Lower step left")]
        public int EntryLowerLeft { get; set; } = 0x075B;

        [Category(CatEntry), DisplayName("Untere Stufe Mitte"), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Lower step middle")]
        public int EntryLowerMid { get; set; } = 0x0751;

        [Category(CatEntry), DisplayName("Untere Stufe rechts"), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Lower step right")]
        public int EntryLowerRight { get; set; } = 0x075A;

        [Category(CatEntry), DisplayName("Tor (Fallgitter)"), Description("Wird über die Durchfahrt an die Außenseite gesetzt. 0 = offene Durchfahrt."), TypeConverter(typeof(HexIdConverter))]
        [En("6 Entrance", "Gate (portcullis)", "Placed over the passage on the outer side. 0 = open passage.")]
        public int Gate { get; set; }

        [Category(CatBase), DisplayName("Hof-Varianten"), Description("Zufällig gemischte Hofkacheln, z.B. 0x050F-0x0514 (leer = nur „Hof-Boden“).")]
        [En("1 Base", "Courtyard variants", "Courtyard tiles mixed by chance, e.g. 0x050F-0x0514 (empty = only \"Courtyard floor\").")]
        public string CourtyardVariants { get; set; } = string.Empty;

        [Category(CatWall), DisplayName("Boden-Varianten"), Description("Zufällig gemischte Bodenkacheln innen, z.B. 0x050F-0x0514 (leer = nur „Boden innen“).")]
        [En("2 Walls / floors", "Floor variants", "Inner floor tiles mixed by chance, e.g. 0x050F-0x0514 (empty = only \"Inner floor\").")]
        public string FloorVariants { get; set; } = string.Empty;

        [Category(CatWall), DisplayName("Fenster Nord/Süd 2. Teil"), Description("Zweiteiliges Fenster: dieses Teil kommt östlich daneben (0 = einteilig)."), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Window north / south 2nd part", "Two-part window: this part goes east of it (0 = one part).")]
        public int WindowNS2 { get; set; }

        [Category(CatWall), DisplayName("Fenster West/Ost 2. Teil"), Description("Zweiteiliges Fenster: dieses Teil kommt südlich daneben (0 = einteilig)."), TypeConverter(typeof(HexIdConverter))]
        [En("2 Walls / floors", "Window west / east 2nd part", "Two-part window: this part goes south of it (0 = one part).")]
        public int WindowWE2 { get; set; }

        [Category(CatCren), DisplayName("Zinnen eingerückt"), Description("0 = Zinnen auf der Außenkante, 1 = ein Feld nach innen auf das Dach (wie Festung 0xAE). Gilt für Türme, Torhaus und Burgfried.")]
        [En("3 Battlements", "Battlements inset", "0 = on the outer edge, 1 = one cell inside on the roof (like fortress 0xAE). For towers, gatehouse and keep.")]
        public int CrenelInset { get; set; }

        [Category(CatCren), DisplayName("Eckpfosten"), Description("Pfosten auf den vier Dachecken (0 = keine)."), TypeConverter(typeof(HexIdConverter))]
        [En("3 Battlements", "Corner posts", "Posts on the four roof corners (0 = none).")]
        public int CrenelPost { get; set; }

        [Category(CatRoof), DisplayName("Giebel Nord-Seite"), Description("Steigt nach Süden – für Dächer mit First von West nach Ost (0 = immer First Nord–Süd)."), TypeConverter(typeof(HexIdConverter))]
        [En("5 Roof", "Gable north side", "Rises to the south – for roofs with the ridge west to east (0 = ridge always north to south).")]
        public int GableNorth { get; set; }

        [Category(CatRoof), DisplayName("Giebel Süd-Seite"), Description("Steigt nach Norden."), TypeConverter(typeof(HexIdConverter))]
        [En("5 Roof", "Gable south side", "Rises to the north.")]
        public int GableSouth { get; set; }

        [Category(CatRoof), DisplayName("First West–Ost"), TypeConverter(typeof(HexIdConverter))]
        [En("5 Roof", "Ridge west to east")]
        public int GableRidgeX { get; set; }

        [Category(CatRoof), DisplayName("Dach-Überstand Ost/Süd"), Description("Das Dach reicht so viele Felder über die Ost- bzw. Südmauer (0xAE: 1).")]
        [En("5 Roof", "Roof overhang east / south", "The roof reaches this many cells over the east / south wall (0xAE: 1).")]
        public int GableOverhang { get; set; }

        [Category(CatExtra), DisplayName("Strebepfeiler"), Description("Pfeiler außen an der Wehrmauer und am Burgfried (0 = keine)."), TypeConverter(typeof(HexIdConverter))]
        [En("7 Extras", "Buttress", "Pillars outside the curtain wall and the keep (0 = none).")]
        public int Buttress { get; set; }

        [Category(CatExtra), DisplayName("Strebepfeiler alle … Felder")]
        [En("7 Extras", "Buttress every … cells")]
        public int ButtressEvery { get; set; } = 5;

        /// <summary>
        /// The fortress of multi 0xAE: cobble floor 0x050F-0x0514, wall 0x0081, window pairs, battlements 0x02C7-0x02CD one cell inside
        /// the roof, slate gable roofs in both directions, stairs 0x071F on blocks 0x071E, buttresses 0x0080, storey 20
        /// </summary>
        public static CastleStyle Fortress()
        {
            return new CastleStyle
            {
                Name = FortressName,
                Foundation = 0x050F, FoundationHeight = 0, StoreyHeight = 20,
                Courtyard = 0x050F, CourtyardVariants = "0x050F-0x0514",
                Wall = 0x0081, WindowNS = 0x0086, WindowNS2 = 0x008A, WindowWE = 0x0087, WindowWE2 = 0x008B,
                Floor = 0x050F, FloorVariants = "0x050F-0x0514", WalkFloor = 0x050F, RoofFlat = 0x057F,
                CrenelNW = 0, CrenelNE = 0x02CD, CrenelSW = 0x02CB, CrenelSE = 0x02C9,
                CrenelN1 = 0x02C8, CrenelN2 = 0x02C8, CrenelS1 = 0x02CA, CrenelS2 = 0x02CA,
                CrenelW1 = 0x02C7, CrenelW2 = 0x02C7, CrenelE1 = 0x02CC, CrenelE2 = 0x02CC,
                CrenelInset = 1, CrenelPost = 0x02C9,
                StairNorth = 0x071F, StairSouth = 0, StairBlock = 0x071E, StepHeight = 5,
                GableWest = 0x217B, GableEast = 0x2179, GableRidge = 0x0595,
                GableNorth = 0x217E, GableSouth = 0x217C, GableRidgeX = 0x05A1, GableStep = 3, GableOverhang = 1,
                EntryUpperLeft = 0, EntryUpperMid = 0, EntryUpperRight = 0, EntryLowerLeft = 0, EntryLowerMid = 0, EntryLowerRight = 0,
                Buttress = 0x0080, ButtressEvery = 5
            };
        }

        public const string FortressName = "Festung (Multi 0xAE)";

        private static readonly Dictionary<string, int[]> _variantCache = new Dictionary<string, int[]>();

        [ThreadStatic]
        internal static int Seed;

        /// <summary>
        /// Id list like "0x050F-0x0514, 0x0709" (ranges, hex or decimal)
        /// </summary>
        public static int[] ParseIds(string text)
        {
            text ??= string.Empty;
            lock (_variantCache)
            {
                if (_variantCache.TryGetValue(text, out int[] cached))
                {
                    return cached;
                }

                var ids = new List<int>();
                foreach (string part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] range = part.Split('-');
                    if (range.Length == 2 && TryId(range[0], out int a) && TryId(range[1], out int b) && b >= a && b - a < 256)
                    {
                        for (int i = a; i <= b; ++i)
                        {
                            ids.Add(i);
                        }
                    }
                    else if (TryId(part, out int one))
                    {
                        ids.Add(one);
                    }
                }

                int[] result = ids.Where(i => i > 1).ToArray();
                _variantCache[text] = result;
                return result;
            }
        }

        private static bool TryId(string s, out int id)
        {
            s = s.Trim();
            return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id)
                : int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
        }

        /// <summary>
        /// A variant for this cell (always the same for the same cell and seed)
        /// </summary>
        internal static int Pick(string variants, int fallback, int x, int y, int z)
        {
            int[] ids = ParseIds(variants);
            if (ids.Length == 0)
            {
                return fallback;
            }

            unchecked
            {
                uint h = (uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ (Seed * 2654435761));
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return ids[h % (uint)ids.Length];
            }
        }

        internal int FloorAt(int x, int y, int z) => Pick(FloorVariants, Floor, x, y, z);

        internal int CourtAt(int x, int y) => Pick(CourtyardVariants, Courtyard, x, y, 0);

        internal int WalkAt(int x, int y, int z) => WalkFloor == Floor ? FloorAt(x, y, z) : WalkFloor;

        public CastleStyle Clone()
        {
            return JsonSerializer.Deserialize<CastleStyle>(JsonSerializer.Serialize(this));
        }

        /// <summary>
        /// Groups of parts (the categories of the property grid) for mixing two styles
        /// </summary>
        public static string[] PartGroups => typeof(CastleStyle).GetProperties()
            .Select(p => p.GetCustomAttributes(typeof(CategoryAttribute), true).OfType<CategoryAttribute>().FirstOrDefault()?.Category)
            .Where(c => c != null).Distinct().OrderBy(c => c).ToArray();

        /// <summary>Name of a part group in the current language, without the sort number</summary>
        public static string PartGroupLabel(string group)
        {
            string text = group;
            if (!UiLanguage.German)
            {
                var prop = typeof(CastleStyle).GetProperties().FirstOrDefault(p =>
                    p.GetCustomAttributes(typeof(CategoryAttribute), true).OfType<CategoryAttribute>().FirstOrDefault()?.Category == group);
                text = prop?.GetCustomAttributes(typeof(EnAttribute), true).OfType<EnAttribute>().FirstOrDefault()?.Category ?? group;
            }

            int space = text.IndexOf(' ');
            return space > 0 && char.IsDigit(text[0]) ? text.Substring(space + 1) : text;
        }

        /// <summary>
        /// A new style from two: per group of parts from A (0), from B (1) or by chance (2, one decision per group)
        /// </summary>
        public static CastleStyle Mix(CastleStyle a, CastleStyle b, IDictionary<string, int> choice, Random rnd, string name)
        {
            CastleStyle r = a.Clone();
            var decided = new Dictionary<string, bool>();
            foreach (var prop in typeof(CastleStyle).GetProperties().Where(p => p.CanWrite && p.CanRead && p.Name != nameof(Name)))
            {
                string cat = prop.GetCustomAttributes(typeof(CategoryAttribute), true).OfType<CategoryAttribute>().FirstOrDefault()?.Category ?? string.Empty;
                if (!decided.TryGetValue(cat, out bool fromB))
                {
                    int c = choice != null && choice.TryGetValue(cat, out int v) ? v : 0;
                    fromB = c == 1 || (c == 2 && rnd.Next(2) == 0);
                    decided[cat] = fromB;
                }

                if (fromB)
                {
                    prop.SetValue(r, prop.GetValue(b));
                }
            }

            r.Name = name;
            return r;
        }

        public override string ToString()
        {
            return Name;
        }

        /// <summary>
        /// Learns the parts of a castle from a multi: walls by height, windows by side, battlements by their place on the
        /// outer edge of a layer, floors / roof by layer, stairs and gables by their rising z. Unknown parts keep the basis.
        /// </summary>
        public static CastleStyle Learn(IList<ImportTile> tiles, CastleStyle basis, string name, List<string> report)
        {
            CastleStyle s = (basis ?? new CastleStyle()).Clone();
            s.Name = name;
            List<ImportTile> all = tiles.Where(t => t.Id > 1).ToList();
            if (all.Count == 0)
            {
                report.Add("Keine Teile im Multi.");
                return s;
            }

            // ground layer: the lowest layer with many tiles (single markers or posts below it do not count)
            var layerCount = all.GroupBy(t => t.Z).ToDictionary(g => g.Key, g => g.Count());
            int biggest = layerCount.Values.Max();
            int minZ = layerCount.Where(p => p.Value * 4 >= biggest).Min(p => p.Key);
            var byZ = all.GroupBy(t => t.Z).ToDictionary(g => g.Key, g => new HashSet<(int, int)>(g.Select(t => (t.X, t.Y))));
            var byCell = new HashSet<(int, int, int, int)>(all.Select(t => (t.X, t.Y, t.Z, (int)t.Id)));

            static string H(int id) => $"0x{id:X4}";

            static string Variants(IEnumerable<ImportTile> flat, int main)
            {
                // ids near the main one that are mixed into the same floor (e.g. 0x050F-0x0514)
                var counts = flat.GroupBy(t => (int)t.Id).ToDictionary(g => g.Key, g => g.Count());
                if (!counts.TryGetValue(main, out int mainCount))
                {
                    return string.Empty;
                }

                int[] ids = counts.Where(p => Math.Abs(p.Key - main) <= 16 && p.Value * 10 >= mainCount).Select(p => p.Key).OrderBy(i => i).ToArray();
                if (ids.Length < 2)
                {
                    return string.Empty;
                }

                bool range = ids[ids.Length - 1] - ids[0] == ids.Length - 1;
                return range ? $"0x{ids[0]:X4}-0x{ids[ids.Length - 1]:X4}" : string.Join(",", ids.Select(i => $"0x{i:X4}"));
            }

            // foundation / ground floor
            var groundTiles = all.Where(t => t.Z == minZ && Height(t.Id) < 15).ToList();
            var ground = groundTiles.GroupBy(t => t.Id).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (ground != null && ground.Count() >= 4)
            {
                s.Foundation = ground.Key;
                s.Courtyard = ground.Key;
                s.CourtyardVariants = Variants(groundTiles, ground.Key);
                int lowestWall = all.Where(t => Height(t.Id) >= 15 && t.Z >= minZ).Select(t => t.Z).DefaultIfEmpty(minZ + 5).Min();
                int h = lowestWall - minZ;
                if (h is >= 0 and <= 10)
                {
                    s.FoundationHeight = h;
                }

                report.Add($"Boden unten: {H(s.Foundation)} ({ground.Count()}×{(s.CourtyardVariants.Length > 0 ? ", gemischt " + s.CourtyardVariants : string.Empty)}), Mauern {s.FoundationHeight} darüber");
            }

            // edge class of every tile in its layer
            static int Side(HashSet<(int, int)> layer, int x, int y)
            {
                bool n = !layer.Contains((x, y - 1)), so = !layer.Contains((x, y + 1)), w = !layer.Contains((x - 1, y)), e = !layer.Contains((x + 1, y));
                // 0 inner, 1 N, 2 S, 3 W, 4 E, 5 NW, 6 NE, 7 SW, 8 SE, 9 other
                int c = (n ? 1 : 0) + (so ? 1 : 0) + (w ? 1 : 0) + (e ? 1 : 0);
                if (c == 0)
                {
                    return 0;
                }

                if (c == 1)
                {
                    return n ? 1 : so ? 2 : w ? 3 : 4;
                }

                if (c == 2)
                {
                    if (n && w) return 5;
                    if (n && e) return 6;
                    if (so && w) return 7;
                    if (so && e) return 8;
                }

                return 9;
            }

            var side = new Dictionary<ImportTile, int>();
            foreach (ImportTile t in all)
            {
                side[t] = Side(byZ[t.Z], t.X, t.Y);
            }

            // walls: high tiles; the most common is the wall, the others in a north/south or west/east line are windows
            var high = all.Where(t => Height(t.Id) >= 15 && t.Z >= minZ).ToList();
            var wall = high.GroupBy(t => t.Id).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (wall != null && wall.Count() >= 4)
            {
                s.Wall = wall.Key;
                report.Add($"Mauer: {H(s.Wall)} ({wall.Count()}×)");

                // storey height: distance of stacked walls in one cell
                var diffs = new Dictionary<int, int>();
                foreach (var cell in wall.GroupBy(t => (t.X, t.Y)))
                {
                    int[] zs = cell.Select(t => t.Z).Distinct().OrderBy(z => z).ToArray();
                    for (int i = 1; i < zs.Length; ++i)
                    {
                        int d = zs[i] - zs[i - 1];
                        if (d is >= 15 and <= 40)
                        {
                            diffs[d] = diffs.TryGetValue(d, out int c) ? c + 1 : 1;
                        }
                    }
                }

                if (diffs.Count > 0)
                {
                    s.StoreyHeight = diffs.OrderByDescending(p => p.Value).First().Key;
                    report.Add($"Stockwerk-Höhe: {s.StoreyHeight}");
                }

                // windows: in a line of walls, not forming runs of the same id (those are walls); two-part windows keep their partner
                var wallCells = new HashSet<(int, int, int)>(high.Select(t => (t.X, t.Y, t.Z)));
                var highId = high.GroupBy(t => (t.X, t.Y, t.Z)).ToDictionary(g => g.Key, g => (int)g.First().Id);
                var winNS = new Dictionary<int, int>();
                var winWE = new Dictionary<int, int>();
                var runs = new Dictionary<int, int>();
                var totals = new Dictionary<int, int>();
                foreach (ImportTile t in high.Where(t => t.Id != s.Wall))
                {
                    bool lineX = wallCells.Contains((t.X - 1, t.Y, t.Z)) && wallCells.Contains((t.X + 1, t.Y, t.Z));
                    bool lineY = wallCells.Contains((t.X, t.Y - 1, t.Z)) && wallCells.Contains((t.X, t.Y + 1, t.Z));
                    totals[t.Id] = totals.TryGetValue(t.Id, out int tc) ? tc + 1 : 1;
                    bool run = (highId.TryGetValue((t.X - 1, t.Y, t.Z), out int l) && l == t.Id) || (highId.TryGetValue((t.X + 1, t.Y, t.Z), out int r) && r == t.Id) ||
                               (highId.TryGetValue((t.X, t.Y - 1, t.Z), out int u) && u == t.Id) || (highId.TryGetValue((t.X, t.Y + 1, t.Z), out int dn) && dn == t.Id);
                    if (run)
                    {
                        runs[t.Id] = runs.TryGetValue(t.Id, out int rc) ? rc + 1 : 1;
                    }

                    if (lineX && !lineY)
                    {
                        winNS[t.Id] = winNS.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                    else if (lineY && !lineX)
                    {
                        winWE[t.Id] = winWE.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                }

                bool NoRun(int id) => !runs.TryGetValue(id, out int rc) || rc * 2 < totals[id];

                int Partner(int id, int dx, int dy)
                {
                    var next = high.Where(t => t.Id == id)
                                   .Select(t => highId.TryGetValue((t.X + dx, t.Y + dy, t.Z), out int n) ? n : 0)
                                   .Where(n => n != 0 && n != s.Wall && n != id)
                                   .GroupBy(n => n).OrderByDescending(g => g.Count()).FirstOrDefault();
                    return next != null && next.Count() * 2 >= high.Count(t => t.Id == id) ? next.Key : 0;
                }

                var bestNS = winNS.Where(p => NoRun(p.Key)).OrderByDescending(p => p.Value).FirstOrDefault();
                if (bestNS.Key > 0)
                {
                    s.WindowNS = bestNS.Key;
                    s.WindowNS2 = Partner(bestNS.Key, 1, 0);
                    report.Add($"Fenster Nord/Süd: {H(s.WindowNS)}{(s.WindowNS2 > 0 ? " + " + H(s.WindowNS2) : string.Empty)} ({bestNS.Value}×)");
                }

                var bestWE = winWE.Where(p => NoRun(p.Key)).OrderByDescending(p => p.Value).FirstOrDefault();
                if (bestWE.Key > 0)
                {
                    s.WindowWE = bestWE.Key;
                    s.WindowWE2 = Partner(bestWE.Key, 0, 1);
                    report.Add($"Fenster West/Ost: {H(s.WindowWE)}{(s.WindowWE2 > 0 ? " + " + H(s.WindowWE2) : string.Empty)} ({bestWE.Value}×)");
                }

                // buttresses: high tiles standing alone just outside a wall line, at regular distance
                var lone = high.Where(t => t.Id != s.Wall && !wallCells.Contains((t.X - 1, t.Y, t.Z)) && !wallCells.Contains((t.X + 1, t.Y, t.Z)) &&
                                           !wallCells.Contains((t.X, t.Y - 1, t.Z)) && !wallCells.Contains((t.X, t.Y + 1, t.Z)) &&
                                           (wallCells.Contains((t.X + 1, t.Y + 1, t.Z)) || wallCells.Contains((t.X - 1, t.Y - 1, t.Z)) ||
                                            byCell.Contains((t.X + 1, t.Y, t.Z, s.Wall)) || byCell.Contains((t.X, t.Y + 1, t.Z, s.Wall)) ||
                                            highId.ContainsKey((t.X + 1, t.Y, t.Z + 2)) || highId.ContainsKey((t.X, t.Y + 1, t.Z + 2))))
                               .GroupBy(t => t.Id).OrderByDescending(g => g.Count()).FirstOrDefault();
                if (lone != null && lone.Count() >= 4)
                {
                    s.Buttress = lone.Key;
                    report.Add($"Strebepfeiler: {H(s.Buttress)} ({lone.Count()}×)");
                }
            }

            // stairs: three steps of the same id in a line, each one cell further north / south and one step higher;
            // only the top tile of a cell counts (the blocks below a stair are stacked)
            var occupied = new HashSet<(int, int, int)>(all.Select(t => (t.X, t.Y, t.Z)));
            bool IsTop(int x, int y, int z, int d)
            {
                for (int k = 1; k <= d; ++k)
                {
                    if (occupied.Contains((x, y, z + k)))
                    {
                        return false;
                    }
                }

                return true;
            }

            var stairN = new Dictionary<int, int>();
            var stairS = new Dictionary<int, int>();
            var steps = new Dictionary<int, int>();
            foreach (ImportTile t in all.Where(t => Height(t.Id) < 15 && !IsRoof(t.Id)))
            {
                for (int d = 4; d <= 7; ++d)
                {
                    if (!IsTop(t.X, t.Y, t.Z, d))
                    {
                        break;
                    }

                    foreach (int dir in new[] { -1, 1 })
                    {
                        if (byCell.Contains((t.X, t.Y + dir, t.Z + d, t.Id)) && byCell.Contains((t.X, t.Y + (2 * dir), t.Z + (2 * d), t.Id)) &&
                            IsTop(t.X, t.Y + dir, t.Z + d, d))
                        {
                            Dictionary<int, int> target = dir < 0 ? stairN : stairS;
                            target[t.Id] = target.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                            steps[d] = steps.TryGetValue(d, out int e) ? e + 1 : 1;
                        }
                    }
                }
            }

            // gable: the same id one cell further east, 2..4 higher (west slope) or lower (east slope)
            var gW = new Dictionary<int, int>();
            var gE = new Dictionary<int, int>();
            var gStep = new Dictionary<int, int>();
            foreach (ImportTile t in all.Where(t => t.Z > minZ))
            {
                for (int d = 2; d <= 4; ++d)
                {
                    if (byCell.Contains((t.X + 1, t.Y, t.Z + d, t.Id)) && byCell.Contains((t.X + 2, t.Y, t.Z + (2 * d), t.Id)) && !stairN.ContainsKey(t.Id) && !stairS.ContainsKey(t.Id))
                    {
                        gW[t.Id] = gW.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                        gStep[d] = gStep.TryGetValue(d, out int e) ? e + 1 : 1;
                    }

                    if (byCell.Contains((t.X + 1, t.Y, t.Z - d, t.Id)) && byCell.Contains((t.X + 2, t.Y, t.Z - (2 * d), t.Id)) && !stairN.ContainsKey(t.Id) && !stairS.ContainsKey(t.Id))
                    {
                        gE[t.Id] = gE.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                }
            }

            if (gW.Count > 0 && gE.Count > 0 && gW.OrderByDescending(p => p.Value).First().Key != gE.OrderByDescending(p => p.Value).First().Key)
            {
                s.GableWest = gW.OrderByDescending(p => p.Value).First().Key;
                s.GableEast = gE.OrderByDescending(p => p.Value).First().Key;
                s.GableStep = gStep.OrderByDescending(p => p.Value).First().Key;

                // ridge: between the two slopes, one step higher than both
                var ridge = new Dictionary<int, int>();
                foreach (ImportTile t in all)
                {
                    int d = s.GableStep;
                    if (byCell.Contains((t.X - 1, t.Y, t.Z - d, s.GableWest)) && byCell.Contains((t.X + 1, t.Y, t.Z - d, s.GableEast)))
                    {
                        ridge[t.Id] = ridge.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                }

                if (ridge.Count > 0)
                {
                    s.GableRidge = ridge.OrderByDescending(p => p.Value).First().Key;
                }

                report.Add($"Giebeldach: West {H(s.GableWest)}, Ost {H(s.GableEast)}, First {H(s.GableRidge)}, +{s.GableStep} je Feld");
            }

            // gable with the ridge west–east: the same id one cell further south, higher (north slope) or lower (south slope)
            var gN = new Dictionary<int, int>();
            var gS = new Dictionary<int, int>();
            foreach (ImportTile t in all.Where(t => t.Z > minZ && !stairN.ContainsKey(t.Id) && !stairS.ContainsKey(t.Id)))
            {
                for (int d = 2; d <= 4; ++d)
                {
                    if (byCell.Contains((t.X, t.Y + 1, t.Z + d, t.Id)) && byCell.Contains((t.X, t.Y + 2, t.Z + (2 * d), t.Id)))
                    {
                        gN[t.Id] = gN.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }

                    if (byCell.Contains((t.X, t.Y + 1, t.Z - d, t.Id)) && byCell.Contains((t.X, t.Y + 2, t.Z - (2 * d), t.Id)))
                    {
                        gS[t.Id] = gS.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                }
            }

            if (gN.Count > 0 && gS.Count > 0)
            {
                int n = gN.OrderByDescending(p => p.Value).First().Key;
                int so = gS.OrderByDescending(p => p.Value).First().Key;
                if (n != so && n != s.GableWest && n != s.GableEast)
                {
                    s.GableNorth = n;
                    s.GableSouth = so;
                    var ridge = new Dictionary<int, int>();
                    foreach (ImportTile t in all)
                    {
                        int d = s.GableStep;
                        if (byCell.Contains((t.X, t.Y - 1, t.Z - d, n)) && byCell.Contains((t.X, t.Y + 1, t.Z - d, so)))
                        {
                            ridge[t.Id] = ridge.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                        }
                    }

                    s.GableRidgeX = ridge.Count > 0 ? ridge.OrderByDescending(p => p.Value).First().Key : 0;
                    report.Add($"Giebeldach West–Ost: Nord {H(n)}, Süd {H(so)}, First {H(s.GableRidgeX)}");
                }
            }

            if (stairN.Count > 0)
            {
                s.StairNorth = stairN.OrderByDescending(p => p.Value).First().Key;
                report.Add($"Treppe nach Norden: {H(s.StairNorth)}");
            }

            if (stairS.Count > 0)
            {
                s.StairSouth = stairS.OrderByDescending(p => p.Value).First().Key;
                report.Add($"Treppe nach Süden: {H(s.StairSouth)}");
            }
            else if (stairN.Count > 0)
            {
                s.StairSouth = 0;
                report.Add("Treppen steigen nur nach Norden – im Turm laufen beide Läufe nach Norden.");
            }

            // block under the steps: the id stacked most often directly below a step
            if (stairN.Count > 0)
            {
                int step = s.StairNorth;
                var below = all.Where(t => t.Id != step && byCell.Contains((t.X, t.Y, t.Z + s.StepHeight, step)))
                               .GroupBy(t => (int)t.Id).OrderByDescending(g => g.Count()).FirstOrDefault();
                if (below != null)
                {
                    s.StairBlock = below.Key;
                }
            }

            if (steps.Count > 0)
            {
                s.StepHeight = steps.OrderByDescending(p => p.Value).First().Key;
            }

            // floors / roof: flat tiles above the ground; the top layer with many of them is the roof
            var used = new HashSet<int> { s.Foundation, s.Wall, s.WindowNS, s.WindowWE, s.StairNorth, s.StairSouth, s.GableWest, s.GableEast, s.GableRidge };
            var innerIds = new HashSet<int>(all.GroupBy(t => t.Id).Where(g => g.Count(t => side[t] == 0) * 2 >= g.Count()).Select(g => (int)g.Key));
            var flat = all.Where(t => t.Z > minZ && Height(t.Id) == 0 && !used.Contains(t.Id) && side[t] == 0 && innerIds.Contains(t.Id)).ToList();
            if (flat.Count > 0)
            {
                var layers = flat.GroupBy(t => t.Z).Where(g => g.Count() >= 8).OrderByDescending(g => g.Key).ToList();
                if (layers.Count > 0)
                {
                    s.RoofFlat = layers[0].GroupBy(t => t.Id).OrderByDescending(g => g.Count()).First().Key;
                    s.WalkFloor = s.RoofFlat;
                    var floor = flat.Where(t => t.Id != s.RoofFlat).GroupBy(t => t.Id).OrderByDescending(g => g.Count()).FirstOrDefault();
                    s.Floor = floor?.Key ?? s.RoofFlat;
                    s.FloorVariants = Variants(flat, s.Floor);
                    report.Add($"Boden innen: {H(s.Floor)}{(s.FloorVariants.Length > 0 ? " (gemischt " + s.FloorVariants + ")" : string.Empty)}, Dach / Wehrgang: {H(s.RoofFlat)}");
                }
            }

            used.Add(s.Floor);
            used.Add(s.RoofFlat);

            // battlements: low tiles on top of their cells that form closed rings; the side follows from the ring's box,
            // so rings standing one cell inside the roof are found as well
            used.Add(s.Buttress);
            foreach (int v in ParseIds(s.FloorVariants).Concat(ParseIds(s.CourtyardVariants)))
            {
                used.Add(v);
            }

            var topZ = all.GroupBy(t => (t.X, t.Y)).ToDictionary(g => g.Key, g => g.Max(t => t.Z));
            var candidates = all.Where(t => t.Z > minZ && !used.Contains(t.Id) && Height(t.Id) < 15 && !IsRoof(t.Id) &&
                                            topZ[(t.X, t.Y)] <= t.Z && Height(t.Id) >= 0).ToList();
            var edge = new Dictionary<int, Dictionary<int, int>>();
            var posts = new Dictionary<int, int>();
            int insetVotes = 0, outerVotes = 0;
            foreach (var layer in candidates.GroupBy(t => t.Z))
            {
                var cellId = layer.GroupBy(t => (t.X, t.Y)).ToDictionary(g => g.Key, g => (int)g.First().Id);
                var seen = new HashSet<(int, int)>();
                foreach (var start in cellId.Keys)
                {
                    if (!seen.Add(start))
                    {
                        continue;
                    }

                    var comp = new List<(int x, int y)> { start };
                    for (int k = 0; k < comp.Count; ++k)
                    {
                        for (int dx = -1; dx <= 1; ++dx)
                        {
                            for (int dy = -1; dy <= 1; ++dy)
                            {
                                var n = (comp[k].x + dx, comp[k].y + dy);
                                if (cellId.ContainsKey(n) && seen.Add(n))
                                {
                                    comp.Add(n);
                                }
                            }
                        }
                    }

                    if (comp.Count == 1)
                    {
                        int pid = cellId[start];
                        posts[pid] = posts.TryGetValue(pid, out int pc) ? pc + 1 : 1;
                        continue;
                    }

                    int x0 = comp.Min(c => c.x), x1 = comp.Max(c => c.x), y0 = comp.Min(c => c.y), y1 = comp.Max(c => c.y);
                    if (comp.Count < 6 || x1 - x0 < 2 || y1 - y0 < 2)
                    {
                        continue;
                    }

                    // a ring has (almost) only cells on its box edge
                    if (comp.Count(c => c.x == x0 || c.x == x1 || c.y == y0 || c.y == y1) * 10 < comp.Count * 9)
                    {
                        continue;
                    }

                    if (byZ.TryGetValue(layer.Key, out HashSet<(int, int)> lay))
                    {
                        int mx = (x0 + x1) / 2;
                        if (lay.Contains((mx, y0 - 1)) && lay.Contains((mx, y1 + 1)))
                        {
                            insetVotes++;
                        }
                        else
                        {
                            outerVotes++;
                        }
                    }

                    foreach (var c in comp)
                    {
                        bool n = c.y == y0, so = c.y == y1, w = c.x == x0, e = c.x == x1;
                        int cls = n && w ? 5 : n && e ? 6 : so && w ? 7 : so && e ? 8 : n ? 1 : so ? 2 : w ? 3 : e ? 4 : 0;
                        if (cls == 0)
                        {
                            continue;
                        }

                        if (!edge.TryGetValue(cls, out Dictionary<int, int> d))
                        {
                            edge[cls] = d = new Dictionary<int, int>();
                        }

                        int id = cellId[c];
                        d[id] = d.TryGetValue(id, out int cnt) ? cnt + 1 : 1;
                    }
                }
            }

            // fallback: battlements on the outer edge of their layer that form a line there (rings broken by other tiles)
            bool ringMethod = edge.Keys.Count(k => k is >= 1 and <= 4) >= 3;
            if (!ringMethod)
            {
                edge.Clear();
                var lineCands = new List<ImportTile>();
                foreach (var g in all.Where(t => t.Z > minZ && !used.Contains(t.Id) && Height(t.Id) < 15 && !IsRoof(t.Id) && topZ[(t.X, t.Y)] <= t.Z).GroupBy(t => t.Id))
                {
                    int onEdge = g.Count(t => side[t] is >= 1 and <= 8);
                    if (onEdge >= Math.Max(2, g.Count() * 0.8))
                    {
                        lineCands.AddRange(g.Where(t => side[t] is >= 1 and <= 8));
                    }
                }

                var line = new HashSet<(int, int, int)>(lineCands.Select(t => (t.X, t.Y, t.Z)));
                foreach (ImportTile t in lineCands)
                {
                    int c = side[t];
                    bool inLine = c switch
                    {
                        1 or 2 => line.Contains((t.X - 1, t.Y, t.Z)) || line.Contains((t.X + 1, t.Y, t.Z)),
                        3 or 4 => line.Contains((t.X, t.Y - 1, t.Z)) || line.Contains((t.X, t.Y + 1, t.Z)),
                        5 => line.Contains((t.X + 1, t.Y, t.Z)) && line.Contains((t.X, t.Y + 1, t.Z)),
                        6 => line.Contains((t.X - 1, t.Y, t.Z)) && line.Contains((t.X, t.Y + 1, t.Z)),
                        7 => line.Contains((t.X + 1, t.Y, t.Z)) && line.Contains((t.X, t.Y - 1, t.Z)),
                        _ => line.Contains((t.X - 1, t.Y, t.Z)) && line.Contains((t.X, t.Y - 1, t.Z))
                    };
                    if (!inLine)
                    {
                        continue;
                    }

                    if (!edge.TryGetValue(c, out Dictionary<int, int> d))
                    {
                        edge[c] = d = new Dictionary<int, int>();
                    }

                    d[t.Id] = d.TryGetValue(t.Id, out int n) ? n + 1 : 1;
                }

                insetVotes = 0;
                posts.Clear();
            }

            int[] Top(int c, int count)
            {
                if (!edge.TryGetValue(c, out Dictionary<int, int> d) || d.Count == 0)
                {
                    return Array.Empty<int>();
                }

                // a second id only if it is about as common as the first (the alternating pieces of a ring)
                var best = d.OrderByDescending(p => p.Value).ToList();
                return best.Take(count).Where(p => p.Value * 4 >= best[0].Value).Select(p => p.Key).ToArray();
            }

            int found = 0;
            void Pair(int c, Action<int> a, Action<int> b)
            {
                int[] ids = Top(c, 2);
                if (ids.Length > 0)
                {
                    a(ids[0]);
                    b(ids.Length > 1 ? ids[1] : ids[0]);
                    found++;
                }
            }

            void One(int c, Action<int> a)
            {
                int[] ids = Top(c, 1);
                if (ids.Length > 0)
                {
                    a(ids[0]);
                    found++;
                }
            }

            Pair(1, v => s.CrenelN1 = v, v => s.CrenelN2 = v);
            Pair(2, v => s.CrenelS1 = v, v => s.CrenelS2 = v);
            Pair(3, v => s.CrenelW1 = v, v => s.CrenelW2 = v);
            Pair(4, v => s.CrenelE1 = v, v => s.CrenelE2 = v);
            if (ringMethod)
            {
                // corners that no ring has stay empty (0xAE has no north-west piece)
                s.CrenelNW = s.CrenelNE = s.CrenelSW = s.CrenelSE = 0;
                s.CrenelInset = insetVotes > outerVotes ? 1 : 0;
                var post = posts.OrderByDescending(p => p.Value).FirstOrDefault();
                s.CrenelPost = post.Value >= 4 ? post.Key : 0;
            }

            One(5, v => s.CrenelNW = v);
            One(6, v => s.CrenelNE = v);
            One(7, v => s.CrenelSW = v);
            One(8, v => s.CrenelSE = v);
            if (found > 0)
            {
                report.Add($"Zinnen{(s.CrenelInset > 0 ? " (ein Feld eingerückt)" : string.Empty)}{(s.CrenelPost > 0 ? ", Eckpfosten " + H(s.CrenelPost) : string.Empty)}: N {H(s.CrenelN1)}/{H(s.CrenelN2)}, S {H(s.CrenelS1)}/{H(s.CrenelS2)}, W {H(s.CrenelW1)}/{H(s.CrenelW2)}, O {H(s.CrenelE1)}/{H(s.CrenelE2)}, " +
                           $"Ecken {H(s.CrenelNW)} {H(s.CrenelNE)} {H(s.CrenelSW)} {H(s.CrenelSE)} ({found} von 8 Stellen erkannt)");
            }
            else
            {
                report.Add("Zinnen: keine erkannt – bleiben wie im Grundstil.");
            }

            return s;
        }

        internal static bool IsRoof(int id)
        {
            try
            {
                return id >= 0 && id < TileData.ItemTable.Length && (TileData.ItemTable[id].Flags & TileFlag.Roof) != 0;
            }
            catch
            {
                return false;
            }
        }

        internal static int Height(int id)
        {
            try
            {
                return id >= 0 && id < TileData.ItemTable.Length ? TileData.ItemTable[id].Height : 0;
            }
            catch
            {
                return 0;
            }
        }
    }

    public sealed class CastleStyleLibrary
    {
        public List<CastleStyle> Styles { get; set; } = new List<CastleStyle>();

        private static CastleStyleLibrary _instance;

        public static CastleStyleLibrary Instance => _instance ??= Load();

        private static string FilePath => Path.Combine(Options.AppDataPath ?? AppContext.BaseDirectory, "plugins", "MultiEditorCastleStyles.json");

        private static CastleStyleLibrary Load()
        {
            CastleStyleLibrary lib = null;
            try
            {
                if (File.Exists(FilePath))
                {
                    lib = JsonSerializer.Deserialize<CastleStyleLibrary>(File.ReadAllText(FilePath));
                }
            }
            catch
            {
                lib = null;
            }

            lib ??= new CastleStyleLibrary();
            if (lib.Styles.Count == 0)
            {
                lib.Styles.Add(new CastleStyle());
            }

            if (!lib.Styles.Any(st => st.Name == CastleStyle.FortressName))
            {
                lib.Styles.Add(CastleStyle.Fortress());
            }

            return lib;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // ignore
            }
        }
    }

    [TypeConverter(typeof(LocalizedEnumConverter))]
    public enum CastleRoof
    {
        [En("Flat")]
        Flach,
        [En("Gable")]
        Giebel
    }

    [TypeConverter(typeof(LocalizedEnumConverter))]
    public enum KeepPlace
    {
        [En("North")]
        Norden,
        [En("Middle")]
        Mitte
    }

    public sealed class CastleOptions
    {
        private const string CatWall = "1 Wehrmauer";
        private const string CatTower = "2 Türme";
        private const string CatGate = "3 Torhaus";
        private const string CatKeep = "4 Burgfried / Palas";

        [Category(CatWall), DisplayName("Breite (X)"), Description("Außenmaß der Wehrmauer von West nach Ost.")]
        [En("1 Curtain wall", "Width (X)", "Outer size of the curtain wall from west to east.")]
        public int Width { get; set; } = 40;

        [Category(CatWall), DisplayName("Tiefe (Y)"), Description("Außenmaß der Wehrmauer von Nord nach Süd.")]
        [En("1 Curtain wall", "Depth (Y)", "Outer size of the curtain wall from north to south.")]
        public int Depth { get; set; } = 36;

        [Category(CatWall), DisplayName("Mauerdicke"), Description("Felder (mind. 2): außen Mauer mit Zinnen, innen Mauer, oben der Wehrgang.")]
        [En("1 Curtain wall", "Wall thickness", "Cells (at least 2): outer wall with battlements, inner wall, the wall walk on top.")]
        public int WallThickness { get; set; } = 2;

        [Category(CatWall), DisplayName("Mauer-Stockwerke"), Description("Höhe der Wehrmauer; der Wehrgang liegt oben darauf.")]
        [En("1 Curtain wall", "Wall storeys", "Height of the curtain wall; the wall walk lies on top.")]
        public int WallStoreys { get; set; } = 1;

        [Category(CatWall), DisplayName("Fenster / Schießscharten")]
        [En("1 Curtain wall", "Windows / arrow slits")]
        public bool Windows { get; set; } = true;

        [Category(CatWall), DisplayName("Fenster alle … Felder")]
        [En("1 Curtain wall", "Window every … cells")]
        public int WindowEvery { get; set; } = 4;

        [Category(CatWall), DisplayName("Treppen zum Wehrgang"), Description("Je eine Treppe innen an West- und Ostmauer vom Hof hinauf.")]
        [En("1 Curtain wall", "Stairs to the wall walk", "One stair inside the west and the east wall up from the courtyard.")]
        public bool WallStairs { get; set; } = true;

        [Category(CatTower), DisplayName("Ecktürme")]
        [En("2 Towers", "Corner towers")]
        public bool CornerTowers { get; set; } = true;

        [Category(CatTower), DisplayName("Turmgröße"), Description("Kantenlänge (mind. 7, damit innen die Treppe passt).")]
        [En("2 Towers", "Tower size", "Edge length (at least 7 so the stair fits inside).")]
        public int TowerSize { get; set; } = 7;

        [Category(CatTower), DisplayName("Turm-Stockwerke"), Description("Mindestens Mauer-Stockwerke + 1.")]
        [En("2 Towers", "Tower storeys", "At least wall storeys + 1.")]
        public int TowerStoreys { get; set; } = 2;

        [Category(CatTower), DisplayName("Türme je Seite (Mitte)"), Description("Zusätzliche Mauertürme auf West-, Nord- und Ostseite (Südseite ohne Torhaus auch).")]
        [En("2 Towers", "Towers per side (middle)", "Extra wall towers on the west, north and east side (south too without gatehouse).")]
        public int TowersPerSide { get; set; } = 1;

        [Category(CatGate), DisplayName("Torhaus"), Description("Torhaus in der Südmauer; sonst nur ein Durchlass.")]
        [En("3 Gatehouse", "Gatehouse", "Gatehouse in the south wall; otherwise only a passage.")]
        public bool Gatehouse { get; set; } = true;

        [Category(CatGate), DisplayName("Durchfahrt-Breite")]
        [En("3 Gatehouse", "Passage width")]
        public int GateWidth { get; set; } = 3;

        [Category(CatGate), DisplayName("Torhaus-Seitenbreite"), Description("Breite jeder Seitenstube neben der Durchfahrt (mit Mauern, mind. 5).")]
        [En("3 Gatehouse", "Gatehouse side width", "Width of each side room next to the passage (with walls, at least 5).")]
        public int GateSide { get; set; } = 5;

        [Category(CatGate), DisplayName("Torhaus-Tiefe")]
        [En("3 Gatehouse", "Gatehouse depth")]
        public int GateDepth { get; set; } = 7;

        [Category(CatGate), DisplayName("Torhaus-Stockwerke")]
        [En("3 Gatehouse", "Gatehouse storeys")]
        public int GateStoreys { get; set; } = 2;

        [Category(CatGate), DisplayName("Eingangsstufen"), Description("Zwei Stufenreihen vor dem Tor (Fundament ist 5 hoch).")]
        [En("3 Gatehouse", "Entrance steps", "Two rows of steps in front of the gate (the foundation is 5 high).")]
        public bool EntranceSteps { get; set; } = true;

        [Category(CatKeep), DisplayName("Burgfried / Palas")]
        [En("4 Keep", "Keep")]
        public bool Keep { get; set; } = true;

        [Category(CatKeep), DisplayName("Breite")]
        [En("4 Keep", "Width")]
        public int KeepWidth { get; set; } = 14;

        [Category(CatKeep), DisplayName("Tiefe")]
        [En("4 Keep", "Depth")]
        public int KeepDepth { get; set; } = 12;

        [Category(CatKeep), DisplayName("Stockwerke")]
        [En("4 Keep", "Storeys")]
        public int KeepStoreys { get; set; } = 3;

        [Category(CatKeep), DisplayName("Dach")]
        [En("4 Keep", "Roof")]
        public CastleRoof KeepRoof { get; set; } = CastleRoof.Flach;

        [Category(CatKeep), DisplayName("Lage")]
        [En("4 Keep", "Position")]
        public KeepPlace KeepPlace { get; set; } = KeepPlace.Norden;

        [Category("5 Zufall"), DisplayName("Zufallszahl"), Description("Bestimmt die Verteilung der Boden-Varianten.")]
        [En("5 Random", "Seed", "Decides how the floor variants are spread.")]
        public int Seed { get; set; } = 1;

        public CastleOptions Clone()
        {
            return (CastleOptions)MemberwiseClone();
        }

        /// <summary>
        /// Keeps the values in a range that builds
        /// </summary>
        public void Normalize()
        {
            WallThickness = Math.Clamp(WallThickness, 2, 6);
            WallStoreys = Math.Clamp(WallStoreys, 1, 5);
            TowerSize = Math.Clamp(TowerSize, 5, 21);
            TowerStoreys = Math.Clamp(TowerStoreys, WallStoreys + 1, 10);
            TowersPerSide = Math.Clamp(TowersPerSide, 0, 6);
            WindowEvery = Math.Clamp(WindowEvery, 2, 20);
            GateWidth = Math.Clamp(GateWidth, 1, 9);
            GateSide = Math.Clamp(GateSide, 3, 12);
            GateDepth = Math.Clamp(GateDepth, 4, 15);
            GateStoreys = Math.Clamp(GateStoreys, WallStoreys + 1, 8);
            KeepStoreys = Math.Clamp(KeepStoreys, 1, 10);

            int minSide = (2 * WallThickness) + 8 + (CornerTowers ? TowerSize : 0);
            int gateNeed = Gatehouse ? GateWidth + (2 * GateSide) + 4 + (CornerTowers ? TowerSize : 0) : 0;
            Width = Math.Clamp(Width, Math.Max(minSide, gateNeed), 160);
            Depth = Math.Clamp(Depth, minSide, 160);

            int inner = (CornerTowers ? TowerSize : 2 * WallThickness) + 2;
            KeepWidth = Math.Clamp(KeepWidth, 5, Math.Max(5, Width - (2 * inner)));
            KeepDepth = Math.Clamp(KeepDepth, 5, Math.Max(5, Depth - (2 * inner) - (Gatehouse ? GateDepth / 2 : 0)));
        }
    }

    public sealed class CastleResult
    {
        public List<ImportTile> Tiles { get; } = new List<ImportTile>();
        public Dictionary<ImportTile, CastlePart> Parts { get; } = new Dictionary<ImportTile, CastlePart>(ReferenceEqualityComparer.Instance);
        public List<string> Notes { get; } = new List<string>();

        /// <summary>Where one walks in (cell + walking height) – start of the walkability check</summary>
        public List<(int x, int y, int z)> Entrances { get; } = new List<(int, int, int)>();
        public int Width { get; set; }
        public int Depth { get; set; }
        public int TopZ { get; set; }
    }

    public static class CastleBuilder
    {
        private sealed class Building
        {
            public int X0, Y0, X1, Y1, Storeys;
            public bool IsTower;
            public string Name;

            public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
        }

        private sealed class Grid
        {
            public readonly Dictionary<(int x, int y, int z), (int id, CastlePart part)> Cells = new Dictionary<(int, int, int), (int, CastlePart)>();

            public void Set(int x, int y, int z, int id, CastlePart part)
            {
                if (id > 1)
                {
                    Cells[(x, y, z)] = (id, part);
                }
            }

            public void Remove(int x, int y, int z) => Cells.Remove((x, y, z));

            public bool Has(int x, int y, int z) => Cells.ContainsKey((x, y, z));

            public bool Has(int x, int y, int z, CastlePart part) => Cells.TryGetValue((x, y, z), out var v) && v.part == part;

            public void ClearColumns(int x0, int y0, int x1, int y1)
            {
                foreach (var key in Cells.Keys.Where(k => k.x >= x0 && k.x <= x1 && k.y >= y0 && k.y <= y1).ToList())
                {
                    Cells.Remove(key);
                }
            }
        }

        public static CastleResult Build(CastleOptions options, CastleStyle style)
        {
            return Build(options, style, null, null);
        }

        /// <summary>
        /// Builds the castle; towers / gatehouse and the keep may use other styles (their heights follow the main style,
        /// so floors, wall walk and openings stay at the same z)
        /// </summary>
        public static CastleResult Build(CastleOptions options, CastleStyle style, CastleStyle towerStyle, CastleStyle keepStyle)
        {
            CastleOptions o = options.Clone();
            o.Normalize();
            CastleStyle s = style ?? new CastleStyle();
            CastleStyle.Seed = o.Seed;

            CastleStyle Geo(CastleStyle sub)
            {
                if (sub == null || ReferenceEquals(sub, s))
                {
                    return s;
                }

                CastleStyle c = sub.Clone();
                c.FoundationHeight = s.FoundationHeight;
                c.StoreyHeight = s.StoreyHeight;
                c.StepHeight = s.StepHeight;
                return c;
            }

            CastleStyle st2 = Geo(towerStyle);
            CastleStyle ks = Geo(keepStyle);
            var g = new Grid();
            var result = new CastleResult();
            var buildings = new List<Building>();

            int Zs(int storey) => s.FoundationHeight + (storey * s.StoreyHeight);

            int W = o.Width, D = o.Depth, T = o.WallThickness;

            // ---------- courtyard / foundation ----------
            for (int x = 0; x < W; ++x)
            {
                for (int y = 0; y < D; ++y)
                {
                    bool wallCell = x < T || y < T || x >= W - T || y >= D - T;
                    if (wallCell)
                    {
                        g.Set(x, y, 0, s.FoundationHeight == 0 ? s.CourtAt(x, y) : s.Foundation, CastlePart.Foundation);
                    }
                    else
                    {
                        g.Set(x, y, 0, s.CourtAt(x, y), CastlePart.Courtyard);
                    }
                }
            }

            // ---------- curtain wall ----------
            int gateX0 = (W - o.GateWidth) / 2;
            int gateX1 = gateX0 + o.GateWidth - 1;
            bool Gap(int x, int y, int st) => !o.Gatehouse && st == 0 && y >= D - T && x >= gateX0 && x <= gateX1;

            for (int st = 0; st < o.WallStoreys; ++st)
            {
                Ring(g, s, 0, 0, W - 1, D - 1, Zs(st), o.Windows, o.WindowEvery, (x, y) => Gap(x, y, st));
                Ring(g, s, T - 1, T - 1, W - T, D - T, Zs(st), false, 0, (x, y) => Gap(x, y, st));
            }

            int walkZ = Zs(o.WallStoreys);
            Battlements(g, s, 0, 0, W - 1, D - 1, walkZ, 0, null);
            for (int r = 1; r < T; ++r)
            {
                foreach ((int x, int y) in Perimeter(r, r, W - 1 - r, D - 1 - r))
                {
                    g.Set(x, y, walkZ, s.WalkAt(x, y, walkZ), CastlePart.Walk);
                }
            }

            // buttresses outside the curtain wall
            if (s.Buttress > 1 && s.ButtressEvery > 1)
            {
                for (int x = s.ButtressEvery; x < W - 1; x += s.ButtressEvery)
                {
                    g.Set(x, -1, Zs(0), s.Buttress, CastlePart.Wall);
                    if (o.Gatehouse || x < gateX0 - 1 || x > gateX1 + 1)
                    {
                        g.Set(x, D, Zs(0), s.Buttress, CastlePart.Wall);
                    }
                }

                for (int y = s.ButtressEvery; y < D - 1; y += s.ButtressEvery)
                {
                    g.Set(-1, y, Zs(0), s.Buttress, CastlePart.Wall);
                    g.Set(W, y, Zs(0), s.Buttress, CastlePart.Wall);
                }
            }

            result.Notes.Add($"Wehrmauer {W}×{D}, Dicke {T}, {o.WallStoreys} Stockwerk(e), Wehrgang bei z {walkZ}");

            // ---------- towers ----------
            int ts = o.TowerSize;
            int half = ts / 2;
            var towerSpots = new List<(int cx, int cy, string name)>();
            if (o.CornerTowers)
            {
                towerSpots.Add((0, 0, "Eckturm NW"));
                towerSpots.Add((W - 1, 0, "Eckturm NO"));
                towerSpots.Add((0, D - 1, "Eckturm SW"));
                towerSpots.Add((W - 1, D - 1, "Eckturm SO"));
            }

            for (int i = 1; i <= o.TowersPerSide; ++i)
            {
                int px = i * (W - 1) / (o.TowersPerSide + 1);
                int py = i * (D - 1) / (o.TowersPerSide + 1);
                towerSpots.Add((0, py, "Mauerturm West"));
                towerSpots.Add((W - 1, py, "Mauerturm Ost"));
                towerSpots.Add((px, 0, "Mauerturm Nord"));
                towerSpots.Add((px, D - 1, "Mauerturm Süd"));
            }

            // gatehouse box (to keep towers out of it)
            int gx0 = gateX0 - o.GateSide, gx1 = gateX1 + o.GateSide;
            int gy0 = D - 1 - (o.GateDepth / 2), gy1 = gy0 + o.GateDepth - 1;

            foreach (var spot in towerSpots)
            {
                var b = new Building { X0 = spot.cx - half, Y0 = spot.cy - half, Storeys = o.TowerStoreys, IsTower = true, Name = spot.name };
                b.X1 = b.X0 + ts - 1;
                b.Y1 = b.Y0 + ts - 1;
                bool inGate = o.Gatehouse ? Overlap(b, gx0 - 1, gy0, gx1 + 1, gy1) : Overlap(b, gateX0 - 2, D - T - 1, gateX1 + 2, D + 2);
                if (inGate || buildings.Any(o2 => Overlap(o2, b)))
                {
                    continue;
                }

                var door = DoorTowardCenter(b, W, D, T);
                BuildHouse(g, st2, b, o.Windows, o.WindowEvery, 1, CastleRoof.Flach, new[] { door }, Zs);
                buildings.Add(b);
            }

            if (buildings.Count > 0)
            {
                result.Notes.Add($"{buildings.Count} Türme ({ts}×{ts}, {o.TowerStoreys} Stockwerke, Dach bei z {Zs(o.TowerStoreys)})");
            }

            // ---------- gatehouse ----------
            if (o.Gatehouse)
            {
                var b = new Building { X0 = gx0, Y0 = gy0, X1 = gx1, Y1 = gy1, Storeys = o.GateStoreys, IsTower = true, Name = "Torhaus" };
                var doors = new List<(int x, int y)>();
                for (int x = gateX0; x <= gateX1; ++x)
                {
                    doors.Add((x, gy0));
                    doors.Add((x, gy1));
                }

                // the stairs run in the side rooms: west room on the ground floor, east room above
                BuildHouse(g, st2, b, o.Windows, o.WindowEvery, 1, CastleRoof.Flach, doors, Zs);

                // walls between passage and side rooms (ground floor), with a door in the middle
                int midY = (gy0 + gy1) / 2;
                for (int y = gy0 + 1; y < gy1; ++y)
                {
                    if (y == midY)
                    {
                        continue;
                    }

                    g.Set(gateX0 - 1, y, Zs(0), st2.Wall, CastlePart.Wall);
                    g.Set(gateX1 + 1, y, Zs(0), st2.Wall, CastlePart.Wall);
                }

                // no stair inside the passage
                for (int x = gateX0; x <= gateX1; ++x)
                {
                    for (int y = gy0; y <= gy1; ++y)
                    {
                        foreach (var key in g.Cells.Where(c => c.Key.x == x && c.Key.y == y && c.Key.z > 0 && c.Key.z < Zs(1) && c.Value.part == CastlePart.Stair).Select(c => c.Key).ToList())
                        {
                            g.Remove(key.x, key.y, key.z);
                        }
                    }
                }

                if (st2.Gate > 1)
                {
                    for (int x = gateX0; x <= gateX1; ++x)
                    {
                        g.Set(x, gy1, Zs(0), st2.Gate, CastlePart.Gate);
                    }
                }

                buildings.Add(b);
                result.Notes.Add($"Torhaus {gx1 - gx0 + 1}×{o.GateDepth}, Durchfahrt {o.GateWidth} breit, {o.GateStoreys} Stockwerke");
            }

            int entranceY = o.Gatehouse ? gy1 + 1 : D;
            if (o.EntranceSteps)
            {
                g.Set(gateX0 - 1, entranceY, 0, s.EntryUpperLeft, CastlePart.Entrance);
                g.Set(gateX1 + 1, entranceY, 0, s.EntryUpperRight, CastlePart.Entrance);
                g.Set(gateX0 - 1, entranceY + 1, 0, s.EntryLowerLeft, CastlePart.Entrance);
                g.Set(gateX1 + 1, entranceY + 1, 0, s.EntryLowerRight, CastlePart.Entrance);
                for (int x = gateX0; x <= gateX1; ++x)
                {
                    g.Set(x, entranceY, 0, s.EntryUpperMid, CastlePart.Entrance);
                    g.Set(x, entranceY + 1, 0, s.EntryLowerMid, CastlePart.Entrance);
                }
            }

            // ---------- keep ----------
            if (o.Keep)
            {
                int inner = o.CornerTowers ? Math.Max(T, half + 1) : T;
                int kx0 = (W - o.KeepWidth) / 2;
                int ky0 = o.KeepPlace == KeepPlace.Norden ? inner + 2 : (D - o.KeepDepth) / 2;
                var b = new Building { X0 = kx0, Y0 = ky0, X1 = kx0 + o.KeepWidth - 1, Y1 = ky0 + o.KeepDepth - 1, Storeys = o.KeepStoreys, Name = "Burgfried" };
                if (buildings.Any(o2 => Overlap(o2, b)))
                {
                    result.Notes.Add("Burgfried passt nicht in den Hof – kleiner machen oder Lage ändern.");
                }
                else
                {
                    BuildHouse(g, ks, b, o.Windows, o.WindowEvery, 0, o.KeepRoof, new[] { ((b.X0 + b.X1) / 2, b.Y1) }, Zs);
                    if (ks.Buttress > 1 && ks.ButtressEvery > 1)
                    {
                        for (int x = b.X0 + ks.ButtressEvery; x < b.X1; x += ks.ButtressEvery)
                        {
                            g.Set(x, b.Y0 - 1, Zs(0), ks.Buttress, CastlePart.Wall);
                            if (Math.Abs(x - ((b.X0 + b.X1) / 2)) > 1)
                            {
                                g.Set(x, b.Y1 + 1, Zs(0), ks.Buttress, CastlePart.Wall);
                            }
                        }

                        for (int y = b.Y0 + ks.ButtressEvery; y < b.Y1; y += ks.ButtressEvery)
                        {
                            g.Set(b.X0 - 1, y, Zs(0), ks.Buttress, CastlePart.Wall);
                            g.Set(b.X1 + 1, y, Zs(0), ks.Buttress, CastlePart.Wall);
                        }
                    }
                    buildings.Add(b);
                    result.Notes.Add($"Burgfried {o.KeepWidth}×{o.KeepDepth}, {o.KeepStoreys} Stockwerke, {(o.KeepRoof == CastleRoof.Flach ? "Flachdach mit Zinnen" : "Giebeldach")}");
                }
            }

            // ---------- stairs up to the wall walk ----------
            if (o.WallStairs)
            {
                int height = o.WallStoreys * s.StoreyHeight;
                int k = Math.Max(1, (int)Math.Round(height / (double)Math.Max(1, s.StepHeight)));
                foreach (int x in new[] { T, W - 1 - T })
                {
                    int bestY = -1;
                    for (int dy = 0; dy < D && bestY < 0; ++dy)
                    {
                        foreach (int yb in new[] { (D / 2) + dy, (D / 2) - dy })
                        {
                            if (yb - k + 1 < T || yb + 1 > D - 1 - T)
                            {
                                continue;
                            }

                            bool free = true;
                            for (int y = yb - k + 1; y <= yb + 1 && free; ++y)
                            {
                                free = !buildings.Any(b => b.Contains(x, y) || b.Contains(x + (x == T ? 1 : -1), y));
                            }

                            if (free)
                            {
                                bestY = yb;
                                break;
                            }
                        }
                    }

                    if (bestY >= 0)
                    {
                        StairRun(g, s, x, bestY, -1, Zs(0), height);
                    }
                }
            }

            // ---------- openings from towers to the wall walk ----------
            foreach (Building b in buildings.Where(b => b.IsTower && b.Storeys > o.WallStoreys))
            {
                foreach ((int x, int y) in Perimeter(b.X0, b.Y0, b.X1, b.Y1))
                {
                    bool corner = (x == b.X0 || x == b.X1) && (y == b.Y0 || y == b.Y1);
                    if (corner)
                    {
                        continue;
                    }

                    int nx = x == b.X0 ? x - 1 : x == b.X1 ? x + 1 : x;
                    int ny = y == b.Y0 ? y - 1 : y == b.Y1 ? y + 1 : y;
                    if (g.Has(nx, ny, walkZ, CastlePart.Walk))
                    {
                        g.Remove(x, y, walkZ);
                        g.Set(x, y, walkZ, s.WalkAt(x, y, walkZ), CastlePart.Walk);
                    }
                }
            }

            // ---------- result ----------
            int minX = g.Cells.Keys.Min(k => k.x);
            int minY = g.Cells.Keys.Min(k => k.y);

            // in the passage of the gate (or the gap in the wall) and on the courtyard just inside
            int gateMid = (gateX0 + gateX1) / 2;
            result.Entrances.Add((gateMid - minX, (o.Gatehouse ? gy1 : D - 1) - minY, Zs(0)));
            result.Entrances.Add((gateMid - minX, (o.Gatehouse ? gy0 - 1 : D - T - 1) - minY, Zs(0)));
            foreach (var c in g.Cells.OrderBy(c => c.Key.z).ThenBy(c => c.Key.y).ThenBy(c => c.Key.x))
            {
                var t = new ImportTile { Id = (ushort)c.Value.id, X = c.Key.x - minX, Y = c.Key.y - minY, Z = c.Key.z };
                result.Tiles.Add(t);
                result.Parts[t] = c.Value.part;
            }

            result.Width = result.Tiles.Max(t => t.X) + 1;
            result.Depth = result.Tiles.Max(t => t.Y) + 1;
            result.TopZ = result.Tiles.Max(t => t.Z);
            result.Notes.Add($"Gesamt {result.Tiles.Count} Teile, {result.Width}×{result.Depth} Felder, höchstes z {result.TopZ}");
            return result;
        }

        private static bool Overlap(Building a, Building b) => Overlap(a, b.X0, b.Y0, b.X1, b.Y1);

        private static bool Overlap(Building a, int x0, int y0, int x1, int y1) => a.X0 <= x1 && x0 <= a.X1 && a.Y0 <= y1 && y0 <= a.Y1;

        private static IEnumerable<(int x, int y)> Perimeter(int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; ++x)
            {
                yield return (x, y0);
                if (y1 != y0)
                {
                    yield return (x, y1);
                }
            }

            for (int y = y0 + 1; y < y1; ++y)
            {
                yield return (x0, y);
                if (x1 != x0)
                {
                    yield return (x1, y);
                }
            }
        }

        /// <summary>
        /// One storey of walls on a rectangle; windows in rhythm (not at corners)
        /// </summary>
        private static void Ring(Grid g, CastleStyle s, int x0, int y0, int x1, int y1, int z, bool windows, int every, Func<int, int, bool> gap)
        {
            foreach ((int x, int y) in Perimeter(x0, y0, x1, y1))
            {
                if (gap != null && gap(x, y))
                {
                    continue;
                }

                bool ns = y == y0 || y == y1;
                bool we = x == x0 || x == x1;
                bool corner = ns && we;
                int id = s.Wall;
                CastlePart part = CastlePart.Wall;
                if (windows && !corner && every > 1)
                {
                    int idx = ns ? x - x0 : y - y0;
                    int len = ns ? x1 - x0 : y1 - y0;
                    int second = ns ? s.WindowNS2 : s.WindowWE2;
                    if (idx >= 2 && idx <= len - 2 && idx % every == every / 2)
                    {
                        id = ns ? s.WindowNS : s.WindowWE;
                        part = CastlePart.Window;
                    }
                    else if (second > 1 && idx >= 3 && idx <= len - 2 && (idx - 1) % every == every / 2)
                    {
                        // second half of a two-part window
                        id = second;
                        part = CastlePart.Window;
                    }
                }

                g.Set(x, y, z, id, part);
            }
        }

        /// <summary>
        /// Battlement ring on the outer line and a flat roof inside (holes stay open for stairs)
        /// </summary>
        private static void Battlements(Grid g, CastleStyle s, int x0, int y0, int x1, int y1, int z, int roofId, HashSet<(int, int)> holes, int inset = 0)
        {
            if (inset > 0 && roofId > 1 && x1 - x0 >= 2 + (2 * inset) && y1 - y0 >= 2 + (2 * inset))
            {
                // roof over the whole top, the battlement ring one cell further in, posts on the roof corners
                for (int x = x0; x <= x1; ++x)
                {
                    for (int y = y0; y <= y1; ++y)
                    {
                        if (holes == null || !holes.Contains((x, y)))
                        {
                            g.Set(x, y, z, roofId, CastlePart.Roof);
                        }
                    }
                }

                Battlements(g, s, x0 + inset, y0 + inset, x1 - inset, y1 - inset, z, 0, holes);
                foreach ((int x, int y) in new[] { (x0, y0), (x1, y0), (x0, y1), (x1, y1) })
                {
                    g.Set(x, y, z, s.CrenelPost, CastlePart.Battlement);
                }

                return;
            }

            foreach ((int x, int y) in Perimeter(x0, y0, x1, y1))
            {
                if (holes != null && holes.Contains((x, y)))
                {
                    // the stair comes up here
                    continue;
                }

                int id;
                if (x == x0 && y == y0) id = s.CrenelNW;
                else if (x == x1 && y == y0) id = s.CrenelNE;
                else if (x == x0 && y == y1) id = s.CrenelSW;
                else if (x == x1 && y == y1) id = s.CrenelSE;
                else if (y == y0) id = (x - x0) % 2 == 1 ? s.CrenelN1 : s.CrenelN2;
                else if (y == y1) id = (x - x0) % 2 == 1 ? s.CrenelS1 : s.CrenelS2;
                else if (x == x0) id = (y - y0) % 2 == 1 ? s.CrenelW1 : s.CrenelW2;
                else id = (y - y0) % 2 == 1 ? s.CrenelE1 : s.CrenelE2;
                g.Set(x, y, z, id, CastlePart.Battlement);
            }

            if (roofId <= 1)
            {
                return;
            }

            for (int x = x0 + 1; x < x1; ++x)
            {
                for (int y = y0 + 1; y < y1; ++y)
                {
                    if (holes == null || !holes.Contains((x, y)))
                    {
                        g.Set(x, y, z, roofId, CastlePart.Roof);
                    }
                }
            }
        }

        /// <summary>
        /// A straight stair: k steps from zFrom up by height, starting at (x, yStart) and going north (dir -1) or south (dir +1)
        /// </summary>
        private static List<(int x, int y)> StairRun(Grid g, CastleStyle s, int x, int yStart, int dir, int zFrom, int height)
        {
            var cells = new List<(int, int)>();
            int k = Math.Max(1, (int)Math.Round(height / (double)Math.Max(1, s.StepHeight)));
            int id = dir < 0 ? s.StairNorth : s.StairSouth;
            for (int j = 0; j < k; ++j)
            {
                int y = yStart + (j * dir);
                int z = zFrom + (int)Math.Round(j * height / (double)k);
                for (int i = 0; i < j && s.StairBlock > 1; ++i)
                {
                    g.Set(x, y, zFrom + (int)Math.Round(i * height / (double)k), s.StairBlock, CastlePart.Stair);
                }

                g.Set(x, y, z, id, CastlePart.Stair);
                cells.Add((x, y));
            }

            return cells;
        }

        private static (int x, int y) DoorTowardCenter(Building b, int w, int d, int t)
        {
            double cx = (b.X0 + b.X1) / 2.0, cy = (b.Y0 + b.Y1) / 2.0;
            double dx = (w - 1) / 2.0 - cx, dy = (d - 1) / 2.0 - cy;
            int tx = Math.Clamp((w - 1) / 2, b.X0 + 1, b.X1 - 1);
            int ty = Math.Clamp((d - 1) / 2, b.Y0 + 1, b.Y1 - 1);
            if (Math.Abs(dy) >= Math.Abs(dx))
            {
                return (tx, dy > 0 ? b.Y1 : b.Y0);
            }

            return (dx > 0 ? b.X1 : b.X0, ty);
        }

        /// <summary>
        /// A building with walls, floors, inner stairs (west column going north, east column going south, alternating)
        /// and a flat roof with battlements or a gable roof
        /// </summary>
        private static void BuildHouse(Grid g, CastleStyle s, Building b, bool windows, int every, int windowFrom, CastleRoof roof,
            IEnumerable<(int x, int y)> doors, Func<int, int> zs)
        {
            g.ClearColumns(b.X0, b.Y0, b.X1, b.Y1);
            for (int x = b.X0; x <= b.X1; ++x)
            {
                for (int y = b.Y0; y <= b.Y1; ++y)
                {
                    g.Set(x, y, 0, s.FoundationHeight == 0 ? s.FloorAt(x, y, 0) : s.Foundation, CastlePart.Foundation);
                }
            }

            var doorSet = new HashSet<(int, int)>(doors);
            for (int st = 0; st < b.Storeys; ++st)
            {
                int storey = st;
                Ring(g, s, b.X0, b.Y0, b.X1, b.Y1, zs(st), windows && st >= windowFrom, every, (x, y) => storey == 0 && doorSet.Contains((x, y)));
            }

            int ix0 = b.X0 + 1, ix1 = b.X1 - 1, iy0 = b.Y0 + 1, iy1 = b.Y1 - 1;
            int k = Math.Max(1, (int)Math.Round(s.StoreyHeight / (double)Math.Max(1, s.StepHeight)));
            bool stairs = ix1 - ix0 >= 2 && iy1 - iy0 + 1 >= k + 1;
            int runs = roof == CastleRoof.Flach ? b.Storeys : b.Storeys - 1;
            var holes = new Dictionary<int, HashSet<(int, int)>>();
            for (int st = 0; st < runs && stairs; ++st)
            {
                // west column going north, east column going south; styles without a south stair go north in both
                List<(int x, int y)> run = st % 2 == 0
                    ? StairRun(g, s, ix0, iy1, -1, zs(st), s.StoreyHeight)
                    : s.StairSouth > 1
                        ? StairRun(g, s, ix1, iy0, 1, zs(st), s.StoreyHeight)
                        : StairRun(g, s, ix1, iy1, -1, zs(st), s.StoreyHeight);
                holes[st + 1] = new HashSet<(int, int)>(run);
            }

            for (int st = 1; st < b.Storeys; ++st)
            {
                holes.TryGetValue(st, out HashSet<(int, int)> h);
                for (int x = ix0; x <= ix1; ++x)
                {
                    for (int y = iy0; y <= iy1; ++y)
                    {
                        if (h == null || !h.Contains((x, y)))
                        {
                            g.Set(x, y, zs(st), s.FloorAt(x, y, zs(st)), CastlePart.Floor);
                        }
                    }
                }
            }

            int topZ = zs(b.Storeys);
            if (roof == CastleRoof.Flach)
            {
                holes.TryGetValue(b.Storeys, out HashSet<(int, int)> h);
                Battlements(g, s, b.X0, b.Y0, b.X1, b.Y1, topZ, s.RoofFlat, h, Math.Max(0, s.CrenelInset));
                return;
            }

            // gable roof: ridge along the longer side (west–east only if the style has north/south slopes)
            int ov = Math.Max(0, s.GableOverhang);
            int gx1 = b.X1 + ov, gy1 = b.Y1 + ov;
            bool ridgeX = s.GableNorth > 1 && s.GableSouth > 1 && (b.X1 - b.X0) > (b.Y1 - b.Y0);
            if (ridgeX)
            {
                int depth = gy1 - b.Y0;
                int ridge = s.GableRidgeX > 1 ? s.GableRidgeX : s.GableRidge;
                for (int y = b.Y0; y <= gy1; ++y)
                {
                    int i = y - b.Y0;
                    int d = Math.Min(i, depth - i);
                    int id = (depth % 2 == 0 && i == depth / 2) ? ridge : (i * 2 < depth ? s.GableNorth : s.GableSouth);
                    for (int x = b.X0; x <= gx1; ++x)
                    {
                        g.Set(x, y, topZ + (d * s.GableStep), id, CastlePart.Gable);
                    }
                }

                return;
            }

            int width = gx1 - b.X0;
            for (int x = b.X0; x <= gx1; ++x)
            {
                int i = x - b.X0;
                int d = Math.Min(i, width - i);
                int id = (width % 2 == 0 && i == width / 2) ? s.GableRidge : (i * 2 < width ? s.GableWest : s.GableEast);
                for (int y = b.Y0; y <= gy1; ++y)
                {
                    g.Set(x, y, topZ + (d * s.GableStep), id, CastlePart.Gable);
                }
            }
        }
    }
}
