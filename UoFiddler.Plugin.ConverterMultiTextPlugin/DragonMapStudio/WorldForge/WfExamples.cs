// /***************************************************************************
//  *
//  * WorldForge – examples ("Beispiele"): a hand-made area (coast, mountain, forest …) saved as a folder with readable text
//  * files, a picture and the patterns learned from it. The folder is copied into the project
//  * (DragonMapStudio\WorldForge\Beispiele\<Kategorie>\<Name>) so the examples are there for learning and for reading.
//  *
//  *   info.txt          name, category, source map, coordinates, size, the description of what should be learned
//  *   hoehen.txt        land heights as a grid (x across, y down)
//  *   texturen.txt      land tile ids as a grid
//  *   statics.txt       every static: x y z id hue name (relative to the top left corner)
//  *   abstand.txt       row from the shore (+1 first land row, −1 first row under water statics)
//  *   bereich.json      everything exact (land, heights, statics) for programs
//  *   vorschau.png      picture of the CGI view
//  *   *.wfhoehen.json / *.wfbesetzung.json   height profile and population learned from the area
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
using System.Linq;
using System.Text;
using System.Text.Json;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public static class WfExamples
    {
        /// <summary>Categories = sub folders (ASCII only, so the names survive git and ZIP).</summary>
        public static readonly string[] Categories =
        {
            "Kueste", "Insel", "Berg", "Fluss", "See", "Wald", "Dschungel", "Wiese", "Sumpf", "Schnee", "Wueste", "Lava", "Stadt", "Weg", "Hoehle", "Sonstiges"
        };

        public static string Folder => Path.Combine(WfProject.Folder, "Beispiele");

        /// <summary>Name for files and folders: ASCII, no spaces (ä → ae, ' ' → '_').</summary>
        public static string SafeName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? string.Empty).Trim())
            {
                switch (c)
                {
                    case 'ä': sb.Append("ae"); break;
                    case 'ö': sb.Append("oe"); break;
                    case 'ü': sb.Append("ue"); break;
                    case 'Ä': sb.Append("Ae"); break;
                    case 'Ö': sb.Append("Oe"); break;
                    case 'Ü': sb.Append("Ue"); break;
                    case 'ß': sb.Append("ss"); break;
                    case ' ': sb.Append('_'); break;
                    default:
                        if (char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-')
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.Length == 0 ? "Beispiel" : sb.ToString();
        }

        /// <summary>Next free number: Kueste_Sand_flach → Kueste_Sand_flach_01, _02 …</summary>
        public static string NextName(string category, string name)
        {
            string baseName = SafeName(name);
            if (!baseName.StartsWith(category + "_", StringComparison.OrdinalIgnoreCase))
            {
                baseName = category + "_" + baseName;
            }
            string dir = Path.Combine(Folder, category);
            for (int n = 1; n < 1000; n++)
            {
                string candidate = $"{baseName}_{n:00}";
                if (!Directory.Exists(Path.Combine(dir, candidate)))
                {
                    return candidate;
                }
            }
            return baseName + "_" + DateTime.Now.ToString("HHmmss");
        }

        private sealed class AreaData
        {
            public string Name { get; set; }
            public string Category { get; set; }
            public string SourceMap { get; set; }
            public int X { get; set; }
            public int Y { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
            public int[] Land { get; set; }
            public int[] Z { get; set; }
            public List<int[]> Statics { get; set; } = new List<int[]>();   // dx, dy, z, id, hue
        }

        /// <summary>Writes the example folder and returns its path.</summary>
        public static string Save(MapData map, Rectangle area, string category, string name, string description, out string report)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, map.Width, map.Height));
            string folder = Path.Combine(Folder, category, name);
            Directory.CreateDirectory(folder);
            int w = area.Width, h = area.Height;

            var data = new AreaData
            {
                Name = name, Category = category, SourceMap = Path.GetFileName(map.Source), X = area.X, Y = area.Y, Width = w, Height = h,
                Land = new int[w * h], Z = new int[w * h]
            };
            var heights = new StringBuilder();
            var tex = new StringBuilder();
            var statics = new StringBuilder();
            string header = "      " + string.Concat(Enumerable.Range(0, w).Select(x => $"{x,5}"));
            heights.AppendLine($"Höhen (Z) – {name}, links oben = ({area.X}, {area.Y}) in {data.SourceMap}");
            heights.AppendLine(header);
            tex.AppendLine($"Texturen (Land-ID hex) – {name}, links oben = ({area.X}, {area.Y})");
            tex.AppendLine(header);
            statics.AppendLine($"Statics – {name}: x y (relativ zu links oben), z, id, hue, name");
            for (int y = 0; y < h; y++)
            {
                heights.Append($"{y,5} ");
                tex.Append($"{y,5} ");
                for (int x = 0; x < w; x++)
                {
                    int mx = area.X + x, my = area.Y + y;
                    int z = map.LandZ(mx, my);
                    ushort id = map.LandId(mx, my);
                    data.Land[y * w + x] = id;
                    data.Z[y * w + x] = z;
                    heights.Append($"{z,5}");
                    tex.Append($" {id:x4}");
                    foreach (StaticItem s in map.StaticsAt(mx, my).OrderBy(s => s.Z))
                    {
                        data.Statics.Add(new[] { x, y, s.Z, s.Id, s.Hue });
                        statics.AppendLine($"{x,4} {y,4} {s.Z,5}  {s.Id:x4}  {s.Hue,4}  {UoArtCache.ItemName(s.Id)}");
                    }
                }
                heights.AppendLine();
                tex.AppendLine();
            }
            File.WriteAllText(Path.Combine(folder, "hoehen.txt"), heights.ToString(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "texturen.txt"), tex.ToString(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "statics.txt"), statics.ToString(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "bereich.json"), JsonSerializer.Serialize(data), Encoding.UTF8);

            // rows from the shore
            int[] dist = WfHeightProfile.Distances(map, area);
            var ab = new StringBuilder();
            ab.AppendLine("Reihe vom Ufer: +1 = erste Land-Reihe, -1 = erste Reihe unter Wasser-Statics, 0 = tiefes Wasser / weit weg");
            ab.AppendLine(header);
            for (int y = 0; y < h; y++)
            {
                ab.Append($"{y,5} ");
                for (int x = 0; x < w; x++)
                {
                    ab.Append($"{dist[y * w + x],5}");
                }
                ab.AppendLine();
            }
            File.WriteAllText(Path.Combine(folder, "abstand.txt"), ab.ToString(), Encoding.UTF8);

            // patterns learned from the example (kept in the example folder)
            var learned = new List<string>();
            try
            {
                WfHeightPattern hp = WfHeightProfile.Learn(map, area, name, out string hr);
                if (hp.Rows.Count > 0)
                {
                    hp.Source = $"Beispiel {category}/{name}";
                    hp.Save(folder);
                    learned.Add("Höhenprofil: " + hr);
                }
            }
            catch (Exception ex)
            {
                learned.Add("Höhenprofil nicht gelernt: " + ex.Message);
            }
            try
            {
                WfPopulationPattern pp = WfPopulation.Learn(map, area, name, out string pr);
                if (pp.Rules.Count > 0)
                {
                    pp.Source = $"Beispiel {category}/{name}";
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, SafeName(name) + ".wfbesetzung.json"), JsonSerializer.Serialize(pp));
                    learned.Add("Besetzung: " + pr);
                }
            }
            catch (Exception ex)
            {
                learned.Add("Besetzung nicht gelernt: " + ex.Message);
            }

            // picture of the CGI view
            try
            {
                int pw = Math.Clamp(w * 44 + 200, 600, 1600), ph = Math.Clamp(h * 44 / 2 + 300, 450, 1100);
                using (Bitmap b = WfSelfCheck.RenderCgi(map, area.X + w / 2.0, area.Y + h / 2.0, pw, ph, w > 40 || h > 40 ? -1 : 0))
                {
                    b.Save(Path.Combine(folder, "vorschau.png"), ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                learned.Add("Kein Vorschaubild: " + ex.Message);
            }

            int nStatics = data.Statics.Count;
            var info = new StringBuilder();
            info.AppendLine($"Name:        {name}");
            info.AppendLine($"Kategorie:   {category}");
            info.AppendLine($"Gespeichert: {DateTime.Now:yyyy-MM-dd HH:mm}");
            info.AppendLine($"Karte:       {data.SourceMap}");
            info.AppendLine($"Bereich:     x {area.X}, y {area.Y}, {w} × {h} Tiles ({nStatics} Statics)");
            info.AppendLine();
            info.AppendLine("Beschreibung (was ist hier richtig gemacht / was soll gelernt und automatisch gemacht werden):");
            info.AppendLine(string.IsNullOrWhiteSpace(description) ? "(keine)" : description.Trim());
            info.AppendLine();
            info.AppendLine("Gelernt:");
            foreach (string l in learned)
            {
                info.AppendLine("  " + l);
            }
            info.AppendLine();
            info.AppendLine("Dateien: hoehen.txt, texturen.txt, statics.txt, abstand.txt, bereich.json, vorschau.png, *.wfhoehen.json, *.wfbesetzung.json");
            File.WriteAllText(Path.Combine(folder, "info.txt"), info.ToString(), Encoding.UTF8);
            report = $"{w}×{h}, {nStatics} Statics. " + string.Join(" · ", learned.Select(l => l.Split(':')[0]));
            return folder;
        }
    }
}
