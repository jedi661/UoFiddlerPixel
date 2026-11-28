// /***************************************************************************
//  *
//  * WorldForge – world generator for Dragon Map Studio
//  * Model: terrain classes, world elements (islands, ring islands, volcanoes …) and the settings of every phase.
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

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    /// <summary>Terrain classes of the WorldForge world (turned into Dragon groups at the end, see <see cref="WfGroupMap"/>).</summary>
    public enum WfTerrain : byte
    {
        DeepWater,
        Shelf,
        Beach,
        Grass,
        Forest,
        Jungle,
        Swamp,
        Desert,
        Savanna,
        Prairie,
        Wasteland,
        Rock,
        Snow,
        SnowForest,
        SnowMeadow,
        Lava,
        Dirt,
        Cobble,
        Clearcut,
        Marble,
        Glacier,
        CaveEntrance,
        DungeonFloor,
        Void,

        /// <summary>Taken over unchanged from a Dragon colour map (colour index in <see cref="WfWorld.Original"/>).</summary>
        Keep = 255
    }

    public static class WfTerrainInfo
    {
        public const int Count = (int)WfTerrain.Void + 1;

        private static readonly string[] Names =
        {
            "Tiefes Wasser", "Schelf (Flachwasser)", "Strand", "Gras", "Wald", "Dschungel", "Sumpf", "Wüste", "Savanne",
            "Prärie", "Ödland / Asche", "Fels / Gebirge", "Schnee", "Schneewald", "Schneewiese", "Lava", "Erdweg",
            "Pflaster", "Lichtung / Feld", "Marmor", "Gletscher", "Höhleneingang", "Höhlenboden", "Leere (schwarz)"
        };

        /// <summary>Colours of the preview and of the sketch import ("Gelände-Farben").</summary>
        public static readonly Color[] Colors =
        {
            Color.FromArgb(22, 52, 92), Color.FromArgb(44, 100, 150), Color.FromArgb(222, 204, 146), Color.FromArgb(92, 142, 52),
            Color.FromArgb(38, 92, 32), Color.FromArgb(24, 112, 44), Color.FromArgb(72, 92, 58), Color.FromArgb(214, 184, 118),
            Color.FromArgb(172, 160, 82), Color.FromArgb(150, 172, 80), Color.FromArgb(112, 102, 86), Color.FromArgb(132, 126, 120),
            Color.FromArgb(244, 244, 248), Color.FromArgb(186, 210, 198), Color.FromArgb(222, 232, 230), Color.FromArgb(214, 52, 20),
            Color.FromArgb(122, 92, 60), Color.FromArgb(92, 92, 98), Color.FromArgb(142, 122, 70), Color.FromArgb(204, 204, 192),
            Color.FromArgb(200, 230, 252), Color.FromArgb(62, 40, 30), Color.FromArgb(102, 82, 70), Color.FromArgb(0, 0, 0)
        };

        public static string Name(WfTerrain t) => t == WfTerrain.Keep ? "Original-Farbe" : (int)t < Names.Length ? Names[(int)t] : t.ToString();

        public static bool IsWater(WfTerrain t) => t == WfTerrain.DeepWater || t == WfTerrain.Shelf;

        public static bool IsLand(WfTerrain t) => !IsWater(t) && t != WfTerrain.Void && t != WfTerrain.DungeonFloor;

        public static bool IsMountain(WfTerrain t) => t == WfTerrain.Rock || t == WfTerrain.Snow || t == WfTerrain.Glacier;
    }

    /// <summary>Dragon group of every terrain class (IMod13 numbers, editable).</summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfGroupMap
    {
        [DisplayName("Tiefes Wasser"), Description("Dragon-Gruppe (dezimal). IMod13: 2 = Water.")]
        public int DeepWater { get; set; } = 0x02;

        [DisplayName("Schelf-Boden"), Description("Boden unter dem Flachwasser (IMod13: 5 = Desert/Sand). Darüber kommen Wasser-Statics.")]
        public int Shelf { get; set; } = 0x05;

        [DisplayName("Strand")] public int Beach { get; set; } = 0x05;
        [DisplayName("Gras")] public int Grass { get; set; } = 0x00;
        [DisplayName("Wald")] public int Forest { get; set; } = 0x01;
        [DisplayName("Dschungel")] public int Jungle { get; set; } = 0x08;
        [DisplayName("Sumpf")] public int Swamp { get; set; } = 0x18;
        [DisplayName("Wüste")] public int Desert { get; set; } = 0x05;
        [DisplayName("Savanne")] public int Savanna { get; set; } = 0x1a;
        [DisplayName("Prärie")] public int Prairie { get; set; } = 0x19;
        [DisplayName("Ödland / Asche")] public int Wasteland { get; set; } = 0x0b;
        [DisplayName("Fels / Gebirge")] public int Rock { get; set; } = 0x06;
        [DisplayName("Schnee")] public int Snow { get; set; } = 0x07;
        [DisplayName("Schneewald")] public int SnowForest { get; set; } = 0x17;
        [DisplayName("Schneewiese")] public int SnowMeadow { get; set; } = 0x16;
        [DisplayName("Lava")] public int Lava { get; set; } = 0x10;
        [DisplayName("Erdweg")] public int Dirt { get; set; } = 0x09;
        [DisplayName("Pflaster")] public int Cobble { get; set; } = 0x0a;
        [DisplayName("Lichtung / Feld")] public int Clearcut { get; set; } = 0x12;
        [DisplayName("Marmor")] public int Marble { get; set; } = 0x14;
        [DisplayName("Gletscher")] public int Glacier { get; set; } = 0x11;
        [DisplayName("Höhleneingang"), Description("IMod13: 29 (= 1d hex, Invisible Cave entrance).")] public int CaveEntrance { get; set; } = 0x1d;
        [DisplayName("Höhlenboden"), Description("IMod13: 3 = Dungeon Caves.")] public int DungeonFloor { get; set; } = 0x03;
        [DisplayName("Leere"), Description("IMod13: 4 = black unwalkable.")] public int Void { get; set; } = 0x04;

        public int GroupOf(WfTerrain t)
        {
            switch (t)
            {
                case WfTerrain.DeepWater: return DeepWater;
                case WfTerrain.Shelf: return Shelf;
                case WfTerrain.Beach: return Beach;
                case WfTerrain.Grass: return Grass;
                case WfTerrain.Forest: return Forest;
                case WfTerrain.Jungle: return Jungle;
                case WfTerrain.Swamp: return Swamp;
                case WfTerrain.Desert: return Desert;
                case WfTerrain.Savanna: return Savanna;
                case WfTerrain.Prairie: return Prairie;
                case WfTerrain.Wasteland: return Wasteland;
                case WfTerrain.Rock: return Rock;
                case WfTerrain.Snow: return Snow;
                case WfTerrain.SnowForest: return SnowForest;
                case WfTerrain.SnowMeadow: return SnowMeadow;
                case WfTerrain.Lava: return Lava;
                case WfTerrain.Dirt: return Dirt;
                case WfTerrain.Cobble: return Cobble;
                case WfTerrain.Clearcut: return Clearcut;
                case WfTerrain.Marble: return Marble;
                case WfTerrain.Glacier: return Glacier;
                case WfTerrain.CaveEntrance: return CaveEntrance;
                case WfTerrain.DungeonFloor: return DungeonFloor;
                case WfTerrain.Void: return Void;
                default: return Grass;
            }
        }

        public override string ToString() => "Gruppen je Gelände";
    }

    public enum WfFeatureKind
    {
        [Description("Insel / Kontinent")] Island,
        [Description("Ring-Insel (Bucht in der Mitte)")] Ring,
        [Description("Vulkan-Insel (Krater, Lava)")] Volcano,
        [Description("Atoll (Kranz kleiner Inseln)")] Atoll,
        [Description("Gebirgszug (Linie von A nach B)")] MountainRange,
        [Description("See (im Land)")] Lake,
        [Description("Stadt")] Town,
        [Description("Dungeon-Bereich")] DungeonArea
    }

    public enum WfTheme
    {
        [Description("Automatisch (Klima nach Lage)")] Auto,
        [Description("Gemäßigt (Gras, Wälder)")] Temperate,
        [Description("Dschungel")] Jungle,
        [Description("Schnee")] Snow,
        [Description("Wüste")] Desert,
        [Description("Sumpf")] Swamp,
        [Description("Savanne")] Savanna,
        [Description("Vulkanisch (Asche, Lava)")] Volcanic,
        [Description("Ödland")] Wasteland
    }

    /// <summary>One element of the world. Coordinates are tiles of the target map.</summary>
    public sealed class WfFeature
    {
        [Category("1 Element"), DisplayName("Name")]
        public string Name { get; set; } = "Insel";

        [Category("1 Element"), DisplayName("Art")]
        public WfFeatureKind Kind { get; set; } = WfFeatureKind.Island;

        [Category("1 Element"), DisplayName("Thema"), Description("Bestimmt Boden, Bewuchs und Gebirge des Elements.")]
        public WfTheme Theme { get; set; } = WfTheme.Temperate;

        [Category("1 Element"), DisplayName("Aktiv")]
        public bool Enabled { get; set; } = true;

        [Category("2 Lage"), DisplayName("Mitte X")]
        public int X { get; set; } = 512;

        [Category("2 Lage"), DisplayName("Mitte Y")]
        public int Y { get; set; } = 512;

        [Category("2 Lage"), DisplayName("Radius X (Tiles)"), Description("Bei Gebirgszug: Breite des Zuges.")]
        public int RadiusX { get; set; } = 200;

        [Category("2 Lage"), DisplayName("Radius Y (Tiles)")]
        public int RadiusY { get; set; } = 150;

        [Category("2 Lage"), DisplayName("Drehung (Grad)")]
        public double Rotation { get; set; }

        [Category("2 Lage"), DisplayName("Ende X (Gebirgszug)")]
        public int X2 { get; set; } = 700;

        [Category("2 Lage"), DisplayName("Ende Y (Gebirgszug)")]
        public int Y2 { get; set; } = 600;

        [Category("3 Form"), DisplayName("Küsten-Rauheit (0..1)"), Description("0 = glatte Ellipse, 1 = stark zerklüftet.")]
        public double Roughness { get; set; } = 0.55;

        [Category("3 Form"), DisplayName("Eckigkeit (0..1)"), Description("0 = rund, 1 = eher rechteckig.")]
        public double Squareness { get; set; }

        [Category("3 Form"), DisplayName("Ring: Lücke (Grad)"), Description("Öffnung der Ring-Insel zum Meer (0 = geschlossen).")]
        public double GapAngle { get; set; } = 70;

        [Category("3 Form"), DisplayName("Ring: Richtung der Lücke (Grad)"), Description("0 = Osten, 90 = Süden.")]
        public double GapDirection { get; set; } = 90;

        [Category("3 Form"), DisplayName("Ring: Breite (0..1)"), Description("Anteil des Radius, der Land ist.")]
        public double RingWidth { get; set; } = 0.38;

        [Category("3 Form"), DisplayName("Atoll: Anzahl Inseln")]
        public int AtollIslands { get; set; } = 10;

        [Category("3 Form"), DisplayName("Atoll: Insel in der Mitte"), Description("Eine kleine Marmor-Insel (Tempel-Platz) in der Mitte.")]
        public bool AtollCenter { get; set; } = true;

        [Category("4 Gelände"), DisplayName("Gebirge (0..1)"), Description("Anteil der Fläche mit Gebirge (Fels).")]
        public double Mountains { get; set; } = 0.25;

        [Category("4 Gelände"), DisplayName("Höchste Höhe (Z)"), Description("Höhe der Gipfel bzw. des Gebirgszugs.")]
        public int Peak { get; set; } = 70;

        [Category("4 Gelände"), DisplayName("Wald-Anteil (0..1)")]
        public double ForestAmount { get; set; } = 0.45;

        [Category("4 Gelände"), DisplayName("Flüsse"), Description("Anzahl Flüsse (−1 = nach Größe).")]
        public int Rivers { get; set; } = -1;

        [Category("4 Gelände"), DisplayName("Städte"), Description("Anzahl automatischer Städte (−1 = nach Größe, 0 = keine). Eigene Städte als Element 'Stadt'.")]
        public int AutoTowns { get; set; } = -1;

        [Category("4 Gelände"), DisplayName("Seed-Versatz"), Description("Ändert nur dieses Element.")]
        public int SeedOffset { get; set; }

        [Category("5 Stadt"), DisplayName("Hafen"), Description("Steg ins Wasser, wenn die Stadt am Meer liegt.")]
        public bool Harbor { get; set; } = true;

        [Category("5 Stadt"), DisplayName("Platz in der Mitte")]
        public bool Plaza { get; set; } = true;

        [Category("6 Dungeon"), DisplayName("Dungeons im Bereich")]
        public int Dungeons { get; set; } = 6;

        public WfFeature Clone() => (WfFeature)MemberwiseClone();

        [Browsable(false), JsonIgnore]
        public bool IsLandShape => Kind == WfFeatureKind.Island || Kind == WfFeatureKind.Ring || Kind == WfFeatureKind.Volcano || Kind == WfFeatureKind.Atoll;

        [Browsable(false), JsonIgnore]
        public Rectangle Bounds
        {
            get
            {
                if (Kind == WfFeatureKind.MountainRange)
                {
                    int r = Math.Max(4, RadiusX);
                    return Rectangle.FromLTRB(Math.Min(X, X2) - r, Math.Min(Y, Y2) - r, Math.Max(X, X2) + r, Math.Max(Y, Y2) + r);
                }
                if (Kind == WfFeatureKind.DungeonArea)
                {
                    return new Rectangle(X - RadiusX, Y - RadiusY, RadiusX * 2, RadiusY * 2);
                }
                int m = (int)(Math.Max(RadiusX, RadiusY) * (1.35 + Roughness * 0.4)) + 4;
                return new Rectangle(X - m, Y - m, m * 2, m * 2);
            }
        }

        public override string ToString() => $"{Name}  [{WfModelText.KindName(Kind)}{(IsLandShape ? ", " + WfModelText.ThemeName(Theme) : string.Empty)}]{(Enabled ? string.Empty : "  (aus)")}";
    }

    public static class WfModelText
    {
        public static string KindName(WfFeatureKind k) => Desc(typeof(WfFeatureKind), k.ToString());

        public static string ThemeName(WfTheme t) => Desc(typeof(WfTheme), t.ToString());

        private static string Desc(Type t, string name)
        {
            var a = t.GetField(name)?.GetCustomAttributes(typeof(DescriptionAttribute), false).FirstOrDefault() as DescriptionAttribute;
            return a?.Description ?? name;
        }
    }

    public enum WfBase
    {
        [Description("Elemente (Inseln, Ringe, Vulkane … aus der Liste)")] Features,
        [Description("Skizze / Bild (plus Elemente)")] Sketch,
        [Description("Aktuelle Karte aus Dragon Map Studio")] StudioMap
    }

    public enum WfSketchMode
    {
        [Description("Gelände-Farben (WorldForge-Farben, nächste Farbe)")] TerrainColors,
        [Description("Gerendertes Bild / Foto (Farben werden erkannt)")] Rendered,
        [Description("Nur Umriss (Land / Wasser), Themen aus den Elementen")] Outline
    }

    public enum WfProjection
    {
        [Description("Von oben (1 Pixel = Fläche)")] TopDown,
        [Description("Isometrisch (wie die UO-Ansicht, um 45° gedreht)")] Isometric
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfGroundSettings
    {
        [DisplayName("Strand-Breite (Tiles)")] public int BeachWidth { get; set; } = 4;
        [DisplayName("Land-Grundhöhe (Z)")] public int BaseAltitude { get; set; } = 2;
        [DisplayName("Anstieg ins Inland (Z)"), Description("So viel steigt das Land von der Küste zur Mitte.")] public int InlandRise { get; set; } = 14;
        [DisplayName("Hügel (Z)"), Description("Stärke der Hügel.")] public int Hills { get; set; } = 8;
        [DisplayName("Hügel-Größe (Tiles)")] public int HillSize { get; set; } = 90;
        [DisplayName("Fels ab Höhe (Z)"), Description("Darüber wird Gebirge zu Fels.")] public int RockAltitude { get; set; } = 24;
        [DisplayName("Schnee ab Höhe (Z)"), Description("Darüber liegt Schnee auf den Gipfeln (Schnee-Thema: halbe Höhe).")] public int SnowAltitude { get; set; } = 60;
        [DisplayName("Bewuchs-Flecken (Tiles)"), Description("Größe der Wald- und Lichtungs-Flecken.")] public int PatchSize { get; set; } = 70;
        [DisplayName("Wasserhöhe (Z)")] public int WaterAltitude { get; set; } = -5;
        [DisplayName("Norden kalt"), Description("Für Thema 'Automatisch': Norden kalt, Süden warm.")] public bool NorthCold { get; set; } = true;
        [DisplayName("Einzel-Tiles entfernen"), Description("Glättet die Gelände-Klassen (keine 1-Tile-Flecken, weniger harte Übergänge).")] public bool CleanUp { get; set; } = true;
        public override string ToString() => "Grund";
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfWaterSettings
    {
        [DisplayName("Flüsse"), Description("Flüsse von den Bergen zum Meer.")] public bool Rivers { get; set; } = true;
        [DisplayName("Fluss-Breite Anfang")] public int RiverWidthStart { get; set; } = 2;
        [DisplayName("Fluss-Breite Mündung")] public int RiverWidthEnd { get; set; } = 6;
        [DisplayName("Ufer-Breite (Sand)")] public int BankWidth { get; set; } = 2;
        [DisplayName("Mäander (0..1)"), Description("Wie stark der Fluss schlängelt.")] public double Meander { get; set; } = 0.6;
        [DisplayName("See an der Quelle"), Description("Kleiner Bergsee am Anfang jedes Flusses.")] public bool SourceLakes { get; set; } = true;
        [DisplayName("Schelf-Breite (Tiles)"), Description("Flachwasser um die Küsten: Sand-Boden mit Wasser-Statics darüber (wie im Video). 0 = aus.")] public int ShelfWidth { get; set; }
        [DisplayName("Schelf: Wasser-Statics"), Description("Statics (hex, mit Komma), zufällig gewählt.")] public string ShelfStatics { get; set; } = "1797,1798,1799,179a,179b,179c";
        public override string ToString() => "Wasser";
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfSettlementSettings
    {
        [DisplayName("Städte bauen")] public bool Towns { get; set; } = true;
        [DisplayName("Wege bauen"), Description("Wege zwischen den Städten einer Insel (A*-Suche über das Gelände).")] public bool Roads { get; set; } = true;
        [DisplayName("Stadt-Radius (Tiles)")] public int TownRadius { get; set; } = 48;
        [DisplayName("Block-Größe (Tiles)"), Description("Abstand der Straßen.")] public int BlockSize { get; set; } = 16;
        [DisplayName("Straßen-Breite")] public int StreetWidth { get; set; } = 2;
        [DisplayName("Weg-Breite")] public int RoadWidth { get; set; } = 2;
        [DisplayName("Häuser (Multi-IDs)"), Description("Multi-IDs (hex, mit Komma). Leer = automatisch (Häuser 0x64–0x9F aus multi.mul).")] public string HouseMultis { get; set; } = string.Empty;
        [DisplayName("Laternen"), Description("Laternen an den Straßen (Teil wird aus der TileData gesucht).")] public bool Lamps { get; set; } = true;
        [DisplayName("Steg-Länge (Tiles)")] public int PierLength { get; set; } = 14;
        [DisplayName("Brücken über Flüsse"), Description("Holz-Planken (aus der TileData gesucht), wo ein Weg einen Fluss kreuzt.")] public bool Bridges { get; set; } = true;
        public override string ToString() => "Orte & Wege";
    }

    /// <summary>Plants of one terrain class: Dragon item file + density.</summary>
    public sealed class WfFloraRule
    {
        [DisplayName("Gelände")] public WfTerrain Terrain { get; set; }
        [DisplayName("Item-Datei"), Description("Dragon-Item-Datei (z. B. jungle.txt) aus den Regeln.")] public string ItemFile { get; set; } = string.Empty;
        [DisplayName("Dichte (0..1)"), Description("Anteil der Tiles mit einer Pflanze (Dschungel im Video: ~0,6).")] public double Density { get; set; } = 0.1;
        [DisplayName("Gruppen (0..1)"), Description("0 = gleichmäßig, 1 = Haine und Lichtungen.")] public double Clustering { get; set; } = 0.6;
        [DisplayName("Abstand großer Teile"), Description("Freie Tiles um Bäume aus mehreren Teilen.")] public int Spacing { get; set; } = 1;

        public WfFloraRule Clone() => (WfFloraRule)MemberwiseClone();

        public override string ToString() => $"{WfTerrainInfo.Name(Terrain)}: {ItemFile} {Density:0.##}";
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfFloraSettings
    {
        [DisplayName("Bewuchs setzen")] public bool Enabled { get; set; } = true;
        [DisplayName("Dichte gesamt (Faktor)"), Description("Multipliziert alle Dichten.")] public double DensityFactor { get; set; } = 1.0;
        [DisplayName("Hain-Größe (Tiles)")] public int ClusterSize { get; set; } = 28;
        [DisplayName("Gärten in Städten (0..1)"), Description("Bewuchs in Städten außerhalb von Häusern und Straßen (Anteil der normalen Dichte).")] public double TownGardens { get; set; } = 0.12;

        [Browsable(false)]
        public List<WfFloraRule> Rules { get; set; } = DefaultRules();

        public static List<WfFloraRule> DefaultRules() => new List<WfFloraRule>
        {
            new WfFloraRule { Terrain = WfTerrain.Jungle, ItemFile = "jungle.txt", Density = 0.55, Clustering = 0.35 },
            new WfFloraRule { Terrain = WfTerrain.Forest, ItemFile = "forest.txt", Density = 0.32, Clustering = 0.5 },
            new WfFloraRule { Terrain = WfTerrain.Grass, ItemFile = "grass.txt", Density = 0.07, Clustering = 0.6, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.Grass, ItemFile = "forest.txt", Density = 0.025, Clustering = 0.9, Spacing = 2 },
            new WfFloraRule { Terrain = WfTerrain.Swamp, ItemFile = "swamp.txt", Density = 0.25, Clustering = 0.5 },
            new WfFloraRule { Terrain = WfTerrain.Desert, ItemFile = "desert.txt", Density = 0.04, Clustering = 0.5, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.Savanna, ItemFile = "savannah.txt", Density = 0.08, Clustering = 0.6 },
            new WfFloraRule { Terrain = WfTerrain.Prairie, ItemFile = "prairie.txt", Density = 0.07, Clustering = 0.5, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.Wasteland, ItemFile = "wasteland.txt", Density = 0.05, Clustering = 0.5, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.Rock, ItemFile = "rockveg.txt", Density = 0.04, Clustering = 0.5, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.SnowForest, ItemFile = "snowforest.txt", Density = 0.3, Clustering = 0.5 },
            new WfFloraRule { Terrain = WfTerrain.SnowMeadow, ItemFile = "snowmeadow.txt", Density = 0.06, Clustering = 0.6, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.Snow, ItemFile = "alpine.txt", Density = 0.03, Clustering = 0.6 },
            new WfFloraRule { Terrain = WfTerrain.Lava, ItemFile = "lavarand.txt", Density = 0.03, Clustering = 0.3, Spacing = 0 },
            new WfFloraRule { Terrain = WfTerrain.Clearcut, ItemFile = "clearcut.txt", Density = 0.05, Clustering = 0.5, Spacing = 0 }
        };

        public override string ToString() => $"Bewuchs ({Rules.Count} Regeln)";
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class WfDungeonSettings
    {
        [DisplayName("Höhleneingänge"), Description("Anzahl Eingänge (2×2, unsichtbar) an Berghängen.")] public int CaveEntrances { get; set; } = 8;
        [DisplayName("Räume je Dungeon")] public int Rooms { get; set; } = 10;
        [DisplayName("Raum min")] public int RoomMin { get; set; } = 6;
        [DisplayName("Raum max")] public int RoomMax { get; set; } = 16;
        [DisplayName("Gang-Breite")] public int CorridorWidth { get; set; } = 3;
        [DisplayName("Dungeon-Größe (Tiles)")] public int DungeonSize { get; set; } = 120;
        [DisplayName("Boden-Höhe (Z)")] public int FloorAltitude { get; set; }
        public override string ToString() => "Höhlen & Dungeons";
    }

    /// <summary>A WorldForge project (saved as *.worldforge.json).</summary>
    public sealed class WfProject
    {
        [Category("1 Welt"), DisplayName("Name")] public string Name { get; set; } = "Neue Welt";
        [Category("1 Welt"), DisplayName("Breite (Tiles)"), Description("Vielfaches von 8.")] public int Width { get; set; } = 2304;
        [Category("1 Welt"), DisplayName("Höhe (Tiles)"), Description("Vielfaches von 8.")] public int Height { get; set; } = 1600;
        [Category("1 Welt"), DisplayName("Seed"), Description("Gleiche Zahl = gleiche Welt.")] public int Seed { get; set; } = 1234;
        [Category("1 Welt"), DisplayName("Grundlage")] public WfBase Base { get; set; } = WfBase.Features;

        [Category("2 Skizze"), DisplayName("Skizzen-Bild"), Description("PNG/BMP/JPG. Wird auf die Weltgröße gestreckt.")] public string SketchFile { get; set; } = string.Empty;
        [Category("2 Skizze"), DisplayName("Skizzen-Art")] public WfSketchMode SketchMode { get; set; } = WfSketchMode.TerrainColors;
        [Category("2 Skizze"), DisplayName("Ansicht des Bildes")] public WfProjection SketchProjection { get; set; } = WfProjection.TopDown;
        [Category("2 Skizze"), DisplayName("Iso: Karten-Breite im Bild"), Description("Nur isometrisch: Breite der Karte (Tiles), die das Bild zeigt (Galerie 'Sundered Sea': 2304).")] public int SketchMapWidth { get; set; } = 2304;
        [Category("2 Skizze"), DisplayName("Iso: Karten-Höhe im Bild")] public int SketchMapHeight { get; set; } = 1600;
        [Category("2 Skizze"), DisplayName("Skizze glätten (Tiles)"), Description("Mehrheits-Filter gegen Pixel-Rauschen aus Fotos / JPGs.")] public int SketchSmooth { get; set; } = 2;
        [Category("2 Skizze"), DisplayName("Thema ohne Element"), Description("Thema für Land der Skizze, das kein Element überdeckt (Umriss-Modus).")] public WfTheme SketchTheme { get; set; } = WfTheme.Auto;

        [Category("3 Phasen"), DisplayName("Grund")] public WfGroundSettings Ground { get; set; } = new WfGroundSettings();
        [Category("3 Phasen"), DisplayName("Wasser")] public WfWaterSettings Water { get; set; } = new WfWaterSettings();
        [Category("3 Phasen"), DisplayName("Orte & Wege")] public WfSettlementSettings Settlements { get; set; } = new WfSettlementSettings();
        [Category("3 Phasen"), DisplayName("Bewuchs")] public WfFloraSettings Flora { get; set; } = new WfFloraSettings();
        [Category("3 Phasen"), DisplayName("Höhlen & Dungeons")] public WfDungeonSettings Dungeons { get; set; } = new WfDungeonSettings();
        [Category("4 Dragon"), DisplayName("Gruppen")] public WfGroupMap Groups { get; set; } = new WfGroupMap();

        [Browsable(false)] public List<WfFeature> Features { get; set; } = new List<WfFeature>();

        public static JsonSerializerOptions JsonOptions => new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

        public void Save(string path)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }

        public static WfProject Load(string path)
        {
            WfProject p = JsonSerializer.Deserialize<WfProject>(File.ReadAllText(path), JsonOptions) ?? new WfProject();
            p.Ground ??= new WfGroundSettings();
            p.Water ??= new WfWaterSettings();
            p.Settlements ??= new WfSettlementSettings();
            p.Flora ??= new WfFloraSettings();
            p.Flora.Rules ??= WfFloraSettings.DefaultRules();
            p.Dungeons ??= new WfDungeonSettings();
            p.Groups ??= new WfGroupMap();
            p.Features ??= new List<WfFeature>();
            return p;
        }

        public WfProject Clone()
        {
            return JsonSerializer.Deserialize<WfProject>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions);
        }

        public static string Folder => Path.Combine(Core.StudioSettings.SettingsFolder, "WorldForge");

        /// <summary>Parses "1797, 0x1798 179a" into ids.</summary>
        public static List<ushort> ParseIds(string text)
        {
            var list = new List<ushort>();
            foreach (string part in (text ?? string.Empty).Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = part.Trim();
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(2);
                }
                if (ushort.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out ushort id))
                {
                    list.Add(id);
                }
            }
            return list;
        }
    }
}
