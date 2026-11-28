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
            map.FilePath = path;
            map.Modified = false;
            SetMap(map);
            tabMain.SelectedTab = tabEditor;
            Log($"WorldForge: {map.Width}×{map.Height} übernommen – {path} + Statics-Ebene ({layer.Items.Count:N0} Statics).");
            Activate();
            if (buildMul)
            {
                StartBuild(map, path, adjust: adjustBuild);
                Log("WorldForge: beim Bau wurde die Küste nach den WorldForge-Einstellungen gesetzt (Projekt ▸ Wasser ▸ 'Küste beim MUL-Bau'). " +
                    "Beim späteren Bauen über den Reiter 'Bauen' gelten wieder die Studio-Einstellungen – für WorldForge-Welten dort 'Küsten-Profil' aus.");
            }
        }
    }
}
