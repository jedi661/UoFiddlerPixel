// /***************************************************************************
//  *
//  * WorldForge – multis on the world: castles from the castle kit, multis of multi.mul, learned templates of the MultiEditor.
//  *   Sources (WfFeature.MultiSource):
//  *     · "0x54"                      – multi.mul id,
//  *     · a file "…\Burg.txt"          – text multi (0xID x y z flag; the castle kit writes this; also UOA / decimal ids),
//  *     · "Vorlage: <name>"            – a learned template of the MultiEditor ("Nach Vorlage bauen", plugins\MultiEditorTemplates.json).
//  *   PlaceAll: the ground under the multi (and a margin) is levelled to its middle height, water there becomes land,
//  *   the cells are marked as building (flora keeps away), the parts become statics above that ground.
//  *   Also the house sources of the towns (multi.mul, templates, folder WorldForge\Multis).
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public static class WfMultis
    {
        public const string TemplatePrefix = "Vorlage: ";

        /// <summary>Folder for text multis (castle kit "Als TXT speichern" can save here)</summary>
        public static string Folder => Path.Combine(WfProject.Folder, "Multis");

        /// <summary>Templates learned in the MultiEditor ("Nach Vorlage bauen")</summary>
        public static string TemplatesFile => Path.Combine(UoFiddler.Controls.Classes.Options.AppDataPath ?? AppContext.BaseDirectory, "plugins", "MultiEditorTemplates.json");

        private sealed class TemplateFile
        {
            public List<TemplateEntry> Templates { get; set; } = new List<TemplateEntry>();
        }

        private sealed class TemplateEntry
        {
            public string Name { get; set; } = string.Empty;
            public List<TemplateTile> Tiles { get; set; } = new List<TemplateTile>();
        }

        private sealed class TemplateTile
        {
            public int Id { get; set; }
            public int X { get; set; }
            public int Y { get; set; }
            public int Z { get; set; }
            public int Flag { get; set; } = 1;
            public bool Deco { get; set; }
        }

        private static readonly Dictionary<string, (DateTime stamp, List<MultiPart> parts)> _cache = new Dictionary<string, (DateTime, List<MultiPart>)>();

        /// <summary>Names of the learned templates (empty if the MultiEditor has none)</summary>
        public static List<string> TemplateNames()
        {
            try
            {
                if (!File.Exists(TemplatesFile))
                {
                    return new List<string>();
                }

                TemplateFile f = JsonSerializer.Deserialize<TemplateFile>(File.ReadAllText(TemplatesFile));
                return f?.Templates?.Select(t => t.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList() ?? new List<string>();
            }
            catch (Exception)
            {
                return new List<string>();
            }
        }

        /// <summary>Text multis in the WorldForge folder "Multis"</summary>
        public static List<string> FolderFiles()
        {
            try
            {
                return Directory.Exists(Folder)
                    ? Directory.GetFiles(Folder, "*.*").Where(f => new[] { ".txt", ".uoa", ".csv" }.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f).ToList()
                    : new List<string>();
            }
            catch (Exception)
            {
                return new List<string>();
            }
        }

        /// <summary>The parts of a multi (only visible ones, the centre marker 0x1 left out), shifted so the smallest x / y is 0</summary>
        public static List<MultiPart> Load(string source, out string error)
        {
            error = null;
            source = (source ?? string.Empty).Trim();
            if (source.Length == 0)
            {
                error = "keine Quelle";
                return new List<MultiPart>();
            }

            List<MultiPart> parts;
            try
            {
                if (source.StartsWith(TemplatePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    parts = FromTemplate(source.Substring(TemplatePrefix.Length).Trim());
                }
                else if (TryId(source, out int id) && !File.Exists(source))
                {
                    parts = UoArtCache.Multi(id).Where(q => q.Visible).ToList();
                }
                else
                {
                    string file = File.Exists(source) ? source : Path.Combine(Folder, source);
                    DateTime stamp = File.GetLastWriteTimeUtc(file);
                    if (_cache.TryGetValue(file, out var c) && c.stamp == stamp)
                    {
                        parts = c.parts;
                    }
                    else
                    {
                        parts = file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? FromXml(file) : FromText(file);
                        _cache[file] = (stamp, parts);
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return new List<MultiPart>();
            }

            parts = parts.Where(q => q.Id > 1).ToList();
            if (parts.Count == 0)
            {
                error ??= "keine Teile";
                return parts;
            }

            int minX = parts.Min(q => q.Dx), minY = parts.Min(q => q.Dy);
            return parts.Select(q => new MultiPart { Id = q.Id, Dx = q.Dx - minX, Dy = q.Dy - minY, Dz = q.Dz, Hue = q.Hue, Visible = true }).ToList();
        }

        private static bool TryId(string s, out int id)
        {
            s = s.Replace("multi.mul", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id)
                : int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
        }

        private static List<MultiPart> FromTemplate(string name)
        {
            if (!File.Exists(TemplatesFile))
            {
                return new List<MultiPart>();
            }

            TemplateFile f = JsonSerializer.Deserialize<TemplateFile>(File.ReadAllText(TemplatesFile));
            TemplateEntry t = f?.Templates?.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            return t == null
                ? new List<MultiPart>()
                : t.Tiles.Where(x => x.Flag != 0 && !x.Deco).Select(x => new MultiPart { Id = (ushort)x.Id, Dx = x.X, Dy = x.Y, Dz = x.Z, Visible = true }).ToList();
        }

        /// <summary>Text multi: "0xID x y z [flag]" (hex with 0x), UOA text (4 header lines, decimal) or CSV (Punt's multi tool)</summary>
        private static List<MultiPart> FromText(string file)
        {
            var parts = new List<MultiPart>();
            var hidden = new List<MultiPart>();
            string[] lines = File.ReadAllLines(file);
            bool uoa = lines.Length > 0 && lines[0].Trim().EndsWith("version", StringComparison.OrdinalIgnoreCase);
            bool anyHex = lines.Any(l => l.TrimStart().StartsWith("0x", StringComparison.OrdinalIgnoreCase));
            foreach (string raw in lines.Skip(uoa ? 4 : 0))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//") || line.StartsWith("TileID", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] p = line.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4)
                {
                    continue;
                }

                bool hex = p[0].StartsWith("0x", StringComparison.OrdinalIgnoreCase);
                string idText = hex ? p[0].Substring(2) : p[0];
                bool ok = (hex || (!uoa && anyHex))
                    ? int.TryParse(idText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int id)
                    : int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
                if (!ok || !int.TryParse(p[1], out int x) || !int.TryParse(p[2], out int y) || !int.TryParse(p[3], out int z))
                {
                    continue;
                }

                int flag = 1;
                if (p.Length > 4 && !p[4].StartsWith("0x") && int.TryParse(p[4], out int f))
                {
                    flag = f;
                }

                (flag != 0 ? parts : hidden).Add(new MultiPart { Id = (ushort)id, Dx = x, Dy = y, Dz = z, Visible = true });
            }

            // some exports write flag 0 for every part (newer multi formats): then all parts count
            return parts.Any(q => q.Id > 1) ? parts : hidden;
        }

        /// <summary>Static export (XML): &lt;Static ItemID="0x2547" X="-2" Y="-2" Z="0" Hue="0" /&gt; (also the attributes Id / Graphic).</summary>
        private static List<MultiPart> FromXml(string file)
        {
            var parts = new List<MultiPart>();
            System.Xml.Linq.XDocument doc = System.Xml.Linq.XDocument.Load(file);
            foreach (System.Xml.Linq.XElement e in doc.Descendants().Where(e => e.Attribute("X") != null && e.Attribute("Y") != null))
            {
                string idText = (string)e.Attribute("ItemID") ?? (string)e.Attribute("Id") ?? (string)e.Attribute("ID") ?? (string)e.Attribute("Graphic");
                if (!TryNumber(idText, out int id) || !TryNumber((string)e.Attribute("X"), out int x) || !TryNumber((string)e.Attribute("Y"), out int y))
                {
                    continue;
                }
                TryNumber((string)e.Attribute("Z"), out int z);
                TryNumber((string)e.Attribute("Hue"), out int hue);
                parts.Add(new MultiPart { Id = (ushort)id, Dx = x, Dy = y, Dz = z, Hue = (ushort)hue, Visible = true });
            }
            return parts;
        }

        private static bool TryNumber(string s, out int value)
        {
            value = 0;
            s = (s ?? string.Empty).Trim();
            return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)
                : int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>Houses for the towns from the chosen source (sizes 3–26 like the multi.mul houses)</summary>
        public static List<WfHouse> Houses(WfHouseSource source)
        {
            var list = new List<WfHouse>();
            void Add(List<MultiPart> parts, int id)
            {
                if (parts.Count < 6)
                {
                    return;
                }

                int w = parts.Max(q => q.Dx) + 1, h = parts.Max(q => q.Dy) + 1;
                if (w >= 3 && h >= 3 && w <= 26 && h <= 26)
                {
                    list.Add(new WfHouse { Id = id, Parts = parts, MinX = 0, MinY = 0, W = w, H = h });
                }
            }

            if (source == WfHouseSource.Vorlagen || source == WfHouseSource.Alle)
            {
                foreach (string name in TemplateNames())
                {
                    Add(Load(TemplatePrefix + name, out _), -1);
                }
            }

            if (source == WfHouseSource.Ordner || source == WfHouseSource.Alle)
            {
                foreach (string file in FolderFiles())
                {
                    Add(Load(file, out _), -1);
                }
            }

            return list;
        }

        /// <summary>Puts every multi feature on the world: level the ground, land under it, building flag, statics (full size only)</summary>
        public static void PlaceAll(WfProject p, WfWorld w, CancellationToken cancel)
        {
            int W = w.Width, H = w.Height;
            bool full = w.Scale >= 0.999;
            foreach (WfFeature f in p.Features.Where(f => f.Enabled && f.Kind == WfFeatureKind.Multi))
            {
                cancel.ThrowIfCancellationRequested();
                List<MultiPart> parts = Load(f.MultiSource, out string error);
                if (parts.Count == 0)
                {
                    w.AddLog($"Multi '{f.Name}': {error ?? "keine Teile"} ({f.MultiSource})");
                    continue;
                }

                int mw = parts.Max(q => q.Dx) + 1, mh = parts.Max(q => q.Dy) + 1;
                int left = f.X - mw / 2, top = f.Y - mh / 2, margin = Math.Max(0, f.MultiMargin);

                // footprint in world cells (previews are scaled)
                int x0 = (int)Math.Floor((left - margin) * w.Scale), y0 = (int)Math.Floor((top - margin) * w.Scale);
                int x1 = (int)Math.Ceiling((left + mw + margin) * w.Scale), y1 = (int)Math.Ceiling((top + mh + margin) * w.Scale);
                int ix0 = (int)Math.Floor(left * w.Scale), iy0 = (int)Math.Floor(top * w.Scale);
                int ix1 = (int)Math.Ceiling((left + mw) * w.Scale), iy1 = (int)Math.Ceiling((top + mh) * w.Scale);
                x0 = Math.Clamp(x0, 0, W - 1);
                y0 = Math.Clamp(y0, 0, H - 1);
                x1 = Math.Clamp(x1, 0, W - 1);
                y1 = Math.Clamp(y1, 0, H - 1);

                // ground height: middle of the land under the multi (or the given height)
                var land = new List<float>();
                for (int y = Math.Max(0, iy0); y <= Math.Min(H - 1, iy1); y++)
                {
                    for (int x = Math.Max(0, ix0); x <= Math.Min(W - 1, ix1); x++)
                    {
                        int i = y * W + x;
                        if (w.IsLand(i))
                        {
                            land.Add(w.Alt[i]);
                        }
                    }
                }

                float ground = f.MultiHeight != 0 ? f.MultiHeight : land.Count > 0 ? land.OrderBy(v => v).ElementAt(land.Count / 2) : 2;
                ground = Math.Max(ground, 1);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        int i = y * W + x;
                        bool inner = x >= ix0 && x <= ix1 && y >= iy0 && y <= iy1;
                        if (!f.MultiLevel && !inner)
                        {
                            continue;
                        }

                        if (!w.IsLand(i))
                        {
                            w.Terrain[i] = WfTerrain.Dirt;
                        }

                        if (f.MultiLevel || !w.IsLand(i))
                        {
                            // margin: blend into the surrounding ground
                            float t = inner ? 1f : 0.5f;
                            w.Alt[i] = inner ? ground : (w.Alt[i] * (1 - t)) + (ground * t);
                        }

                        w.Flags[i] |= WfFlag.Building;
                    }
                }

                if (full)
                {
                    foreach (MultiPart q in parts)
                    {
                        int x = left + q.Dx, y = top + q.Dy;
                        if (x >= 0 && y >= 0 && x < W && y < H)
                        {
                            w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = q.Dz, Id = q.Id });
                        }
                    }
                }

                w.AddLog($"Multi '{f.Name}': {parts.Count} Teile, {mw}×{mh}, Boden auf Höhe {ground:0}");
            }
        }
    }
}
