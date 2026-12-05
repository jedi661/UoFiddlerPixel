// /***************************************************************************
//  *
//  * Dragon Map Studio – coast regions (mixed coast styles) in the Karten-Editor: mark an area (tool 'Auswahl'), right click ▸
//  * Küste ▸ style. The regions are coloured frames on the colour map, stored next to it (<map>.kuesten-bereiche.txt) and used
//  * by every build of this map (MUL, CGI view, live preview, cut-outs). The test island (the one of the coast style preview)
//  * can be drawn into the colour map: right click ▸ Küste ▸ Test-Insel, or the button 'Küste / Test-Insel'.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio
{
    public partial class DragonMapStudioForm
    {
        private CoastRegionSet _editorCoast;
        private IndexedMap _editorCoastMap;
        private string _editorCoastFile;

        private static string CoastRegionPath(string mapFile) => mapFile + ".kuesten-bereiche.txt";

        /// <summary>Once: the button 'Küste / Test-Insel' in the editor bar and the drawing of the frames.</summary>
        private void InitEditorCoastRegions()
        {
            var b = new ToolStripButton(L.T("Küste / Test-Insel"))
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                Image = WfQuickIcons.Get("coastregions"),
                ToolTipText = L.T("Küsten-Stile ansehen (Test-Insel + Erklärung) und die Test-Insel mit einem Küsten-Bereich in die Farbkarte zeichnen. Stile mischen: mit 'Auswahl' markieren ▸ Rechtsklick ▸ Küste.")
            };
            b.Click += (s, e) => ShowEditorCoastStyles();
            toolStripEditor.Items.Add(b);
            mapCanvas.OverlayPaint += DrawEditorCoastRegions;
        }

        /// <summary>The coast regions of the open colour map (loaded once per map; a map saved under a new name takes them along).</summary>
        private CoastRegionSet EditorCoastRegions()
        {
            if (_map == null)
            {
                return null;
            }
            if (!ReferenceEquals(_map, _editorCoastMap))
            {
                _editorCoastMap = _map;
                _editorCoastFile = _map.FilePath;
                _editorCoast = (string.IsNullOrEmpty(_map.FilePath) ? null : CoastRegionSet.Load(CoastRegionPath(_map.FilePath))) ?? new CoastRegionSet();
            }
            else if (_editorCoastFile != _map.FilePath)
            {
                // saved under a new name: the regions go along
                _editorCoastFile = _map.FilePath;
                SaveEditorCoastRegions();
            }
            _editorCoast.DefaultStyle = CurrentCoastStyleName();
            return _editorCoast;
        }

        /// <summary>The coast style of the builds of this map (settings, WorldForge hints).</summary>
        private string CurrentCoastStyleName()
        {
            BuildOptions o = _settings.Build.Clone();
            ApplyWorldForgeHints(o, _map?.FilePath, false);
            return o.CoastStyleName;
        }

        private void SaveEditorCoastRegions()
        {
            if (_editorCoast == null || string.IsNullOrEmpty(_editorCoastFile))
            {
                return;
            }
            try
            {
                string file = CoastRegionPath(_editorCoastFile);
                if (_editorCoast.Regions.Count > 0 || File.Exists(file))
                {
                    _editorCoast.Save(file);
                }
            }
            catch (Exception ex)
            {
                Log("Küsten-Bereiche nicht gespeichert: " + ex.Message);
            }
        }

        /// <summary>The coast regions for a build of the open map (null = none); 'origin' = map position of a cut-out.</summary>
        private void ApplyEditorCoastRegions(BuildOptions o, Point origin)
        {
            CoastRegionSet set = EditorCoastRegions();
            o.CoastRegions = set != null && set.Regions.Count > 0 ? set : null;
            o.CoastRegionOrigin = origin;
        }

        private void DrawEditorCoastRegions(Graphics g)
        {
            CoastRegionSet set = _map == null ? null : EditorCoastRegions();
            if (set == null || set.Regions.Count == 0)
            {
                return;
            }
            using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            using var back = new SolidBrush(Color.FromArgb(190, 0, 0, 0));
            for (int i = 0; i < set.Regions.Count; i++)
            {
                CoastRegion r = set.Regions[i];
                Color c = CoastRegionSet.ColorOf(r.Style);
                PointF a = mapCanvas.MapToClient(r.Area.Left, r.Area.Top), b = mapCanvas.MapToClient(r.Area.Right, r.Area.Bottom);
                using (var fill = new SolidBrush(Color.FromArgb(30, c)))
                using (var pen = new Pen(c, 2f) { DashStyle = DashStyle.Dash })
                {
                    g.FillRectangle(fill, a.X, a.Y, b.X - a.X, b.Y - a.Y);
                    g.DrawRectangle(pen, a.X, a.Y, b.X - a.X, b.Y - a.Y);
                }
                string label = $"{i + 1}: {r.Style}";
                SizeF size = g.MeasureString(label, font);
                g.FillRectangle(back, a.X + 2, a.Y + 2, size.Width, size.Height);
                using var text = new SolidBrush(c);
                g.DrawString(label, font, text, a.X + 2, a.Y + 2);
            }
        }

        /// <summary>The menu 'Küste' of the Karten-Editor context menu.</summary>
        private ToolStripMenuItem EditorCoastMenu(Point at)
        {
            Rectangle sel = mapCanvas.Selection;
            return WfCoastMenu.Build(sel.IsEmpty ? (Rectangle?)null : sel, at, EditorCoastRegions(),
                (r, style) =>
                {
                    EditorCoastRegions()?.Regions.Add(new CoastRegion { Area = r, Style = style });
                    SaveEditorCoastRegions();
                    mapCanvas.Invalidate();
                    SetStatus($"Küsten-Bereich {r.Width}×{r.Height} bei ({r.X}, {r.Y}): Stil '{style}' – wirkt bei jedem Bau dieser Karte (MUL, CGI, Vorschau).");
                },
                r =>
                {
                    EditorCoastRegions()?.Regions.Remove(r);
                    SaveEditorCoastRegions();
                    mapCanvas.Invalidate();
                    SetStatus($"Küsten-Bereich '{r.Style}' entfernt.");
                },
                DrawEditorTestIsland, ShowEditorCoastStyles);
        }

        private void ShowEditorCoastStyles()
        {
            Point at = Point.Empty;
            if (_map != null)
            {
                RectangleF v = mapCanvas.ViewRect;
                at = new Point((int)(v.X + v.Width / 2), (int)(v.Y + v.Height / 2));
            }
            using var f = new WfCoastStyleViewer(CurrentCoastStyleName(), _map == null ? null : (Action<string>)(style => DrawEditorTestIsland(at, style)), "in den Karten-Editor");
            f.ShowDialog(this);
        }

        /// <summary>
        /// Draws the test island (meadow, sand, water around it) into the colour map, centred on 'at', one undo step; with a style also a
        /// coast region around it. Then 'CGI-Ansicht aktualisieren' shows the coast.
        /// </summary>
        private void DrawEditorTestIsland(Point at, string style)
        {
            if (_map == null)
            {
                MessageBox.Show(this, L.T("Im Karten-Editor ist keine Karte geöffnet."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int water = _rules.NearestIndex(_settings.Generator.WaterGroup, _settings.Generator.WaterAltitude);
            int meadow = _rules.NearestIndex(0x00, 0), sand = _rules.NearestIndex(0x05, 0);
            if (water < 0 || meadow < 0 || sand < 0)
            {
                MessageBox.Show(this, L.T("In der Farbtabelle fehlen Wasser (Gruppe 02), Gras (00) oder Sand (05)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            byte[] cells = WfCoastMenu.TestIslandCells(out int size);
            var block = new IndexedMap(size, size, 0, _map.Bits);
            for (int i = 0; i < cells.Length; i++)
            {
                block.Pixels[i] = (ushort)(cells[i] == 1 ? meadow : cells[i] == 2 ? sand : water);
            }
            var origin = new Point(Math.Clamp(at.X - size / 2, 0, Math.Max(0, _map.Width - size)), Math.Clamp(at.Y - size / 2, 0, Math.Max(0, _map.Height - size)));
            mapCanvas.WriteBlock(block, origin, L.T("Test-Insel"));
            if (style != null)
            {
                EditorCoastRegions()?.Regions.Add(new CoastRegion { Area = new Rectangle(origin, new Size(size, size)), Style = style });
                SaveEditorCoastRegions();
            }
            mapCanvas.Invalidate();
            SetStatus($"Test-Insel {size}×{size} bei ({origin.X}, {origin.Y})" + (style != null ? $" mit Küsten-Bereich '{style}'" : string.Empty) +
                      " – Rechtsklick ▸ 'CGI-Ansicht aktualisieren' zeigt die Küste. Strg+Z nimmt die Insel zurück.");
        }

        /// <summary>The menu 'Küste' of the CGI view: the coast regions of the quick bar (the CGI map).</summary>
        private ToolStripMenuItem CgiCoastMenu(Point at)
        {
            if (_quickBar == null || _quickBar.IsDisposed)
            {
                // the coast regions of the CGI map live in the quick bar
                ToggleQuickBar();
            }
            return _quickBar?.CoastMenu(at);
        }
    }
}
