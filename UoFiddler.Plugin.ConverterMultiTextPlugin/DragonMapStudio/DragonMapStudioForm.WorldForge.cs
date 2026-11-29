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
using System.IO;
using System.Windows.Forms;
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
                var item = new ToolStripMenuItem(L.T("&WorldForge"));
                item.DropDownItems.Add(L.T("WorldForge öffnen …"), null, (s, e) => OpenWorldForge());
                item.DropDownItems.Add(L.T("WorldForge-Hilfe"), null, (s, e) =>
                    MessageBox.Show(this, L.T("WorldForge baut ganze Welten in Phasen (Grund, Wasser, Orte & Wege, Bewuchs, Höhlen) und übergibt sie als Farbkarte + Statics-Ebene. Hilfe im WorldForge-Fenster mit F1."),
                        "WorldForge", MessageBoxButtons.OK, MessageBoxIcon.Information));
                int at = menuStrip.Items.IndexOf(mnuHelp);
                menuStrip.Items.Insert(at < 0 ? menuStrip.Items.Count : at, item);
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
        private void ApplyWorldForgeHints(BuildOptions o, string sourceName)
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
                    }
                }
                Log($"WorldForge-Karte: Küsten-Einstellungen aus {Path.GetFileName(hint)} (Küsten-Profil {(o.CoastProfile ? "an" : "aus")}).");
            }
            catch (Exception ex)
            {
                Log("WorldForge-Hinweise nicht lesbar: " + ex.Message);
            }
        }

        /// <summary>Saves the world next to the project (map + statics layer) and opens it in the editor.</summary>
        private void TakeWorldForgeResult(IndexedMap map, StaticsLayer layer, string name, bool buildMul, Action<BuildOptions> adjustBuild)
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
            File.WriteAllText(HintPath(path), $"CoastProfile={probe.CoastProfile}\nCoastWaterStatics={probe.CoastWaterStatics}\nSmoothCoast={probe.SmoothCoast}\nCoastWaterStaticIds={probe.CoastWaterStaticIds}\nWaterSurfaceZ={probe.WaterSurfaceZ}\nSkipStaticTransitionGroups={probe.SkipStaticTransitionGroups}\nExtraHeightsAfterTransitions={probe.ExtraHeightsAfterTransitions}\n");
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
