// /***************************************************************************
//  *
//  * Dragon Map Studio – preview and explanation of a coast style: a small test island (meadow on the left, sand beach on the
//  * right, a bay and a tongue of land) is built with the style, and a text says in plain words what the style does and where
//  * it fits. Used by the coast style dialog and the coast regions of the quick bar.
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
using System.Linq;
using System.Text;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core
{
    public static class CoastPreview
    {
        public const int Size = 48;
        public const ushort Meadow = 0x03;
        public const ushort Sand = 0x16;

        /// <summary>The raw test island: meadow (left) and sand (right) at z 0, map water at −5 around it, a bay in the south-east.</summary>
        public static MapData Island()
        {
            int n = Size;
            var tiles = new ushort[n * n];
            var z = new sbyte[n * n];
            double c = n / 2.0;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    double dx = x + 0.5 - c, dy = y + 0.5 - c;
                    double a = Math.Atan2(dy, dx);
                    // a wavy outline, a bay in the south-east and a tongue in the north-west
                    double r = 14 + 2.2 * Math.Sin(a * 3) + 1.3 * Math.Cos(a * 5);
                    bool land = Math.Sqrt(dx * dx + dy * dy) < r;
                    if (Math.Sqrt((dx - 7) * (dx - 7) + (dy - 8) * (dy - 8)) < 5)
                    {
                        land = false;
                    }
                    if (dx < -10 && dx > -20 && Math.Abs(dy + dx * 0.15 + 2) < 1.6)
                    {
                        land = true;
                    }
                    int i = y * n + x;
                    tiles[i] = land ? (dx < 0 ? Meadow : Sand) : (ushort)0xA8;
                    z[i] = land ? (sbyte)0 : (sbyte)-5;
                }
            }
            return new MapData(n, n, tiles, z);
        }

        /// <summary>The test island built with the style (land rings + coast). Never throws: on an error the raw island and the message.</summary>
        public static (MapData map, string report) Build(CoastStyle s)
        {
            MapData map = Island();
            if (s == null)
            {
                return (map, "kein Stil");
            }
            try
            {
                string report = CoastBuilder.Build(map, new Rectangle(0, 0, map.Width, map.Height), s);
                return (map, report);
            }
            catch (Exception ex)
            {
                return (Island(), "Fehler: " + ex.Message);
            }
        }

        /// <summary>What the style does, in plain words, plus where it fits.</summary>
        public static string Explain(CoastStyle s, MapData built = null)
        {
            if (s == null)
            {
                return "Kein Stil gewählt.";
            }
            var sb = new StringBuilder();
            sb.AppendLine($"■ {s.Name}");
            if (!string.IsNullOrWhiteSpace(s.Note))
            {
                sb.AppendLine(s.Note.Trim());
            }
            sb.AppendLine();
            sb.AppendLine("Was der Stil macht:");
            sb.AppendLine(s.Line == CoastLine.Low
                ? "• Küstenlinie LOW: die Randstücke der Küsten unten links / unten rechts rücken ein Feld tiefer (x+1, y+1) – die Küste wirkt flacher, das Wasser reicht näher an den Strand."
                : "• Küstenlinie HIGH: jedes Randstück bleibt auf seiner Uferkachel, nur die kleinen Ecken rücken auf – eine klare, hohe Uferkante.");
            sb.AppendLine($"• Meeresboden {Signed(s.SeabedDepth)} unter dem Land, Wasserfläche {Signed(s.SurfaceDepth)}" + (s.CornerShift != 0 ? $", Eck-Versatz Z +{s.CornerShift}." : "."));
            switch (s.ShoreHeight)
            {
                case CoastShoreHeight.Corners:
                    sb.AppendLine("• Uferkachel nach dem Ecken-Modell (wie Caeri): sie bleibt auf Land-Höhe, wenn Land im W / N / NW liegt, sonst geht sie zum Meeresboden – das Ufer ist immer schräg gestreckt.");
                    break;
                case CoastShoreHeight.Seabed:
                    sb.AppendLine("• Uferkachel immer auf dem Meeresboden – steiler Abbruch direkt am Land.");
                    break;
                default:
                    sb.AppendLine("• Uferkachel immer auf Land-Höhe – das Wasser beginnt erst eine Kachel weiter.");
                    break;
            }
            if (s.Rows <= 0)
            {
                sb.AppendLine("• Das GANZE Meer wird Meeresboden mit 44er-Wasser-Statics. Mit durchsichtigem Wasser sieht man überall den Grund – braucht aber viele Statics.");
            }
            else
            {
                sb.AppendLine($"• Nur {s.Rows} Reihe(n) Meeresboden am Ufer, danach normales Kartenwasser – wie die OSI-Karte, spart sehr viele Statics.");
            }
            int rings = string.IsNullOrWhiteSpace(s.SeabedRings) ? 0 : s.SeabedRings.Split('|').Count(r => r.Trim().Length > 0);
            if (rings > 0)
            {
                sb.AppendLine($"• {rings} Übergangs-Ring(e) aus braunen Meeresboden-Kacheln (Kanten, Ecken, Spitzen) – weicher Übergang vom Boden zum Kartenwasser.");
            }
            if (s.Rows > 0 && s.OuterRaise)
            {
                sb.AppendLine("• Der äußere Rand steigt zum Kartenwasser hin an (wie map0) – keine Stufe zwischen Boden und offenem Meer.");
            }
            if (s.Rows > 0 && !string.IsNullOrWhiteSpace(s.MapWaterEdge))
            {
                sb.AppendLine($"• Rand-Statics {s.MapWaterEdge} auf dem Kartenwasser (Höhen {s.MapWaterEdgeZ}) schließen den Meeresboden sauber ab.");
            }
            if (!string.IsNullOrWhiteSpace(s.LandRings))
            {
                RingProfile ring = RingProfile.Load(s.LandRings);
                sb.AppendLine(ring == null
                    ? $"• Land-Ringe '{s.LandRings}' (Profil nicht gefunden)."
                    : $"• Vorher fällt das Land in Ringen zum Meer ab (Profil '{s.LandRings}': {string.Join(" ", ring.Values())}) – ein sanfter Keil statt einer Kante.");
            }
            if (s.ClearPlants)
            {
                sb.AppendLine("• Pflanzen und Deko auf der Uferkachel werden entfernt (Bauten bleiben).");
            }
            sb.AppendLine();
            sb.AppendLine("Gut geeignet für:");
            foreach (string use in Uses(s))
            {
                sb.AppendLine("• " + use);
            }
            if (built != null)
            {
                int statics = built.AllStatics().Count();
                int seabed = Enumerable.Range(0, built.Width * built.Height).Count(i => built.Tiles[i] != 0xA8 && built.Tiles[i] != Meadow && built.Tiles[i] != Sand);
                sb.AppendLine();
                sb.AppendLine($"Test-Insel ({built.Width} × {built.Height}): {statics} Wasser-Statics, {seabed} Meeresboden-Kacheln.");
            }
            return sb.ToString();
        }

        private static IEnumerable<string> Uses(CoastStyle s)
        {
            if (s.Line == CoastLine.Low)
            {
                yield return "flache Strände und Buchten, an denen das Wasser nah ans Land kommt";
            }
            else
            {
                yield return "Inseln und Küsten mit klarer Uferkante, Steilufer, Hafenkanten";
            }
            if (s.Rows <= 0)
            {
                yield return "Seen, Buchten und kleine Meere mit durchsichtigem Wasser (der Grund ist überall zu sehen)";
            }
            else
            {
                yield return "große Meere und die offene See: wenig Statics, Kartenwasser wie im Original-Client";
            }
            if (!string.IsNullOrWhiteSpace(s.LandRings))
            {
                yield return "sanft abfallende Ufer (Wiesen, Sandstrände)";
            }
            if (!string.IsNullOrWhiteSpace(s.SeabedRings))
            {
                yield return "einen Look wie die OSI-Original-Karte (braune Übergänge im flachen Wasser)";
            }
        }

        private static string Signed(int v) => v >= 0 ? "+" + v : "−" + (-v);
    }
}
