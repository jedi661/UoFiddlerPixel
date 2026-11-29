// /***************************************************************************
//  *
//  * WorldForge – quick bar for the CGI view: a small window that can be placed anywhere (second screen too) with the
//  * most used edit buttons (statics z ± / copy / delete / show, land of the area ±, tools, undo) and the correction
//  * patterns (remember – correct by hand – learn – apply to an area / the whole map).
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
using System.Text.Json;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfQuickBar : Form
    {
        private readonly IsoMapView _view;
        private readonly Action<IsoTool> _selectTool;
        private readonly Action<string> _log;
        private readonly ComboBox _patterns = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
        private readonly Label _info = new Label { AutoSize = false, Width = 270, Height = 44, ForeColor = Color.DimGray };
        private Dictionary<int, WfTileState> _before;
        private Rectangle _beforeArea;

        private sealed class Placement
        {
            public int X { get; set; } = -1;
            public int Y { get; set; } = -1;
            public int W { get; set; } = 300;
            public int H { get; set; } = 640;
            public bool Visible { get; set; }
        }

        private static string PlacementFile => Path.Combine(WfProject.Folder, "schnellleiste.json");

        public static bool WasVisible()
        {
            try
            {
                return File.Exists(PlacementFile) && JsonSerializer.Deserialize<Placement>(File.ReadAllText(PlacementFile))?.Visible == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public WfQuickBar(IsoMapView view, Action<IsoTool> selectTool, Action<string> log)
        {
            _view = view;
            _selectTool = selectTool;
            _log = log;
            Text = "Schnellleiste";
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Padding = new Padding(4) };
            Controls.Add(flow);

            void Head(string text)
            {
                flow.SetFlowBreak(flow.Controls.Count > 0 ? flow.Controls[flow.Controls.Count - 1] : flow, true);
                var l = new Label { Text = text, AutoSize = false, Width = 270, Height = 18, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(2, 8, 2, 2) };
                flow.Controls.Add(l);
                flow.SetFlowBreak(l, true);
            }

            void Btn(string text, string tip, Action click, int width = 64)
            {
                var b = new Button { Text = text, Width = width, Height = 28, Margin = new Padding(2) };
                new ToolTip().SetToolTip(b, tip);
                b.Click += (s, e) =>
                {
                    try
                    {
                        click();
                    }
                    catch (Exception ex)
                    {
                        Say("Fehler: " + ex.Message);
                    }
                    _view.Focus();
                };
                flow.Controls.Add(b);
            }

            Head("Statics (Auswahl)");
            Btn("Z +1", "Gewählte Statics 1 höher", () => _view.MoveSelection(0, 0, 1, false));
            Btn("Z −1", "Gewählte Statics 1 tiefer", () => _view.MoveSelection(0, 0, -1, false));
            Btn("Z +5", "Gewählte Statics 5 höher", () => _view.MoveSelection(0, 0, 5, false));
            Btn("Z −5", "Gewählte Statics 5 tiefer", () => _view.MoveSelection(0, 0, -5, false));
            Btn("Kopieren", "Auswahl kopieren (dann 'Einfügen' und klicken)", () => _view.CopySelection(), 84);
            Btn("Einfügen", "Kopiertes einfügen: klicken setzt, Rechtsklick / Esc beendet", () => _view.BeginPaste(), 84);
            Btn("Löschen", "Gewählte Statics löschen", () => _view.DeleteSelection(), 84);
            Btn("Kopie →", "Kopie der Auswahl 1 Tile nach Osten", () => _view.MoveSelection(1, 0, 0, true), 64);
            Btn("Kopie ↓", "Kopie der Auswahl 1 Tile nach Süden", () => _view.MoveSelection(0, 1, 0, true), 64);
            Btn("Gleiche im Bereich", "Alle Statics im markierten Bereich wählen, die dieselbe ID wie die Auswahl haben (dann gemeinsam Z ± / Löschen)", () => _view.SelectSameInArea(), 134);
            Btn("Statics ein/aus", "Statics zeigen / verstecken", () => { _view.ShowStatics = !_view.ShowStatics; _view.Refresh(true); }, 130);

            Head("Land im markierten Bereich");
            Btn("Land +1", "Land und Statics im Bereich 1 höher", () => _view.RaiseArea(1), 84);
            Btn("Land −1", "Land und Statics im Bereich 1 tiefer", () => _view.RaiseArea(-1), 84);
            Btn("Nur Land +1", "Nur das Land 1 höher, Statics bleiben", () => _view.RaiseAreaLandOnly(1), 100);
            Btn("Nur Land −1", "Nur das Land 1 tiefer, Statics bleiben", () => _view.RaiseAreaLandOnly(-1), 100);

            Head("Werkzeug");
            Btn("Auswählen", "Werkzeug Auswählen (Statics anklicken, Strg = dazu)", () => _selectTool(IsoTool.Select), 84);
            Btn("Bereich", "Werkzeug Bereich (Rechteck aufziehen)", () => _selectTool(IsoTool.Area), 84);
            Btn("↶ Zurück", "Rückgängig", () => _view.Undo(), 84);
            Btn("↷ Wieder", "Wiederholen", () => _view.Redo(), 84);

            Head("Korrektur-Muster (lernen → überall anwenden)");
            Btn("1 Vorher merken", "Den markierten Bereich merken – danach von Hand korrigieren", Remember, 132);
            Btn("2 Korrektur lernen", "Vergleicht mit 'vorher' und speichert, was du je Lage geändert hast", LearnPattern, 132);
            flow.Controls.Add(_patterns);
            Btn("Auf Bereich anwenden", "Gewähltes Muster im markierten Bereich anwenden (z. B. die ganze Insel)", () => Apply(false), 134);
            Btn("Auf ganze Karte", "Gewähltes Muster auf der ganzen CGI-Karte anwenden", () => Apply(true), 130);
            Btn("Löschen", "Gewähltes Muster löschen", DeletePattern, 84);
            flow.Controls.Add(_info);

            FillPatterns();
            LoadPlacement();
            FormClosing += (s, e) =>
            {
                // closing only hides – the bar keeps its place
                if (e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                }
                SavePlacement();
            };
            VisibleChanged += (s, e) => SavePlacement();
            Move += (s, e) => SavePlacement();
            ResizeEnd += (s, e) => SavePlacement();
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Z)
                {
                    _view.Undo();
                    e.Handled = true;
                }
            };
        }

        private void Say(string text)
        {
            _info.Text = text;
            _log?.Invoke("Schnellleiste: " + text);
        }

        private void FillPatterns()
        {
            _patterns.Items.Clear();
            foreach (string f in WfCorrectionPattern.All())
            {
                _patterns.Items.Add(new PatternItem(f));
            }
            if (_patterns.Items.Count > 0)
            {
                _patterns.SelectedIndex = _patterns.Items.Count - 1;
            }
        }

        private sealed class PatternItem
        {
            public PatternItem(string file)
            {
                File = file;
            }

            public string File { get; }

            public override string ToString() => Path.GetFileName(File).Replace(".wfkorrektur.json", string.Empty);
        }

        private void Remember()
        {
            MapData map = _view.MapShown;
            if (map == null || _view.Area.IsEmpty)
            {
                Say("Erst mit 'Bereich' ein Stück markieren (z. B. ein Küstenstück), dann 'Vorher merken'.");
                return;
            }
            _before = WfCorrection.Snapshot(map, _view.Area);
            _beforeArea = _view.Area;
            Say($"Gemerkt: {_beforeArea.Width}×{_beforeArea.Height}. Jetzt von Hand korrigieren, dann '2 Korrektur lernen'.");
        }

        private void LearnPattern()
        {
            MapData map = _view.MapShown;
            if (map == null || _before == null)
            {
                Say("Erst '1 Vorher merken'.");
                return;
            }
            string name = Ask("Name des Korrektur-Musters (z. B. 'Küste Sand Wasserkante')", "Korrektur " + DateTime.Now.ToString("HHmm"));
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            WfCorrectionPattern p = WfCorrection.Learn(_before, map, _beforeArea, name, out string report);
            if (p.Rules.Count == 0)
            {
                Say("Keine Änderung gefunden – im gemerkten Bereich korrigieren, dann lernen.");
                return;
            }
            p.Source = map.Source + " " + _beforeArea;
            string file = p.Save();
            FillPatterns();
            Say($"Gelernt: {report}. Gespeichert: {Path.GetFileName(file)}");
        }

        private void Apply(bool wholeMap)
        {
            MapData map = _view.MapShown;
            if (map == null || !(_patterns.SelectedItem is PatternItem item))
            {
                Say("Kein Muster gewählt.");
                return;
            }
            Rectangle area = wholeMap ? new Rectangle(0, 0, map.Width, map.Height) : _view.Area;
            if (area.IsEmpty)
            {
                Say("Erst einen Bereich markieren (oder 'Auf ganze Karte').");
                return;
            }
            WfCorrectionPattern p = WfCorrectionPattern.Load(item.File);
            var (statics, land, tiles) = WfCorrection.Plan(p, map, area);
            _view.ApplyChanges(statics, land, $"Korrektur '{p.Name}': {tiles} Tiles angepasst");
            Say($"'{p.Name}' angewendet: {tiles} Tiles ({statics.Count} Static-Änderungen, {land.Count} Land). Strg+Z / '↶ Zurück' nimmt es zurück.");
        }

        private void DeletePattern()
        {
            if (_patterns.SelectedItem is PatternItem item && MessageBox.Show(this, item + " löschen?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                File.Delete(item.File);
                FillPatterns();
            }
        }

        private string Ask(string label, string value)
        {
            using (var f = new Form { Text = Text, Width = 440, Height = 140, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var lbl = new Label { Text = label, Left = 10, Top = 8, Width = 410 };
                var box = new TextBox { Text = value, Left = 10, Top = 30, Width = 405 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 260, Top = 62, Width = 75 };
                var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 340, Top = 62, Width = 75 };
                f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }

        private void LoadPlacement()
        {
            Placement p = null;
            try
            {
                if (File.Exists(PlacementFile))
                {
                    p = JsonSerializer.Deserialize<Placement>(File.ReadAllText(PlacementFile));
                }
            }
            catch (Exception)
            {
                p = null;
            }
            p ??= new Placement();
            Size = new Size(Math.Max(220, p.W), Math.Max(200, p.H));
            var pos = new Point(p.X, p.Y);
            bool onScreen = Screen.AllScreens.Any(s => s.WorkingArea.Contains(pos.X + 40, pos.Y + 10));
            Location = p.X >= 0 && onScreen ? pos : new Point(Screen.PrimaryScreen.WorkingArea.Right - Width - 20, Screen.PrimaryScreen.WorkingArea.Top + 80);
        }

        private bool _loading = true;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _loading = false;
        }

        private void SavePlacement()
        {
            if (_loading)
            {
                return;
            }
            try
            {
                Directory.CreateDirectory(WfProject.Folder);
                var p = new Placement { X = Location.X, Y = Location.Y, W = Width, H = Height, Visible = Visible };
                File.WriteAllText(PlacementFile, JsonSerializer.Serialize(p));
            }
            catch (Exception)
            {
                // not important
            }
        }
    }
}
