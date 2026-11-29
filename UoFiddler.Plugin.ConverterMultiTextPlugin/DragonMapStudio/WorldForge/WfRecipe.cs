// /***************************************************************************
//  *
//  * WorldForge – world recipe ("Welt-Rezept"): how many continents / islands / islets, their size and shape (round, oval, long,
//  * long and thin, rugged, square, ring, atoll, volcano), the mix of themes (jungle, forest, desert, snow …), mountains and their
//  * height, rivers, towns, lakes, mountain ranges per island, dungeons and cave entrances, beach width, coast style, own
//  * templates (cut-outs saved from the CGI view) placed on the islands – or a sketch instead of the islands.
//  * The recipe makes the elements of a WorldForge project; it is saved as JSON (WorldForge\Rezepte\*.wfrezept.json) to make the
//  * same kind of world again or to load it.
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public enum WfShape
    {
        [Description("Rund")] Round,
        [Description("Oval")] Oval,
        [Description("Länglich (Länge : Breite = 'Streckung')")] Long,
        [Description("Lang und schmal")] LongThin,
        [Description("Zerklüftet")] Rugged,
        [Description("Eckig")] Square,
        [Description("Ring-Insel mit Bucht")] Ring,
        [Description("Atoll (Kranz kleiner Inseln)")] Atoll,
        [Description("Vulkan-Insel")] Volcano,
        [Description("Gemischt (zufällig je Insel)")] Mixed
    }

    /// <summary>One line of the recipe: e.g. "2 big long continents, jungle and forest, high mountains, 3 rivers each".</summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfLandGroup
    {
        [Category("1 Gruppe"), DisplayName("Name")] public string Name { get; set; } = "Inseln";
        [Category("1 Gruppe"), DisplayName("Anzahl")] public int Count { get; set; } = 4;

        [Category("2 Größe & Form"), DisplayName("Größe min (0..1)"), Description("Durchmesser als Anteil der kürzeren Kartenseite (0,4 = Kontinent, 0,15 = Insel, 0,03 = Eiland).")]
        public double SizeMin { get; set; } = 0.12;

        [Category("2 Größe & Form"), DisplayName("Größe max (0..1)")] public double SizeMax { get; set; } = 0.2;
        [Category("2 Größe & Form"), DisplayName("Form")] public WfShape Shape { get; set; } = WfShape.Oval;
        [Category("2 Größe & Form"), DisplayName("Streckung"), Description("Nur 'Länglich': Länge : Breite (1 = rund, 3 = dreimal so lang wie breit).")] public double Elongation { get; set; } = 2.5;
        [Category("2 Größe & Form"), DisplayName("Küsten-Rauheit (0..1)"), Description("0 = glatt, 1 = stark zerklüftet.")] public double Roughness { get; set; } = 0.6;

        [Category("3 Gelände"), DisplayName("Themen (Gewicht)"), Description("Welche Themen in welchem Verhältnis, z. B. 'Jungle 2, Temperate 1, Desert 1'. Namen: Temperate (Wald / Gras), Jungle, Desert, Snow, Swamp, Savanna, Volcanic, Wasteland, Auto.")]
        public string Themes { get; set; } = "Temperate 2, Jungle 1, Desert 1";

        [Category("3 Gelände"), DisplayName("Gebirge (0..1)"), Description("Anteil der Fläche mit Fels.")] public double Mountains { get; set; } = 0.2;
        [Category("3 Gelände"), DisplayName("Gipfel min (Z)")] public int PeakMin { get; set; } = 45;
        [Category("3 Gelände"), DisplayName("Gipfel max (Z)")] public int PeakMax { get; set; } = 75;
        [Category("3 Gelände"), DisplayName("Gebirgszüge je Insel"), Description("Zusätzliche lange Gebirgszüge quer über die Insel.")] public int Ranges { get; set; }
        [Category("3 Gelände"), DisplayName("Wald-Anteil (0..1)")] public double Forest { get; set; } = 0.5;
        [Category("3 Gelände"), DisplayName("Flüsse je Insel"), Description("−1 = nach Größe.")] public int Rivers { get; set; } = -1;
        [Category("3 Gelände"), DisplayName("Seen je Insel")] public int Lakes { get; set; }
        [Category("3 Gelände"), DisplayName("Städte je Insel"), Description("−1 = nach Größe, 0 = keine.")] public int Towns { get; set; } = 1;

        public override string ToString() => $"{Count} × {Name} ({Shape}, {SizeMin:0.##}–{SizeMax:0.##})";
    }

    /// <summary>Own templates (cut-outs of a map, *.wftemplate.json) put on the islands.</summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfStampPlacement
    {
        [DisplayName("Vorlagen-Datei"), Description("*.wftemplate.json (CGI ▸ Bereich als Vorlage speichern / WorldForge ▸ Vorlage speichern).")]
        [Editor(typeof(System.Windows.Forms.Design.FileNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string File { get; set; } = string.Empty;

        [DisplayName("Anzahl")] public int Count { get; set; } = 1;
        [DisplayName("Nur auf Thema"), Description("Leer = auf jeder Insel, sonst nur auf Inseln mit diesem Thema (z. B. Jungle).")] public string Theme { get; set; } = string.Empty;
        [DisplayName("Mit Statics")] public bool Statics { get; set; } = true;

        public override string ToString() => $"{Count} × {Path.GetFileName(File)}";
    }

    public sealed class WfRecipe
    {
        [Category("1 Welt"), DisplayName("Name")] public string Name { get; set; } = "Meine Welt";
        [Category("1 Welt"), DisplayName("Breite (Tiles)"), Description("Vielfaches von 8.")] public int Width { get; set; } = 2304;
        [Category("1 Welt"), DisplayName("Höhe (Tiles)")] public int Height { get; set; } = 1600;
        [Category("1 Welt"), DisplayName("Seed"), Description("0 = jedes Mal neu würfeln. Gleiche Zahl = gleiche Welt.")] public int Seed { get; set; }
        [Category("1 Welt"), DisplayName("Abstand zwischen Inseln (Tiles)")] public int Spacing { get; set; } = 24;
        [Category("1 Welt"), DisplayName("Rand zum Kartenrand (Tiles)")] public int Margin { get; set; } = 40;

        [Category("2 Land"), DisplayName("Land-Gruppen"), Description("Jede Gruppe: Anzahl, Größe, Form, Themen, Gebirge, Flüsse, Städte … (Klick auf … zum Bearbeiten). Größte Gruppen zuerst.")]
        public List<WfLandGroup> Groups { get; set; } = new List<WfLandGroup>();

        [Category("2 Land"), DisplayName("Skizze statt Inseln"), Description("Bild (PNG / BMP / JPG): Farben = Gelände bzw. Umriss. Gesetzt = die Land-Gruppen werden nicht benutzt.")]
        [Editor(typeof(System.Windows.Forms.Design.FileNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string Sketch { get; set; } = string.Empty;

        [Category("2 Land"), DisplayName("Skizzen-Art")] public WfSketchMode SketchMode { get; set; } = WfSketchMode.TerrainColors;

        [Category("3 Unterwelt"), DisplayName("Dungeons"), Description("Anzahl Dungeons (eigener Bereich am rechten Rand). 0 = keine.")] public int Dungeons { get; set; } = 6;
        [Category("3 Unterwelt"), DisplayName("Höhleneingänge"), Description("Unsichtbare Eingänge an Berghängen.")] public int CaveEntrances { get; set; } = 8;

        [Category("4 Küste & Berge"), DisplayName("Strand-Breite (Tiles)")] public int BeachWidth { get; set; } = 6;
        [Category("4 Küste & Berge"), DisplayName("Küsten-Stil"), TypeConverter(typeof(CoastStyleNameConverter))] public string CoastStyle { get; set; } = "Caeri-High";
        [Category("4 Küste & Berge"), DisplayName("Berg-Ringprofil"), TypeConverter(typeof(RingProfileNameConverter)), Description("Höhen je Berg-Ring aus einem Ring-Profil (leer = Standard).")] public string MountainRings { get; set; } = string.Empty;

        [Category("5 Eigene Vorlagen"), DisplayName("Vorlagen auf den Inseln"), Description("Eigene Ausschnitte (Städte, Ruinen, Küstenstücke …) zufällig auf passende Inseln setzen.")]
        public List<WfStampPlacement> Stamps { get; set; } = new List<WfStampPlacement>();

        public static string Folder => Path.Combine(WfProject.Folder, "Rezepte");

        /// <summary>A start recipe: 2 continents, 5 islands, 18 islets, 6 dungeons.</summary>
        public static WfRecipe Default()
        {
            var r = new WfRecipe();
            r.Groups.Add(new WfLandGroup { Name = "Kontinente", Count = 2, SizeMin = 0.38, SizeMax = 0.48, Shape = WfShape.Long, Elongation = 1.8, Themes = "Temperate 2, Jungle 1, Snow 1", Mountains = 0.25, PeakMin = 70, PeakMax = 95, Ranges = 1, Rivers = 4, Lakes = 1, Towns = 3, Forest = 0.55 });
            r.Groups.Add(new WfLandGroup { Name = "Inseln", Count = 5, SizeMin = 0.12, SizeMax = 0.2, Shape = WfShape.Mixed, Themes = "Jungle 2, Desert 1, Swamp 1, Savanna 1, Volcanic 1", Mountains = 0.2, PeakMin = 45, PeakMax = 70, Rivers = 1, Towns = 1, Forest = 0.6 });
            r.Groups.Add(new WfLandGroup { Name = "Eilande", Count = 18, SizeMin = 0.02, SizeMax = 0.05, Shape = WfShape.Round, Roughness = 0.4, Themes = "Jungle 1, Temperate 1, Desert 1", Mountains = 0.1, PeakMin = 25, PeakMax = 40, Rivers = 0, Towns = 0, Forest = 0.4 });
            return r;
        }

        public string Save()
        {
            Directory.CreateDirectory(Folder);
            string safe = string.Concat((Name ?? "Rezept").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = Path.Combine(Folder, safe + ".wfrezept.json");
            File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            return path;
        }

        public static WfRecipe Load(string path) => JsonSerializer.Deserialize<WfRecipe>(File.ReadAllText(path)) ?? Default();

        public static List<string> All()
        {
            Directory.CreateDirectory(Folder);
            return Directory.GetFiles(Folder, "*.wfrezept.json").OrderBy(f => f).ToList();
        }

        private static List<(WfTheme theme, double weight)> ParseThemes(string text)
        {
            var list = new List<(WfTheme, double)>();
            foreach (string part in (text ?? string.Empty).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] t = part.Trim().Split(new[] { ' ', ':', '=' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length == 0 || !Enum.TryParse(t[0], true, out WfTheme theme))
                {
                    continue;
                }
                double w = t.Length > 1 && double.TryParse(t[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 1;
                list.Add((theme, Math.Max(0.01, w)));
            }
            if (list.Count == 0)
            {
                list.Add((WfTheme.Temperate, 1));
            }
            return list;
        }

        /// <summary>The project for this recipe (the other settings come from 'basis', e.g. the current project).</summary>
        public WfProject Make(WfProject basis, out int seedUsed)
        {
            WfProject p = basis?.Clone() ?? new WfProject();
            seedUsed = Seed != 0 ? Seed : Environment.TickCount & 0xFFFF;
            p.Name = Name;
            p.Width = Math.Max(64, Width / 8 * 8);
            p.Height = Math.Max(64, Height / 8 * 8);
            p.Seed = seedUsed;
            p.Ground.BeachWidth = BeachWidth;
            p.Water.CoastMode = WfCoastMode.Osi;
            p.Water.CoastStyle = string.IsNullOrWhiteSpace(CoastStyle) ? "Caeri-High" : CoastStyle;
            p.Fix.MountainRingProfile = MountainRings ?? string.Empty;
            p.Dungeons.CaveEntrances = CaveEntrances;
            p.Features = new List<WfFeature>();
            var rnd = new Random(seedUsed);
            int W = p.Width, H = p.Height;
            int seaW = Dungeons > 0 ? (int)(W * 0.8) : W;
            if (!string.IsNullOrWhiteSpace(Sketch) && File.Exists(Sketch))
            {
                p.Base = WfBase.Sketch;
                p.SketchFile = Sketch;
                p.SketchMode = SketchMode;
            }
            else
            {
                p.Base = WfBase.Features;
                PlaceGroups(p, rnd, seaW, H);
            }
            if (Dungeons > 0)
            {
                int dx0 = seaW + 16;
                p.Features.Add(new WfFeature
                {
                    Name = "Dungeons", Kind = WfFeatureKind.DungeonArea, X = (dx0 + W) / 2, Y = H / 2,
                    RadiusX = Math.Max(16, (W - dx0) / 2 - 8), RadiusY = H / 2 - 8, Dungeons = Dungeons
                });
            }
            PlaceStamps(p, rnd);
            return p;
        }

        private void PlaceGroups(WfProject p, Random rnd, int seaW, int H)
        {
            int minSide = Math.Min(seaW, H);
            var placed = new List<(double x, double y, double r)>();
            bool TryPlace(double r, out double x, out double y)
            {
                for (int attempt = 0; attempt < 500; attempt++)
                {
                    x = Margin + r + rnd.NextDouble() * Math.Max(1, seaW - 2 * (Margin + r));
                    y = Margin + r + rnd.NextDouble() * Math.Max(1, H - 2 * (Margin + r));
                    bool ok = true;
                    foreach (var q in placed)
                    {
                        double dx = q.x - x, dy = q.y - y, need = q.r + r + Spacing;
                        if (dx * dx + dy * dy < need * need)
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
            WfShape[] mixed = { WfShape.Round, WfShape.Oval, WfShape.Long, WfShape.Rugged, WfShape.Ring, WfShape.Volcano };
            foreach (WfLandGroup g in Groups.Where(g => g.Count > 0).OrderByDescending(g => g.SizeMax))
            {
                var themes = ParseThemes(g.Themes);
                double total = themes.Sum(t => t.weight);
                for (int k = 0; k < g.Count; k++)
                {
                    WfShape shape = g.Shape == WfShape.Mixed ? mixed[rnd.Next(mixed.Length)] : g.Shape;
                    double size = g.SizeMin + rnd.NextDouble() * Math.Max(0, g.SizeMax - g.SizeMin);
                    double r = Math.Max(4, size * minSide / 2);
                    double e = shape == WfShape.Long ? Math.Max(1, g.Elongation) : shape == WfShape.LongThin ? 4.5 : shape == WfShape.Oval ? 1.5 : 1;
                    double rx = r * Math.Sqrt(e), ry = r / Math.Sqrt(e);
                    double x = 0, y = 0;
                    bool ok = false;
                    for (int shrink = 0; shrink < 5 && !ok; shrink++)
                    {
                        ok = TryPlace(Math.Max(rx, ry), out x, out y);
                        if (!ok)
                        {
                            rx *= 0.85;
                            ry *= 0.85;
                        }
                    }
                    if (!ok)
                    {
                        continue;
                    }
                    double pick = rnd.NextDouble() * total;
                    WfTheme theme = themes[0].theme;
                    foreach (var t in themes)
                    {
                        if ((pick -= t.weight) < 0)
                        {
                            theme = t.theme;
                            break;
                        }
                    }
                    var f = new WfFeature
                    {
                        Name = $"{g.Name} {k + 1}", Kind = WfFeatureKind.Island, Theme = theme, X = (int)x, Y = (int)y,
                        RadiusX = (int)rx, RadiusY = (int)ry, Rotation = rnd.Next(180),
                        Roughness = Math.Clamp(shape == WfShape.Rugged ? Math.Max(0.85, g.Roughness) : g.Roughness, 0, 1),
                        Squareness = shape == WfShape.Square ? 0.65 : 0,
                        Mountains = g.Mountains, Peak = g.PeakMin + rnd.Next(Math.Max(1, g.PeakMax - g.PeakMin + 1)),
                        ForestAmount = g.Forest, Rivers = g.Rivers, AutoTowns = g.Towns, SeedOffset = rnd.Next(1000)
                    };
                    if (shape == WfShape.Ring)
                    {
                        f.Kind = WfFeatureKind.Ring;
                        f.RadiusY = f.RadiusX = (int)r;
                        f.GapDirection = rnd.Next(360);
                        f.GapAngle = 50 + rnd.Next(40);
                    }
                    else if (shape == WfShape.Atoll)
                    {
                        f.Kind = WfFeatureKind.Atoll;
                        f.RadiusY = f.RadiusX = (int)r;
                        f.AtollIslands = 8 + rnd.Next(6);
                        f.Mountains = 0;
                        f.Rivers = 0;
                    }
                    else if (shape == WfShape.Volcano)
                    {
                        f.Kind = WfFeatureKind.Volcano;
                        f.Theme = WfTheme.Volcanic;
                        f.Rivers = 0;
                    }
                    p.Features.Add(f);
                    // mountain ranges across the island and lakes inside
                    for (int m = 0; m < g.Ranges && f.Kind == WfFeatureKind.Island; m++)
                    {
                        double a = (f.Rotation + rnd.Next(-25, 26)) * Math.PI / 180, off = (rnd.NextDouble() - 0.5) * 0.5;
                        p.Features.Add(new WfFeature
                        {
                            Name = $"Gebirgszug {f.Name}", Kind = WfFeatureKind.MountainRange, Theme = f.Theme,
                            X = (int)(x - Math.Cos(a) * rx * 0.6 + Math.Sin(a) * ry * off), Y = (int)(y - Math.Sin(a) * rx * 0.6 - Math.Cos(a) * ry * off),
                            X2 = (int)(x + Math.Cos(a) * rx * 0.5 + Math.Sin(a) * ry * off), Y2 = (int)(y + Math.Sin(a) * rx * 0.5 - Math.Cos(a) * ry * off),
                            RadiusX = (int)Math.Max(10, Math.Min(rx, ry) * 0.22), Peak = Math.Max(f.Peak, g.PeakMax)
                        });
                    }
                    for (int l = 0; l < g.Lakes && f.Kind == WfFeatureKind.Island; l++)
                    {
                        double a = rnd.NextDouble() * Math.PI * 2, d = rnd.NextDouble() * 0.45;
                        int lr = (int)Math.Max(5, Math.Min(rx, ry) * (0.08 + rnd.NextDouble() * 0.08));
                        p.Features.Add(new WfFeature
                        {
                            Name = $"See {f.Name}", Kind = WfFeatureKind.Lake, Theme = f.Theme,
                            X = (int)(x + Math.Cos(a) * rx * d), Y = (int)(y + Math.Sin(a) * ry * d), RadiusX = lr, RadiusY = (int)(lr * 0.75), Rotation = rnd.Next(180)
                        });
                    }
                }
            }
        }

        private void PlaceStamps(WfProject p, Random rnd)
        {
            var islands = p.Features.Where(f => f.Kind == WfFeatureKind.Island || f.Kind == WfFeatureKind.Ring).ToList();
            foreach (WfStampPlacement s in Stamps.Where(s => s.Count > 0 && !string.IsNullOrWhiteSpace(s.File)))
            {
                var fit = islands.Where(f => string.IsNullOrWhiteSpace(s.Theme) || string.Equals(f.Theme.ToString(), s.Theme.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                if (fit.Count == 0)
                {
                    fit = islands;
                }
                for (int k = 0; k < s.Count && fit.Count > 0; k++)
                {
                    WfFeature f = fit[rnd.Next(fit.Count)];
                    double a = rnd.NextDouble() * Math.PI * 2, d = rnd.NextDouble() * 0.4;
                    p.Features.Add(new WfFeature
                    {
                        Name = "Vorlage " + Path.GetFileNameWithoutExtension(s.File), Kind = WfFeatureKind.Template, TemplateFile = s.File, TemplateStatics = s.Statics,
                        X = (int)(f.X + Math.Cos(a) * f.RadiusX * d), Y = (int)(f.Y + Math.Sin(a) * f.RadiusY * d)
                    });
                }
            }
        }
    }
}
