// /***************************************************************************
//  *
//  * Dragon Map Studio – BMP -> map#.mul / staidx#.mul / statics#.mul (+ UOP)
//  * Replaces Dragon.exe and Dragonsp.exe.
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
using System.Drawing.Design;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms.Design;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core
{
    /// <summary>Base height of transition statics.</summary>
    public enum StaticZMode
    {
        /// <summary>Height of the cell itself.</summary>
        Cell,
        /// <summary>Highest land z of the neighbours of the source group (literal tutorial text).</summary>
        SourceHighest,
        /// <summary>Lowest land z of the neighbours of the source group – shore waves sit on the (lowered) water.</summary>
        SourceLowest
    }

    public enum StaticTileMode
    {
        /// <summary>All statics of a pattern line are placed on the tile (multi part borders).</summary>
        PlaceAll,
        /// <summary>One of the statics is chosen randomly.</summary>
        RandomOne
    }

    /// <summary>Options of the MUL build (PropertyGrid).</summary>
    public sealed class BuildOptions
    {
        [Category("1 Ausgabe"), DisplayName("Ausgabe-Ordner"), Description("Hier werden map#.mul, staidx#.mul, statics#.mul (und map#LegacyMUL.uop) gespeichert.")]
        [Editor(typeof(FolderNameEditor), typeof(UITypeEditor))]
        public string OutputFolder { get; set; } = string.Empty;

        [Category("1 Ausgabe"), DisplayName("Karten-Nummer"), Description("0 = Felucca, 1 = Trammel, 2 = Ilshenar, 3 = Malas, 4 = Tokuno, 5 = Ter Mur …")]
        public int MapNumber { get; set; }

        [Category("1 Ausgabe"), DisplayName("map#.mul schreiben")]
        public bool WriteMul { get; set; } = true;

        [Category("1 Ausgabe"), DisplayName("map#LegacyMUL.uop schreiben"), Description("Für neuere Clients (ab 7.0.24). Benutzt den UOP-Packer von UoFiddler.")]
        public bool WriteUop { get; set; }

        [Category("1 Ausgabe"), DisplayName("Statics schreiben"), Description("staidx#.mul und statics#.mul.")]
        public bool WriteStatics { get; set; } = true;

        [Category("1 Ausgabe"), DisplayName("WSC-Datei (UOX3) schreiben"), Description("Statics zusätzlich als Text (wie Dragon 'UOX Static File').")]
        public bool WriteWsc { get; set; }

        [Category("1 Ausgabe"), DisplayName("Bericht schreiben"), Description("dragon_log.txt: Statistik, Reparaturen, fehlende Übergänge mit Koordinaten (zum Weiterschicken).")]
        public bool WriteReport { get; set; } = true;

        [Category("2 Schritte"), DisplayName("Zufalls-Seed"), Description("Gleiche Zahl = gleiche Tiles / Items.")]
        public int Seed { get; set; } = 1;

        [Category("2 Schritte"), DisplayName("Unebenheit (unevenly.txt)")]
        public bool ApplyUneven { get; set; } = true;

        [Category("2 Schritte"), DisplayName("Map-Übergänge")]
        public bool ApplyMapTransitions { get; set; } = true;

        [Category("2 Schritte"), DisplayName("Static-Übergänge")]
        public bool ApplyStaticTransitions { get; set; } = true;

        [Category("2 Schritte"), DisplayName("Items (items.txt)")]
        public bool ApplyItems { get; set; } = true;

        [Category("2 Schritte"), DisplayName("Fix-Tabelle")]
        public bool ApplyFixes { get; set; } = true;

        [Category("3 Details"), DisplayName("Items: Chance-Basis"), Description("Chance in items.txt geteilt durch diesen Wert (1000 = Promille).")]
        public int ItemChanceBase { get; set; } = 1000;

        [Category("3 Details"), DisplayName("Items nicht überlappen")]
        public bool ItemOverlapCheck { get; set; } = true;

        [Category("3 Details"), DisplayName("Items nur auf gleicher Gruppe"), Description("Mehrteilige Items nur, wenn alle Teile auf der Gruppe liegen.")]
        public bool ItemSameGroup { get; set; } = true;

        [Category("3 Details"), DisplayName("Keine Items auf Übergangs-Statics")]
        public bool ItemsAvoidTransitionStatics { get; set; } = true;

        [Category("3 Details"), DisplayName("Statics mehrerer IDs"), Description("RandomOne = eine ID zufällig (wie Dragon: 'itemid1 to x will be used randomly'), PlaceAll = alle IDs einer Zeile setzen.")]
        public StaticTileMode StaticMode { get; set; } = StaticTileMode.RandomOne;

        /// <summary>Statics layer of the colour map (set by the studio before a build, not saved).</summary>
        [Browsable(false), System.Text.Json.Serialization.JsonIgnore]
        public List<LayerStatic> ExtraStatics { get; set; }

        /// <summary>Coast style (DragonData\Kuesten\&lt;name&gt;.txt) built as the last step; 'Dragon (alt)' / empty = the old Dragon coast.</summary>
        [Category("6 Küste"), DisplayName("Küsten-Stil"), Description("Küsten-Baukasten nach UO-Caeri (Stil-Datei in DragonData\\Kuesten): Uferkachel gestreckt, ein Randstück je Uferkachel, Meeresboden 15 unter Land mit 44er-Wasser 5 unter Land, Eck-Items Z+11 versetzt – alles relativ zur Land-Höhe. Ersetzt Küsten-Profil, Dragon-Wasser-Statics und Küste glätten. 'Dragon (alt)' = die alte Küste.")]
        [TypeConverter(typeof(CoastStyleNameConverter))]
        public string CoastStyleName { get; set; } = "Caeri-High";

        [Category("6 Küste"), DisplayName("Wasser-Gruppen"), Description("Dragon-Gruppen (hex), die Wasser sind (IMod13: 02).")]
        public string CoastWaterGroups { get; set; } = "02";

        /// <summary>
        /// Last step before the files are written (and before the in-memory map is returned): gets the finished map (land + statics)
        /// and may change it, e.g. the OSI coast of WorldForge. Null = nothing (default). Not saved.
        /// </summary>
        [Browsable(false), System.Text.Json.Serialization.JsonIgnore]
        public Action<MapData, Action<string>> PostProcess { get; set; }

        /// <summary>
        /// Coast regions (mixed coast styles): areas with their own coast style, the rest keeps 'CoastStyleName'. Set by the studio /
        /// WorldForge before a build, not saved. Null or no region = one style as before.
        /// </summary>
        [Browsable(false), System.Text.Json.Serialization.JsonIgnore]
        public CoastRegionSet CoastRegions { get; set; }

        /// <summary>Map position of the built part (a cut-out starts there): the regions are moved by it. Not saved.</summary>
        [Browsable(false), System.Text.Json.Serialization.JsonIgnore]
        public System.Drawing.Point CoastRegionOrigin { get; set; }

        /// <summary>
        /// The statics layer holds ALL statics (a whole map converted from the CGI view): Dragon then sets no statics of its own
        /// (no static transitions, items, water / NODRAW statics) – otherwise they would be there twice.
        /// </summary>
        [Browsable(false), System.Text.Json.Serialization.JsonIgnore]
        public bool ExtraStaticsComplete { get; set; }

        /// <summary>Height layer of the colour map: index (y * width + x) -> height, used while the cell still has the colour.</summary>
        [Browsable(false), System.Text.Json.Serialization.JsonIgnore]
        public Dictionary<int, (sbyte z, ushort colour)> ExtraHeights { get; set; }

        [Category("3 Details"), DisplayName("Höhleneingang: NODRAW-Statics"), Description("Wie im Original: auf jedes Tile der Mund-Reihe eines Höhleneingangs (01DA/01DB/01D6 vor 01DC–01E7, nach Osten 01D4/01DB/01D8) ein unsichtbares Static 0001 auf Bodenhöhe.")]
        public bool CaveNoDrawStatics { get; set; } = true;

        [Category("3 Details"), DisplayName("Übergang: Höhe Z1..Z2"), Description("Dragon-Tutorial: neue Höhe = alte Höhe + Zufallszahl zwischen Z1 und Z2 (z. B. '005 007' → +5..+7). Aus = Höhe bleibt.")]
        public bool MapTransitionZ { get; set; } = true;

        [Category("3 Details"), DisplayName("Static-Z Basis"), Description("SourceLowest (Standard) = tiefste Höhe der Nachbarn der Quellgruppe + Z1..Z2 – Ufer-Wellen liegen dann auf dem (abgesenkten) Wasser. SourceHighest = höchste (Tutorial-Text), Cell = Höhe der Zelle.")]
        public StaticZMode StaticZ { get; set; } = StaticZMode.SourceLowest;

        [Category("3 Details"), DisplayName("Küste glätten"), Description("Ufer-Tiles (Land neben Wasser) bekommen den Durchschnitt der Nachbar-Uferhöhen – verhindert das Zickzack, das sand2water / grass2water (-10 an Kanten, 0 an Ecken) erzeugt.")]
        public bool SmoothCoast { get; set; } = true;

        [Category("3 Details"), DisplayName("Küste glätten: Durchgänge")]
        public int SmoothCoastPasses { get; set; } = 2;

        [Category("6 Küste"), DisplayName("Küsten-Profil an"), Description("Küste wie die Original-Karte (map0 ausgewertet): Meeresgrund-Tiles auf -15 mit Wasser-Statics auf -5 darüber, äußerer Rand auf -5, Strand flach zum Wasser. Ersetzt die zufälligen -10/0-Höhen der Skripte.")]
        public bool CoastProfile { get; set; } = true;

        [Category("6 Küste"), DisplayName("Küste weich (ohne Zacken)"), Description("Die Höhen am Ufer folgen dem echten Abstand zur Küstenlinie statt den Zell-Stufen: schräge und unruhige Küsten bekommen keine Sand-Zacken mehr, der Meeresgrund fällt über 'Abfall-Breite' Tiles auf seine Tiefe. Wie 'Küste glätten' in der CGI-Ansicht.")]
        public bool CoastSoft { get; set; } = true;

        [Category("6 Küste"), DisplayName("Küste weich: Abfall-Breite"), Description("Tiles von der Wasserlinie bis zur vollen Tiefe des Meeresgrunds (Standard 3).")]
        public double CoastSoftDrop { get; set; } = 3;

        [Category("6 Küste"), DisplayName("Küste weich: Weichheit"), Description("Glättungs-Durchgänge des Abstands (0–4, Standard 1).")]
        public int CoastSoftPasses { get; set; } = 1;

        [Category("6 Küste"), DisplayName("Land-Höhen zum Wasser"), Description("Höchste Höhe der Land-Tiles in 1, 2, 3 … Tiles Abstand zum Wasser (Leerzeichen getrennt).")]
        public string CoastLandHeights { get; set; } = "-3 -1 0";

        [Category("6 Küste"), DisplayName("Nur flache Küsten"), Description("Land höher als dieser Wert wird nicht abgesenkt (Klippen-Küsten bleiben).")]
        public int CoastMaxLandZ { get; set; } = 10;

        [Category("6 Küste"), DisplayName("Meeresgrund Höhe"), Description("Höhe des Meeresgrunds unter dem Ufer-Wasser (Original map0: -15 bei 88 %).")]
        public int CoastWaterZ { get; set; } = -15;

        [Category("6 Küste"), DisplayName("Ufer-Wasser Breite"), Description("So viele Tiles vom Land aus wird das Wasser zu Meeresgrund + Wasser-Statics (Original: 6). 0 = aus. Der äußerste Ring liegt auf Wasserhöhe und schließt an das offene Wasser an.")]
        public int CoastWaterWidth { get; set; } = 6;

        [Category("6 Küste"), DisplayName("Meeresgrund-Tiles"), Description("Land-Tile(s) des Meeresgrunds, hex (Original map0: 0064).")]
        public string SeaFloorTiles { get; set; } = "0064";

        [Category("6 Küste"), DisplayName("Wasser-Statics setzen"), Description("Auf den Meeresgrund kommen Wasser-Statics (Original: 1797–179c auf z -5), sonst sieht man einen braunen Graben.")]
        public bool CoastWaterStatics { get; set; } = true;

        [Category("6 Küste"), DisplayName("Wasser-Statics IDs"), Description("Zufällig gewählte Wasser-Statics (hex).")]
        public string CoastWaterStaticIds { get; set; } = "1797 1798 1799 179a 179b 179c";

        [Category("6 Küste"), DisplayName("Wasserhöhe"), Description("Höhe der Wasser-Oberfläche (Wasser-Statics, äußerer Ring; Original: -5).")]
        public int WaterSurfaceZ { get; set; } = -5;

        [Category("6 Küste"), DisplayName("Ufer-Statics feste Höhe"), Description("Statics der Wasser-Übergänge (water2x / x2water) auf eine feste Höhe setzen.")]
        public bool CoastStaticFixed { get; set; } = true;

        /// <summary>Static transitions of these groups (hex, e.g. "02") are not applied – WorldForge sets its own coast statics.</summary>
        [Browsable(false)]
        public string SkipStaticTransitionGroups { get; set; } = string.Empty;

        /// <summary>Set the heights of the height layer again after the map transitions / unevenness / coast (WorldForge coastline: exact z).</summary>
        [Browsable(false)]
        public bool ExtraHeightsAfterTransitions { get; set; }

        /// <summary>Map (land) transitions of these groups (hex) are not applied – WorldForge coast: plain sand under the water statics.</summary>
        [Browsable(false)]
        public string SkipMapTransitionGroups { get; set; } = string.Empty;

        [Category("6 Küste"), DisplayName("Ufer-Statics Höhe"), Description("Feste Höhe der Ufer-Statics (Original map0: 1796, 17a9, 17ab, 179f … liegen auf -5 = Wasserhöhe).")]
        public int CoastStaticZ { get; set; } = -5;

        [Category("3 Details"), DisplayName("Doppelte Statics entfernen"), Description("Gleiche ID an gleicher Stelle und Höhe nur einmal schreiben.")]
        public bool RemoveDuplicateStatics { get; set; } = true;

        [Category("5 Reparatur"), DisplayName("Vor dem Build reparieren"), Description("Repariert eine Kopie der Karte vor dem Build (die Karte im Editor bleibt unverändert). Einstellungen unten.")]
        public bool AutoFixBeforeBuild { get; set; }

        [Category("5 Reparatur"), DisplayName("Reparatur-Einstellungen"), TypeConverter(typeof(ExpandableObjectConverter))]
        public MapFixOptions Fix { get; set; } = new MapFixOptions();

        [Category("3 Details"), DisplayName("Unbekannte Farbe: Tile"), Description("Tile für Farben ohne maptrans-Eintrag (hex, 0244 = schwarz/nodraw).")]
        public string UnknownTile { get; set; } = "0244";

        [Category("4 Bestehende Statics"), DisplayName("Statics übernehmen"), Description("Statics aus vorhandenen Dateien dazu mischen (wie Dragonsp).")]
        public bool MergeExistingStatics { get; set; }

        [Category("4 Bestehende Statics"), DisplayName("staidx#.mul (alt)")]
        [Editor(typeof(FileNameEditor), typeof(UITypeEditor))]
        public string MergeStaidxFile { get; set; } = string.Empty;

        [Category("4 Bestehende Statics"), DisplayName("statics#.mul (alt)")]
        [Editor(typeof(FileNameEditor), typeof(UITypeEditor))]
        public string MergeStaticsFile { get; set; } = string.Empty;

        public BuildOptions Clone()
        {
            var c = (BuildOptions)MemberwiseClone();
            c.Fix = (Fix ?? new MapFixOptions()).Clone();
            return c;
        }
    }

    public struct StaticEntry
    {
        public ushort Id;
        public int X;
        public int Y;
        public sbyte Z;
        public ushort Hue;
    }

    /// <summary>Result of a build (statistics for the log and report).</summary>
    public sealed class BuildResult
    {
        public int Width;
        public int Height;
        public long MapTransitions;
        public long StaticTransitionStatics;
        public long Items;
        public long ItemStatics;
        public long UnevenCells;
        public long Fixes;
        public long MergedStatics;
        public long UnknownColors;
        public long UnmatchedEdges;
        public long DuplicatesRemoved;

        /// <summary>Up to 10 example coordinates per entry of <see cref="MissingTransitions"/>.</summary>
        public readonly Dictionary<string, List<System.Drawing.Point>> MissingSamples = new Dictionary<string, List<System.Drawing.Point>>();

        /// <summary>Report of the automatic repair (when on).</summary>
        public MapFixReport FixReport;
        public readonly List<string> Files = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        /// <summary>Edge situations without a transition: "A->B pattern" -> count.</summary>
        public readonly Dictionary<string, int> MissingTransitions = new Dictionary<string, int>();

        public TimeSpan Duration;
    }

    /// <summary>
    /// The Dragon algorithm: colour -> group / altitude / random tile, unevenly, map transitions by 8-neighbour patterns,
    /// static transitions, random items, fix table; writes the client files.
    /// </summary>
    public sealed class DragonCompiler
    {
        private sealed class CompiledRule
        {
            public TransitionRule Rule;
            public Dictionary<byte, TransitionPattern> Patterns;
        }

        private static readonly int[] Dx = { -1, 0, 1, 1, 1, 0, -1, -1 };
        private static readonly int[] Dy = { -1, -1, -1, 0, 1, 1, 1, 0 };

        private readonly DragonRuleSet _rules;
        private readonly BuildOptions _o;
        private readonly Action<string> _log;

        public DragonCompiler(DragonRuleSet rules, BuildOptions options, Action<string> log)
        {
            _rules = rules;
            _o = options;
            _log = log ?? (_ => { });
        }

        // working data
        private int _w, _h;
        private ushort[] _group;

        /// <summary>Group value of a cell without group.</summary>
        private const ushort NoGroup = 0xFFFF;
        private ushort[] _tile;
        private sbyte[] _z;
        private bool[] _occupied;
        private List<StaticEntry> _statics;
        private Random _rnd;

        public BuildResult Build(IndexedMap source, IProgress<int> progress, CancellationToken cancel)
        {
            DateTime start = DateTime.Now;
            var result = new BuildResult();
            if (_o.AutoFixBeforeBuild)
            {
                source = source.Clone();
                result.FixReport = MapFixer.Fix(source, _rules, _o.Fix ?? new MapFixOptions(), null, cancel);
                _log(result.FixReport.Summary());
            }
            IndexedMap map = PadToBlocks(source, result);
            _w = map.Width;
            _h = map.Height;
            result.Width = _w;
            result.Height = _h;
            int n = _w * _h;
            _rnd = new Random(_o.Seed);
            _group = new ushort[n];
            _tile = new ushort[n];
            _z = new sbyte[n];
            _occupied = new bool[n];
            _statics = new List<StaticEntry>(n / 16);

            _log($"Karte {_w}×{_h} ({_w / 8}×{_h / 8} Blöcke), Seed {_o.Seed}");

            // 1) colours -> group, altitude, tile
            ushort unknown = HexList.ParseHex(_o.UnknownTile);
            const int colours = 65536;
            var groupOf = new ushort[colours];
            Array.Fill(groupOf, NoGroup);
            var defined = new bool[colours];
            var altOf = new int[colours];
            var tilesOf = new ushort[colours][];
            foreach (DragonPaletteEntry e in _rules.Palette)
            {
                groupOf[e.Index] = e.Group < 0 ? NoGroup : (ushort)e.Group;
                ushort[] ids = e.GetTileIds();
                defined[e.Index] = e.Defined && ids.Length > 0;
                altOf[e.Index] = e.Altitude;
                tilesOf[e.Index] = ids;
            }
            var unknownSeen = new bool[colours];
            for (int i = 0; i < n; i++)
            {
                ushort c = map.Pixels[i];
                _group[i] = groupOf[c];
                if (defined[c])
                {
                    ushort[] ids = tilesOf[c];
                    _tile[i] = ids.Length == 1 ? ids[0] : ids[_rnd.Next(ids.Length)];
                    _z[i] = ClampZ(altOf[c]);
                }
                else
                {
                    _tile[i] = unknown;
                    _z[i] = 0;
                    result.UnknownColors++;
                    unknownSeen[c] = true;
                }
                if ((i & 0xFFFFF) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    progress?.Report((int)(i * 10L / n));
                }
            }
            if (_o.ExtraHeights != null && _o.ExtraHeights.Count > 0)
            {
                // height layer: the colour has no colour of this height in its group (e.g. a floor painted on higher ground)
                int srcW = source.Width;
                long applied = 0;
                foreach (KeyValuePair<int, (sbyte z, ushort colour)> kv in _o.ExtraHeights)
                {
                    int x = kv.Key % srcW, y = kv.Key / srcW;
                    if (x < _w && y < _h && map.Pixels[y * _w + x] == kv.Value.colour)
                    {
                        _z[y * _w + x] = kv.Value.z;
                        applied++;
                    }
                }
                _log($"Höhen-Ebene: {applied:N0} Zellen auf ihre gemalte Höhe gesetzt.");
            }
            if (result.UnknownColors > 0)
            {
                string list = string.Join(", ", Enumerable.Range(0, colours).Where(k => unknownSeen[k]).Take(200).Select(k => _rules.HexIndex(k)));
                result.Warnings.Add($"{result.UnknownColors:N0} Pixel mit Farben ohne maptrans-Eintrag ({list}) – Tile {unknown:x4} gesetzt.");
            }

            // 2) unevenly
            if (_o.ApplyUneven)
            {
                ApplyUneven(result, cancel);
            }
            progress?.Report(15);

            // 3) map transitions
            if (_o.ApplyMapTransitions)
            {
                ApplyTransitions(TransitionLayer.Map, result, progress, 15, 45, cancel);
            }

            if (_o.CoastProfile && !NewCoast)
            {
                (long land, long water) = ApplyCoastProfile(cancel);
                _log($"Küsten-Profil: {land:N0} Land-Tiles, {water:N0} Wasser-Tiles angepasst.");
                if (_o.CoastSoft)
                {
                    long soft = ApplySoftCoast(cancel);
                    _log($"Küste weich: {soft:N0} Tile-Höhen angepasst (keine Zacken).");
                }
            }
            else if (_o.SmoothCoast && !NewCoast)
            {
                long smoothed = SmoothCoastHeights(cancel);
                _log($"Küste geglättet: {smoothed:N0} Tile-Höhen angepasst.");
            }

            if (_o.ExtraHeightsAfterTransitions && _o.ExtraHeights != null && _o.ExtraHeights.Count > 0)
            {
                int srcW = source.Width;
                long again = 0;
                foreach (KeyValuePair<int, (sbyte z, ushort colour)> kv in _o.ExtraHeights)
                {
                    int x = kv.Key % srcW, y = kv.Key / srcW;
                    if (x < _w && y < _h && map.Pixels[y * _w + x] == kv.Value.colour && _z[y * _w + x] != kv.Value.z)
                    {
                        _z[y * _w + x] = kv.Value.z;
                        again++;
                    }
                }
                _log($"Höhen-Ebene nach den Übergängen: {again:N0} Zellen wieder auf ihre genaue Höhe.");
            }

            bool layerOnly = _o.ExtraStaticsComplete && _o.ExtraStatics != null && _o.ExtraStatics.Count > 0;
            if (layerOnly)
            {
                _log("Statics-Ebene ist vollständig (aus der CGI-Ansicht umgewandelt): Dragon setzt keine eigenen Statics dazu.");
            }

            // 4) static transitions
            if (_o.ApplyStaticTransitions && _o.WriteStatics && !layerOnly)
            {
                ApplyTransitions(TransitionLayer.Static, result, progress, 45, 60, cancel);
            }

            if (_o.ExtraStatics != null && _o.ExtraStatics.Count > 0 && _o.WriteStatics)
            {
                // statics layer of the colour map: 1:1 on the built land height
                long added = 0;
                foreach (LayerStatic s in _o.ExtraStatics)
                {
                    if (s.X >= 0 && s.Y >= 0 && s.X < _w && s.Y < _h)
                    {
                        AddStatic(s.Id, s.X, s.Y, s.Absolute ? s.Dz : _z[s.Y * _w + s.X] + s.Dz, s.Hue);
                        added++;
                    }
                }
                _log($"Statics-Ebene: {added:N0} Statics übernommen.");
            }

            if (_o.CaveNoDrawStatics && _o.WriteStatics && !layerOnly)
            {
                long nodraw = AddCaveNoDrawStatics();
                if (nodraw > 0)
                {
                    _log($"Höhleneingänge: {nodraw:N0} NODRAW-Statics auf der Mund-Reihe.");
                }
            }

            long waterStatics = layerOnly ? 0 : AddCoastWaterStatics();
            if (waterStatics > 0)
            {
                _log($"Wasser-Statics auf dem Meeresgrund: {waterStatics:N0}");
            }

            // 5) items
            if (_o.ApplyItems && _o.WriteStatics && !(_o.ExtraStaticsComplete && _o.ExtraStatics != null && _o.ExtraStatics.Count > 0))
            {
                ApplyItems(result, progress, cancel);
            }
            progress?.Report(80);

            // 6) fixes
            if (_o.ApplyFixes)
            {
                foreach (FixEntry f in _rules.Fixes)
                {
                    if (f.X >= 0 && f.Y >= 0 && f.X < _w && f.Y < _h)
                    {
                        int i = f.Y * _w + f.X;
                        _tile[i] = f.TileId;
                        _z[i] = ClampZ(f.Z);
                        result.Fixes++;
                    }
                }
            }

            // 7) merge old statics
            if (_o.MergeExistingStatics && _o.WriteStatics)
            {
                result.MergedStatics = MergeExisting(result);
            }

            cancel.ThrowIfCancellationRequested();
            if (_o.RemoveDuplicateStatics)
            {
                var seen = new HashSet<(int, int, sbyte, ushort, ushort)>();
                int before = _statics.Count;
                _statics = _statics.Where(st => seen.Add((st.X, st.Y, st.Z, st.Id, st.Hue))).ToList();
                result.DuplicatesRemoved = before - _statics.Count;
                if (result.DuplicatesRemoved > 0)
                {
                    _log($"Doppelte Statics entfernt: {result.DuplicatesRemoved:N0}");
                }
            }
            CoastStyle coastStyle = NewCoast ? CoastStyle.Load(_o.CoastStyleName) : null;
            if (NewCoast && coastStyle == null)
            {
                _log($"Küsten-Stil '{_o.CoastStyleName}' nicht gefunden (DragonData\\Kuesten) – keine Küste gebaut.");
            }
            if (_o.PostProcess != null || coastStyle != null)
            {
                var finished = new MapData(_w, _h, _tile, _z);
                finished.Statics.AddRange(_statics);
                if (coastStyle != null)
                {
                    var water = new HashSet<int>();
                    foreach (string t in (_o.CoastWaterGroups ?? "02").Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (HexList.TryParseHexAddress(t, out int g))
                        {
                            water.Add(g);
                        }
                    }
                    var cells = new bool[_w * _h];
                    for (int i = 0; i < cells.Length; i++)
                    {
                        cells[i] = water.Contains(_group[i]);
                    }
                    CoastRegionSet regions = _o.CoastRegions?.Shifted(-_o.CoastRegionOrigin.X, -_o.CoastRegionOrigin.Y, _w, _h);
                    if (regions != null && regions.Regions.Count > 0)
                    {
                        // mixed coast styles: every region with its style, the rest with the style of the settings
                        regions.DefaultStyle = _o.CoastStyleName;
                        _log("Küste (gemischt): " + regions.Build(finished, new System.Drawing.Rectangle(0, 0, _w, _h), null, cells).report);
                    }
                    else
                    {
                        _log(CoastBuilder.ApplyAll(finished, coastStyle, cells));
                    }
                }
                _o.PostProcess?.Invoke(finished, _log);
                _statics = finished.ToEntries();
            }
            if (!_inMemory)
            {
                WriteFiles(result, progress, cancel);
            }
            progress?.Report(100);
            result.Duration = DateTime.Now - start;
            if (_o.WriteReport && !_inMemory)
            {
                WriteReport(result);
            }
            return result;
        }

        private bool _inMemory;

        /// <summary>The coast builder (coast style) replaces the old Dragon coast.</summary>
        private bool NewCoast => CoastStyleNameConverter.IsNew(_o.CoastStyleName);

        /// <summary>Runs all steps without writing files (for the CGI view). Statics are always created.</summary>
        public MapData BuildInMemory(IndexedMap source, IProgress<int> progress, CancellationToken cancel)
        {
            _inMemory = true;
            bool writeStatics = _o.WriteStatics;
            _o.WriteStatics = true;
            try
            {
                BuildResult result = Build(source, progress, cancel);
                var data = new MapData(_w, _h, _tile, _z) { Source = "Editor-Karte (im Speicher gebaut)", MapNumber = _o.MapNumber, Report = result };
                data.Statics.AddRange(_statics);
                return data;
            }
            finally
            {
                _o.WriteStatics = writeStatics;
                _inMemory = false;
            }
        }

        private IndexedMap PadToBlocks(IndexedMap source, BuildResult result)
        {
            int w = (source.Width + 7) / 8 * 8, h = (source.Height + 7) / 8 * 8;
            if (w == source.Width && h == source.Height)
            {
                return source;
            }
            result.Warnings.Add($"Größe {source.Width}×{source.Height} ist nicht durch 8 teilbar – auf {w}×{h} aufgefüllt (Randfarbe wiederholt).");
            var padded = new IndexedMap(w, h, 0, source.Bits);
            for (int y = 0; y < h; y++)
            {
                int sy = Math.Min(y, source.Height - 1);
                for (int x = 0; x < w; x++)
                {
                    padded.Pixels[y * w + x] = source.Pixels[sy * source.Width + Math.Min(x, source.Width - 1)];
                }
            }
            return padded;
        }

        private static sbyte ClampZ(int z) => (sbyte)Math.Clamp(z, -128, 127);

        private void ApplyUneven(BuildResult result, CancellationToken cancel)
        {
            foreach (UnevenRule r in _rules.UnevenRules.Where(r => r.Enabled && r.Amount != 0 && r.Frequency > 0))
            {
                int x0 = Math.Max(0, r.Left), y0 = Math.Max(0, r.Top);
                int x1 = Math.Min(_w - 1, r.Right), y1 = Math.Min(_h - 1, r.Bottom);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        int i = y * _w + x;
                        if (_group[i] == r.Group && _rnd.Next(1000) < r.Frequency)
                        {
                            _z[i] = ClampZ(_z[i] + _rnd.Next(Math.Abs(r.Amount) + 1) * Math.Sign(r.Amount));
                            result.UnevenCells++;
                        }
                    }
                    cancel.ThrowIfCancellationRequested();
                }
            }
        }

        private List<CompiledRule> Compile(TransitionLayer layer)
        {
            var list = new List<CompiledRule>();
            var skip = new HashSet<int>();
            {
                string skipList = layer == TransitionLayer.Static ? _o.SkipStaticTransitionGroups : _o.SkipMapTransitionGroups;
                if (layer == TransitionLayer.Static && NewCoast)
                {
                    // the coast builder sets the water statics: no Dragon water statics (x2water)
                    skipList = (skipList ?? string.Empty) + " " + _o.CoastWaterGroups;
                }
                foreach (string t in (skipList ?? string.Empty).Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (HexList.TryParseHexAddress(t, out int g))
                    {
                        skip.Add(g);
                    }
                }
            }
            foreach (TransitionRule r in _rules.Transitions.Where(t => t.Enabled && t.Layer == layer))
            {
                if (skip.Count > 0 && (skip.Contains(r.GroupA) || skip.Contains(r.GroupB)))
                {
                    continue;
                }
                TransitionFile f = _rules.FindTransitionFile(r.File);
                if (f == null)
                {
                    continue;
                }
                var dict = new Dictionary<byte, TransitionPattern>();
                foreach (TransitionPattern p in f.Patterns)
                {
                    if (p.GetTileIds().Length > 0)
                    {
                        dict.TryAdd(p.Mask, p);
                    }
                }
                if (dict.Count > 0)
                {
                    list.Add(new CompiledRule { Rule = r, Patterns = dict });
                }
            }
            return list;
        }

        private void ApplyTransitions(TransitionLayer layer, BuildResult result, IProgress<int> progress, int p0, int p1, CancellationToken cancel)
        {
            List<CompiledRule> all = Compile(layer);
            if (all.Count == 0)
            {
                return;
            }
            // candidate rules per cell group (keeps the file order)
            // all groups of the map (8 bit: up to fe, 16 bit: up to 7fff)
            var groupIds = new SortedSet<int>(_rules.AllGroupIds());
            var present = new bool[65536];
            foreach (ushort gv in _group)
            {
                present[gv] = true;
            }
            for (int gv = 0; gv < NoGroup; gv++)
            {
                if (present[gv])
                {
                    groupIds.Add(gv);
                }
            }
            var byGroup = new List<CompiledRule>[65536];
            foreach (int g in groupIds)
            {
                var l = all.Where(c => c.Rule.GroupA == g || (c.Rule.GroupA < 0 && c.Rule.GroupB != g)).ToList();
                byGroup[g] = l.Count > 0 ? l : null;
            }

            bool isMap = layer == TransitionLayer.Map;
            // group pairs with a rule: directed (cell group -> neighbour group) and in any direction
            var directed = new HashSet<int>();
            var anyDirection = new HashSet<int>();
            foreach (CompiledRule cr in all)
            {
                int ga = cr.Rule.GroupA, gb = cr.Rule.GroupB;
                foreach (int x in groupIds)
                {
                    if (ga >= 0 && x != ga)
                    {
                        continue;
                    }
                    foreach (int y in groupIds)
                    {
                        if (x != y && (gb < 0 || y == gb) && (ga >= 0 || x != gb))
                        {
                            directed.Add(DragonRuleSet.PairKey(x, y));
                            anyDirection.Add(DragonRuleSet.PairKey(x, y));
                            anyDirection.Add(DragonRuleSet.PairKey(y, x));
                        }
                    }
                }
            }
            var ng = new ushort[8];
            var newTile = isMap ? (ushort[])_tile.Clone() : null;
            var newZ = isMap ? (sbyte[])_z.Clone() : null;
            long applied = 0;

            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    int i = y * _w + x;
                    ushort g = _group[i];
                    List<CompiledRule> rules = byGroup[g];
                    if (rules == null)
                    {
                        continue;
                    }
                    bool edge = false;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + Dx[k], ny = y + Dy[k];
                        ng[k] = nx < 0 || ny < 0 || nx >= _w || ny >= _h ? g : _group[ny * _w + nx];
                        edge |= ng[k] != g;
                    }
                    if (!edge)
                    {
                        continue;
                    }

                    bool matched = false;
                    foreach (CompiledRule cr in rules)
                    {
                        int b = cr.Rule.GroupB;
                        byte mask = 0;
                        for (int k = 0; k < 8; k++)
                        {
                            bool isB = b < 0 ? ng[k] != g : ng[k] == b;
                            if (isB)
                            {
                                mask |= (byte)(1 << k);
                            }
                        }
                        if (mask == 0 || !cr.Patterns.TryGetValue(mask, out TransitionPattern p))
                        {
                            continue;
                        }
                        ushort[] ids = p.GetTileIds();
                        if (isMap)
                        {
                            newTile[i] = ids.Length == 1 ? ids[0] : ids[_rnd.Next(ids.Length)];
                            if (_o.MapTransitionZ)
                            {
                                newZ[i] = ClampZ(_z[i] + RandomZ(p));
                            }
                            applied++;
                            matched = true;
                            break; // one map tile per cell
                        }

                        int baseZ = _o.StaticZ == StaticZMode.Cell ? _z[i] : SourceGroupZ(x, y, cr.Rule, _o.StaticZ == StaticZMode.SourceHighest);
                        bool coastRule = _o.CoastStaticFixed && (cr.Rule.GroupA == WaterGroup || cr.Rule.GroupB == WaterGroup);
                        int sz = coastRule ? _o.CoastStaticZ : baseZ + RandomZ(p);
                        if (coastRule)
                        {
                            _hasCoastStatic ??= new bool[_w * _h];
                            _hasCoastStatic[i] = true;
                        }
                        if (_o.StaticMode == StaticTileMode.RandomOne)
                        {
                            AddStatic(ids[_rnd.Next(ids.Length)], x, y, sz, 0);
                            applied++;
                        }
                        else
                        {
                            foreach (ushort id in ids)
                            {
                                AddStatic(id, x, y, sz, 0);
                                applied++;
                            }
                        }
                        if (_o.ItemsAvoidTransitionStatics)
                        {
                            _occupied[i] = true;
                        }
                        matched = true;
                    }

                    if (isMap && !matched)
                    {
                        // which neighbour group is the problem?
                        ushort other = NoGroup;
                        byte mask = 0;
                        for (int k = 0; k < 8; k++)
                        {
                            if (ng[k] != g)
                            {
                                if (other == NoGroup)
                                {
                                    other = ng[k];
                                }
                                mask |= (byte)(1 << k);
                            }
                        }
                        string key = null;
                        if (SkipGroup(g) || SkipGroup(other))
                        {
                            // e.g. invisible cave entrance: the open side has no transition on purpose
                        }
                        else if (directed.Contains(DragonRuleSet.PairKey(g, other)))
                        {
                            key = $"Muster fehlt  {_rules.HexGroup(g)}->{_rules.HexGroup(other)} {TransitionPattern.MaskToPattern(mask)}";
                        }
                        else if (!anyDirection.Contains(DragonRuleSet.PairKey(g, other)))
                        {
                            key = $"Regel fehlt   {_rules.HexGroup(g)}<>{_rules.HexGroup(other)} ({_rules.GroupName(g)} / {_rules.GroupName(other)})";
                        }
                        if (key != null)
                        {
                            result.UnmatchedEdges++;
                            if (result.MissingTransitions.Count < 5000 || result.MissingTransitions.ContainsKey(key))
                            {
                                result.MissingTransitions.TryGetValue(key, out int count);
                                result.MissingTransitions[key] = count + 1;
                                if (!result.MissingSamples.TryGetValue(key, out var samples))
                                {
                                    result.MissingSamples[key] = samples = new List<System.Drawing.Point>();
                                }
                                if (samples.Count < 10)
                                {
                                    samples.Add(new System.Drawing.Point(x, y));
                                }
                            }
                        }
                    }
                }
                if ((y & 31) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    progress?.Report(p0 + (p1 - p0) * y / _h);
                }
            }

            if (isMap)
            {
                _tile = newTile;
                _z = newZ;
                result.MapTransitions = applied;
                _log($"Map-Übergänge: {applied:N0} Tiles, {result.UnmatchedEdges:N0} Rand-Tiles ohne passenden Übergang (siehe dragon_log.txt).");
            }
            else
            {
                result.StaticTransitionStatics = applied;
                _log($"Static-Übergänge: {applied:N0} Statics.");
            }
        }

        /// <summary>Random height change between Z1 and Z2 (both included).</summary>
        private int RandomZ(TransitionPattern p)
        {
            int a = Math.Min(p.Z1, p.Z2), b = Math.Max(p.Z1, p.Z2);
            return a == b ? a : _rnd.Next(a, b + 1);
        }

        /// <summary>Highest / lowest land z of the cell and its 8 neighbours that belong to the source group of the rule.</summary>
        private int SourceGroupZ(int x, int y, TransitionRule rule, bool highest)
        {
            int source = rule.GroupA >= 0 ? rule.GroupA : rule.GroupB;
            int best = int.MinValue;
            int lowest = int.MaxValue;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= _w || ny >= _h)
                    {
                        continue;
                    }
                    int i = ny * _w + nx;
                    if (_group[i] == source)
                    {
                        best = Math.Max(best, _z[i]);
                        lowest = Math.Min(lowest, _z[i]);
                    }
                }
            }
            if (best == int.MinValue)
            {
                return _z[y * _w + x];
            }
            return highest ? best : lowest;
        }

        private int WaterGroup => _o.Fix?.WaterGroup ?? 2;

        private bool[] _coastBand;
        private bool[] _hasCoastStatic;

        /// <summary>Water statics on the sea floor band, except where a coast transition static already lies.</summary>
        private long AddCoastWaterStatics()
        {
            if (_coastBand == null || !_o.CoastWaterStatics || NewCoast)
            {
                return 0;
            }
            ushort[] ids = HexList.Parse(_o.CoastWaterStaticIds);
            if (ids.Length == 0)
            {
                return 0;
            }
            long count = 0;
            for (int i = 0; i < _coastBand.Length; i++)
            {
                if (_coastBand[i] && (_hasCoastStatic == null || !_hasCoastStatic[i]))
                {
                    AddStatic(ids[_rnd.Next(ids.Length)], i % _w, i / _w, _o.WaterSurfaceZ, 0);
                    _occupied[i] = true;
                    count++;
                }
            }
            return count;
        }

        private HashSet<int> _skipGroups;

        private bool SkipGroup(int g)
        {
            if (_skipGroups == null)
            {
                _skipGroups = new HashSet<int>();
                foreach (string t in (_o.Fix?.SkipGroups ?? "1d").Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (HexList.TryParseHexAddress(t, out int v))
                    {
                        _skipGroups.Add(v);
                    }
                }
            }
            return _skipGroups.Contains(g);
        }

        /// <summary>
        /// Coast like the original map: land z capped by its distance to the water (e.g. -5, -2, 0),
        /// water within CoastWaterWidth tiles of the land at CoastWaterZ. Uses 8-neighbour distances.
        /// </summary>
        private (long land, long water) ApplyCoastProfile(CancellationToken cancel)
        {
            var heights = new List<int>();
            foreach (string t in (_o.CoastLandHeights ?? string.Empty).Split(new[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                {
                    heights.Add(v);
                }
            }
            int water = WaterGroup;
            int maxDist = Math.Max(heights.Count, Math.Max(0, _o.CoastWaterWidth));
            int n = _w * _h;
            var distToWater = new int[n];
            var distToLand = new int[n];
            Array.Fill(distToWater, int.MaxValue);
            Array.Fill(distToLand, int.MaxValue);
            var qWater = new Queue<int>();
            var qLand = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (_group[i] == water)
                {
                    distToWater[i] = 0;
                    qWater.Enqueue(i);
                }
                else
                {
                    distToLand[i] = 0;
                    qLand.Enqueue(i);
                }
            }
            void Bfs(Queue<int> q, int[] dist)
            {
                while (q.Count > 0)
                {
                    int i = q.Dequeue();
                    if (dist[i] >= maxDist)
                    {
                        continue;
                    }
                    int x = i % _w, y = i / _w;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= _w || ny >= _h)
                            {
                                continue;
                            }
                            int j = ny * _w + nx;
                            if (dist[j] == int.MaxValue)
                            {
                                dist[j] = dist[i] + 1;
                                q.Enqueue(j);
                            }
                        }
                    }
                }
            }
            Bfs(qWater, distToWater);
            cancel.ThrowIfCancellationRequested();
            Bfs(qLand, distToLand);
            cancel.ThrowIfCancellationRequested();

            ushort[] floor = HexList.Parse(_o.SeaFloorTiles);
            long landChanged = 0, waterChanged = 0;
            for (int i = 0; i < n; i++)
            {
                if (_group[i] == water)
                {
                    int dl = distToLand[i];
                    if (_o.CoastWaterWidth > 0 && dl >= 1 && dl <= _o.CoastWaterWidth)
                    {
                        // like the original map: sea floor below, water statics on the surface;
                        // the outermost ring lies at the water surface and joins the open water
                        bool rim = dl == _o.CoastWaterWidth;
                        _z[i] = ClampZ(rim ? _o.WaterSurfaceZ : _o.CoastWaterZ);
                        if (floor.Length > 0)
                        {
                            _tile[i] = floor.Length == 1 ? floor[0] : floor[_rnd.Next(floor.Length)];
                        }
                        _coastBand ??= new bool[n];
                        _coastBand[i] = true;
                        waterChanged++;
                    }
                    continue;
                }
                int d = distToWater[i];
                if (d < 1 || d > heights.Count)
                {
                    continue;
                }
                int cap = heights[d - 1];
                int z = _z[i];
                if (z > _o.CoastMaxLandZ)
                {
                    continue; // cliff coast stays
                }
                int target;
                if (d == 1)
                {
                    target = cap; // the tile at the water: always the same height (no zigzag)
                }
                else if (z < cap)
                {
                    target = cap; // dips from the scripts (-10) are filled
                }
                else
                {
                    target = cap + (z - cap) / 2; // softer slope towards the water
                }
                if (target != z)
                {
                    _z[i] = ClampZ(target);
                    landChanged++;
                }
            }
            return (landChanged, waterChanged);
        }

        /// <summary>Soft shore heights after the coast profile (see <see cref="CoastSmoother"/>); the colour groups decide land / water.</summary>
        private long ApplySoftCoast(CancellationToken cancel)
        {
            var heights = new List<int>();
            foreach (string t in (_o.CoastLandHeights ?? string.Empty).Split(new[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                {
                    heights.Add(v);
                }
            }
            var p = new ShoreProfile
            {
                LandHeights = heights,
                MaxLandZ = _o.CoastMaxLandZ,
                SurfaceZ = _o.WaterSurfaceZ,
                FloorZ = _o.CoastWaterZ,
                WaterWidth = _o.CoastWaterWidth,
                DropWidth = Math.Max(0.5, _o.CoastSoftDrop),
                BlurPasses = Math.Clamp(_o.CoastSoftPasses, 0, 4)
            };
            int water = WaterGroup;
            var changes = new List<(int i, sbyte z)>();
            CoastSmoother.Profile(_w, _h, new System.Drawing.Rectangle(0, 0, _w, _h), (x, y) => _group[y * _w + x] == water, (x, y) => _z[y * _w + x],
                null, p, (x, y, z) => changes.Add((y * _w + x, ClampZ(z))), null, null, cancel);
            // written afterwards: every cell is computed from the same (unchanged) heights
            foreach ((int i, sbyte z) in changes)
            {
                _z[i] = z;
            }
            return changes.Count;
        }

        /// <summary>Land cells next to water get the average height of the shore cells around them.</summary>
        private long SmoothCoastHeights(CancellationToken cancel)
        {
            int water = _o.Fix?.WaterGroup ?? 2;
            var shore = new bool[_w * _h];
            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    int i = y * _w + x;
                    if (_group[i] == water)
                    {
                        continue;
                    }
                    for (int dy = -1; dy <= 1 && !shore[i]; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < _w && ny < _h && _group[ny * _w + nx] == water)
                            {
                                shore[i] = true;
                                break;
                            }
                        }
                    }
                }
            }
            long changed = 0;
            for (int pass = 0; pass < Math.Max(1, _o.SmoothCoastPasses); pass++)
            {
                var z = (sbyte[])_z.Clone();
                for (int y = 0; y < _h; y++)
                {
                    for (int x = 0; x < _w; x++)
                    {
                        int i = y * _w + x;
                        if (!shore[i])
                        {
                            continue;
                        }
                        int sum = 0, n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx >= 0 && ny >= 0 && nx < _w && ny < _h && shore[ny * _w + nx])
                                {
                                    sum += z[ny * _w + nx];
                                    n++;
                                }
                            }
                        }
                        sbyte avg = ClampZ((int)Math.Round(sum / (double)n));
                        if (avg != _z[i])
                        {
                            _z[i] = avg;
                            changed++;
                        }
                    }
                    if ((y & 63) == 0)
                    {
                        cancel.ThrowIfCancellationRequested();
                    }
                }
            }
            return changed;
        }

        /// <summary>
        /// Original cave entrance: every tile of the mouth row (01DA / 01DB / 01D6 with the cave-to-dirt row 01DC–01E7 south of it,
        /// or 01D4 / 01DB / 01D8 with it east of it) carries the invisible static 0001 on the ground height in front.
        /// </summary>
        private long AddCaveNoDrawStatics()
        {
            static bool Front(ushort t) => t >= 0x01DC && t <= 0x01E7;
            long n = 0;
            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    ushort t = _tile[y * _w + x];
                    if (t < 0x01D3 || t > 0x01DB)
                    {
                        continue;
                    }
                    if ((t == 0x01DA || t == 0x01DB || t == 0x01D6) && y + 1 < _h && Front(_tile[(y + 1) * _w + x]))
                    {
                        AddStatic(0x0001, x, y, _z[(y + 1) * _w + x], 0);
                        n++;
                    }
                    else if ((t == 0x01D4 || t == 0x01DB || t == 0x01D8) && x + 1 < _w && Front(_tile[y * _w + x + 1]))
                    {
                        AddStatic(0x0001, x, y, _z[y * _w + x + 1], 0);
                        n++;
                    }
                }
            }
            return n;
        }

        private void AddStatic(ushort id, int x, int y, int z, ushort hue)
        {
            _statics.Add(new StaticEntry { Id = id, X = x, Y = y, Z = ClampZ(z), Hue = hue });
        }

        private void ApplyItems(BuildResult result, IProgress<int> progress, CancellationToken cancel)
        {
            var byGroup = new List<(ItemRule rule, ItemFile file, int total)>[65536];
            foreach (ItemRule r in _rules.ItemRules.Where(r => r.Enabled && r.Chance > 0))
            {
                ItemFile f = _rules.FindItemFile(r.File);
                if (f == null || f.Groups.Count == 0)
                {
                    continue;
                }
                int total = f.Groups.Sum(g => Math.Max(0, g.Frequency));
                if (total <= 0)
                {
                    continue;
                }
                if (r.Group < 0 || r.Group > 0xFFFE)
                {
                    continue;
                }
                int gi = r.Group;
                (byGroup[gi] ??= new List<(ItemRule, ItemFile, int)>()).Add((r, f, total));
            }
            int chanceBase = Math.Max(1, _o.ItemChanceBase);

            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    int i = y * _w + x;
                    if (_occupied[i])
                    {
                        continue;
                    }
                    var list = byGroup[_group[i]];
                    if (list == null)
                    {
                        continue;
                    }
                    foreach ((ItemRule rule, ItemFile file, int total) in list)
                    {
                        if (x < rule.Left || x > rule.Right || y < rule.Top || y > rule.Bottom)
                        {
                            continue;
                        }
                        if (_rnd.Next(chanceBase) >= rule.Chance)
                        {
                            continue;
                        }
                        ItemGroupDef def = Pick(file, total);
                        if (def != null && TryPlace(def, x, y, _group[i]))
                        {
                            result.Items++;
                            result.ItemStatics += def.Parts.Count;
                            break;
                        }
                    }
                }
                if ((y & 31) == 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    progress?.Report(60 + 20 * y / _h);
                }
            }
            _log($"Items: {result.Items:N0} Objekte mit {result.ItemStatics:N0} Statics.");
        }

        private ItemGroupDef Pick(ItemFile file, int total)
        {
            int r = _rnd.Next(total);
            foreach (ItemGroupDef g in file.Groups)
            {
                r -= Math.Max(0, g.Frequency);
                if (r < 0)
                {
                    return g;
                }
            }
            return null;
        }

        private bool TryPlace(ItemGroupDef def, int x, int y, ushort group)
        {
            foreach (ItemPart p in def.Parts)
            {
                int tx = x + p.Dx, ty = y + p.Dy;
                if (tx < 0 || ty < 0 || tx >= _w || ty >= _h)
                {
                    return false;
                }
                int ti = ty * _w + tx;
                if (_o.ItemSameGroup && _group[ti] != group)
                {
                    return false;
                }
                if (_o.ItemOverlapCheck && _occupied[ti])
                {
                    return false;
                }
            }
            foreach (ItemPart p in def.Parts)
            {
                int tx = x + p.Dx, ty = y + p.Dy;
                int ti = ty * _w + tx;
                AddStatic(p.Id, tx, ty, _z[ti] + p.Z, p.Hue);
                _occupied[ti] = true;
            }
            return true;
        }

        private long MergeExisting(BuildResult result)
        {
            if (!File.Exists(_o.MergeStaidxFile) || !File.Exists(_o.MergeStaticsFile))
            {
                result.Warnings.Add("Statics übernehmen: staidx / statics Datei nicht gefunden.");
                return 0;
            }
            long count = 0;
            int bw = _w / 8, bh = _h / 8;
            using var idx = new BinaryReader(File.OpenRead(_o.MergeStaidxFile));
            using var sta = new BinaryReader(File.OpenRead(_o.MergeStaticsFile));
            long blocks = Math.Min((long)bw * bh, idx.BaseStream.Length / 12);
            for (long b = 0; b < blocks; b++)
            {
                int offset = idx.ReadInt32();
                int length = idx.ReadInt32();
                idx.ReadInt32();
                if (offset < 0 || length <= 0 || offset + (long)length > sta.BaseStream.Length)
                {
                    continue;
                }
                int bx = (int)(b / bh), by = (int)(b % bh);
                sta.BaseStream.Seek(offset, SeekOrigin.Begin);
                for (int k = 0; k < length / 7; k++)
                {
                    ushort id = sta.ReadUInt16();
                    byte x = sta.ReadByte();
                    byte y = sta.ReadByte();
                    sbyte z = sta.ReadSByte();
                    ushort hue = sta.ReadUInt16();
                    _statics.Add(new StaticEntry { Id = id, X = bx * 8 + (x & 7), Y = by * 8 + (y & 7), Z = z, Hue = hue });
                    count++;
                }
            }
            _log($"Bestehende Statics übernommen: {count:N0}");
            return count;
        }

        // ------------------------------------------------------------------ output

        private void WriteFiles(BuildResult result, IProgress<int> progress, CancellationToken cancel)
        {
            string folder = string.IsNullOrWhiteSpace(_o.OutputFolder) ? Environment.CurrentDirectory : _o.OutputFolder;
            Directory.CreateDirectory(folder);
            int bw = _w / 8, bh = _h / 8;
            int num = _o.MapNumber;

            string mapPath = Path.Combine(folder, $"map{num}.mul");
            if (_o.WriteMul || _o.WriteUop)
            {
                string target = _o.WriteMul ? mapPath : Path.Combine(folder, $"map{num}.mul.tmp_for_uop");
                MulMapIO.WriteMap(target, _w, _h, _tile, _z);
                if (_o.WriteMul)
                {
                    result.Files.Add(mapPath);
                }
                _log($"geschrieben: {target}");
                progress?.Report(88);

                if (_o.WriteUop)
                {
                    string uop = Path.Combine(folder, $"map{num}LegacyMUL.uop");
                    MulMapIO.WriteUop(target, uop, num);
                    result.Files.Add(uop);
                    _log($"geschrieben: {uop}");
                    if (!_o.WriteMul)
                    {
                        File.Delete(target);
                    }
                }
            }
            cancel.ThrowIfCancellationRequested();

            if (_o.WriteStatics)
            {
                string idxPath = Path.Combine(folder, $"staidx{num}.mul");
                string staPath = Path.Combine(folder, $"statics{num}.mul");
                MulMapIO.WriteStatics(idxPath, staPath, bw, bh, _statics);
                result.Files.Add(idxPath);
                result.Files.Add(staPath);
                _log($"geschrieben: {idxPath}, {staPath} ({_statics.Count:N0} Statics)");
                if (_o.WriteWsc)
                {
                    string wsc = Path.Combine(folder, $"statics{num}.wsc");
                    WriteWsc(wsc, _statics);
                    result.Files.Add(wsc);
                }
            }
            progress?.Report(98);
        }

        private static void WriteWsc(string path, List<StaticEntry> statics)
        {
            using var sw = new StreamWriter(path, false, Encoding.ASCII);
            int serial = 0x40000000;
            int n = 0;
            foreach (StaticEntry s in statics)
            {
                sw.WriteLine($"SECTION WORLDITEM {n++}");
                sw.WriteLine("{");
                sw.WriteLine($"SERIAL {serial++}");
                sw.WriteLine("NAME #");
                sw.WriteLine($"ID {s.Id}");
                sw.WriteLine($"X {s.X}");
                sw.WriteLine($"Y {s.Y}");
                sw.WriteLine($"Z {s.Z}");
                sw.WriteLine($"COLOR {s.Hue}");
                sw.WriteLine("CONT -1");
                sw.WriteLine("TYPE 255");
                sw.WriteLine("AMOUNT 1");
                sw.WriteLine("}");
                sw.WriteLine();
            }
        }

        private void WriteReport(BuildResult r)
        {
            try
            {
                string folder = string.IsNullOrWhiteSpace(_o.OutputFolder) ? Environment.CurrentDirectory : _o.OutputFolder;
                string path = Path.Combine(folder, "dragon_log.txt");
                File.WriteAllText(path, BuildLog.Create(_rules, _o, r));
                r.Files.Add(path);
            }
            catch (Exception ex)
            {
                _log("Log konnte nicht geschrieben werden / log could not be written: " + ex.Message);
            }
        }
    }
}
