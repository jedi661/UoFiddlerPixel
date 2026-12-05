// /***************************************************************************
//  *
//  * WorldForge – the same coast menu everywhere (WorldForge preview, Karten-Editor, CGI view): give the marked area a coast
//  * style, remove the coast region under the mouse, draw a test island, look at the coast styles (test island + explanation).
//  * WfCoastStyleViewer is the window with the coast styles and the button that draws the test island into the map.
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
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public static class WfCoastMenu
    {
        /// <summary>Small colour square of a style (the colour of its frames in the map).</summary>
        public static Image Swatch(string style)
        {
            var bmp = new Bitmap(16, 16);
            using Graphics g = Graphics.FromImage(bmp);
            using var b = new SolidBrush(CoastRegionSet.ColorOf(style));
            g.FillRectangle(b, 1, 2, 14, 12);
            g.DrawRectangle(Pens.Black, 1, 2, 13, 11);
            return bmp;
        }

        /// <summary>
        /// The menu "Küste": style for the marked area, remove the region at 'at', test island at 'at', show the styles.
        /// 'set' may be null (no map). 'testIsland' / 'showStyles' null = item left out.
        /// </summary>
        public static ToolStripMenuItem Build(Rectangle? marked, Point at, CoastRegionSet set, Action<Rectangle, string> addRegion, Action<CoastRegion> removeRegion,
            Action<Point, string> testIsland, Action showStyles)
        {
            var root = new ToolStripMenuItem("Küste (Küsten-Stil)") { Image = Swatch(set?.DefaultStyle ?? "Caeri-High") };
            List<string> names = CoastStyle.Names();
            var forArea = new ToolStripMenuItem(marked.HasValue ? $"Küsten-Stil für die Auswahl ({marked.Value.Width}×{marked.Value.Height})" : "Küsten-Stil für die Auswahl (erst markieren)")
            {
                Enabled = marked.HasValue && set != null && addRegion != null
            };
            foreach (string n in names)
            {
                string name = n;
                forArea.DropDownItems.Add(new ToolStripMenuItem(name, Swatch(name), (s, e) => addRegion(marked.Value, name)) { ToolTipText = Short(name) });
            }
            root.DropDownItems.Add(forArea);
            int owner = set?.OwnerAt(at.X, at.Y) ?? -1;
            if (owner >= 0)
            {
                CoastRegion r = set.Regions[owner];
                root.DropDownItems.Add(new ToolStripMenuItem($"Küsten-Bereich hier entfernen ({r.Style}, {r.Area.Width}×{r.Area.Height})", Swatch(r.Style), (s, e) => removeRegion?.Invoke(r)));
            }
            if (set != null)
            {
                root.DropDownItems.Add(new ToolStripMenuItem($"Standard-Stil: {set.DefaultStyle} · {set.Regions.Count} Bereich(e)") { Enabled = false });
            }
            if (testIsland != null)
            {
                var island = new ToolStripMenuItem("Test-Insel hier zeichnen (48×48)");
                island.DropDownItems.Add(new ToolStripMenuItem("nur die Insel (Standard-Stil)", null, (s, e) => testIsland(at, null)));
                island.DropDownItems.Add(new ToolStripSeparator());
                foreach (string n in names)
                {
                    string name = n;
                    island.DropDownItems.Add(new ToolStripMenuItem("mit Küsten-Bereich " + name, Swatch(name), (s, e) => testIsland(at, name)));
                }
                root.DropDownItems.Add(island);
            }
            if (showStyles != null)
            {
                root.DropDownItems.Add(new ToolStripSeparator());
                root.DropDownItems.Add("Küsten-Stile ansehen (Test-Insel + Erklärung) …", null, (s, e) => showStyles());
            }
            return root;
        }

        private static string Short(string name)
        {
            CoastStyle s = CoastStyle.Load(name);
            return s == null ? name : (s.Note ?? string.Empty).Trim();
        }

        /// <summary>
        /// The test island as colour map cells: 0 = water, 1 = meadow, 2 = sand (the same island as the coast style preview).
        /// </summary>
        public static byte[] TestIslandCells(out int size)
        {
            MapData m = CoastPreview.Island();
            size = m.Width;
            var cells = new byte[size * size];
            for (int i = 0; i < cells.Length; i++)
            {
                ushort t = m.Tiles[i];
                cells[i] = t == CoastPreview.Meadow ? (byte)1 : t == CoastPreview.Sand ? (byte)2 : (byte)0;
            }
            return cells;
        }
    }

    /// <summary>The coast styles side by side: choose one, see the test island built with it and what it does; draw the island into the map.</summary>
    public sealed class WfCoastStyleViewer : Form
    {
        private readonly ComboBox _combo = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly WfCoastStyleInfo _info = new WfCoastStyleInfo { Dock = DockStyle.Fill };

        /// <param name="draw">Draws the test island (with a coast region of the chosen style) into the map; null = no button.</param>
        /// <param name="where">Text for the button, e.g. "in den Karten-Editor".</param>
        public WfCoastStyleViewer(string select, Action<string> draw, string where)
        {
            Text = "Küsten-Stile – Test-Insel und Erklärung";
            Width = 760;
            Height = 760;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 6, 6, 0), WrapContents = false };
            top.Controls.Add(new Label { Text = "Stil:", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
            top.Controls.Add(_combo);
            if (draw != null)
            {
                var b = new Button { Text = "Test-Insel " + where + " zeichnen", AutoSize = true, Height = 28 };
                new ToolTip().SetToolTip(b, "Zeichnet die Test-Insel (48×48: links Wiese, rechts Sand, Bucht, Landzunge) in die Mitte der sichtbaren Karte und legt einen Küsten-Bereich mit diesem Stil darum. Strg+Z nimmt es zurück.");
                b.Click += (s, e) =>
                {
                    if (_combo.SelectedItem is string n)
                    {
                        draw(n);
                    }
                };
                top.Controls.Add(b);
            }
            Controls.Add(_info);
            Controls.Add(top);
            foreach (string n in CoastStyle.Names())
            {
                _combo.Items.Add(n);
            }
            _combo.SelectedIndexChanged += (s, e) =>
            {
                if (_combo.SelectedItem is string n)
                {
                    Cursor = Cursors.WaitCursor;
                    _info.ShowStyle(CoastStyle.Load(n), n);
                    Cursor = Cursors.Default;
                }
            };
            int at = _combo.Items.IndexOf(select ?? string.Empty);
            _combo.SelectedIndex = at >= 0 ? at : (_combo.Items.Count > 0 ? 0 : -1);
        }
    }
}
