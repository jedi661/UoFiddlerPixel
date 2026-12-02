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

        [Category(CatBase), DisplayName("Name")]
        public string Name { get; set; } = "Standard (Burg 0x54 / 0x4C)";

        [Category(CatBase), DisplayName("Fundament"), Description("Liegt bei z 0 unter allem (Hof, Mauern, Türme)."), TypeConverter(typeof(HexIdConverter))]
        public int Foundation { get; set; } = 0x0750;

        [Category(CatBase), DisplayName("Fundament-Höhe"), Description("Darauf beginnen die Mauern (klassisch 5).")]
        public int FoundationHeight { get; set; } = 5;

        [Category(CatBase), DisplayName("Stockwerk-Höhe"), Description("Abstand der Stockwerke (klassisch 22: Mauern bei z 5, 27, 49 …).")]
        public int StoreyHeight { get; set; } = 22;

        [Category(CatBase), DisplayName("Hof-Boden"), Description("Boden im offenen Hof bei z 0 (gleich Fundament = durchgehend)."), TypeConverter(typeof(HexIdConverter))]
        public int Courtyard { get; set; } = 0x0750;

        [Category(CatWall), DisplayName("Mauer"), TypeConverter(typeof(HexIdConverter))]
        public int Wall { get; set; } = 0x0080;

        [Category(CatWall), DisplayName("Fenster in Nord-/Süd-Mauer"), TypeConverter(typeof(HexIdConverter))]
        public int WindowNS { get; set; } = 0x008D;

        [Category(CatWall), DisplayName("Fenster in West-/Ost-Mauer"), TypeConverter(typeof(HexIdConverter))]
        public int WindowWE { get; set; } = 0x008F;

        [Category(CatWall), DisplayName("Boden innen"), Description("Böden der oberen Stockwerke in Türmen und Burgfried."), TypeConverter(typeof(HexIdConverter))]
        public int Floor { get; set; } = 0x07BE;

        [Category(CatWall), DisplayName("Wehrgang-Boden"), TypeConverter(typeof(HexIdConverter))]
        public int WalkFloor { get; set; } = 0x0584;

        [Category(CatWall), DisplayName("Flachdach"), TypeConverter(typeof(HexIdConverter))]
        public int RoofFlat { get; set; } = 0x0584;

        [Category(CatCren), DisplayName("Ecke NW"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelNW { get; set; } = 0x02CE;

        [Category(CatCren), DisplayName("Ecke NO"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelNE { get; set; } = 0x02D4;

        [Category(CatCren), DisplayName("Ecke SW"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelSW { get; set; } = 0x02D1;

        [Category(CatCren), DisplayName("Ecke SO"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelSE { get; set; } = 0x02CF;

        [Category(CatCren), DisplayName("Nord 1"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelN1 { get; set; } = 0x02D0;

        [Category(CatCren), DisplayName("Nord 2"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelN2 { get; set; } = 0x02D6;

        [Category(CatCren), DisplayName("Süd 1"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelS1 { get; set; } = 0x02D7;

        [Category(CatCren), DisplayName("Süd 2"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelS2 { get; set; } = 0x02D2;

        [Category(CatCren), DisplayName("West 1"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelW1 { get; set; } = 0x02D8;

        [Category(CatCren), DisplayName("West 2"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelW2 { get; set; } = 0x02D3;

        [Category(CatCren), DisplayName("Ost 1"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelE1 { get; set; } = 0x02D5;

        [Category(CatCren), DisplayName("Ost 2"), TypeConverter(typeof(HexIdConverter))]
        public int CrenelE2 { get; set; } = 0x02D9;

        [Category(CatStair), DisplayName("Treppe steigt nach Norden"), TypeConverter(typeof(HexIdConverter))]
        public int StairNorth { get; set; } = 0x0751;

        [Category(CatStair), DisplayName("Treppe steigt nach Süden"), TypeConverter(typeof(HexIdConverter))]
        public int StairSouth { get; set; } = 0x0753;

        [Category(CatStair), DisplayName("Treppen-Block (darunter)"), Description("0 = Stufen ohne Unterbau."), TypeConverter(typeof(HexIdConverter))]
        public int StairBlock { get; set; } = 0x0750;

        [Category(CatStair), DisplayName("Stufen-Höhe")]
        public int StepHeight { get; set; } = 5;

        [Category(CatRoof), DisplayName("Giebel West-Seite"), Description("Steigt nach Osten."), TypeConverter(typeof(HexIdConverter))]
        public int GableWest { get; set; } = 0x0597;

        [Category(CatRoof), DisplayName("Giebel Ost-Seite"), Description("Steigt nach Westen."), TypeConverter(typeof(HexIdConverter))]
        public int GableEast { get; set; } = 0x0596;

        [Category(CatRoof), DisplayName("First"), TypeConverter(typeof(HexIdConverter))]
        public int GableRidge { get; set; } = 0x0595;

        [Category(CatRoof), DisplayName("Giebel-Steigung"), Description("Höher je Feld (klassisch 3).")]
        public int GableStep { get; set; } = 3;

        [Category(CatEntry), DisplayName("Obere Stufe links"), TypeConverter(typeof(HexIdConverter))]
        public int EntryUpperLeft { get; set; } = 0x0764;

        [Category(CatEntry), DisplayName("Obere Stufe Mitte"), TypeConverter(typeof(HexIdConverter))]
        public int EntryUpperMid { get; set; } = 0x0768;

        [Category(CatEntry), DisplayName("Obere Stufe rechts"), TypeConverter(typeof(HexIdConverter))]
        public int EntryUpperRight { get; set; } = 0x075E;

        [Category(CatEntry), DisplayName("Untere Stufe links"), TypeConverter(typeof(HexIdConverter))]
        public int EntryLowerLeft { get; set; } = 0x075B;

        [Category(CatEntry), DisplayName("Untere Stufe Mitte"), TypeConverter(typeof(HexIdConverter))]
        public int EntryLowerMid { get; set; } = 0x0751;

        [Category(CatEntry), DisplayName("Untere Stufe rechts"), TypeConverter(typeof(HexIdConverter))]
        public int EntryLowerRight { get; set; } = 0x075A;

        [Category(CatEntry), DisplayName("Tor (Fallgitter)"), Description("Wird über die Durchfahrt an die Außenseite gesetzt. 0 = offene Durchfahrt."), TypeConverter(typeof(HexIdConverter))]
        public int Gate { get; set; }

        public CastleStyle Clone()
        {
            return JsonSerializer.Deserialize<CastleStyle>(JsonSerializer.Serialize(this));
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

            int minZ = all.Min(t => t.Z);
            var byZ = all.GroupBy(t => t.Z).ToDictionary(g => g.Key, g => new HashSet<(int, int)>(g.Select(t => (t.X, t.Y))));
            var byCell = new HashSet<(int, int, int, int)>(all.Select(t => (t.X, t.Y, t.Z, (int)t.Id)));

            static string H(int id) => $"0x{id:X4}";

            // foundation
            var ground = all.Where(t => t.Z == minZ).GroupBy(t => t.Id).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (ground != null && ground.Count() >= 4)
            {
                s.Foundation = ground.Key;
                s.Courtyard = ground.Key;
                int h = Height(ground.Key);
                if (h is > 0 and <= 10)
                {
                    s.FoundationHeight = h;
                }

                report.Add($"Fundament: {H(s.Foundation)} ({ground.Count()}×, Höhe {s.FoundationHeight})");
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
            var high = all.Where(t => Height(t.Id) >= 15 && t.Z > minZ).ToList();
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

                // windows: in a line of walls (wall left and right, or above and below)
                var winNS = new Dictionary<int, int>();
                var winWE = new Dictionary<int, int>();
                var wallCells = new HashSet<(int, int, int)>(high.Select(t => (t.X, t.Y, t.Z)));
                foreach (ImportTile t in high.Where(t => t.Id != s.Wall))
                {
                    bool lineX = wallCells.Contains((t.X - 1, t.Y, t.Z)) && wallCells.Contains((t.X + 1, t.Y, t.Z));
                    bool lineY = wallCells.Contains((t.X, t.Y - 1, t.Z)) && wallCells.Contains((t.X, t.Y + 1, t.Z));
                    if (lineX && !lineY)
                    {
                        winNS[t.Id] = winNS.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                    else if (lineY && !lineX)
                    {
                        winWE[t.Id] = winWE.TryGetValue(t.Id, out int c) ? c + 1 : 1;
                    }
                }

                if (winNS.Count > 0)
                {
                    var best = winNS.OrderByDescending(p => p.Value).First();
                    s.WindowNS = best.Key;
                    report.Add($"Fenster Nord/Süd: {H(best.Key)} ({best.Value}×)");
                }

                if (winWE.Count > 0)
                {
                    var best = winWE.OrderByDescending(p => p.Value).First();
                    s.WindowWE = best.Key;
                    report.Add($"Fenster West/Ost: {H(best.Key)} ({best.Value}×)");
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
            foreach (ImportTile t in all.Where(t => Height(t.Id) < 15))
            {
                for (int d = 3; d <= 7; ++d)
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
                    report.Add($"Boden innen: {H(s.Floor)}, Dach / Wehrgang: {H(s.RoofFlat)}");
                }
            }

            used.Add(s.Floor);
            used.Add(s.RoofFlat);

            // battlements: low tiles that sit only on the edge of their layer and form a line there
            var candidates = new List<ImportTile>();
            foreach (var g in all.Where(t => t.Z > minZ && !used.Contains(t.Id) && Height(t.Id) < 15).GroupBy(t => t.Id))
            {
                int onEdge = g.Count(t => side[t] is >= 1 and <= 8);
                if (onEdge >= Math.Max(2, g.Count() * 0.8))
                {
                    candidates.AddRange(g.Where(t => side[t] is >= 1 and <= 8));
                }
            }

            // the battlement ring is the top of its cells (nothing above it)
            var topZ = all.GroupBy(t => (t.X, t.Y)).ToDictionary(g => g.Key, g => g.Max(t => t.Z));
            candidates = candidates.Where(t => topZ[(t.X, t.Y)] <= t.Z).ToList();
            var ring = new HashSet<(int, int, int)>(candidates.Select(t => (t.X, t.Y, t.Z)));
            var edge = new Dictionary<int, Dictionary<int, int>>();
            foreach (ImportTile t in candidates)
            {
                int c = side[t];
                bool inLine = c switch
                {
                    1 or 2 => ring.Contains((t.X - 1, t.Y, t.Z)) || ring.Contains((t.X + 1, t.Y, t.Z)),
                    3 or 4 => ring.Contains((t.X, t.Y - 1, t.Z)) || ring.Contains((t.X, t.Y + 1, t.Z)),
                    5 => ring.Contains((t.X + 1, t.Y, t.Z)) && ring.Contains((t.X, t.Y + 1, t.Z)),
                    6 => ring.Contains((t.X - 1, t.Y, t.Z)) && ring.Contains((t.X, t.Y + 1, t.Z)),
                    7 => ring.Contains((t.X + 1, t.Y, t.Z)) && ring.Contains((t.X, t.Y - 1, t.Z)),
                    _ => ring.Contains((t.X - 1, t.Y, t.Z)) && ring.Contains((t.X, t.Y - 1, t.Z))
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
            One(5, v => s.CrenelNW = v);
            One(6, v => s.CrenelNE = v);
            One(7, v => s.CrenelSW = v);
            One(8, v => s.CrenelSE = v);
            if (found > 0)
            {
                report.Add($"Zinnen: N {H(s.CrenelN1)}/{H(s.CrenelN2)}, S {H(s.CrenelS1)}/{H(s.CrenelS2)}, W {H(s.CrenelW1)}/{H(s.CrenelW2)}, O {H(s.CrenelE1)}/{H(s.CrenelE2)}, " +
                           $"Ecken {H(s.CrenelNW)} {H(s.CrenelNE)} {H(s.CrenelSW)} {H(s.CrenelSE)} ({found} von 8 Stellen erkannt)");
            }
            else
            {
                report.Add("Zinnen: keine erkannt – bleiben wie im Grundstil.");
            }

            return s;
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

    public enum CastleRoof
    {
        Flach,
        Giebel
    }

    public enum KeepPlace
    {
        Norden,
        Mitte
    }

    public sealed class CastleOptions
    {
        private const string CatWall = "1 Wehrmauer";
        private const string CatTower = "2 Türme";
        private const string CatGate = "3 Torhaus";
        private const string CatKeep = "4 Burgfried / Palas";

        [Category(CatWall), DisplayName("Breite (X)"), Description("Außenmaß der Wehrmauer von West nach Ost.")]
        public int Width { get; set; } = 40;

        [Category(CatWall), DisplayName("Tiefe (Y)"), Description("Außenmaß der Wehrmauer von Nord nach Süd.")]
        public int Depth { get; set; } = 36;

        [Category(CatWall), DisplayName("Mauerdicke"), Description("Felder (mind. 2): außen Mauer mit Zinnen, innen Mauer, oben der Wehrgang.")]
        public int WallThickness { get; set; } = 2;

        [Category(CatWall), DisplayName("Mauer-Stockwerke"), Description("Höhe der Wehrmauer; der Wehrgang liegt oben darauf.")]
        public int WallStoreys { get; set; } = 1;

        [Category(CatWall), DisplayName("Fenster / Schießscharten")]
        public bool Windows { get; set; } = true;

        [Category(CatWall), DisplayName("Fenster alle … Felder")]
        public int WindowEvery { get; set; } = 4;

        [Category(CatWall), DisplayName("Treppen zum Wehrgang"), Description("Je eine Treppe innen an West- und Ostmauer vom Hof hinauf.")]
        public bool WallStairs { get; set; } = true;

        [Category(CatTower), DisplayName("Ecktürme")]
        public bool CornerTowers { get; set; } = true;

        [Category(CatTower), DisplayName("Turmgröße"), Description("Kantenlänge (mind. 7, damit innen die Treppe passt).")]
        public int TowerSize { get; set; } = 7;

        [Category(CatTower), DisplayName("Turm-Stockwerke"), Description("Mindestens Mauer-Stockwerke + 1.")]
        public int TowerStoreys { get; set; } = 2;

        [Category(CatTower), DisplayName("Türme je Seite (Mitte)"), Description("Zusätzliche Mauertürme auf West-, Nord- und Ostseite (Südseite ohne Torhaus auch).")]
        public int TowersPerSide { get; set; } = 1;

        [Category(CatGate), DisplayName("Torhaus"), Description("Torhaus in der Südmauer; sonst nur ein Durchlass.")]
        public bool Gatehouse { get; set; } = true;

        [Category(CatGate), DisplayName("Durchfahrt-Breite")]
        public int GateWidth { get; set; } = 3;

        [Category(CatGate), DisplayName("Torhaus-Seitenbreite"), Description("Breite jeder Seitenstube neben der Durchfahrt (mit Mauern, mind. 5).")]
        public int GateSide { get; set; } = 5;

        [Category(CatGate), DisplayName("Torhaus-Tiefe")]
        public int GateDepth { get; set; } = 7;

        [Category(CatGate), DisplayName("Torhaus-Stockwerke")]
        public int GateStoreys { get; set; } = 2;

        [Category(CatGate), DisplayName("Eingangsstufen"), Description("Zwei Stufenreihen vor dem Tor (Fundament ist 5 hoch).")]
        public bool EntranceSteps { get; set; } = true;

        [Category(CatKeep), DisplayName("Burgfried / Palas")]
        public bool Keep { get; set; } = true;

        [Category(CatKeep), DisplayName("Breite")]
        public int KeepWidth { get; set; } = 14;

        [Category(CatKeep), DisplayName("Tiefe")]
        public int KeepDepth { get; set; } = 12;

        [Category(CatKeep), DisplayName("Stockwerke")]
        public int KeepStoreys { get; set; } = 3;

        [Category(CatKeep), DisplayName("Dach")]
        public CastleRoof KeepRoof { get; set; } = CastleRoof.Flach;

        [Category(CatKeep), DisplayName("Lage")]
        public KeepPlace KeepPlace { get; set; } = KeepPlace.Norden;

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
            CastleOptions o = options.Clone();
            o.Normalize();
            CastleStyle s = style ?? new CastleStyle();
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
                    g.Set(x, y, 0, wallCell ? s.Foundation : s.Courtyard, wallCell ? CastlePart.Foundation : CastlePart.Courtyard);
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
                    g.Set(x, y, walkZ, s.WalkFloor, CastlePart.Walk);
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
                BuildHouse(g, s, b, o.Windows, o.WindowEvery, 1, CastleRoof.Flach, new[] { door }, Zs);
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
                BuildHouse(g, s, b, o.Windows, o.WindowEvery, 1, CastleRoof.Flach, doors, Zs);

                // walls between passage and side rooms (ground floor), with a door in the middle
                int midY = (gy0 + gy1) / 2;
                for (int y = gy0 + 1; y < gy1; ++y)
                {
                    if (y == midY)
                    {
                        continue;
                    }

                    g.Set(gateX0 - 1, y, Zs(0), s.Wall, CastlePart.Wall);
                    g.Set(gateX1 + 1, y, Zs(0), s.Wall, CastlePart.Wall);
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

                if (s.Gate > 1)
                {
                    for (int x = gateX0; x <= gateX1; ++x)
                    {
                        g.Set(x, gy1, Zs(0), s.Gate, CastlePart.Gate);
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
                    BuildHouse(g, s, b, o.Windows, o.WindowEvery, 0, o.KeepRoof, new[] { ((b.X0 + b.X1) / 2, b.Y1) }, Zs);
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
                        g.Set(x, y, walkZ, s.WalkFloor, CastlePart.Walk);
                    }
                }
            }

            // ---------- result ----------
            int minX = g.Cells.Keys.Min(k => k.x);
            int minY = g.Cells.Keys.Min(k => k.y);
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
                    if (idx >= 2 && idx <= len - 2 && idx % every == every / 2)
                    {
                        id = ns ? s.WindowNS : s.WindowWE;
                        part = CastlePart.Window;
                    }
                }

                g.Set(x, y, z, id, part);
            }
        }

        /// <summary>
        /// Battlement ring on the outer line and a flat roof inside (holes stay open for stairs)
        /// </summary>
        private static void Battlements(Grid g, CastleStyle s, int x0, int y0, int x1, int y1, int z, int roofId, HashSet<(int, int)> holes)
        {
            foreach ((int x, int y) in Perimeter(x0, y0, x1, y1))
            {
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
                    g.Set(x, y, 0, s.Foundation, CastlePart.Foundation);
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
                List<(int x, int y)> run = st % 2 == 0
                    ? StairRun(g, s, ix0, iy1, -1, zs(st), s.StoreyHeight)
                    : StairRun(g, s, ix1, iy0, 1, zs(st), s.StoreyHeight);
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
                            g.Set(x, y, zs(st), s.Floor, CastlePart.Floor);
                        }
                    }
                }
            }

            int topZ = zs(b.Storeys);
            if (roof == CastleRoof.Flach)
            {
                holes.TryGetValue(b.Storeys, out HashSet<(int, int)> h);
                Battlements(g, s, b.X0, b.Y0, b.X1, b.Y1, topZ, s.RoofFlat, h);
                return;
            }

            // gable roof, ridge from north to south
            int width = b.X1 - b.X0;
            for (int x = b.X0; x <= b.X1; ++x)
            {
                int i = x - b.X0;
                int d = Math.Min(i, width - i);
                int id = (width % 2 == 0 && i == width / 2) ? s.GableRidge : (i * 2 < width ? s.GableWest : s.GableEast);
                for (int y = b.Y0; y <= b.Y1; ++y)
                {
                    g.Set(x, y, topZ + (d * s.GableStep), id, CastlePart.Gable);
                }
            }
        }
    }
}
