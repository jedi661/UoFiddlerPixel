/***************************************************************************
 *
 *  * Dragon Map Studio – protocol of cave / entrance edits. Every cave edit (stamp, one-click entrance, pattern,
 *  *  rebuild, entrance brush, cave brush) writes a text file: what was done with which settings, the land BEFORE and
 *  *  AFTER as a grid (id + height + kind per field) and the check that matters for holes: an entrance tile takes its
 *  *  east / south / west corner from its neighbours – if one of them is much higher, the black parts of the entrance
 *  *  texture are pulled up the mountain (holes, slots). Those tiles are listed with the neighbour that pulls.
 *  *  The file can be given to the developer as it is.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core
{
    public static class CaveLog
    {
        /// <summary>Folder of the protocols (settings folder / Protokolle).</summary>
        public static string Folder => Path.Combine(StudioSettings.SettingsFolder, "Protokolle");

        /// <summary>The text of the last protocol (also when writing the file failed).</summary>
        public static string Last { get; private set; } = string.Empty;

        /// <summary>The file of the last protocol (or empty).</summary>
        public static string LastFile { get; private set; } = string.Empty;

        /// <summary>Warning about rules that put entrance tiles into the mountain (set by the form when the rules are loaded).</summary>
        public static string RulesWarning { get; set; } = string.Empty;

        /// <summary>Program version written into every protocol.</summary>
        public static string Version { get; set; } = string.Empty;

        /// <summary>Where the standard cave tools take their tiles from (written into every protocol).</summary>
        public const string Sources =
            "Quellen der Höhlen-Werkzeuge:\r\n" +
            "  Höhlen-Stempel / Ein-Klick 'Standard': fest eingebautes Raster wie das Original (oben 01D3 01D4.. 01D5, Mund 01DA 01DB.. 01D6, vorn 01E6 01DF.. 01E4;\r\n" +
            "     nach Osten oben 01D3 01DA.. 01D9, Mund 01D4 01DB.. 01D8, vorn 01E7 01DD.. 01E4), Höhen / Breite / Variante / Weg aus dem Reiter Höhlen-Stempel (Einstellungen: CaveStamp).\r\n" +
            "  Eingang-Pinsel (Malen): Regeldatei DragonData\\Scripts\\map\\cave-enti2mountain.txt (Muster je Nachbarschaft A = Eingang, B = Berg), Mund-Höhe Reiter Höhle.\r\n" +
            "  Karten-Editor → CGI: die Farben werden über die Dragon-Regeln (DragonData\\Scripts, auch cave-enti2mountain.txt) zu Land-Tiles.\r\n" +
            "  Gespeicherte Eingangs-Muster: Einstellungs-Ordner\\Hoehleneingaenge und DragonData\\Hoehleneingaenge (*.dmsv.json, im Reiter 'Eingangs-Muster bearbeiten' änderbar).\r\n" +
            "  Höhlen-Pinsel: Boden-Sets im Höhlen-Fenster (Einstellungen: CaveTileSets).";

        private static bool IsEntranceTexture(ushort id) => id >= 0x01D3 && id <= 0x01DB;

        private static char Kind(ushort id, Func<ushort, bool> isMountain) =>
            id <= 2 ? 'N' : IsEntranceTexture(id) ? 'E' : id >= 0x01DC && id <= 0x01E7 ? 'V' : isMountain != null && isMountain(id) ? 'B' : '.';

        /// <summary>
        /// Writes the protocol of an edit. <paramref name="steps"/> = the undo steps of the edit (newest first, e.g.
        /// <see cref="MapData.RecentSteps"/>); the "before" grid is the map with their old values.
        /// </summary>
        public static string Write(MapData map, IList<EditStep> steps, string operation, string details, Point click, Func<ushort, bool> isMountain, Func<int, string> landName)
        {
            var changed = new HashSet<int>();
            foreach (EditStep s in steps)
            {
                foreach (LandChange c in s.Land)
                {
                    changed.Add(c.Index);
                }
            }
            Rectangle rect;
            if (changed.Count > 0)
            {
                int x0 = changed.Min(i => i % map.Width), x1 = changed.Max(i => i % map.Width);
                int y0 = changed.Min(i => i / map.Width), y1 = changed.Max(i => i / map.Width);
                rect = Rectangle.FromLTRB(x0 - 3, y0 - 3, x1 + 4, y1 + 4);
            }
            else
            {
                rect = new Rectangle(click.X - 6, click.Y - 6, 13, 13);
            }
            rect.Intersect(new Rectangle(0, 0, map.Width, map.Height));
            if (rect.Width > 48 || rect.Height > 48)
            {
                // a long stroke: around the click / the middle, at most 48 × 48
                int cx = rect.X + rect.Width / 2, cy = rect.Y + rect.Height / 2;
                rect = Rectangle.Intersect(new Rectangle(cx - 24, cy - 24, 48, 48), new Rectangle(0, 0, map.Width, map.Height));
            }

            // before = now, with the old values of the steps (oldest wins)
            var beforeId = new Dictionary<int, ushort>();
            var beforeZ = new Dictionary<int, int>();
            foreach (EditStep s in steps)
            {
                foreach (LandChange c in s.Land)
                {
                    beforeId[c.Index] = c.OldId;
                    beforeZ[c.Index] = c.OldZ;
                }
            }
            ushort IdB(int x, int y) => beforeId.TryGetValue(y * map.Width + x, out ushort v) ? v : map.LandId(x, y);
            int ZB(int x, int y) => beforeZ.TryGetValue(y * map.Width + x, out int v) ? v : map.LandZ(x, y);

            var sb = new StringBuilder();
            sb.AppendLine($"Dragon Map Studio – Höhlen-Protokoll · {Version}");
            sb.AppendLine($"Zeit: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Aktion: {operation}");
            sb.AppendLine($"Klick / Start: ({click.X}, {click.Y})  Boden dort vorher z {ZB(Math.Clamp(click.X, 0, map.Width - 1), Math.Clamp(click.Y, 0, map.Height - 1))}");
            if (!string.IsNullOrWhiteSpace(details))
            {
                sb.AppendLine(details.TrimEnd());
            }
            sb.AppendLine($"Geändert: {changed.Count} Land-Felder, {steps.Sum(s => s.Statics.Count)} Statics · Ausschnitt x {rect.Left}..{rect.Right - 1}, y {rect.Top}..{rect.Bottom - 1}");
            sb.AppendLine("Feld = ID@Höhe + Art: B = Berg, E = Eingangs-Textur 01D3–01DB, V = Vorderreihe 01DC–01E7, N = unsichtbar 0000–0002, . = anderes; * = geändert");
            sb.AppendLine();
            Grid(sb, "VORHER", rect, map.Width, IdB, ZB, i => false, isMountain);
            Grid(sb, "NACHHER", rect, map.Width, map.LandId, map.LandZ, i => changed.Contains(i), isMountain);
            sb.AppendLine(Check(map, rect, isMountain, landName));
            List<StaticChange> statics = steps.SelectMany(s => s.Statics).ToList();
            if (statics.Count > 0)
            {
                sb.AppendLine("Statics:");
                foreach (StaticChange c in statics.Take(200))
                {
                    StaticItem a = c.After ?? c.Item, b = c.Before;
                    sb.AppendLine(b == null ? $"  + {a.Id:X4} ({a.X}, {a.Y}, {a.Z})" : a == null || c.After == null ? $"  − {b.Id:X4} ({b.X}, {b.Y}, {b.Z})" : $"  ~ {b.Id:X4} ({b.X}, {b.Y}, {b.Z}) → ({a.X}, {a.Y}, {a.Z})");
                }
                sb.AppendLine();
            }
            sb.AppendLine(Sources);
            return Save(sb.ToString(), operation);
        }

        /// <summary>Protocol of the marked area as it is now (no before), with the hole check.</summary>
        public static string Snapshot(MapData map, Rectangle rect, string operation, Func<ushort, bool> isMountain, Func<int, string> landName)
        {
            rect.Intersect(new Rectangle(0, 0, map.Width, map.Height));
            if (rect.Width > 64 || rect.Height > 64)
            {
                rect = new Rectangle(rect.X, rect.Y, Math.Min(64, rect.Width), Math.Min(64, rect.Height));
            }
            var sb = new StringBuilder();
            sb.AppendLine($"Dragon Map Studio – Höhlen-Protokoll · {Version}");
            sb.AppendLine($"Zeit: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Aktion: {operation} · Ausschnitt x {rect.Left}..{rect.Right - 1}, y {rect.Top}..{rect.Bottom - 1}");
            sb.AppendLine("Feld = ID@Höhe + Art: B = Berg, E = Eingangs-Textur 01D3–01DB, V = Vorderreihe 01DC–01E7, N = unsichtbar 0000–0002, . = anderes");
            sb.AppendLine();
            Grid(sb, "JETZT", rect, map.Width, map.LandId, map.LandZ, i => false, isMountain);
            sb.AppendLine(Check(map, rect, isMountain, landName));
            var statics = new List<string>();
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    statics.AddRange(map.StaticsAt(x, y).Select(s => $"  {s.Id:X4} ({s.X}, {s.Y}, {s.Z})"));
                }
            }
            if (statics.Count > 0)
            {
                sb.AppendLine($"Statics ({statics.Count}):");
                statics.Take(300).ToList().ForEach(s => sb.AppendLine(s));
                sb.AppendLine();
            }
            sb.AppendLine(Sources);
            return Save(sb.ToString(), operation);
        }

        private static void Grid(StringBuilder sb, string title, Rectangle rect, int width, Func<int, int, ushort> id, Func<int, int, int> z, Func<int, bool> mark, Func<ushort, bool> isMountain)
        {
            sb.AppendLine(title + ":");
            sb.Append("        ");
            for (int x = rect.Left; x < rect.Right; x++)
            {
                sb.Append($"x{x,-10}");
            }
            sb.AppendLine();
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                sb.Append($"y{y,-6} ");
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    ushort v = id(x, y);
                    sb.Append($"{v:X4}@{z(x, y),4}{Kind(v, isMountain)}");
                    sb.Append(mark(y * width + x) ? '*' : ' ');
                }
                sb.AppendLine();
            }
            sb.AppendLine();
        }

        /// <summary>
        /// The hole check: every entrance-texture tile (01D3–01DB) whose corner from a neighbour (east, south, west – the
        /// client takes them from (x+1, y), (x+1, y+1), (x, y+1)) is clearly higher than the tile itself: its texture is
        /// pulled up the mountain, the black parts show as holes / slots above or beside the cave.
        /// </summary>
        public static string Check(MapData map, Rectangle rect, Func<ushort, bool> isMountain, Func<int, string> landName)
        {
            var sb = new StringBuilder();
            sb.AppendLine("PRÜFUNG (Löcher): Eingangs-Tiles, deren Ecken von höheren Nachbarn nach oben gezogen werden");
            int found = 0;
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    ushort id = map.LandId(x, y);
                    if (!IsEntranceTexture(id))
                    {
                        continue;
                    }
                    int own = map.LandZ(x, y);
                    var corners = new List<(string name, int cx, int cy)> { ("Ost", x + 1, y), ("Süd", x + 1, y + 1), ("West", x, y + 1) };
                    foreach ((string name, int cx, int cy) in corners)
                    {
                        if (!map.InBounds(cx, cy))
                        {
                            continue;
                        }
                        int nz = map.LandZ(cx, cy);
                        if (nz > own + 12)
                        {
                            found++;
                            ushort nid = map.LandId(cx, cy);
                            sb.AppendLine($"  !! {id:X4} ({landName?.Invoke(id)}) bei ({x}, {y}) z {own}: Ecke {name} kommt von ({cx}, {cy}) {nid:X4} {landName?.Invoke(nid)} z {nz} – {nz - own} höher → Textur wird hochgezogen");
                        }
                    }
                }
            }
            if (found == 0)
            {
                sb.AppendLine("  keine – alle Eingangs-Tiles liegen bündig (keine Ecke mehr als 12 über dem Tile).");
            }
            // entrance textures standing alone higher up (not next to a mouth 01DB / 0002) – e.g. a second row above the cave
            int lonely = 0;
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    ushort id = map.LandId(x, y);
                    if (!IsEntranceTexture(id) || id == 0x01DB)
                    {
                        continue;
                    }
                    bool nearMouth = false;
                    for (int dy = -1; dy <= 1 && !nearMouth; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (map.InBounds(x + dx, y + dy) && (map.LandId(x + dx, y + dy) == 0x01DB || map.LandId(x + dx, y + dy) <= 2))
                            {
                                nearMouth = true;
                                break;
                            }
                        }
                    }
                    if (!nearMouth)
                    {
                        lonely++;
                        sb.AppendLine($"  ?? {id:X4} bei ({x}, {y}) z {map.LandZ(x, y)}: Eingangs-Textur ohne Mund (01DB / 0002) daneben – gehört zu keinem Eingang, liegt im Berg (Loch)");
                    }
                }
            }
            sb.AppendLine($"Ergebnis: {found} hochgezogene Ecke(n), {lonely} Eingangs-Tile(s) ohne Mund daneben.");
            if (!string.IsNullOrEmpty(RulesWarning))
            {
                sb.AppendLine(RulesWarning);
            }
            return sb.ToString();
        }

        private static string Save(string text, string operation)
        {
            Last = text;
            try
            {
                Directory.CreateDirectory(Folder);
                string safe = string.Concat(operation.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
                string file = Path.Combine(Folder, $"Hoehle_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{(safe.Length > 30 ? safe.Substring(0, 30) : safe)}.txt");
                File.WriteAllText(file, text, Encoding.UTF8);
                LastFile = file;
                // keep the folder small: the newest 200
                foreach (FileInfo old in new DirectoryInfo(Folder).GetFiles("Hoehle_*.txt").OrderByDescending(f => f.Name).Skip(200))
                {
                    old.Delete();
                }
                return file;
            }
            catch (Exception)
            {
                LastFile = string.Empty;
                return string.Empty;
            }
        }
    }
}
