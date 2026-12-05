/***************************************************************************
 *
 * Reads multi files for the import (no UI): TXT, UOA text / binary, WSC, CSV, UOX3, XML.
 * Tolerant (blank lines, comments, tabs, missing flag column), ids with or without 0x (hex / decimal / auto).
 *
 * "THE BEER-WARE LICENSE"
 * As long as you retain this notice you can do whatever you want with
 * this stuff. If we meet some day, and you think this stuff is worth it,
 * you can buy me a beer in return.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Ultima;

namespace UoFiddler.Controls.Classes
{
    public static class MultiImportReader
    {
        public enum Format
        {
            Auto,
            Txt,
            UoaText,
            UoaBinary,
            Wsc,
            Csv,
            Uox3,
            Xml
        }

        public enum IdMode
        {
            Auto,
            Hex,
            Decimal
        }

        public sealed class ParseResult
        {
            public Format Format;
            public readonly List<MultiComponentList.MultiTileEntry> Tiles = new List<MultiComponentList.MultiTileEntry>();
            public readonly List<string> Warnings = new List<string>();
            public int Skipped;
            public bool DecimalIds;
            public string Text = string.Empty;
            public int Lines;
        }

        public static Format Detect(string file, byte[] head)
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            bool binary = head.Take(256).Any(b => b == 0);
            string text = binary ? string.Empty : Encoding.Latin1.GetString(head);
            string first = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? string.Empty;

            if (ext == ".uoa")
            {
                return binary ? Format.UoaBinary : Format.UoaText;
            }

            if (binary)
            {
                return Format.UoaBinary;
            }

            if (text.Contains("SECTION WORLDITEM"))
            {
                return Format.Wsc;
            }

            if (text.Contains("[HOUSE ITEM"))
            {
                return Format.Uox3;
            }

            if (first.StartsWith("<") || ext == ".xml")
            {
                return Format.Xml;
            }

            if (first.StartsWith("TileID,", StringComparison.OrdinalIgnoreCase) || ext == ".csv")
            {
                return Format.Csv;
            }

            if (first.EndsWith("version", StringComparison.OrdinalIgnoreCase))
            {
                return Format.UoaText;
            }

            return Format.Txt;
        }

        public static ParseResult Parse(string file, Format format, IdMode idMode, bool ascii)
        {
            var r = new ParseResult();
            byte[] head;
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                head = new byte[Math.Min(fs.Length, 16384)];
                _ = fs.Read(head, 0, head.Length);
            }

            r.Format = format == Format.Auto ? Detect(file, head) : format;

            if (r.Format == Format.UoaBinary)
            {
                r.Text = ascii ? Encoding.Latin1.GetString(head.Select(b => b == 10 || (b >= 32 && b <= 126) ? b : (byte)'.').ToArray()) : HexDump(head);
                MultiComponentList m = Multis.LoadFromFile(file, Multis.ImportType.UOAB);
                if (m != MultiComponentList.Empty && m.SortedTiles != null)
                {
                    r.Tiles.AddRange(m.SortedTiles);
                }
                else
                {
                    r.Warnings.Add(UiLanguage.T("UOA-Binärdatei nicht lesbar (Version 1 erwartet).", "UOA binary file not readable (version 1 expected)."));
                }

                return r;
            }

            string[] lines = File.ReadAllLines(file, Encoding.Latin1);
            r.Lines = lines.Length;
            const int showLines = 400;
            r.Text = string.Join("\r\n", lines.Take(showLines)) + (lines.Length > showLines ? $"\r\n… ({lines.Length} Zeilen)" : string.Empty);

            switch (r.Format)
            {
                case Format.Txt:
                    ParseTxt(lines, idMode, r);
                    break;
                case Format.UoaText:
                    ParseUoaText(lines, r);
                    break;
                case Format.Wsc:
                    ParseBlocks(lines, r, "SECTION WORLDITEM", "ID", "X", "Y", "Z", ' ', '\t');
                    break;
                case Format.Uox3:
                    ParseBlocks(lines, r, "[HOUSE ITEM", "ITEM", "X", "Y", "Z", '=');
                    break;
                case Format.Csv:
                    ParseCsv(lines, r);
                    break;
                case Format.Xml:
                    ParseXml(file, r);
                    break;
            }

            return r;
        }

        private static string HexDump(byte[] data)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < data.Length; i += 16)
            {
                sb.Append($"{i:x8}  ");
                for (int k = 0; k < 16 && i + k < data.Length; ++k)
                {
                    sb.Append($"{data[i + k]:x2} ");
                    if (k == 7)
                    {
                        sb.Append(' ');
                    }
                }

                sb.Append("\r\n");
            }

            return sb.ToString();
        }

        private static bool IsComment(string line) => line.Length == 0 || line.StartsWith("#") || line.StartsWith("//") || line.StartsWith(";");

        private static bool TryId(string s, bool decimalDefault, out ushort id)
        {
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return ushort.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id);
            }

            return decimalDefault
                ? ushort.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out id)
                : ushort.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id);
        }

        private static bool TryNumber(string s, out int v)
        {
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v);
            }

            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        }

        private static void Add(ParseResult r, ushort id, int x, int y, int z, int flags)
        {
            if (x < short.MinValue || x > short.MaxValue || y < short.MinValue || y > short.MaxValue || z < short.MinValue || z > short.MaxValue)
            {
                r.Skipped++;
                return;
            }

            r.Tiles.Add(new MultiComponentList.MultiTileEntry { ItemId = id, OffsetX = (short)x, OffsetY = (short)y, OffsetZ = (short)z, Flags = flags, Unk1 = 0 });
        }

        private static readonly char[] _separators = { ' ', '\t', ',', ';' };

        private static void ParseTxt(string[] lines, IdMode mode, ParseResult r)
        {
            var rows = new List<string[]>();
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (IsComment(line))
                {
                    continue;
                }

                string[] p = line.Split(_separators, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4)
                {
                    r.Skipped++;
                    continue;
                }

                rows.Add(p);
            }

            bool dec = mode == IdMode.Decimal;
            if (mode == IdMode.Auto)
            {
                // UoFiddler always writes 0x – plain digits everywhere means another tool with decimal ids
                bool anyPrefix = rows.Any(p => p[0].StartsWith("0x", StringComparison.OrdinalIgnoreCase));
                bool anyLetter = rows.Any(p => !p[0].StartsWith("0x", StringComparison.OrdinalIgnoreCase) && p[0].Any(char.IsLetter));
                dec = !anyPrefix && !anyLetter;
            }

            r.DecimalIds = dec;
            foreach (string[] p in rows)
            {
                if (!TryId(p[0], dec, out ushort id) || !TryNumber(p[1], out int x) || !TryNumber(p[2], out int y) || !TryNumber(p[3], out int z))
                {
                    r.Skipped++;
                    continue;
                }

                int flags = 1;
                if (p.Length > 4 && !TryNumber(p[4], out flags))
                {
                    flags = 1;
                }

                Add(r, id, x, y, z, flags);
            }
        }

        private static void ParseUoaText(string[] lines, ParseResult r)
        {
            // 4 header lines ("6 version", "1 template id", "-1 item version", "N num components"), then id x y z flag (decimal)
            int start = 0;
            for (int i = 0; i < Math.Min(lines.Length, 6); ++i)
            {
                if (lines[i].Contains("num components", StringComparison.OrdinalIgnoreCase))
                {
                    start = i + 1;
                    break;
                }

                if (lines[i].Contains("version", StringComparison.OrdinalIgnoreCase) || lines[i].Contains("template", StringComparison.OrdinalIgnoreCase))
                {
                    start = i + 1;
                }
            }

            for (int i = start; i < lines.Length; ++i)
            {
                string line = lines[i].Trim();
                if (IsComment(line))
                {
                    continue;
                }

                string[] p = line.Split(_separators, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4 || !TryId(p[0], true, out ushort id) || !TryNumber(p[1], out int x) || !TryNumber(p[2], out int y) || !TryNumber(p[3], out int z))
                {
                    r.Skipped++;
                    continue;
                }

                int flags = 1;
                if (p.Length > 4 && !TryNumber(p[4], out flags))
                {
                    flags = 1;
                }

                Add(r, id, x, y, z, flags);
            }
        }

        /// <summary>
        /// WSC (SECTION WORLDITEM / ID / X / Y / Z) and UOX3 ([HOUSE ITEM] / ITEM= / X= …)
        /// </summary>
        private static void ParseBlocks(string[] lines, ParseResult r, string section, string idKey, string xKey, string yKey, string zKey, params char[] sep)
        {
            int? id = null;
            int x = 0, y = 0, z = 0;

            void Flush()
            {
                if (id is int v && v is >= 0 and <= 0xFFFF)
                {
                    Add(r, (ushort)v, x, y, z, 1);
                }
                else if (id != null)
                {
                    r.Skipped++;
                }

                id = null;
                x = y = z = 0;
            }

            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.StartsWith(section, StringComparison.OrdinalIgnoreCase))
                {
                    Flush();
                    continue;
                }

                int cut = line.IndexOfAny(sep);
                if (cut <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, cut).Trim();
                string value = line.Substring(cut + 1).Trim();
                if (!TryNumber(value, out int n))
                {
                    continue;
                }

                if (key.Equals(idKey, StringComparison.OrdinalIgnoreCase))
                {
                    id = n;
                }
                else if (key.Equals(xKey, StringComparison.OrdinalIgnoreCase))
                {
                    x = n;
                }
                else if (key.Equals(yKey, StringComparison.OrdinalIgnoreCase))
                {
                    y = n;
                }
                else if (key.Equals(zKey, StringComparison.OrdinalIgnoreCase))
                {
                    z = n;
                }
            }

            Flush();
        }

        private static void ParseCsv(string[] lines, ParseResult r)
        {
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (IsComment(line) || line.StartsWith("TileID", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] p = line.Split(',');
                if (p.Length < 4 || !TryId(p[0], false, out ushort id) || !TryNumber(p[1], out int x) || !TryNumber(p[2], out int y) || !TryNumber(p[3], out int z))
                {
                    r.Skipped++;
                    continue;
                }

                int flags = 1;
                if (p.Length > 4 && p[4].Trim().Length > 0)
                {
                    string f = p[4].Trim();
                    if (f.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? !int.TryParse(f.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out flags) : !int.TryParse(f, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out flags))
                    {
                        flags = 1;
                    }
                }

                Add(r, id, x, y, z, flags);
            }
        }

        private static void ParseXml(string file, ParseResult r)
        {
            var doc = new XmlDocument();
            doc.Load(file);
            XmlNodeList items = doc.SelectNodes("//Item");
            if (items == null)
            {
                return;
            }

            foreach (XmlElement el in items.OfType<XmlElement>())
            {
                string idText = el.GetAttribute("ID");
                if (idText.Length == 0)
                {
                    idText = el.GetAttribute("Id");
                }

                if (!TryId(idText, !idText.StartsWith("0x", StringComparison.OrdinalIgnoreCase), out ushort id) ||
                    !TryNumber(el.GetAttribute("X"), out int x) || !TryNumber(el.GetAttribute("Y"), out int y) || !TryNumber(el.GetAttribute("Z"), out int z))
                {
                    r.Skipped++;
                    continue;
                }

                int flags = 1;
                string f = el.GetAttribute("Flags");
                if (f.Length > 0 && !TryNumber(f, out flags))
                {
                    flags = 1;
                }

                Add(r, id, x, y, z, flags);
            }
        }
    }
}
