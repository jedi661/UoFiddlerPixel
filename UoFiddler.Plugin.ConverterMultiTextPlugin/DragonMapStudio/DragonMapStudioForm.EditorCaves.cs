/***************************************************************************
 *
 *  * Dragon Map Studio – cave entrances of the map editor with the CGI entrances: the tool "Höhleneingang" still paints
 *  *  the colours (so the colour map knows there is an entrance) and remembers which entrance belongs there – the cave
 *  *  stamp or a saved entrance pattern (button "▾ Eingang: …" beside the tool). When the CGI map is built / brought up to
 *  *  date from the colour map, the entrance the Dragon rules made there is taken out and the chosen one is put in at the
 *  *  foot of the mountain – like one click in the CGI view. The marks are saved beside the map (<map>.eingaenge.json).
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio
{
    public sealed class EditorEntrance
    {
        public int X { get; set; }
        public int Y { get; set; }

        /// <summary>Name of the entrance pattern, empty = cave stamp (Standard).</summary>
        public string Pattern { get; set; } = string.Empty;

        /// <summary>Lift of mouth / frame / top row (like Umschalt + Mausrad).</summary>
        public int Height { get; set; }
    }

    public partial class DragonMapStudioForm
    {
        /// <summary>"Nur Farben": the editor entrance stays as the Dragon rules build it.</summary>
        private const string EntranceColoursOnly = "-";

        private List<EditorEntrance> _editorEntrances = new List<EditorEntrance>();
        private ToolStripDropDownButton _editorEntranceButton;

        private static string EntrancesFileFor(string mapFile) => string.IsNullOrEmpty(mapFile) ? null : mapFile + ".eingaenge.json";

        private void LoadEditorEntrances()
        {
            _editorEntrances = new List<EditorEntrance>();
            string f = EntrancesFileFor(_map?.FilePath);
            try
            {
                if (f != null && File.Exists(f))
                {
                    _editorEntrances = JsonSerializer.Deserialize<List<EditorEntrance>>(File.ReadAllText(f)) ?? new List<EditorEntrance>();
                }
            }
            catch (Exception ex)
            {
                Log(L.T("Eingangs-Markierungen nicht lesbar") + ": " + ex.Message);
            }
            mapCanvas.Invalidate();
        }

        private void SaveEditorEntrances(string mapFile)
        {
            string f = EntrancesFileFor(mapFile);
            if (f == null)
            {
                return;
            }
            try
            {
                if (_editorEntrances.Count == 0)
                {
                    if (File.Exists(f))
                    {
                        File.Delete(f);
                    }
                    return;
                }
                File.WriteAllText(f, JsonSerializer.Serialize(_editorEntrances, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                Log(L.T("Eingangs-Markierungen nicht gespeichert") + ": " + ex.Message);
            }
        }

        /// <summary>Once: the button beside the editor tool "Höhleneingang" and the drawing of the marks.</summary>
        private void InitEditorEntrances()
        {
            _editorEntranceButton = new ToolStripDropDownButton { ToolTipText = L.T("Welcher Eingang beim Werkzeug Höhleneingang in die CGI-Karte kommt (Höhlen-Stempel oder ein Eingangs-Muster)") };
            _editorEntranceButton.DropDownOpening += (s, e) => FillEditorEntranceMenu();
            int at = toolStripEditor.Items.IndexOf(tsbCaveStamp2D);
            toolStripEditor.Items.Insert(at < 0 ? toolStripEditor.Items.Count : at + 1, _editorEntranceButton);
            isoView.PresetKeepMountain = _settings.PresetKeepMountain;
            FillEditorEntranceMenu();
            mapCanvas.OverlayPaint += DrawEditorEntrances;
        }

        private string EditorEntranceText(string pattern) =>
            pattern == EntranceColoursOnly ? L.T("nur Farben (Dragon-Regeln)") : string.IsNullOrEmpty(pattern) ? L.T("Höhlen-Stempel") : pattern;

        private void FillEditorEntranceMenu()
        {
            string current = _settings.EditorEntrancePattern ?? string.Empty;
            _editorEntranceButton.Text = "⛰ " + L.T("Eingang") + ": " + EditorEntranceText(current);
            _editorEntranceButton.DropDownItems.Clear();
            void Item(string text, string pattern, string tip)
            {
                var it = new ToolStripMenuItem(text) { Checked = current == pattern, ToolTipText = L.T(tip) };
                it.Click += (s, e) =>
                {
                    _settings.EditorEntrancePattern = pattern;
                    SaveLayoutSoon();
                    FillEditorEntranceMenu();
                    SelectTool(MapTool.CaveStamp);
                    SetStatus(L.T("Karten-Editor, Höhleneingang") + ": " + EditorEntranceText(pattern) + " – " + L.T("Klick neben den Berg setzt Farben + Markierung; in der CGI-Karte kommt genau dieser Eingang hin."));
                };
                _editorEntranceButton.DropDownItems.Add(it);
            }
            Item(L.T("Höhlen-Stempel (wie ein Klick in der CGI-Ansicht)"), string.Empty, "Der Standard-Eingang: Höhlen-Stempel mit den Einstellungen der Höhlen-Werkstatt, am Bergfuß");
            foreach (MapTemplate t in CaveEntrancePresets.All)
            {
                Item("◆ " + t.Name, t.Name, "Gespeichertes Eingangs-Muster, am Bergfuß");
            }
            Item(L.T("nur Farben (Dragon-Regeln wie bisher)"), EntranceColoursOnly, "Keine Markierung – die Dragon-Regeln bauen den Eingang aus den Farben");
            _editorEntranceButton.DropDownItems.Add(new ToolStripSeparator());
            var height = new ToolStripMenuItem(L.T("Höhe") + $": {_settings.EditorEntranceHeight:+0;-0;0}") { ToolTipText = L.T("Mund, Rahmen und obere Reihe höher / tiefer (wie Umschalt + Mausrad in der CGI-Ansicht)") };
            foreach (int h in new[] { -10, -5, 0, 5, 10, 15, 20 })
            {
                int hv = h;
                var hi = new ToolStripMenuItem($"{h:+0;-0;0}") { Checked = _settings.EditorEntranceHeight == h };
                hi.Click += (s, e) =>
                {
                    _settings.EditorEntranceHeight = hv;
                    SaveLayoutSoon();
                    FillEditorEntranceMenu();
                };
                height.DropDownItems.Add(hi);
            }
            _editorEntranceButton.DropDownItems.Add(height);
            var keep = new ToolStripMenuItem(L.T("Muster: nur den Eingang setzen (Berg und Höhen der Karte bleiben)")) { Checked = _settings.PresetKeepMountain, CheckOnClick = true,
                ToolTipText = L.T("An: vom Muster nur die Eingangs-Reihen (Mund, Rahmen, oben, vorn) auf Boden-Höhe + Muster-Höhe, der Berg der Karte bleibt. Aus: das ganze Muster mit seinem eigenen Berg.") };
            keep.CheckedChanged += (s, e) =>
            {
                _settings.PresetKeepMountain = keep.Checked;
                isoView.PresetKeepMountain = keep.Checked;
                SaveLayoutSoon();
            };
            _editorEntranceButton.DropDownItems.Add(keep);
            var apply = new ToolStripMenuItem("⟳ " + L.T("Markierte Eingänge jetzt in die CGI-Karte setzen")) { ToolTipText = L.T("Für alle Markierungen: den Eingang der Regeln in der CGI-Karte durch den gewählten ersetzen (sonst passiert das beim Bauen / Abgleichen)") };
            apply.Click += (s, e) => ApplyEditorEntrances(Rectangle.Empty, true);
            var clear = new ToolStripMenuItem(L.T("Alle Eingangs-Markierungen entfernen") + $" ({_editorEntrances.Count})");
            clear.Click += (s, e) =>
            {
                _editorEntrances.Clear();
                SaveEditorEntrances(_map?.FilePath);
                mapCanvas.Invalidate();
                FillEditorEntranceMenu();
            };
            _editorEntranceButton.DropDownItems.Add(apply);
            _editorEntranceButton.DropDownItems.Add(clear);
        }

        /// <summary>Tool "Höhleneingang" was used at (x, y): remember (left) or forget (right) the entrance there.</summary>
        private void NoteEditorEntrance(int x, int y, bool remove)
        {
            _editorEntrances.RemoveAll(m => Math.Abs(m.X - x) <= 4 && Math.Abs(m.Y - y) <= 4);
            string pattern = _settings.EditorEntrancePattern ?? string.Empty;
            if (!remove && pattern != EntranceColoursOnly)
            {
                _editorEntrances.Add(new EditorEntrance { X = x, Y = y, Pattern = pattern, Height = _settings.EditorEntranceHeight });
            }
            SaveEditorEntrances(_map?.FilePath);
            mapCanvas.Invalidate();
        }

        private void DrawEditorEntrances(Graphics g)
        {
            if (_editorEntrances.Count == 0 || mapCanvas.Zoom < 0.5)
            {
                return;
            }
            using var ring = new Pen(Color.FromArgb(240, 251, 146, 60), 2f);
            using var back = new SolidBrush(Color.FromArgb(190, 15, 23, 42));
            using var fore = new SolidBrush(Color.FromArgb(253, 186, 116));
            using var font = new Font("Segoe UI", 8f, FontStyle.Bold);
            RectangleF v = mapCanvas.ViewRect;
            foreach (EditorEntrance m in _editorEntrances)
            {
                if (m.X < v.Left - 4 || m.Y < v.Top - 4 || m.X > v.Right + 4 || m.Y > v.Bottom + 4)
                {
                    continue;
                }
                PointF p = mapCanvas.MapToClient(m.X + 0.5, m.Y + 0.5);
                float r = (float)Math.Max(6, mapCanvas.Zoom * 2);
                g.DrawEllipse(ring, p.X - r, p.Y - r, r * 2, r * 2);
                if (mapCanvas.Zoom >= 2)
                {
                    string text = "⛰ " + EditorEntranceText(m.Pattern) + (m.Height != 0 ? $" {m.Height:+0;-0}" : string.Empty);
                    SizeF sz = g.MeasureString(text, font);
                    g.FillRectangle(back, p.X + r + 2, p.Y - sz.Height / 2, sz.Width, sz.Height);
                    g.DrawString(text, font, fore, p.X + r + 2, p.Y - sz.Height / 2);
                }
            }
        }

        /// <summary>
        /// Live CGI / preview (V): the map built from <paramref name="source"/> of the colour map gets the marked entrances
        /// as well – the preview shows the entrance as it will be in the CGI map, not the one of the Dragon rules.
        /// </summary>
        private void ApplyEntrancesToPreview(MapData data, Rectangle source)
        {
            if (data == null || _editorEntrances.Count == 0)
            {
                return;
            }
            List<EditorEntrance> here = _editorEntrances.Where(m => (m.Pattern ?? string.Empty) != EntranceColoursOnly && source.Contains(m.X, m.Y)).ToList();
            if (here.Count == 0)
            {
                return;
            }
            if (isoView.CaveIsMountain == null)
            {
                ApplyCaveEntranceRules();
            }
            CaveEntranceOptions o = isoView.CaveOptions;
            List<MapTemplate> presets = CaveEntrancePresets.All;
            var rnd = new Random(1);
            LandTransitionEngine trans = isoView.LandTransitions;
            data.BeginLand();
            foreach (EditorEntrance m in here)
            {
                MapTemplate preset = string.IsNullOrEmpty(m.Pattern) ? null : presets.FirstOrDefault(t => t.Name == m.Pattern);
                CaveEntranceBuilder.ReplaceAt(data, new Point(m.X - source.X, m.Y - source.Y), preset, m.Height, isoView.CaveStamp, o, isoView.CaveMountainTiles,
                    _settings.PresetKeepMountain, trans == null ? null : r => trans.Apply(data, r, rnd), rnd, out _, out _);
            }
            data.EndLand();
        }

        /// <summary>
        /// After the CGI map was built / brought up to date from the colour map: every marked entrance in
        /// <paramref name="area"/> (empty = all) replaces the entrance the rules made there. <paramref name="user"/>: report.
        /// </summary>
        private void ApplyEditorEntrances(Rectangle area, bool user)
        {
            if (_cgiMap == null || _map == null || _cgiMap.Width != _map.Width || _cgiMap.Height != _map.Height || _editorEntrances.Count == 0)
            {
                if (user)
                {
                    SetStatus(_editorEntrances.Count == 0 ? L.T("Keine Eingangs-Markierungen im Karten-Editor.") : L.T("Erst die CGI-Karte aus der Farbkarte bauen (gleiche Größe)."));
                }
                return;
            }
            ApplyCaveEntranceRules();
            List<MapTemplate> presets = CaveEntrancePresets.All;
            int done = 0, missing = 0;
            _viewSyncing = true;
            try
            {
                foreach (EditorEntrance m in _editorEntrances.ToList())
                {
                    if (!area.IsEmpty && !Rectangle.Inflate(area, 6, 6).Contains(m.X, m.Y))
                    {
                        continue;
                    }
                    MapTemplate preset = string.IsNullOrEmpty(m.Pattern) ? null : presets.FirstOrDefault(t => t.Name == m.Pattern);
                    if (isoView.ReplaceEntrance(new Point(m.X, m.Y), preset, m.Height, out _))
                    {
                        done++;
                    }
                    else
                    {
                        missing++;
                    }
                }
            }
            finally
            {
                _viewSyncing = false;
            }
            if (done > 0)
            {
                isoView.Refresh(true);
                UpdateCgiThumbnail();
            }
            if (user || done > 0)
            {
                SetStatus($"{done} " + L.T("Eingänge aus dem Karten-Editor in der CGI-Karte gesetzt") + (missing > 0 ? $", {missing} " + L.T("Markierungen ohne Eingang in der CGI-Karte (Farben dort entfernt?)") : string.Empty) + ".");
            }
        }
    }
}
