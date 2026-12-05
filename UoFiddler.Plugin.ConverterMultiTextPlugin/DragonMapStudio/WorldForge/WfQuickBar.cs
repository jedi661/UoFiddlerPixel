// /***************************************************************************
//  *
//  * WorldForge – quick bar for the CGI view: an independent, wide window that can be placed anywhere (second screen too).
//  * Row 1: save / art save / undo / redo, statics (z ±, move, copy, paste, delete, same in area, see-through, show)
//  * Row 2: texture (current, catalogue, pipette, paint, fill), land of the area ± (with / without statics), smooth
//  * Row 3: automation – remember, learn a correction, learn a population, apply to area / whole map (step by step with
//          marks), use with WorldForge, export.
//  * The layout is in WfQuickBar.Designer.cs (editable in the Visual Studio designer). Every item with a Tag gets the drawn
//  * symbol of that key (WfQuickIcons) and runs the action of that key (Run).
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public partial class WfQuickBar : Form
    {
        private readonly WfQuickBarHost _host;
        private IsoMapView View => _host.View;
        private Dictionary<int, WfTileState> _before;
        private Rectangle _beforeArea;
        private bool _pickLand;
        private ushort _shownLand = 0xFFFF;
        private readonly Timer _poll = new Timer { Interval = 200 };

        private sealed class Placement
        {
            public int X { get; set; } = -1;
            public int Y { get; set; } = -1;
            public int W { get; set; } = 980;
            public int H { get; set; } = 150;
            public bool Visible { get; set; }
            public bool Follow { get; set; } = true;
            public int Step { get; set; } = 1;
            public bool MoveStatics { get; set; } = true;
            public bool Repeat { get; set; } = true;
            public string CoastStyle { get; set; } = "Caeri-High";
            public string RingProfile { get; set; } = "Kueste-Keil";
            public bool SlopeLight { get; set; } = true;
            public int LightModel { get; set; }
            public int LightLevel { get; set; } = 30;
            public bool AlwaysTextures { get; set; }
            public bool ShowCoastRegions { get; set; } = true;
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

        /// <summary>For the Visual Studio designer only.</summary>
        public WfQuickBar()
        {
            InitializeComponent();
        }

        public WfQuickBar(WfQuickBarHost host)
        {
            _host = host;
            InitializeComponent();
            foreach (ToolStrip strip in new[] { tsMain, tsLand, tsAuto })
            {
                foreach (ToolStripItem item in strip.Items)
                {
                    if (item.Tag is string key && !(item is ToolStripComboBox))
                    {
                        item.Image = WfQuickIcons.Get(key);
                    }
                }
            }
            _syncing = true;
            for (int r = 0; r <= 30; r++)
            {
                cmbRadius.Items.Add(r == 0 ? "1 Kachel" : $"Radius {r}");
            }
            foreach (int st in new[] { 1, 2, 3, 4, 5, 10, 15, 20 })
            {
                cmbStep.Items.Add($"Stufe {st}");
            }
            cmbRadius.SelectedIndex = Math.Clamp(View.LandRadius, 0, 30);
            cmbStep.SelectedIndex = 0;
            cmbLight.Items.AddRange(new object[] { "Licht: Original-Client", "Licht: ClassicUO", "Licht: aus" });
            cmbLight.SelectedIndex = 0;
            for (int lv = 30; lv >= 0; lv--)
            {
                cmbLightlevel.Items.Add(lv == 30 ? "Hell 30 (Tag)" : $"Hell {lv}");
            }
            cmbLightlevel.SelectedIndex = 0;
            _syncing = false;
            FillPatterns();
            LoadPlacement();
            View.MouseDown += View_MouseDown;
            _poll.Tick += (s, e) => SyncState();
            Disposed += (s, e) =>
            {
                _poll.Dispose();
                View.MouseDown -= View_MouseDown;
            };
            _poll.Start();
            SyncState();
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
                    Run("undo");
                    e.Handled = true;
                }
                else if (e.Control && e.KeyCode == Keys.Y)
                {
                    Run("redo");
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Delete)
                {
                    Run("delete");
                    e.Handled = true;
                }
            };
        }

        private void Say(string text)
        {
            lblInfo.Text = text;
            _host?.Log?.Invoke("Schnellleiste: " + text);
        }

        /// <summary>Keeps the check buttons and the current texture in step with the CGI view.</summary>
        private void SyncState()
        {
            if (View == null || !Visible)
            {
                return;
            }
            tsbEye.Checked = View.ShowStatics;
            tsbWaterview.Checked = View.TranslucentWater;
            if (View.PlaceLandId != _shownLand)
            {
                _shownLand = View.PlaceLandId;
                tsbLandcurrent.Text = _shownLand.ToString("x4");
                Bitmap art = UoArtCache.Land(_shownLand);
                tsbLandcurrent.Image = art == null ? WfQuickIcons.Get("landcatalog") : new Bitmap(art, 24, 24);
                tsbLandcurrent.ToolTipText = $"Aktuelle Textur {_shownLand:x4} {UoArtCache.LandName(_shownLand)} – klicken öffnet den Katalog";
            }
            bool busy = View.AutoRunning;
            tsAuto.Enabled = !busy;
            tsLand.Enabled = !busy;
            tsMain.Enabled = !busy;

            // active tool lit up like in the old tool bar (both bars show the same tool)
            tsbSelect.Checked = View.Tool == IsoTool.Select && !_pickLand;
            tsbArea.Checked = View.Tool == IsoTool.Area;
            tsbLandset.Checked = View.Tool == IsoTool.LandSet;
            tsbPicker.Checked = _pickLand;
            tsbBrushdown.Checked = View.Tool == IsoTool.EvenLower;
            tsbBrushup.Checked = View.Tool == IsoTool.EvenRaise;
            tsbBrushlevel.Checked = View.Tool == IsoTool.EvenLevel;
            if (!cmbRadius.DroppedDown && cmbRadius.SelectedIndex != Math.Clamp(View.LandRadius, 0, 30))
            {
                _syncing = true;
                cmbRadius.SelectedIndex = Math.Clamp(View.LandRadius, 0, 30);
                _syncing = false;
            }

            // buttons for the selection / the marked area are active as soon as something is selected / marked
            MapData map = View.MapShown;
            bool sel = map != null && View.SelectedStatics.Count > 0;
            bool area = map != null && !View.Area.IsEmpty;
            foreach (ToolStripItem i in new ToolStripItem[] { tsbZup, tsbZdown, tsbZup5, tsbZdown5, tsbNorth, tsbSouth, tsbWest, tsbEast, tsbCopy, tsbCopyeast, tsbCopysouth, tsbDelete, tsbSeethrough, tsbOpaque })
            {
                i.Enabled = sel;
            }
            tsbSame.Enabled = sel && area;
            foreach (ToolStripItem i in new ToolStripItem[] { tsbFill, tsbLandup, tsbLanddown, tsbLandonlyup, tsbLandonlydown, tsbSmooth, tsbRemember, tsbPopulation, tsbApply, tsbHeightprofile, tsbExample })
            {
                i.Enabled = area;
            }
            tsbLearn.Enabled = map != null && _before != null;
            tsbApplymap.Enabled = map != null;
            tsbUndo.Enabled = map != null && map.CanUndo;
            tsbRedo.Enabled = map != null && map.CanRedo;
            string state = map == null
                ? "Keine CGI-Karte gebaut."
                : $"{(sel ? View.SelectedStatics.Count + " Statics gewählt" : "keine Statics gewählt")} · {(area ? $"Bereich {View.Area.Width}×{View.Area.Height}" : "kein Bereich")}";
            if (state != _lastState)
            {
                _lastState = state;
                Text = "Schnellleiste – " + state;
            }
        }

        private string _lastState;

        private bool _syncing;

        private static readonly int[] Steps = { 1, 2, 3, 4, 5, 10, 15, 20 };

        private void Combo_Changed(object sender, EventArgs e)
        {
            if (_syncing || View == null)
            {
                return;
            }
            if (sender == cmbRadius && cmbRadius.SelectedIndex >= 0)
            {
                if (_host.SetRadius != null)
                {
                    _host.SetRadius(cmbRadius.SelectedIndex);
                }
                else
                {
                    View.LandRadius = cmbRadius.SelectedIndex;
                }
                Say($"Pinsel-Radius {cmbRadius.SelectedIndex}.");
            }
            else if (sender == cmbLight && cmbLight.SelectedIndex >= 0)
            {
                View.LightModel = (TerrainLight)cmbLight.SelectedIndex;
                View.Refresh(true);
                SavePlacement();
                Say(View.LightModel == TerrainLight.Off
                    ? "Licht aus: schräge Kacheln behalten die Helligkeit der Textur (nur Ansicht)."
                    : $"Licht wie CentrED# ({(View.LightModel == TerrainLight.ClassicUO ? "ClassicUO" : "Original-Client")}): je Ecke, nur auf Texturen, von Süden und oben.");
            }
            else if (sender == cmbLightlevel && cmbLightlevel.SelectedIndex >= 0)
            {
                View.GlobalLightLevel = 30 - cmbLightlevel.SelectedIndex;
                View.Invalidate();
                SavePlacement();
                Say($"Lichtstärke {View.GlobalLightLevel} (30 = Tag).");
            }
            else if (sender == cmbStep && cmbStep.SelectedIndex >= 0)
            {
                View.EvenStep = Steps[cmbStep.SelectedIndex];
                SavePlacement();
                Say($"Stufe {View.EvenStep}: ein Strich senkt / hebt um {View.EvenStep} Z.");
            }
            if (ActiveForm == this)
            {
                Owner?.Activate();
            }
            View.Focus();
        }

        private void Item_Click(object sender, EventArgs e)
        {
            if (sender is ToolStripItem item && item.Tag is string key)
            {
                Run(key);
            }
        }

        /// <summary>The action of a button (by its key / Tag).</summary>
        public void Run(string key)
        {
            if (View == null)
            {
                return;
            }
            try
            {
                switch (key)
                {
                    case "save":
                        if (_host.Save?.Invoke() == true)
                        {
                            Say("Karte gespeichert.");
                        }
                        break;
                    case "artsave":
                        if (MessageBox.Show(this, "art.mul / artidx.mul und tiledata.mul in den Ausgabe-Ordner schreiben?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            Cursor = Cursors.WaitCursor;
                            try
                            {
                                Say("Grafiken gespeichert in " + WfSeeThrough.SaveFiles());
                            }
                            finally
                            {
                                Cursor = Cursors.Default;
                            }
                        }
                        break;
                    case "undo": View.Undo(); break;
                    case "redo": View.Redo(); break;
                    case "select": _host.SelectTool(IsoTool.Select); Say("Werkzeug Auswählen."); break;
                    case "zup": View.MoveSelection(0, 0, 1, false); break;
                    case "zdown": View.MoveSelection(0, 0, -1, false); break;
                    case "zup5": View.MoveSelection(0, 0, 5, false); break;
                    case "zdown5": View.MoveSelection(0, 0, -5, false); break;
                    case "north": View.MoveSelection(0, -1, 0, false); break;
                    case "south": View.MoveSelection(0, 1, 0, false); break;
                    case "west": View.MoveSelection(-1, 0, 0, false); break;
                    case "east": View.MoveSelection(1, 0, 0, false); break;
                    case "copy": View.CopySelection(); Say("Kopiert – 'Einfügen' und in die Karte klicken."); break;
                    case "paste": View.BeginPaste(); break;
                    case "copyeast": View.MoveSelection(1, 0, 0, true); break;
                    case "copysouth": View.MoveSelection(0, 1, 0, true); break;
                    case "delete": View.DeleteSelection(); break;
                    case "same": View.SelectSameInArea(); break;
                    case "seethrough": SeeThrough(true); break;
                    case "opaque": SeeThrough(false); break;
                    case "eye": View.ShowStatics = tsbEye.Checked; View.Refresh(true); break;
                    case "waterview": View.TranslucentWater = tsbWaterview.Checked; View.Refresh(true); break;
                    case "itemcatalog": _host.PickItem?.Invoke(); break;
                    case "landcurrent":
                    case "landcatalog": _host.PickLand?.Invoke(); break;
                    case "picker":
                        _host.SelectTool(IsoTool.Select);
                        _pickLand = true;
                        Say("Pipette: in die Karte klicken – Textur und Höhe dort werden übernommen, danach malst du gleich damit (Rechtsklick beim Malen = wieder Pipette).");
                        break;
                    case "brushdown":
                    case "brushup":
                    case "brushlevel":
                        _host.SelectTool(key == "brushdown" ? IsoTool.EvenLower : key == "brushup" ? IsoTool.EvenRaise : IsoTool.EvenLevel);
                        Say(key == "brushlevel"
                            ? $"Ebnen, Radius {View.LandRadius}: Strich auf der Kachel mit der gewünschten Höhe beginnen."
                            : $"Gleichmäßig {(key == "brushdown" ? "senken" : "heben")}, Radius {View.LandRadius}, Stufe {View.EvenStep}: klicken oder ziehen, gedrückt halten = weitere Stufe.");
                        break;
                    case "staticsmove": View.EvenMoveStatics = tsbStaticsmove.Checked; SavePlacement(); break;
                    case "repeat": View.EvenRepeat = tsbRepeat.Checked; SavePlacement(); break;
                    case "heightprofile": LearnHeightProfile(); break;
                    case "osicoast": OsiCoast(); break;
                    case "osisettings": OsiSettings(); break;
                    case "coastcheck": CoastCheck(); break;
                    case "coastregions": CoastRegions(); break;
                    case "rings": RingSettings(); break;
                    case "alwaystex": View.AlwaysTextures = tsbAlwaystex.Checked; View.Refresh(true); SavePlacement(); Say(tsbAlwaystex.Checked ? "Immer Textur: auch flache Kacheln mit Textur – einheitliches Bild (nur Ansicht; der Client zeichnet flache Kacheln mit dem Kachelbild)." : "Wie der Client: flache Kacheln mit Kachelbild, schräge mit Textur."); break;
                    case "texreplace": ReplaceTexture(); break;
                    case "waterswitch": SwitchWater(); break;
                    case "ringsapply": ApplyRings(); break;
                    case "watertwins": WaterTwins(); break;
                    case "example": SaveExample(); break;
                    case "examplefolder":
                        Directory.CreateDirectory(WfExamples.Folder);
                        Process.Start(new ProcessStartInfo { FileName = WfExamples.Folder, UseShellExecute = true });
                        break;
                    case "landset": _host.SelectTool(IsoTool.LandSet); Say($"Textur {View.PlaceLandId:x4} malen."); break;
                    case "fill": View.FillArea(new[] { View.PlaceLandId }, View.PlaceLandId.ToString("x4")); break;
                    case "area": _host.SelectTool(IsoTool.Area); Say("Bereich aufziehen."); break;
                    case "landup": View.RaiseArea(1); break;
                    case "landdown": View.RaiseArea(-1); break;
                    case "landonlyup": View.RaiseAreaLandOnly(1); break;
                    case "landonlydown": View.RaiseAreaLandOnly(-1); break;
                    case "smooth": View.SmoothArea(); break;
                    case "remember": Remember(); break;
                    case "learn": LearnCorrection(); break;
                    case "population": LearnPopulation(); break;
                    case "apply": Apply(false); break;
                    case "applymap": Apply(true); break;
                    case "active": ToggleActive(); break;
                    case "follow": SavePlacement(); break;
                    case "marks": View.ClearAutoMarks(); Say("Markierungen entfernt."); break;
                    case "export": Export(); break;
                    case "folder":
                        Directory.CreateDirectory(WfProject.Folder);
                        Process.Start(new ProcessStartInfo { FileName = WfProject.Folder, UseShellExecute = true });
                        break;
                    case "deletepattern": DeletePattern(); break;
                }
            }
            catch (Exception ex)
            {
                Say("Fehler: " + ex.Message);
            }
            if (key != "folder" && key != "export" && key != "examplefolder")
            {
                // back to the map (keys like Entf / Strg+Z go to the map again)
                if (ActiveForm == this)
                {
                    Owner?.Activate();
                }
                View.Focus();
            }
            SyncState();
        }

        private void View_MouseDown(object sender, MouseEventArgs e)
        {
            if (!_pickLand || e.Button != MouseButtons.Left || View.MapShown == null)
            {
                return;
            }
            _pickLand = false;
            Point t = View.TileAt(e.Location);
            if (!View.MapShown.InBounds(t.X, t.Y))
            {
                return;
            }
            ushort id = View.MapShown.LandId(t.X, t.Y);
            int z = View.MapShown.LandZ(t.X, t.Y);
            _host.SetLand?.Invoke(id, z);
            Say($"Textur aufgenommen: {id:x4} {UoArtCache.LandName(id)}, Höhe {z} bei ({t.X}, {t.Y}) – jetzt malen (Rechtsklick = wieder Pipette).");
        }

        // ------------------------------------------------------------------ see-through

        private void SeeThrough(bool on)
        {
            if (View.SelectedStatics.Count == 0)
            {
                Say("Erst die Statics wählen, die durchsichtig werden sollen (Werkzeug Auswählen, Strg = mehrere, oder 'Gleiche im Bereich').");
                return;
            }
            var notes = new List<string>();
            int Map(ushort id)
            {
                if (!on)
                {
                    return WfSeeThrough.OriginalOf(id);
                }
                int twin = WfSeeThrough.TwinOf(id, out string note);
                if (note != null && !notes.Contains(note))
                {
                    notes.Add(note);
                }
                return twin;
            }
            int n = View.ReplaceSelectionIds(Map, on ? "Durchsichtig" : "Wieder deckend");
            string extra = notes.Count > 0 ? " " + string.Join(" ", notes) : string.Empty;
            if (WfSeeThrough.Unsaved)
            {
                extra += " Danach 'Grafiken speichern' (art + tiledata) und die Karte speichern.";
            }
            Say($"{(on ? "Durchsichtig" : "Deckend")}: {n} Statics.{extra}");
        }

        // ------------------------------------------------------------------ patterns

        private void FillPatterns(string select = null)
        {
            cmbAuto.Items.Clear();
            foreach (WfAutoItem item in WfAutomation.All())
            {
                cmbAuto.Items.Add(item);
            }
            if (cmbAuto.Items.Count == 0)
            {
                return;
            }
            int at = select == null ? -1 : cmbAuto.Items.Cast<WfAutoItem>().ToList().FindIndex(i => string.Equals(i.File, select, StringComparison.OrdinalIgnoreCase));
            cmbAuto.SelectedIndex = at >= 0 ? at : cmbAuto.Items.Count - 1;
        }

        private void Remember()
        {
            MapData map = View.MapShown;
            if (map == null || View.Area.IsEmpty)
            {
                Say("Erst mit 'Bereich' ein Stück markieren (z. B. ein Küstenstück), dann 'Vorher merken'.");
                return;
            }
            _before = WfCorrection.Snapshot(map, View.Area);
            _beforeArea = View.Area;
            Say($"Gemerkt: {_beforeArea.Width}×{_beforeArea.Height} ab ({_beforeArea.X}, {_beforeArea.Y}). Jetzt von Hand korrigieren, dann '2 Korrektur lernen'.");
        }

        private void LearnCorrection()
        {
            MapData map = View.MapShown;
            if (map == null || _before == null)
            {
                Say("Erst '1 Vorher merken'.");
                return;
            }
            string name = Ask("Name der Korrektur (z. B. 'Küste Sand Wasserkante')", "Korrektur " + DateTime.Now.ToString("HHmm"));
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
            p.Source = $"{Path.GetFileName(map.Source)} {_beforeArea.X},{_beforeArea.Y} {_beforeArea.Width}×{_beforeArea.Height}";
            string file = p.Save();
            FillPatterns(file);
            Say($"Korrektur gelernt: {report}. Datei {Path.GetFileName(file)}");
        }

        private void LearnPopulation()
        {
            MapData map = View.MapShown;
            if (map == null || View.Area.IsEmpty)
            {
                Say("Erst einen Bereich markieren, der so aussieht, wie es werden soll (z. B. ein Stück Wald).");
                return;
            }
            string name = Ask("Name der Besetzung (z. B. 'Dschungel dicht', 'Strand Treibgut')", "Besetzung " + DateTime.Now.ToString("HHmm"));
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            WfPopulationPattern p = WfPopulation.Learn(map, View.Area, name, out string report);
            if (p.Rules.Count == 0)
            {
                Say("Im Bereich stehen keine Statics (außer Wasser) – nichts zu lernen.");
                return;
            }
            p.Source = $"{Path.GetFileName(map.Source)} {View.Area.X},{View.Area.Y} {View.Area.Width}×{View.Area.Height}";
            string file = p.Save();
            FillPatterns(file);
            Say($"Besetzung gelernt: {report}. Angewendet wird sie nur auf leere Tiles mit derselben Textur.");
        }

        private string _coastStyle = "Caeri-High";

        private void OsiCoast()
        {
            MapData map = View.MapShown;
            if (map == null)
            {
                Say("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            Rectangle area = Selection(map, out bool whole);
            CoastRegionSet regions = Regions();
            if (regions != null && regions.Regions.Count > 0)
            {
                // mixed styles: every coast region with its own style, the rest with the default style
                if (whole && MessageBox.Show(this, $"Kein Bereich / keine Region markiert – die Küste auf der ganzen Karte bauen?\n\n{regions.Regions.Count} Küsten-Bereich(e) mit eigenem Stil, alles andere mit '{_coastStyle}'.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }
                BuildCoast(area, false);
                return;
            }
            if (whole && MessageBox.Show(this, $"Kein Bereich / keine Region markiert – die Küste (Stil '{_coastStyle}') auf der ganzen Karte bauen?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
            CoastStyle style = CoastStyle.Load(_coastStyle);
            if (style == null)
            {
                Say($"Küsten-Stil '{_coastStyle}' nicht gefunden (DragonData\\Kuesten). Unter 'Küsten-Stil' einen wählen.");
                return;
            }
            Cursor = Cursors.WaitCursor;
            (List<StaticChange> statics, List<LandChange> land, int tiles, string report) plan;
            try
            {
                RingProfile ring = string.IsNullOrWhiteSpace(style.LandRings) ? null : RingProfile.Load(style.LandRings);
                if (ring != null)
                {
                    // the land rings of the style first (wedge to the sea), the water stays at the height behind the rings
                    ring.Mode = RingMode.CoastLand;
                    // the water as the coast sees it: an already built shore counts as land (else the rings move inland with every build)
                    var r = ring.Plan(map, area, View.Mask, CoastBuilder.WaterMask(map, area, new[] { style }));
                    View.ApplyChanges(r.statics, r.land, r.report);
                }
                plan = CoastBuilder.Plan(map, area, style);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            string message = $"Küste: {plan.report}. Strg+Z nimmt alles zurück.";
            if (tsbFollow.Checked)
            {
                Say("Küste läuft durch den Bereich …");
                View.ApplyStepwise(plan.statics, plan.land, area, whole || area.Width > 60 || area.Height > 60, message, () => Say(message));
                return;
            }
            var marks = new HashSet<int>(plan.statics.Select(c => c.Before ?? c.After).Select(s => s.Y * map.Width + s.X).Concat(plan.land.Select(l => l.Index)));
            View.ApplyChanges(plan.statics, plan.land, message);
            View.SetAutoMarks(marks);
            Say(message);
        }

        /// <summary>The selection: the drawn region (lasso / magic wand, its bounding box – the map only changes inside it) or the marked rectangle; else the whole map.</summary>
        private Rectangle Selection(MapData map, out bool whole)
        {
            whole = false;
            HashSet<int> mask = View.Mask;
            if (mask != null && mask.Count > 0)
            {
                int minX = mask.Min(i => i % map.Width), maxX = mask.Max(i => i % map.Width), minY = mask.Min(i => i / map.Width), maxY = mask.Max(i => i / map.Width);
                return Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
            }
            if (!View.Area.IsEmpty)
            {
                return View.Area;
            }
            whole = true;
            return new Rectangle(0, 0, map.Width, map.Height);
        }

        private string _ringProfile = "Kueste-Keil";

        /// <summary>
        /// All water statics of the selection (drawn region / marked area, else the whole map) to their see-through copies and back,
        /// one click, one undo step. Missing copies are made in memory (art + tiledata); the CGI view shows it at once. Only the client
        /// needs 'Grafiken speichern' + saving the map.
        /// </summary>
        private void SwitchWater()
        {
            MapData map = View.MapShown;
            if (map == null)
            {
                Say("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            Rectangle area = Selection(map, out bool whole);
            HashSet<int> mask = View.Mask;
            bool IsWater(ushort id)
            {
                int o = WfSeeThrough.OriginalOfSafe(id);
                return (o >= 0x1796 && o <= 0x17B2) || UoArtCache.ItemIsWet(id);
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                var water = new List<StaticItem>();
                foreach (StaticItem st in whole ? map.AllStatics() : Enumerable.Range(area.Top, area.Height).SelectMany(y => Enumerable.Range(area.Left, area.Width).SelectMany(x => map.StaticsAt(x, y))))
                {
                    if ((mask == null || mask.Contains(st.Y * map.Width + st.X)) && IsWater(st.Id))
                    {
                        water.Add(st);
                    }
                }
                if (water.Count == 0)
                {
                    Say("Keine Wasser-Statics in der Auswahl.");
                    return;
                }
                // majority already see-through → back to opaque, else → see-through
                int clear = water.Count(st => UoArtCache.IsTranslucent(st.Id));
                bool toClear = clear * 2 < water.Count;
                var map2 = new Dictionary<ushort, ushort>();
                var notes = new List<string>();
                foreach (ushort id in water.Select(st => st.Id).Distinct())
                {
                    if (toClear)
                    {
                        string note = null;
                        int twin = UoArtCache.IsTranslucent(id) ? id : WfSeeThrough.TwinOf(id, out note);
                        if (note != null && twin < 0 && !notes.Contains(note))
                        {
                            notes.Add(note);
                        }
                        if (twin >= 0)
                        {
                            map2[id] = (ushort)twin;
                        }
                    }
                    else
                    {
                        map2[id] = (ushort)WfSeeThrough.OriginalOfSafe(id);
                    }
                }
                var changes = water.Where(st => map2.TryGetValue(st.Id, out ushort to) && to != st.Id)
                                   .Select(st => MapData.Modify(st, a => a.Id = map2[st.Id])).ToList();
                string msg = (toClear ? $"Wasser durchsichtig: {changes.Count:N0} Statics" : $"Wasser wieder deckend: {changes.Count:N0} Statics") +
                             (whole ? " (ganze Karte)" : " (Auswahl)") + ". Strg+Z nimmt es zurück." +
                             (toClear && WfSeeThrough.Unsaved ? " Für den Client: 'Grafiken speichern' und die Karte speichern." : string.Empty) +
                             (notes.Count > 0 ? " " + string.Join(" ", notes) : string.Empty);
                View.ApplyChanges(changes, null, msg);
                Say(msg);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Replaces land tiles (a list of ids, e.g. all sand variants) by the current texture – in the selection or on the whole map.</summary>
        private void ReplaceTexture()
        {
            MapData map = View.MapShown;
            if (map == null)
            {
                Say("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            ushort target = View.PlaceLandId;
            Rectangle sel = Selection(map, out bool whole);
            // suggestion for 'from': the tiles of the selection with the same name as the current texture (its variants)
            string name = UoArtCache.LandName(target) ?? string.Empty;
            var variants = new SortedSet<ushort>();
            for (int y = sel.Top; y < sel.Bottom && variants.Count < 64; y++)
            {
                for (int x = sel.Left; x < sel.Right; x++)
                {
                    ushort id = map.LandId(x, y);
                    if (id != target && name.Length > 0 && string.Equals(UoArtCache.LandName(id), name, StringComparison.OrdinalIgnoreCase))
                    {
                        variants.Add(id);
                    }
                }
            }
            using (var f = new Form { Text = "Textur ersetzen", Width = 520, Height = 230, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var l1 = new Label { Text = "Von (Land-IDs hex, Bereiche mit '-'):", Left = 10, Top = 12, Width = 480 };
                var from = new TextBox { Left = 10, Top = 32, Width = 480, Text = string.Join(" ", variants.Select(v => v.ToString("x4"))) };
                var l2 = new Label { Text = $"Nach: {target:x4} {name} (aktuelle Textur – mit Pipette / Katalog wählen)", Left = 10, Top = 62, Width = 480 };
                var all = new CheckBox { Text = whole ? "ganze Karte (keine Auswahl)" : "ganze Karte statt Auswahl", Left = 10, Top = 88, Width = 300, Checked = whole, Enabled = !whole };
                var ok = new Button { Text = "Ersetzen", DialogResult = DialogResult.OK, Left = 320, Top = 140, Width = 85 };
                var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 410, Top = 140, Width = 80 };
                f.Controls.AddRange(new Control[] { l1, from, l2, all, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                var ids = new HashSet<ushort>(CoastBuilder.ParseRange(from.Text));
                ids.Remove(target);
                if (ids.Count == 0)
                {
                    Say("Keine Land-IDs bei 'Von'.");
                    return;
                }
                Rectangle area = all.Checked ? new Rectangle(0, 0, map.Width, map.Height) : sel;
                var land = new List<LandChange>();
                for (int y = area.Top; y < area.Bottom; y++)
                {
                    for (int x = area.Left; x < area.Right; x++)
                    {
                        int i = y * map.Width + x;
                        if (ids.Contains(map.Tiles[i]))
                        {
                            land.Add(new LandChange { Index = i, OldId = map.Tiles[i], OldZ = map.Z[i], NewId = target, NewZ = map.Z[i] });
                        }
                    }
                }
                string msg = $"Textur ersetzt: {land.Count:N0} Kacheln ({string.Join(" ", ids.Take(8).Select(v => v.ToString("x4")))}{(ids.Count > 8 ? " …" : string.Empty)} → {target:x4}). Strg+Z nimmt es zurück.";
                View.ApplyChanges(null, land, msg);
                View.SetAutoMarks(land.Select(l => l.Index));
                Say(msg);
            }
        }

        /// <summary>Applies the chosen ring profile to the drawn region / marked area.</summary>
        private void ApplyRings(RingProfile profile = null)
        {
            MapData map = View.MapShown;
            if (map == null)
            {
                Say("Erst eine CGI-Karte bauen oder laden.");
                return;
            }
            profile ??= RingProfile.Load(_ringProfile);
            if (profile == null)
            {
                Say($"Ring-Profil '{_ringProfile}' nicht gefunden (DragonData\\Ringprofile).");
                return;
            }
            Rectangle area = Selection(map, out bool whole);
            if (whole && MessageBox.Show(this, $"Kein Bereich / keine Region markiert – das Ring-Profil '{profile.Name}' auf der ganzen Karte anwenden?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
            var plan = profile.Plan(map, area, View.Mask);
            string message = plan.report + ". Strg+Z nimmt es zurück. Danach 'Küste bauen', damit die Wasser-Statics wieder passen.";
            if (tsbFollow.Checked)
            {
                View.ApplyStepwise(plan.statics, plan.land, area, whole || area.Width > 60 || area.Height > 60, message, () => Say(message));
                return;
            }
            View.ApplyChanges(plan.statics, plan.land, message);
            View.SetAutoMarks(plan.land.Select(l => l.Index));
            Say(message);
        }

        /// <summary>Ring profiles: choose, edit, apply, save, save as.</summary>
        private void RingSettings()
        {
            using (var f = new Form { Text = "Ring-Profil (DragonData\\Ringprofile)", Width = 620, Height = 600, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false })
            {
                var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 6, 6, 0) };
                var combo = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
                top.Controls.AddRange(new Control[] { new Label { Text = "Profil:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) }, combo });
                var grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false };
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
                var close = new Button { Text = "Schließen", DialogResult = DialogResult.Cancel, Width = 90 };
                var apply = new Button { Text = "Auf Auswahl anwenden", Width = 150 };
                var save = new Button { Text = "Speichern", Width = 90 };
                var saveAs = new Button { Text = "Speichern als …", Width = 120 };
                bar.Controls.AddRange(new Control[] { close, apply, save, saveAs });
                f.Controls.Add(grid);
                f.Controls.Add(top);
                f.Controls.Add(bar);
                f.CancelButton = close;
                RingProfile current = null;
                void Fill(string select)
                {
                    combo.Items.Clear();
                    foreach (string n in RingProfile.Names())
                    {
                        combo.Items.Add(n);
                    }
                    int at = combo.Items.IndexOf(select);
                    combo.SelectedIndex = at >= 0 ? at : (combo.Items.Count > 0 ? 0 : -1);
                }
                combo.SelectedIndexChanged += (s2, e2) =>
                {
                    current = combo.SelectedItem is string n ? RingProfile.Load(n) : null;
                    grid.SelectedObject = current;
                    if (current != null)
                    {
                        _ringProfile = (string)combo.SelectedItem;
                        SavePlacement();
                    }
                };
                apply.Click += (s2, e2) =>
                {
                    if (current != null)
                    {
                        ApplyRings(current);
                    }
                };
                save.Click += (s2, e2) =>
                {
                    if (current != null)
                    {
                        current.Name = (string)combo.SelectedItem;
                        Say("Ring-Profil gespeichert: " + current.Save());
                    }
                };
                saveAs.Click += (s2, e2) =>
                {
                    string name = Ask("Name des neuen Ring-Profils (z. B. 'Berg-steil')", (current?.Name ?? "Ringe") + "-neu");
                    if (current == null || string.IsNullOrWhiteSpace(name))
                    {
                        return;
                    }
                    current.Name = name.Trim().Replace(' ', '_');
                    current.Save();
                    Fill(current.Name);
                    Say("Neues Ring-Profil: " + current.Name);
                };
                Fill(_ringProfile);
                f.ShowDialog(this);
            }
        }

        /// <summary>Checks the coast of the marked area / the whole map against the chosen style and marks the problem cells.</summary>
        private void CoastCheck()
        {
            MapData map = View.MapShown;
            CoastStyle style = CoastStyle.Load(_coastStyle);
            if (map == null || style == null)
            {
                Say(map == null ? "Erst eine CGI-Karte bauen oder laden." : $"Küsten-Stil '{_coastStyle}' nicht gefunden.");
                return;
            }
            Rectangle area = Selection(map, out _);
            CoastRegionSet regions = Regions();
            bool mixed = regions != null && regions.Regions.Count > 0;
            Cursor = Cursors.WaitCursor;
            try
            {
                if (mixed)
                {
                    regions.DefaultStyle = _coastStyle;
                }
                var v = mixed ? regions.Verify(map, area) : CoastBuilder.Verify(map, area, style);
                int total = v.problems.Values.Sum();
                View.SetAutoMarks(v.where.Values.SelectMany(l => l).Select(pt => pt.Y * map.Width + pt.X));
                Say(total == 0
                    ? (mixed ? $"Küste mit {regions.Regions.Count} Küsten-Bereich(en) + Standard '{_coastStyle}': jede Kachel nach dem Stil ihres Bereichs – alles nach den Regeln." : $"Küste nach Stil '{style.Name}': {v.shore} Uferkacheln, {v.water} Meer-Kacheln – alles nach den Regeln.")
                    : $"Küste: {total} Probleme – " + string.Join(", ", v.problems.OrderByDescending(k => k.Value).Select(k => $"{k.Key} ×{k.Value}")) + " (magenta markiert; 'Küste bauen' behebt sie).");
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        /// <summary>Coast styles: choose, edit, save, save as a new form.</summary>
        private void OsiSettings()
        {
            using (var f = new Form { Text = "Küsten-Stil (DragonData\\Kuesten)", Width = 1240, Height = 720, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false })
            {
                var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 6, 6, 0) };
                var combo = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
                var lbl = new Label { Text = "Stil:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
                top.Controls.AddRange(new Control[] { lbl, combo });
                var grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false };
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
                var close = new Button { Text = "Schließen", DialogResult = DialogResult.Cancel, Width = 90 };
                var use = new Button { Text = "Verwenden", DialogResult = DialogResult.OK, Width = 90 };
                var save = new Button { Text = "Speichern", Width = 90 };
                var saveAs = new Button { Text = "Speichern als …", Width = 120 };
                var forArea = new Button { Text = "Für markierten Bereich", Width = 150 };
                bar.Controls.AddRange(new Control[] { close, use, save, saveAs, forArea });
                new ToolTip().SetToolTip(forArea, "Der in der Karte markierte Bereich (z. B. ein Strand oder eine Insel) bekommt diesen Stil – der Rest behält den Standard-Stil (Stile mischen, siehe 'Küsten-Bereiche').");
                // left: choice + settings; right: test island, cross section and what the style does
                var left = new Panel { Dock = DockStyle.Left, Width = 600 };
                var info = new WfCoastStyleInfo { Dock = DockStyle.Fill };
                left.Controls.Add(grid);
                left.Controls.Add(top);
                left.Controls.Add(bar);
                f.Controls.Add(info);
                f.Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 });
                f.Controls.Add(left);
                f.CancelButton = close;
                CoastStyle current = null;
                void Fill(string select)
                {
                    combo.Items.Clear();
                    foreach (string n in CoastStyle.Names())
                    {
                        combo.Items.Add(n);
                    }
                    int at = combo.Items.IndexOf(select);
                    combo.SelectedIndex = at >= 0 ? at : (combo.Items.Count > 0 ? 0 : -1);
                }
                combo.SelectedIndexChanged += (s, e) =>
                {
                    current = combo.SelectedItem is string n ? CoastStyle.Load(n) : null;
                    grid.SelectedObject = current;
                    f.Cursor = Cursors.WaitCursor;
                    info.ShowStyle(current, combo.SelectedItem as string);
                    f.Cursor = Cursors.Default;
                };
                // a changed value shows at once on the test island (saved only with 'Speichern')
                grid.PropertyValueChanged += (s, e) => info.ShowStyle(current, combo.SelectedItem as string);
                forArea.Click += (s, e) =>
                {
                    Rectangle? m = Marked();
                    CoastRegionSet set = Regions();
                    if (set == null || !(combo.SelectedItem is string n))
                    {
                        return;
                    }
                    if (!m.HasValue)
                    {
                        MessageBox.Show(f, "Erst in der Karte einen Bereich markieren (Werkzeug 'Bereich' aufziehen, oder Lasso / Zauberstab).", f.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    set.Regions.Add(new CoastRegion { Area = m.Value, Style = n });
                    SaveRegions();
                    ShowRegionFrames();
                    _regionsForm?.Fill();
                    Say($"Küsten-Bereich {m.Value.Width} × {m.Value.Height} bei ({m.Value.X}, {m.Value.Y}) bekommt den Stil '{n}' – 'Küste bauen' setzt ihn um. Alle Bereiche: Knopf 'Küsten-Bereiche'.");
                };
                save.Click += (s, e) =>
                {
                    if (current != null)
                    {
                        current.Name = (string)combo.SelectedItem;
                        Say("Küsten-Stil gespeichert: " + current.Save());
                    }
                };
                saveAs.Click += (s, e) =>
                {
                    string name = Ask("Name der neuen Küstenform (z. B. 'Kueste-Fels-steil')", (current?.Name ?? "Kueste") + "-neu");
                    if (current == null || string.IsNullOrWhiteSpace(name))
                    {
                        return;
                    }
                    current.Name = name.Trim().Replace(' ', '_');
                    current.Save();
                    Fill(current.Name);
                    Say("Neue Küstenform angelegt: " + current.Name);
                };
                Fill(_coastStyle);
                if (f.ShowDialog(this) == DialogResult.OK && combo.SelectedItem is string chosen)
                {
                    _coastStyle = chosen;
                    SavePlacement();
                    DefaultStyleChanged();
                    Say($"Küsten-Stil '{chosen}' wird verwendet (Schnellleiste; mit Küsten-Bereichen: Standard für den Rest der Karte). Für Dragon-Bau / WorldForge: Einstellung 'Küsten-Stil'.");
                }
            }
        }

        private void WaterTwins()
        {
            if (MessageBox.Show(this, "Für alle Wasser-Statics 1797–17ac durchsichtige Kopien anlegen (Art + TileData, Flag Translucent)?\n\nDanach 'Grafiken speichern', damit der Client sie hat.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
            var notes = new List<string>();
            int made = WfSeeThrough.EnsureTwins(Enumerable.Range(0x1797, 0x17AC - 0x1797 + 1), notes);
            Say($"Wasser-Kopien: {made} neu angelegt." + (notes.Count > 0 ? " " + string.Join(" ", notes.Distinct()) : string.Empty) +
                (WfSeeThrough.Unsaved ? " Jetzt 'Grafiken speichern'. Die OSI-Küste setzt ab jetzt die durchsichtigen Kopien." : string.Empty));
        }

        private void LearnHeightProfile()
        {
            MapData map = View.MapShown;
            if (map == null || View.Area.IsEmpty)
            {
                Say("Erst eine von Hand gebaute Küste mit 'Bereich' markieren (Wasser und Land mit drin).");
                return;
            }
            string name = Ask("Name des Höhenprofils (z. B. 'Kueste Sand flach')", "Hoehenprofil " + DateTime.Now.ToString("HHmm"));
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            WfHeightPattern p = WfHeightProfile.Learn(map, View.Area, name, out string report);
            if (p.Rows.Count == 0)
            {
                Say("Im Bereich gibt es kein Ufer (Land neben Wasser / Wasser-Statics) – nichts zu lernen.");
                return;
            }
            p.Source = $"{Path.GetFileName(map.Source)} {View.Area.X},{View.Area.Y} {View.Area.Width}×{View.Area.Height}";
            string file = p.Save();
            FillPatterns(file);
            Say("Höhenprofil gelernt: " + report);
        }

        private void SaveExample()
        {
            MapData map = View.MapShown;
            if (map == null || View.Area.IsEmpty)
            {
                Say("Erst den Bereich markieren, der als Beispiel dienen soll.");
                return;
            }
            using (var f = new Form { Text = "Beispiel speichern", Width = 560, Height = 330, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var lCat = new Label { Text = "Kategorie (Unterordner):", Left = 10, Top = 12, Width = 160 };
                var cat = new ComboBox { Left = 175, Top = 9, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
                cat.Items.AddRange(WfExamples.Categories);
                cat.SelectedIndex = 0;
                var lName = new Label { Text = "Name (Art_Merkmal):", Left = 10, Top = 44, Width = 160 };
                var name = new TextBox { Left = 175, Top = 41, Width = 355, Text = "Sand_flach" };
                var preview = new Label { Left = 175, Top = 68, Width = 355, ForeColor = Color.DimGray };
                var lDesc = new Label { Text = "Beschreibung: was ist hier richtig, was soll automatisch so gemacht werden?", Left = 10, Top = 94, Width = 520 };
                var desc = new TextBox { Left = 10, Top = 116, Width = 520, Height = 120, Multiline = true, ScrollBars = ScrollBars.Vertical };
                var ok = new Button { Text = "Speichern", DialogResult = DialogResult.OK, Left = 350, Top = 248, Width = 85 };
                var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 445, Top = 248, Width = 85 };
                void UpdatePreview() => preview.Text = $"→ Beispiele\\{cat.SelectedItem}\\{WfExamples.NextName((string)cat.SelectedItem, name.Text)}";
                cat.SelectedIndexChanged += (s, e) => UpdatePreview();
                name.TextChanged += (s, e) => UpdatePreview();
                UpdatePreview();
                f.Controls.AddRange(new Control[] { lCat, cat, lName, name, preview, lDesc, desc, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                string category = (string)cat.SelectedItem;
                string folderName = WfExamples.NextName(category, name.Text);
                Cursor = Cursors.WaitCursor;
                try
                {
                    string folder = WfExamples.Save(map, View.Area, category, folderName, desc.Text, out string report);
                    Say($"Beispiel gespeichert: {category}\\{folderName} ({report}). Ordner: {folder}");
                }
                finally
                {
                    Cursor = Cursors.Default;
                }
            }
        }

        private void Apply(bool wholeMap)
        {
            MapData map = View.MapShown;
            if (map == null || !(cmbAuto.SelectedItem is WfAutoItem item))
            {
                Say("Kein Muster gewählt.");
                return;
            }
            Rectangle area = wholeMap ? new Rectangle(0, 0, map.Width, map.Height) : View.Area;
            if (area.IsEmpty)
            {
                Say("Erst einen Bereich markieren (oder 'Auf ganze Karte').");
                return;
            }
            Cursor = Cursors.WaitCursor;
            (List<StaticChange> statics, List<LandChange> land, int tiles, string name) plan;
            try
            {
                plan = WfAutomation.Plan(item, map, area, Environment.TickCount);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            string message = $"'{plan.name}': {plan.tiles} Tiles angepasst ({plan.statics.Count} Static-Änderungen, {plan.land.Count} Land). Strg+Z nimmt alles zurück.";
            if (tsbFollow.Checked)
            {
                Say($"'{plan.name}' läuft durch den Bereich …");
                View.ApplyStepwise(plan.statics, plan.land, area, wholeMap || area.Width > 60 || area.Height > 60, message, () => Say(message));
                return;
            }
            var marks = new HashSet<int>(plan.statics.Select(c => (c.Before ?? c.After)).Select(s => s.Y * map.Width + s.X).Concat(plan.land.Select(l => l.Index)));
            View.ApplyChanges(plan.statics, plan.land, message);
            View.SetAutoMarks(marks);
            Say(message);
        }

        private void ToggleActive()
        {
            if (!(cmbAuto.SelectedItem is WfAutoItem item))
            {
                Say("Kein Muster gewählt.");
                return;
            }
            WfAutomation.SetActive(item, !item.Active);
            FillPatterns(item.File);
            Say(item.Active
                ? $"'{item.Name}' wird jetzt nach jedem Bau einer WorldForge-Karte angewendet (CGI im Studio und Ausschnitte / Selbsttest in WorldForge)."
                : $"'{item.Name}' wird bei WorldForge nicht mehr angewendet.");
        }

        private void Export()
        {
            string zip = WfAutomation.Export();
            Say("Exportiert: " + zip);
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "/select,\"" + zip + "\"", UseShellExecute = true });
            }
            catch (Exception)
            {
                // not on Windows
            }
        }

        private void DeletePattern()
        {
            if (cmbAuto.SelectedItem is WfAutoItem item && MessageBox.Show(this, item.Name + " löschen?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                if (item.Active)
                {
                    WfAutomation.SetActive(item, false);
                }
                File.Delete(item.File);
                FillPatterns();
                Say(item.Name + " gelöscht.");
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

        // ------------------------------------------------------------------ placement

        private bool _loading = true;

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
            // the old narrow bar (version 66) becomes the wide one
            if (p.W < 400 && p.H > 300)
            {
                p.W = 1180;
                p.H = 150;
            }
            Size = new Size(Math.Max(260, p.W), Math.Max(120, p.H));
            tsbFollow.Checked = p.Follow;
            _coastStyle = string.IsNullOrWhiteSpace(p.CoastStyle) ? "Caeri-High" : p.CoastStyle;
            _ringProfile = string.IsNullOrWhiteSpace(p.RingProfile) ? "Kueste-Keil" : p.RingProfile;
            _showRegions = p.ShowCoastRegions;
            View.SlopeLight = 1.0;
            View.LightModel = (TerrainLight)Math.Clamp(p.LightModel, 0, 2);
            View.GlobalLightLevel = Math.Clamp(p.LightLevel, 0, 30);
            _syncing = true;
            cmbLight.SelectedIndex = (int)View.LightModel;
            cmbLightlevel.SelectedIndex = 30 - View.GlobalLightLevel;
            _syncing = false;
            tsbAlwaystex.Checked = View.AlwaysTextures = p.AlwaysTextures;
            tsbStaticsmove.Checked = View.EvenMoveStatics = p.MoveStatics;
            tsbRepeat.Checked = View.EvenRepeat = p.Repeat;
            View.EvenStep = Math.Max(1, p.Step);
            int si = Array.IndexOf(Steps, View.EvenStep);
            _syncing = true;
            cmbStep.SelectedIndex = si < 0 ? 0 : si;
            _syncing = false;
            var pos = new Point(p.X, p.Y);
            bool onScreen = Screen.AllScreens.Any(s => s.WorkingArea.Contains(pos.X + 40, pos.Y + 10));
            Location = p.X >= 0 && onScreen ? pos : new Point(Screen.PrimaryScreen.WorkingArea.Left + 60, Screen.PrimaryScreen.WorkingArea.Top + 60);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _loading = false;
        }

        private void SavePlacement()
        {
            if (_loading || _host == null)
            {
                return;
            }
            try
            {
                Directory.CreateDirectory(WfProject.Folder);
                var p = new Placement { X = Location.X, Y = Location.Y, W = Width, H = Height, Visible = Visible, Follow = tsbFollow.Checked, Step = View?.EvenStep ?? 1, MoveStatics = tsbStaticsmove.Checked, Repeat = tsbRepeat.Checked, CoastStyle = _coastStyle, RingProfile = _ringProfile, LightModel = View == null ? 0 : (int)View.LightModel, LightLevel = View?.GlobalLightLevel ?? 30, AlwaysTextures = tsbAlwaystex.Checked, ShowCoastRegions = _showRegions };
                File.WriteAllText(PlacementFile, JsonSerializer.Serialize(p));
            }
            catch (Exception)
            {
                // not important
            }
        }
    }

    /// <summary>What the quick bar needs from the studio.</summary>
    public sealed class WfQuickBarHost
    {
        public IsoMapView View { get; set; }
        public Action<IsoTool> SelectTool { get; set; }
        public Action<string> Log { get; set; }

        /// <summary>Opens the land catalogue of the studio (the chosen texture goes to the CGI view).</summary>
        public Action PickLand { get; set; }

        /// <summary>Opens the item catalogue of the studio.</summary>
        public Action PickItem { get; set; }

        /// <summary>Sets the texture of the CGI land tools (id list text of the studio).</summary>
        public Action<ushort, int> SetLand { get; set; }

        /// <summary>Sets the brush radius (the old tool bar shows it too as long as it is ≤ 16).</summary>
        public Action<int> SetRadius { get; set; }

        /// <summary>Saves the CGI map (MUL files).</summary>
        public Func<bool> Save { get; set; }
    }
}
