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
        public static List<WfPiece> Pieces()
        {
            var all = new Dictionary<string, WfPiece>(StringComparer.OrdinalIgnoreCase);
            Collect(ShippedFolder, true, all);
            Collect(OwnFolder, false, all);
            return all.Values.OrderBy(p => p.Category, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static void Collect(string root, bool shipped, Dictionary<string, WfPiece> into)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return;
            }
            foreach (string file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                if (!Extensions.Contains(Path.GetExtension(file).ToLowerInvariant()) || Path.GetFileName(file).StartsWith("LIESMICH", StringComparison.OrdinalIgnoreCase))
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
            int minX = list.Min(s => s.X), minY = list.Min(s => s.Y);
            string dir = Path.Combine(OwnFolder, SafeName(string.IsNullOrWhiteSpace(category) ? "Allgemein" : category));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, SafeName(name) + ".xml");
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine($"<StaticExport Name=\"{Escape(name)}\" Version=\"1\">");
            if (!string.IsNullOrWhiteSpace(note))
            {
                sb.AppendLine($"  <!-- Hinweis: {note.Replace("--", "–")} -->");
            }
            foreach (StaticItem s in list.OrderBy(s => s.X + s.Y).ThenBy(s => s.Z))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <Static ItemID=\"0x{0:X4}\" X=\"{1}\" Y=\"{2}\" Z=\"{3}\" Hue=\"{4}\" />", s.Id, s.X - minX, s.Y - minY, s.Z - ground, s.Hue));
            }
            sb.AppendLine("</StaticExport>");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            return file;
        }

        private static string Escape(string s) => (s ?? string.Empty).Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");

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
