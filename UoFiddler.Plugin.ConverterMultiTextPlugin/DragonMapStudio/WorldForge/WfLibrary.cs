// /***************************************************************************
//  *
//  * WorldForge – "Sammelkasten": a collection of ready map pieces (bridges, tents, wells, castle walls, towers …) to place
//  * in the CGI view or to use in WorldForge. A piece is a file in a category folder:
//  *   · text multi  "0xID x y z flag"  (UoFiddler multi export, castle kit; flag 0 everywhere = all parts),
//  *   · static export (XML)  <Static ItemID="0x…" X=".." Y=".." Z=".." Hue=".." />  (keeps the hue),
//  *   · UOA / CSV like WfMultis.
//  * Folders: shipped DragonData\Sammelkasten\<Kategorie>\ and own WorldForge\Sammelkasten\<Kategorie>\ (an own one with
//  * the same name wins). Plus the multis of multi.mul (by number) and the templates of the MultiEditor.
//  * Pieces saved from the CGI view are static exports with heights relative to the ground below them.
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
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    /// <summary>One piece of the Sammelkasten.</summary>
    public sealed class WfPiece
    {
        public string Name;
        public string Category;

        /// <summary>File, "0x51" (multi.mul) or "Vorlage: name" – what WfMultis.Load understands.</summary>
        public string Source;

        /// <summary>true = shipped (DragonData), false = own (can be deleted / renamed).</summary>
        public bool Shipped;

        /// <summary>Note from the file (line "# Hinweis: …" or the XML attribute Note).</summary>
        public string Note;

        public override string ToString() => Name;
    }

    /// <summary>A point where a piece is joined to the map: "Ufer" (bridge end), "Weg", "Tor", "Platz", "Mauer" … with a direction N / O / S / W.</summary>
    public sealed class WfAnchor
    {
        public string Kind = "Weg";
        public int X;
        public int Y;
        public int Z;
        public string Dir = string.Empty;

        public static readonly string[] Kinds = { "Ufer", "Weg", "Tor", "Platz", "Mauer", "Wasser", "Sonstiges" };
        public static readonly string[] Dirs = { "", "N", "O", "S", "W" };

        public override string ToString() => $"{Kind} ({X}, {Y}, {Z}){(string.IsNullOrEmpty(Dir) ? string.Empty : " " + Dir)}";
    }

    public static class WfLibrary
    {
        public const string MulCategory = "multi.mul";
        public const string TemplateCategory = "MultiEditor-Vorlagen";

        /// <summary>Own pieces: WorldForge\Sammelkasten.</summary>
        public static string OwnFolder => Path.Combine(WfProject.Folder, "Sammelkasten");

        /// <summary>Shipped pieces: DragonData\Sammelkasten (null = not found).</summary>
        public static string ShippedFolder
        {
            get
            {
                string data = StudioPaths.DataFolder;
                return data == null ? null : Path.Combine(data, "Sammelkasten");
            }
        }

        private static readonly string[] Extensions = { ".txt", ".xml", ".uoa", ".csv" };

        /// <summary>All file pieces, by category (an own piece with the same category and name wins over a shipped one).</summary>
        public static List<WfPiece> Pieces() => Pieces(false);

        /// <summary>All pieces; hidden shipped pieces only with 'withHidden'.</summary>
        public static List<WfPiece> Pieces(bool withHidden)
        {
            var all = new Dictionary<string, WfPiece>(StringComparer.OrdinalIgnoreCase);
            Collect(ShippedFolder, true, all);
            Collect(OwnFolder, false, all);
            HashSet<string> hidden = withHidden ? new HashSet<string>() : Hidden();
            return all.Values.Where(p => !(p.Shipped && hidden.Contains(Key(p)))).OrderBy(p => p.Category, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static void Collect(string root, bool shipped, Dictionary<string, WfPiece> into)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return;
            }
            foreach (string file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                if (!Extensions.Contains(Path.GetExtension(file).ToLowerInvariant()) || Path.GetFileName(file).StartsWith("LIESMICH", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileName(file), "ausgeblendet.txt", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                string dir = Path.GetDirectoryName(file);
                string category = string.Equals(Path.GetFullPath(dir).TrimEnd('\\', '/'), Path.GetFullPath(root).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
                    ? "Allgemein"
                    : Path.GetRelativePath(root, dir).Replace('\\', '/');
                var p = new WfPiece { Name = Path.GetFileNameWithoutExtension(file), Category = category, Source = file, Shipped = shipped, Note = ReadNote(file) };
                into[category + "/" + p.Name] = p;
            }
        }

        private static string ReadNote(string file)
        {
            try
            {
                foreach (string line in File.ReadLines(file).Take(12))
                {
                    string t = line.Trim();
                    int i = t.IndexOf("Hinweis:", StringComparison.OrdinalIgnoreCase);
                    if (i >= 0)
                    {
                        string note = t.Substring(i + 8).Trim();
                        return note.EndsWith("-->") ? note.Substring(0, note.Length - 3).Trim() : note;
                    }
                }
            }
            catch (Exception)
            {
                // unreadable: no note
            }
            return null;
        }

        /// <summary>The categories that exist (own and shipped) plus a few suggestions.</summary>
        public static List<string> Categories()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Brücken", "Zelte", "Brunnen", "Burgmauern", "Türme", "Häuser", "Wasserfälle", "Bergpfade", "Allgemein" };
            foreach (WfPiece p in Pieces())
            {
                names.Add(p.Category);
            }
            return names.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>The parts of a piece, centred on (0, 0) – a click in the map puts the middle of the piece there.</summary>
        public static List<MultiPart> Load(WfPiece piece, out string error)
        {
            List<MultiPart> parts = WfMultis.Load(piece.Source, out error);
            if (parts.Count == 0)
            {
                return parts;
            }
            int w = parts.Max(q => q.Dx) + 1, h = parts.Max(q => q.Dy) + 1;
            return parts.Select(q => new MultiPart { Id = q.Id, Dx = q.Dx - w / 2, Dy = q.Dy - h / 2, Dz = q.Dz, Hue = q.Hue, Visible = true }).ToList();
        }

        public static string SafeName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Trim();
        }

        /// <summary>Saves statics as a piece (static export XML) in WorldForge\Sammelkasten\category; heights relative to 'ground'.</summary>
        public static string Save(string category, string name, string note, IEnumerable<StaticItem> statics, int ground)
        {
            List<StaticItem> list = statics.ToList();
            if (list.Count == 0)
            {
                throw new InvalidOperationException("keine Statics");
            }
            return SaveParts(category, name, note, list.Select(s => new MultiPart { Id = s.Id, Dx = s.X, Dy = s.Y, Dz = s.Z - ground, Hue = s.Hue, Visible = true }), null);
        }

        /// <summary>The file an own piece of this category and name has.</summary>
        public static string OwnFile(string category, string name) =>
            Path.Combine(OwnFolder, SafeName(string.IsNullOrWhiteSpace(category) ? "Allgemein" : category), SafeName(name) + ".xml");

        /// <summary>
        /// Saves parts (and anchors) as a piece (static export XML) in WorldForge\Sammelkasten\category. The smallest x / y of the
        /// parts becomes 0 (the anchors move with them), heights as given (relative to the ground).
        /// </summary>
        public static string SaveParts(string category, string name, string note, IEnumerable<MultiPart> parts, IEnumerable<WfAnchor> anchors)
        {
            List<MultiPart> list = parts.Where(q => q.Id > 1).ToList();
            if (list.Count == 0)
            {
                throw new InvalidOperationException("keine Teile");
            }
            string file = OwnFile(category, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            WriteXml(file, name, note, list, anchors);
            return file;
        }

        /// <summary>Static export XML: smallest x / y of the parts = 0 (anchors move with them).</summary>
        private static void WriteXml(string file, string name, string note, List<MultiPart> list, IEnumerable<WfAnchor> anchors)
        {
            int minX = list.Min(q => q.Dx), minY = list.Min(q => q.Dy);
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine($"<StaticExport Name=\"{Escape(name)}\" Version=\"1\">");
            if (!string.IsNullOrWhiteSpace(note))
            {
                sb.AppendLine($"  <!-- Hinweis: {note.Replace("--", "–").Replace(Environment.NewLine, " ").Replace("\n", " ")} -->");
            }
            foreach (MultiPart q in list.OrderBy(q => q.Dx + q.Dy).ThenBy(q => q.Dz))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <Static ItemID=\"0x{0:X4}\" X=\"{1}\" Y=\"{2}\" Z=\"{3}\" Hue=\"{4}\" />", q.Id, q.Dx - minX, q.Dy - minY, q.Dz, q.Hue));
            }
            foreach (WfAnchor a in anchors ?? Enumerable.Empty<WfAnchor>())
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <Anchor Kind=\"{0}\" X=\"{1}\" Y=\"{2}\" Z=\"{3}\" Dir=\"{4}\" />", Escape(a.Kind), a.X - minX, a.Y - minY, a.Z, Escape(a.Dir)));
            }
            sb.AppendLine("</StaticExport>");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>The anchors of a piece file (XML &lt;Anchor Kind X Y Z Dir /&gt;), in the coordinates of the file.</summary>
        public static List<WfAnchor> ReadAnchors(string file)
        {
            var list = new List<WfAnchor>();
            if (string.IsNullOrEmpty(file) || !file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
            {
                return list;
            }
            try
            {
                foreach (System.Xml.Linq.XElement e in System.Xml.Linq.XDocument.Load(file).Descendants("Anchor"))
                {
                    list.Add(new WfAnchor
                    {
                        Kind = (string)e.Attribute("Kind") ?? "Weg",
                        X = (int?)e.Attribute("X") ?? 0,
                        Y = (int?)e.Attribute("Y") ?? 0,
                        Z = (int?)e.Attribute("Z") ?? 0,
                        Dir = (string)e.Attribute("Dir") ?? string.Empty
                    });
                }
            }
            catch (Exception)
            {
                // no anchors
            }
            return list;
        }

        /// <summary>Parts (centred like Load) and anchors (moved the same way).</summary>
        public static (List<MultiPart> parts, List<WfAnchor> anchors) LoadFull(WfPiece piece, out string error)
        {
            List<MultiPart> raw = WfMultis.Load(piece.Source, out error);
            if (raw.Count == 0)
            {
                return (raw, new List<WfAnchor>());
            }
            // WfMultis.Load moved the smallest x / y to 0: the anchors of the file move the same way
            (int fx, int fy) = RawMin(piece.Source);
            int w = raw.Max(q => q.Dx) + 1, h = raw.Max(q => q.Dy) + 1;
            List<MultiPart> parts = raw.Select(q => new MultiPart { Id = q.Id, Dx = q.Dx - w / 2, Dy = q.Dy - h / 2, Dz = q.Dz, Hue = q.Hue, Visible = true }).ToList();
            List<WfAnchor> anchors = ReadAnchors(piece.Source).Select(a => new WfAnchor { Kind = a.Kind, X = a.X - fx - w / 2, Y = a.Y - fy - h / 2, Z = a.Z, Dir = a.Dir }).ToList();
            return (parts, anchors);
        }

        private static (int x, int y) RawMin(string file)
        {
            try
            {
                if (file != null && file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && File.Exists(file))
                {
                    var xs = System.Xml.Linq.XDocument.Load(file).Descendants("Static")
                        .Where(e => !string.Equals((string)e.Attribute("ItemID") ?? (string)e.Attribute("Id") ?? "0x1", "0x1", StringComparison.OrdinalIgnoreCase))
                        .Select(e => ((int?)e.Attribute("X") ?? 0, (int?)e.Attribute("Y") ?? 0)).ToList();
                    if (xs.Count > 0)
                    {
                        return (xs.Min(p => p.Item1), xs.Min(p => p.Item2));
                    }
                }
            }
            catch (Exception)
            {
                // not readable: no shift
            }
            return (0, 0);
        }

        private static string Escape(string s) => (s ?? string.Empty).Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");

        // ---------------- hide, delete, export, import ----------------

        /// <summary>File with the shipped pieces that are hidden ("Kategorie/Name" per line) – shipped files are not deleted, an update would bring them back.</summary>
        public static string HiddenFile => Path.Combine(OwnFolder, "ausgeblendet.txt");

        private static string Key(WfPiece p) => p.Category + "/" + p.Name;

        public static HashSet<string> Hidden()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(HiddenFile))
                {
                    foreach (string line in File.ReadAllLines(HiddenFile))
                    {
                        if (line.Trim().Length > 0 && !line.TrimStart().StartsWith("#"))
                        {
                            set.Add(line.Trim());
                        }
                    }
                }
            }
            catch (Exception)
            {
                // unreadable: nothing hidden
            }
            return set;
        }

        private static void WriteHidden(HashSet<string> set)
        {
            Directory.CreateDirectory(OwnFolder);
            File.WriteAllLines(HiddenFile, new[] { "# Ausgeblendete mitgelieferte Bauteile (Kategorie/Name) – Zeile löschen = wieder sichtbar" }
                .Concat(set.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)), new UTF8Encoding(false));
        }

        /// <summary>Removes a piece: an own file is deleted; a shipped piece is hidden (it stays in DragonData). Returns what was done.</summary>
        public static string Remove(WfPiece piece)
        {
            if (piece.Shipped)
            {
                HashSet<string> set = Hidden();
                set.Add(Key(piece));
                WriteHidden(set);
                return "ausgeblendet";
            }
            File.Delete(piece.Source);
            string dir = Path.GetDirectoryName(piece.Source);
            if (!string.Equals(Path.GetFullPath(dir).TrimEnd('\\', '/'), Path.GetFullPath(OwnFolder).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
            }
            // a shipped piece of the same name shows again: hide it as well, the user wanted it gone
            if (Pieces(true).Any(p => p.Shipped && string.Equals(Key(p), Key(piece), StringComparison.OrdinalIgnoreCase)))
            {
                HashSet<string> set = Hidden();
                set.Add(Key(piece));
                WriteHidden(set);
            }
            return "gelöscht";
        }

        /// <summary>Shows all hidden shipped pieces again; returns how many.</summary>
        public static int UnhideAll()
        {
            int n = Hidden().Count;
            if (File.Exists(HiddenFile))
            {
                File.Delete(HiddenFile);
            }
            return n;
        }

        /// <summary>Writes one piece to 'file': .xml = static export with anchors, .txt = text multi (0xID x y z 1), .csv = ID;X;Y;Z;Hue.</summary>
        public static void ExportPiece(WfPiece piece, string file)
        {
            List<MultiPart> parts = WfMultis.Load(piece.Source, out string error);
            if (parts.Count == 0)
            {
                throw new InvalidOperationException(error ?? "keine Teile");
            }
            string ext = Path.GetExtension(file).ToLowerInvariant();
            var sb = new StringBuilder();
            if (ext == ".txt")
            {
                if (!string.IsNullOrWhiteSpace(piece.Note))
                {
                    sb.AppendLine("# Hinweis: " + piece.Note);
                }
                foreach (MultiPart q in parts)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "0x{0:X4} {1} {2} {3} 1", q.Id, q.Dx, q.Dy, q.Dz));
                }
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            }
            else if (ext == ".csv")
            {
                sb.AppendLine("ID;X;Y;Z;Hue");
                foreach (MultiPart q in parts)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "0x{0:X4};{1};{2};{3};{4}", q.Id, q.Dx, q.Dy, q.Dz, q.Hue));
                }
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            }
            else if (piece.Source.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && File.Exists(piece.Source))
            {
                File.Copy(piece.Source, file, true);
            }
            else
            {
                (int fx, int fy) = RawMin(piece.Source);
                WriteXml(file, piece.Name, piece.Note, parts, ReadAnchors(piece.Source).Select(a => new WfAnchor { Kind = a.Kind, X = a.X - fx, Y = a.Y - fy, Z = a.Z, Dir = a.Dir }));
            }
        }

        /// <summary>Packs pieces into a ZIP (folders = categories) – to pass on or as a backup. Returns how many.</summary>
        public static int ExportZip(IEnumerable<WfPiece> pieces, string zipFile)
        {
            if (File.Exists(zipFile))
            {
                File.Delete(zipFile);
            }
            int n = 0;
            using System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(zipFile, System.IO.Compression.ZipArchiveMode.Create);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (WfPiece p in pieces)
            {
                if (p.Source == null || !File.Exists(p.Source))
                {
                    continue;
                }
                string entry = string.Join("/", p.Category.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(SafeName)) + "/" + Path.GetFileName(p.Source);
                if (!used.Add(entry))
                {
                    continue;
                }
                zip.CreateEntryFromFile(p.Source, entry);
                n++;
            }
            return n;
        }

        /// <summary>
        /// Unpacks a Sammelkasten ZIP into the own Sammelkasten (folder in the ZIP = category; files at the top go to 'category').
        /// Existing pieces are replaced only with 'overwrite'. Returns (added, skipped, last file).
        /// </summary>
        public static (int added, int skipped, string last) ImportZip(string zipFile, string category, bool overwrite)
        {
            int added = 0, skipped = 0;
            string last = null;
            string root = Path.GetFullPath(OwnFolder);
            using System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.OpenRead(zipFile);
            foreach (System.IO.Compression.ZipArchiveEntry e in zip.Entries)
            {
                if (string.IsNullOrEmpty(e.Name) || !Extensions.Contains(Path.GetExtension(e.Name).ToLowerInvariant()) || e.Name.StartsWith("LIESMICH", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                string[] dirs = e.FullName.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
                string cat = dirs.Length > 1 ? string.Join(Path.DirectorySeparatorChar.ToString(), dirs.Take(dirs.Length - 1).Select(SafeName)) : SafeName(string.IsNullOrWhiteSpace(category) ? "Allgemein" : category);
                string target = Path.GetFullPath(Path.Combine(root, cat, SafeName(e.Name)));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || cat.Contains(".."))
                {
                    skipped++;
                    continue;
                }
                if (File.Exists(target) && !overwrite)
                {
                    skipped++;
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                e.ExtractToFile(target, true);
                added++;
                last = target;
            }
            return (added, skipped, last);
        }

        /// <summary>Copies a file (txt / xml / uoa / csv) into the own Sammelkasten.</summary>
        public static string Import(string file, string category)
        {
            string dir = Path.Combine(OwnFolder, SafeName(string.IsNullOrWhiteSpace(category) ? "Allgemein" : category));
            Directory.CreateDirectory(dir);
            string target = Path.Combine(dir, Path.GetFileName(file));
            File.Copy(file, target, true);
            return target;
        }

        /// <summary>Picture of the parts as in the client (iso, sorted back to front); null = no parts / no art.</summary>
        public static Bitmap Render(IReadOnlyCollection<MultiPart> parts, int maxSize = 900)
        {
            if (parts == null || parts.Count == 0)
            {
                return null;
            }
            var placed = new List<(Bitmap art, int x, int y)>();
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            foreach (MultiPart q in parts.OrderBy(q => q.Dx + q.Dy).ThenBy(q => q.Dz).ThenBy(q => UoArtCache.ItemHeight(q.Id) == 0 ? 0 : 1))
            {
                Bitmap art = UoArtCache.Static(q.Id, q.Hue);
                if (art == null)
                {
                    continue;
                }
                int cx = (q.Dx - q.Dy) * 22, cy = (q.Dx + q.Dy) * 22 + 44 - q.Dz * 4;
                int x = cx - art.Width / 2, y = cy - art.Height;
                placed.Add((art, x, y));
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + art.Width);
                bottom = Math.Max(bottom, y + art.Height);
            }
            if (placed.Count == 0)
            {
                return null;
            }
            int w = Math.Max(1, right - left + 8), h = Math.Max(1, bottom - top + 8);
            var bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(28, 32, 38));
                foreach ((Bitmap art, int x, int y) in placed)
                {
                    g.DrawImage(art, x - left + 4, y - top + 4, art.Width, art.Height);
                }
            }
            if (w <= maxSize && h <= maxSize)
            {
                return bmp;
            }
            float f = Math.Min((float)maxSize / w, (float)maxSize / h);
            var small = new Bitmap(Math.Max(1, (int)(w * f)), Math.Max(1, (int)(h * f)));
            using (Graphics g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bmp, 0, 0, small.Width, small.Height);
            }
            bmp.Dispose();
            return small;
        }

        /// <summary>
        /// The protocol of a piece: size, every part (id, name, position, height of the art), a plan per height (which item lies where)
        /// and the anchors – plain text to send along, so the structure of the piece can be read without the art.
        /// </summary>
        public static string Protocol(string name, string source, IReadOnlyCollection<MultiPart> parts, IReadOnlyCollection<WfAnchor> anchors)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Sammelkasten-Protokoll ===");
            sb.AppendLine("Bauteil: " + name);
            if (!string.IsNullOrEmpty(source))
            {
                sb.AppendLine("Quelle: " + source);
            }
            sb.AppendLine(Describe(parts));
            if (parts == null || parts.Count == 0)
            {
                return sb.ToString();
            }
            int minX = parts.Min(q => q.Dx), maxX = parts.Max(q => q.Dx), minY = parts.Min(q => q.Dy), maxY = parts.Max(q => q.Dy);
            sb.AppendLine($"X {minX} … {maxX} (Ost →), Y {minY} … {maxY} (Süd ↓), Z relativ zum Boden");
            sb.AppendLine();
            sb.AppendLine("--- Arten (Kürzel = Zeichen im Plan) ---");
            const string codes = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var kinds = parts.Select(q => q.Id).Distinct().OrderBy(i => i).ToList();
            var code = new Dictionary<ushort, char>();
            for (int i = 0; i < kinds.Count; i++)
            {
                code[kinds[i]] = i < codes.Length ? codes[i] : '?';
                ushort id = kinds[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}  0x{1:X4}  {2,-24} Höhe {3,2}  ×{4}", code[id], id, UoArtCache.ItemName(id), UoArtCache.ItemHeight(id), parts.Count(q => q.Id == id)));
            }
            sb.AppendLine();
            sb.AppendLine("--- Plan je Höhe (Zeilen = Y, Spalten = X; '.' = leer, '*' = mehrere Arten) ---");
            foreach (int z in parts.Select(q => q.Dz).Distinct().OrderBy(z => z))
            {
                sb.AppendLine($"Z {z}:");
                sb.Append("      ");
                for (int x = minX; x <= maxX; x++)
                {
                    sb.Append(Math.Abs(x) % 10);
                }
                sb.AppendLine();
                for (int y = minY; y <= maxY; y++)
                {
                    sb.Append(string.Format(CultureInfo.InvariantCulture, "{0,4}  ", y));
                    for (int x = minX; x <= maxX; x++)
                    {
                        int xx = x, yy = y;
                        var here = parts.Where(q => q.Dx == xx && q.Dy == yy && q.Dz == z).Select(q => q.Id).Distinct().ToList();
                        sb.Append(here.Count == 0 ? '.' : here.Count == 1 ? code[here[0]] : '*');
                    }
                    sb.AppendLine();
                }
            }
            sb.AppendLine();
            sb.AppendLine("--- Alle Teile (ID X Y Z Hue Name) ---");
            foreach (MultiPart q in parts.OrderBy(q => q.Dz).ThenBy(q => q.Dy).ThenBy(q => q.Dx))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "0x{0:X4} {1} {2} {3} {4}  {5}", q.Id, q.Dx, q.Dy, q.Dz, q.Hue, UoArtCache.ItemName(q.Id)));
            }
            if (anchors != null && anchors.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- Andockpunkte ---");
                foreach (WfAnchor a in anchors)
                {
                    sb.AppendLine(a.ToString());
                }
            }
            return sb.ToString();
        }

        /// <summary>Size and height of the parts as text.</summary>
        public static string Describe(IReadOnlyCollection<MultiPart> parts)
        {
            if (parts == null || parts.Count == 0)
            {
                return "keine Teile";
            }
            int w = parts.Max(q => q.Dx) - parts.Min(q => q.Dx) + 1, h = parts.Max(q => q.Dy) - parts.Min(q => q.Dy) + 1;
            int top = parts.Max(q => q.Dz + UoArtCache.ItemHeight(q.Id));
            int kinds = parts.Select(q => q.Id).Distinct().Count();
            return $"{parts.Count} Teile ({kinds} Arten) · {w} × {h} Felder · Höhe bis Z +{top} über dem Boden";
        }
    }
}
