// /***************************************************************************
//  *
//  * Dragon Map Studio – entry point of WorldForge (own window, own folder WorldForge/).
//  * The only connection: menu "WorldForge" and taking over the finished world (colour map + statics layer).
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
using System.IO;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Dialogs;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio
{
    public partial class DragonMapStudioForm
    {
        private WorldForgeForm _worldForge;

        private void InitWorldForge()
        {
            try
            {
                // the coast builder (Core) sets the see-through copies of the water statics when there are any
                CoastBuilder.Translucent = id => (ushort)WfSeeThrough.KnownTwin(id);
                CoastBuilder.Original = id => (ushort)WfSeeThrough.OriginalOfSafe(id);
                // the own sets of the studio in WorldForge (Meine Sets, flora rules 'Streu-Set: …', stamps as templates)
                WfFlora.OwnScatterSets = () => AllScatterSets();
                WfSetsForm.StampFolder = () => ColorStampFolder;
                var item = new ToolStripMenuItem(L.T("&WorldForge"));
                item.DropDownItems.Add(L.T("WorldForge öffnen …"), null, (s, e) => OpenWorldForge());
                item.DropDownItems.Add(L.T("Schnellleiste (CGI) ein / aus"), null, (s, e) => ToggleQuickBar());
                item.DropDownItems.Add(L.T("Fehler-Datei der Karte öffnen"), null, (s, e) => OpenWorldForgeErrorFile());
                item.DropDownItems.Add(L.T("Fehler-Datei der Karte leeren"), null, (s, e) =>
                {
                    string f = ErrorPath();
                    if (f != null && File.Exists(f) && MessageBox.Show(this, f + "\n\n" + L.T("Alle Marker löschen?"), "WorldForge", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    {
                        File.Delete(f);
                        Log("WorldForge: Fehler-Datei geleert.");
                    }
                });
                item.DropDownItems.Add(L.T("WorldForge-Hilfe"), null, (s, e) =>
                    MessageBox.Show(this, L.T("WorldForge baut ganze Welten in Phasen (Grund, Wasser, Orte & Wege, Bewuchs, Höhlen) und übergibt sie als Farbkarte + Statics-Ebene. Hilfe im WorldForge-Fenster mit F1."),
                        "WorldForge", MessageBoxButtons.OK, MessageBoxIcon.Information));
                int at = menuStrip.Items.IndexOf(mnuHelp);
                menuStrip.Items.Insert(at < 0 ? menuStrip.Items.Count : at, item);
                if (WfQuickBar.WasVisible())
                {
                    BeginInvoke(new Action(ToggleQuickBar));
                }
            }
            catch (Exception ex)
            {
                Log("WorldForge: Menü nicht angelegt – " + ex.Message);
            }
        }

        private void OpenWorldForge()
        {
            if (_worldForge == null || _worldForge.IsDisposed)
            {
                _worldForge = new WorldForgeForm(() => _rules, () => _map, TakeWorldForgeResult);
                _worldForge.Show(this);
            }
            else
            {
                if (_worldForge.WindowState == FormWindowState.Minimized)
                {
                    _worldForge.WindowState = FormWindowState.Normal;
                }
                _worldForge.Activate();
            }
        }

        private static string HintPath(string mapFile) => mapFile + ".worldforge.txt";

        /// <summary>A map made by WorldForge: its coast settings for the compiler (file &lt;map&gt;.worldforge.txt).</summary>
        private void ApplyWorldForgeHints(BuildOptions o, string sourceName, bool log)
        {
            try
            {
                string hint = string.IsNullOrEmpty(sourceName) ? null : HintPath(sourceName);
                if (hint == null || !File.Exists(hint))
                {
                    return;
                }
                foreach (string line in File.ReadAllLines(hint))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "CoastProfile": o.CoastProfile = bool.TryParse(value, out bool a) && a; break;
                        case "CoastWaterStatics": o.CoastWaterStatics = bool.TryParse(value, out bool b) && b; break;
                        case "SmoothCoast": o.SmoothCoast = bool.TryParse(value, out bool c) && c; break;
                        case "CoastWaterStaticIds": if (value.Length > 0) { o.CoastWaterStaticIds = value; } break;
                        case "WaterSurfaceZ": if (int.TryParse(value, out int z)) { o.WaterSurfaceZ = z; } break;
                        case "SkipStaticTransitionGroups": o.SkipStaticTransitionGroups = value; break;
                        case "ExtraHeightsAfterTransitions": o.ExtraHeightsAfterTransitions = bool.TryParse(value, out bool h) && h; break;
                        case "SkipMapTransitionGroups": o.SkipMapTransitionGroups = value; break;
                        case "CoastStyleName": o.CoastStyleName = value; break;
                        case "CoastWaterGroups": if (value.Length > 0) { o.CoastWaterGroups = value; } break;
                    }
                }
                if (log)
                {
                    Log($"WorldForge-Karte: Küsten-Einstellungen aus {Path.GetFileName(hint)} (Küsten-Stil '{o.CoastStyleName}', Küsten-Profil {(o.CoastProfile ? "an" : "aus")}).");
                }
            }
            catch (Exception ex)
            {
                Log("WorldForge-Hinweise nicht lesbar: " + ex.Message);
            }
        }

        /// <summary>Saves the world next to the project (map + statics layer) and opens it in the editor.</summary>
        private static string PlanPath(string mapFile) => mapFile + ".worldforge-kueste.txt";

        private WfQuickBar _quickBar;

        /// <summary>Shows / hides the quick bar of the CGI view (a small window that can be placed anywhere).</summary>
        private void ToggleQuickBar()
        {
            if (_quickBar == null || _quickBar.IsDisposed)
            {
                _quickBar = new WfQuickBar(new WfQuickBarHost
                {
                    View = isoView,
                    SelectTool = SelectCgiTool,
                    Log = Log,
                    PickLand = () => OpenCatalog(TileCatalogMode.Land),
                    PickItem = () => OpenCatalog(TileCatalogMode.Items),
                    SetLand = (id, z) =>
                    {
                        txtCgiLandId.Text = id.ToString("x4");
                        numCgiTarget.Value = Math.Clamp(z, (int)numCgiTarget.Minimum, (int)numCgiTarget.Maximum);
                        SelectCgiTool(IsoTool.LandSet);
                    },
                    SetRadius = r =>
                    {
                        if (r < tscCgiBrush.Items.Count)
                        {
                            tscCgiBrush.SelectedIndex = r;
                        }
                        isoView.LandRadius = r;
                    },
                    Save = () => SaveCgi(null)
                });
                _quickBar.Show(this);
                return;
            }
            if (_quickBar.Visible)
            {
                _quickBar.Hide();
            }
            else
            {
                _quickBar.Show(this);
                _quickBar.Activate();
            }
        }

        private string AskWorldForgeName(string title, string value)
        {
            using (var f = new Form { Text = title, Width = 460, Height = 140, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var box = new TextBox { Text = value, Left = 10, Top = 14, Width = 425 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 280, Top = 50, Width = 75 };
                var cancel = new Button { Text = L.T("Abbrechen"), DialogResult = DialogResult.Cancel, Left = 360, Top = 50, Width = 75 };
                f.Controls.AddRange(new Control[] { box, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }

        /// <summary>The marked CGI area (edited by hand) as a WorldForge world: colours of the colour map, heights and statics of the CGI map.</summary>
        private WfWorld CgiAreaToWorld(Rectangle r, out IndexedMap colours)
        {
            colours = null;
            r = Rectangle.Intersect(r, new Rectangle(0, 0, _cgiMap.Width, _cgiMap.Height));
            if (r.Width < 4 || r.Height < 4)
            {
                return null;
            }
            if (_map != null && _cgiFromEditor && _map.Width == _cgiMap.Width && _map.Height == _cgiMap.Height)
            {
                colours = _map.Crop(r);
            }
            else
            {
                // CGI map without a colour map (loaded MUL): colours from the land tiles
                ushort[] tiles = new ushort[r.Width * r.Height];
                sbyte[] zs = new sbyte[r.Width * r.Height];
                for (int y = 0; y < r.Height; y++)
                {
                    for (int x = 0; x < r.Width; x++)
                    {
                        tiles[y * r.Width + x] = _cgiMap.LandId(r.X + x, r.Y + y);
                        zs[y * r.Width + x] = (sbyte)_cgiMap.LandZ(r.X + x, r.Y + y);
                    }
                }
                colours = MapToBitmapConverter.Convert(_rules, tiles, zs, r.Width, r.Height, (ushort)Math.Max(0, _rules.NearestIndex(0, 0)), out _, null, System.Threading.CancellationToken.None);
            }
            var p = new WfProject();
            var w = new WfWorld(r.Width, r.Height, 1);
            WfGround.FromColorMap(p, w, colours, _rules);
            for (int y = 0; y < r.Height; y++)
            {
                for (int x = 0; x < r.Width; x++)
                {
                    w.Alt[y * r.Width + x] = _cgiMap.LandZ(r.X + x, r.Y + y);
                    foreach (StaticItem s in _cgiMap.StaticsAt(r.X + x, r.Y + y))
                    {
                        w.Statics.Add(new LayerStatic { X = x, Y = y, Dz = s.Z, Absolute = true, Id = s.Id, Hue = s.Hue });
                    }
                }
            }
            // keep the exact colours (the template places them as they are)
            w.Original = (ushort[])colours.Pixels.Clone();
            return w;
        }

        /// <summary>CGI area → WorldForge template (*.wftemplate.json): place it in WorldForge worlds (right click ▸ Hier hinzufügen ▸ Vorlage).</summary>
        private void SaveAreaAsWorldForgeTemplate(Rectangle area)
        {
            if (_cgiMap == null)
            {
                return;
            }
            string name = AskWorldForgeName(L.T("WorldForge-Vorlage: Name (z. B. 'Küste Sandbucht', 'Dschungel dicht', 'Hafen')"), "Muster " + area.X + "_" + area.Y);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            WfWorld w = CgiAreaToWorld(area, out IndexedMap colours);
            if (w == null)
            {
                return;
            }
            WfTemplate t = WfTemplate.FromWorld(w, new Rectangle(0, 0, w.Width, w.Height), name);
            // the template keeps the hand-made colours exactly (terrain 'Keep' = colour as it is)
            for (int k = 0; k < t.Terrain.Length; k++)
            {
                if (t.Terrain[k] != (byte)WfTerrain.DeepWater)
                {
                    t.Terrain[k] = (byte)WfTerrain.Keep;
                }
            }
            t.Source = (_map?.FilePath ?? "CGI") + $" {area}";
            string path = t.Save();
            Log($"WorldForge-Vorlage gespeichert: {path} ({t.Width}×{t.Height}, {t.Statics.Count:N0} Statics). In WorldForge: Rechtsklick ▸ Hier hinzufügen ▸ Vorlage.");
        }

        /// <summary>CGI area → WorldForge style (plants per terrain with density / groves, coast profile, water statics).</summary>
        private void LearnWorldForgeStyleFromArea(Rectangle area)
        {
            if (_cgiMap == null)
            {
                return;
            }
            string name = AskWorldForgeName(L.T("WorldForge-Stil: Name (z. B. 'Dschungel wie Galerie')"), "Stil " + area.X + "_" + area.Y);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            WfWorld w = CgiAreaToWorld(area, out _);
            if (w == null)
            {
                return;
            }
            WfStyle style = WfLearn.Learn(w, name);
            style.Source = (_map?.FilePath ?? "CGI") + $" {area}";
            string path = style.Save();
            Log($"WorldForge-Stil gespeichert: {path} – {style.Flora.Count} Pflanzen-Regeln. In WorldForge: Extras ▸ Stil anwenden.");
            foreach (string line in style.Report)
            {
                Log("  " + line);
            }
        }

        /// <summary>Text file with the error markers of the open map (or of the settings folder without a map file).</summary>
        private string ErrorPath()
        {
            string mapFile = _map?.FilePath;
            if (!string.IsNullOrEmpty(mapFile))
            {
                return mapFile + ".worldforge-fehler.txt";
            }
            string dir = Path.Combine(StudioSettings.SettingsFolder, "Protokolle");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "worldforge-fehler.txt");
        }

        private void OpenWorldForgeErrorFile()
        {
            string f = ErrorPath();
            if (f == null || !File.Exists(f))
            {
                MessageBox.Show(this, L.T("Noch keine Marker. In der CGI-Ansicht: Rechtsklick ▸ 'WorldForge: Fehler hier markieren …'."), "WorldForge");
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = f, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("Fehler-Datei: " + ex.Message);
            }
        }

        /// <summary>
        /// Error marker (CGI view, right click): asks for a note and writes everything about the 11×11 tiles around the spot
        /// (built land / z / statics, colour / group / height, height and statics layer, planned coast, build options)
        /// into &lt;map&gt;.worldforge-fehler.txt – a text to send for the analysis.
        /// </summary>
        private void MarkWorldForgeError(int x, int y)
        {
            if (_cgiMap == null)
            {
                return;
            }
            string note = null;
            using (var f = new Form { Text = "WorldForge – Fehler markieren", Width = 520, Height = 170, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var lbl = new Label { Text = $"{L.T("Stelle")} {x}, {y} – {L.T("was ist falsch? (z. B. 'braune Zacke', 'Static fehlt', 'Wasser auf Sand')")}", Left = 10, Top = 10, Width = 490 };
                var box = new TextBox { Left = 10, Top = 34, Width = 485, Multiline = true, Height = 50 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 340, Top = 92, Width = 75 };
                var cancel = new Button { Text = L.T("Abbrechen"), DialogResult = DialogResult.Cancel, Left = 420, Top = 92, Width = 75 };
                f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                note = box.Text;
            }
            try
            {
                string mapFile = _map?.FilePath;
                var plan = string.IsNullOrEmpty(mapFile) ? null : WfInspect.LoadPlan(PlanPath(mapFile));
                string text = WfInspect.Describe(note, x, y, 5, _cgiMap, _cgiFromEditor ? _map : null, _rules, _cgiFromEditor ? _staticsLayer : null, plan, null,
                    CurrentBuildOptions(), (mapFile ?? "CGI") + "  " + BuildMark);
                string file = ErrorPath();
                File.AppendAllText(file, text);
                try
                {
                    Clipboard.SetText(text);
                }
                catch (Exception)
                {
                    // clipboard busy
                }
                Log($"WorldForge: Marker {x},{y} gespeichert → {file} (auch in der Zwischenablage).");
            }
            catch (Exception ex)
            {
                Log("WorldForge-Marker: " + ex.Message);
            }
        }

        private static string ReportPath(string mapFile) => mapFile + ".worldforge-pruefung.txt";

        /// <summary>
        /// After building the CGI map of a WorldForge map: compares the planned coastline (land z, water static) with what the
        /// compiler built and writes a report next to the map (&lt;map&gt;.worldforge-pruefung.txt).
        /// </summary>
        private int _coastCheckRun;

        /// <summary>
        /// After every CGI build with a coast style: checks every shore / water cell against the rules of the style (in the background),
        /// logs the result, writes &lt;map&gt;.kuesten-pruefung.txt and marks the problem cells (magenta).
        /// </summary>
        private void CheckCoastStyle(MapData data, BuildOptions o)
        {
            if (!CoastStyleNameConverter.IsNew(o.CoastStyleName))
            {
                return;
            }
            CoastStyle style = CoastStyle.Load(o.CoastStyleName);
            if (style == null)
            {
                Log($"Küste: Stil '{o.CoastStyleName}' nicht gefunden (DragonData\\Kuesten).");
                return;
            }
            string mapFile = _map?.FilePath;
            int run = ++_coastCheckRun;
            // in the background: the CGI view is there at once, the result comes into the log when it is ready
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var v = CoastBuilder.Verify(data, new Rectangle(0, 0, data.Width, data.Height), style);
                    int total = v.problems.Values.Sum();
                    var lines = new List<string>
                    {
                        $"Küsten-Prüfung {DateTime.Now:yyyy-MM-dd HH:mm} – Stil '{style.Name}' ({style}) – Karte {data.Width}×{data.Height}",
                        $"Uferkacheln {v.shore:N0}, Meer-Kacheln {v.water:N0}, Probleme {total:N0}",
                        string.Empty
                    };
                    foreach (var kv in v.problems.OrderByDescending(k => k.Value))
                    {
                        lines.Add($"{kv.Key}: {kv.Value:N0}");
                        lines.Add("   " + string.Join("  ", v.where[kv.Key].Take(40).Select(pt => $"{pt.X},{pt.Y}")));
                    }
                    foreach (var kv in v.where.Take(3))
                    {
                        Point pt = kv.Value[0];
                        lines.Add(string.Empty);
                        lines.Add(CoastBuilder.Grid(data, pt.X, pt.Y, 4, kv.Key));
                    }
                    if (!string.IsNullOrEmpty(mapFile))
                    {
                        File.WriteAllLines(mapFile + ".kuesten-pruefung.txt", lines);
                    }
                    BeginInvoke(new Action(() =>
                    {
                        if (run != _coastCheckRun || isoView.MapShown != data)
                        {
                            return;   // a newer build is there
                        }
                        if (total > 0)
                        {
                            isoView.SetAutoMarks(v.where.Values.SelectMany(l => l).Select(pt => pt.Y * data.Width + pt.X));
                        }
                        Log(total == 0
                            ? $"Küste (Stil '{style.Name}'): {v.shore:N0} Uferkacheln, {v.water:N0} Meer-Kacheln – alles nach den Regeln."
                            : $"Küste (Stil '{style.Name}'): {total:N0} Probleme ({string.Join(", ", v.problems.OrderByDescending(k => k.Value).Take(4).Select(k => $"{k.Key} ×{k.Value}"))}) – magenta markiert" +
                              (string.IsNullOrEmpty(mapFile) ? "." : $", Bericht {Path.GetFileName(mapFile)}.kuesten-pruefung.txt."));
                    }));
                }
                catch (Exception ex)
                {
                    // e.g. the map was edited while the check ran
                    BeginInvoke(new Action(() => Log("Küsten-Prüfung abgebrochen: " + ex.Message)));
                }
            });
        }

        /// <summary>After the CGI build of a WorldForge map: applies the patterns marked 'use with WorldForge' (quick bar) and marks the changed tiles.</summary>
        private void ApplyWorldForgeAutomation(MapData data)
        {
            try
            {
                string mapFile = _map?.FilePath;
                if (string.IsNullOrEmpty(mapFile) || !File.Exists(HintPath(mapFile)) || !WfAutomation.All().Any(i => i.Active))
                {
                    return;
                }
                HashSet<int> changed = WfAutomation.ApplyActive(data, new Rectangle(0, 0, data.Width, data.Height), 1234, line => Log("WorldForge-" + line));
                isoView.SetAutoMarks(changed);
                if (changed.Count > 0)
                {
                    _cgiUserEdits = true;
                    isoView.Refresh(true);
                    Log($"WorldForge-Automatik: {changed.Count:N0} Tiles angepasst (magenta markiert, Schnellleiste ▸ 'Markierungen weg'). 'Speichern' schreibt sie in die MUL.");
                }
            }
            catch (Exception ex)
            {
                Log("WorldForge-Automatik: " + ex.Message);
            }
        }

        private void CheckWorldForgeCoast(MapData data, BuildOptions o)
        {
            if (CoastStyleNameConverter.IsNew(o.CoastStyleName))
            {
                return;   // the coast builder is checked by CheckCoastStyle
            }
            try
            {
                string mapFile = _map?.FilePath;
                if (string.IsNullOrEmpty(mapFile) || !File.Exists(PlanPath(mapFile)))
                {
                    return;
                }
                var lines = new List<string>
                {
                    $"WorldForge – Küsten-Prüfung {DateTime.Now:yyyy-MM-dd HH:mm}  ({Path.GetFileName(mapFile)}, {data.Width}×{data.Height})",
                    $"Compiler: CoastProfile={o.CoastProfile} CoastWaterStatics={o.CoastWaterStatics} SmoothCoast={o.SmoothCoast} SkipStaticTransitionGroups='{o.SkipStaticTransitionGroups}' ExtraHeightsAfterTransitions={o.ExtraHeightsAfterTransitions} ApplyMapTransitions={o.ApplyMapTransitions} ApplyStaticTransitions={o.ApplyStaticTransitions} ApplyUneven={o.ApplyUneven} MapTransitionZ={o.MapTransitionZ}",
                    $"Höhen-Ebene: {o.ExtraHeights?.Count ?? 0:N0} Einträge, Statics-Ebene: {o.ExtraStatics?.Count ?? 0:N0}",
                    string.Empty
                };
                int total = 0, zOk = 0, staticOk = 0, staticMissing = 0, planNoStatic = 0;
                var zDiff = new Dictionary<int, int>();
                var tileIds = new Dictionary<ushort, int>();
                var samples = new List<string>();
                foreach (string line in File.ReadLines(PlanPath(mapFile)))
                {
                    string[] a = line.Split(' ');
                    if (a.Length < 4 || !int.TryParse(a[0], out int x) || !int.TryParse(a[1], out int y) || !int.TryParse(a[2], out int z) || !int.TryParse(a[3], out int sid))
                    {
                        continue;
                    }
                    if (!data.InBounds(x, y))
                    {
                        continue;
                    }
                    total++;
                    int bz = data.LandZ(x, y);
                    ushort tile = data.LandId(x, y);
                    tileIds.TryGetValue(tile, out int tc);
                    tileIds[tile] = tc + 1;
                    int d = bz - z;
                    zDiff.TryGetValue(d, out int dc);
                    zDiff[d] = dc + 1;
                    if (d == 0)
                    {
                        zOk++;
                    }
                    var statics = data.StaticsAt(x, y).ToList();
                    if (sid == 0)
                    {
                        planNoStatic++;
                    }
                    else if (statics.Any(s => s.Id == sid))
                    {
                        staticOk++;
                    }
                    else
                    {
                        staticMissing++;
                    }
                    if ((d != 0 || (sid != 0 && !statics.Any(s => s.Id == sid))) && samples.Count < 60)
                    {
                        samples.Add($"  {x},{y}: geplant z {z} Static {sid:x4} – gebaut Tile {tile:x4} z {bz}, Statics: " +
                                    string.Join(" ", statics.Select(s => $"{s.Id:x4}@{s.Z}")));
                    }
                }
                // sea floor of the compiler's coast profile (0064) and Dragon water statics on the water
                long floor = 0, waterStatics = 0;
                for (int y = 0; y < data.Height; y++)
                {
                    for (int x = 0; x < data.Width; x++)
                    {
                        if (data.LandId(x, y) == 0x0064)
                        {
                            floor++;
                        }
                    }
                }
                foreach (StaticItem s in data.AllStatics())
                {
                    if (s.Id >= 0x1797 && s.Id <= 0x17B2)
                    {
                        waterStatics++;
                    }
                }
                lines.Add($"Küsten-Tiles geplant: {total:N0}");
                lines.Add($"  Höhe wie geplant: {zOk:N0} ({(total > 0 ? 100.0 * zOk / total : 0):0.0} %)");
                lines.Add("  Abweichung gebaut − geplant: " + string.Join("  ", zDiff.OrderByDescending(kv => kv.Value).Take(12).Select(kv => $"{kv.Key:+0;-0;0}:{kv.Value}")));
                lines.Add($"  Wasser-Static da: {staticOk:N0}, fehlt: {staticMissing:N0}, ohne Static geplant: {planNoStatic:N0}");
                lines.Add("  Gebaute Tile-IDs der Küsten-Reihe: " + string.Join("  ", tileIds.OrderByDescending(kv => kv.Value).Take(14).Select(kv => $"{kv.Key:x4}:{kv.Value}")));
                lines.Add($"Meeresgrund 0064 in der Karte: {floor:N0} Tiles{(floor > 0 && !o.CoastProfile ? " (nicht vom Küsten-Profil – aus Regeln / Übergängen)" : floor > 0 ? " (Küsten-Profil des Compilers war AN)" : string.Empty)}");
                lines.Add($"Wasser-Statics 1797–17b2 in der Karte: {waterStatics:N0}");
                lines.Add(string.Empty);
                lines.Add("Beispiele mit Abweichung:");
                lines.AddRange(samples);
                File.WriteAllLines(ReportPath(mapFile), lines);
                Log($"WorldForge-Küsten-Prüfung: {total:N0} Küsten-Tiles, Höhe ok {zOk:N0}, Static fehlt {staticMissing:N0}, Meeresgrund 0064: {floor:N0} – Bericht: {ReportPath(mapFile)}");
            }
            catch (Exception ex)
            {
                Log("WorldForge-Küsten-Prüfung: " + ex.Message);
            }
        }

        private void TakeWorldForgeResult(IndexedMap map, StaticsLayer layer, string name, bool buildMul, Action<BuildOptions> adjustBuild, List<int[]> coastPlan)
        {
            if (!ConfirmDiscardMap())
            {
                return;
            }
            string folder = string.IsNullOrWhiteSpace(_settings.ProjectFolder) ? WfProject.Folder : _settings.ProjectFolder;
            Directory.CreateDirectory(folder);
            string baseName = MakeSafeFileName("WorldForge_" + name);
            string path = Path.Combine(folder, baseName + MapExtension(map));
            for (int k = 2; File.Exists(path); k++)
            {
                path = Path.Combine(folder, $"{baseName}_{k}{MapExtension(map)}");
            }
            IndexedBitmapIO.Save(path, map, _rules.GetColors());
            layer.Save(StaticsLayer.PathFor(path));
            // build hints next to the map: every later build of this map (also via the 'Bauen' tab) uses the WorldForge coast
            var probe = new BuildOptions();
            adjustBuild?.Invoke(probe);
            if (coastPlan != null && coastPlan.Count > 0)
            {
                File.WriteAllLines(PlanPath(path), coastPlan.Select(a => string.Join(" ", a)));
            }
            else if (File.Exists(PlanPath(path)))
            {
                // coast builder: no plan of the old CentrED coast – an old plan file would check the wrong coast
                File.Delete(PlanPath(path));
            }
            File.WriteAllText(HintPath(path), $"CoastProfile={probe.CoastProfile}\nCoastWaterStatics={probe.CoastWaterStatics}\nSmoothCoast={probe.SmoothCoast}\nCoastWaterStaticIds={probe.CoastWaterStaticIds}\nWaterSurfaceZ={probe.WaterSurfaceZ}\nSkipStaticTransitionGroups={probe.SkipStaticTransitionGroups}\nExtraHeightsAfterTransitions={probe.ExtraHeightsAfterTransitions}\nSkipMapTransitionGroups={probe.SkipMapTransitionGroups}\n" +
                $"CoastStyleName={probe.CoastStyleName}\nCoastWaterGroups={probe.CoastWaterGroups}\n");
            // the coast regions of the WorldForge project (mixed coast styles) go along with the map
            if (probe.CoastRegions != null && probe.CoastRegions.Regions.Count > 0)
            {
                probe.CoastRegions.Save(CoastRegionPath(path));
            }
            map.FilePath = path;
            map.Modified = false;
            SetMap(map);
            tabMain.SelectedTab = tabEditor;
            Log($"WorldForge: {map.Width}×{map.Height} übernommen – {path} + Statics-Ebene ({layer.Items.Count:N0} Statics).");
            Activate();
            if (buildMul)
            {
                StartBuild(map, path);
            }
        }
    }
}
