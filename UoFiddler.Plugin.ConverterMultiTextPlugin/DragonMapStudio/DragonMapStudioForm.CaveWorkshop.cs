/***************************************************************************
 *
 *  * Dragon Map Studio – "Höhlen-Werkstatt": everything about caves in one window with pages (tabs) instead of the
 *  *  small folding sections of the side panel. While the window is open, the sections of the tabs "Höhle" and
 *  *  "Stempel" are moved into it – the same controls with all their functions – and come back when it closes.
 *  *  The window can go to any monitor and remembers its place. Pages: Höhlen-Pinsel, Eingang-Pinsel, Höhlen-Stempel,
 *  *  Muster (list + editor), Auswerten & Farben (also "Eingänge sauber nachbauen"), Karten-Editor, Hilfe.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Dialogs;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio
{
    public partial class DragonMapStudioForm
    {
        /// <summary>Sections in the workshop: where they came from (column, position, folded) to put them back.</summary>
        private readonly List<(CollapsibleSection section, Control parent, int index, bool collapsed)> _workshopMoved = new List<(CollapsibleSection, Control, int, bool)>();
        private readonly List<Control> _workshopPlaceholders = new List<Control>();

        private CollapsibleSection SectionByKey(string key) => _sectionKeys.Where(kv => kv.Value == key).Select(kv => kv.Key).FirstOrDefault();

        /// <summary>Opens the workshop (or brings it to the front) on the given page.</summary>
        private void OpenCaveWorkshop(string page)
        {
            OpenCaveWindow(isoView.Tool == IsoTool.CaveEntrance ? IsoTool.CaveEntrance : IsoTool.Cave);
            if (_caveForm != null && !_caveForm.IsDisposed)
            {
                if (page != null)
                {
                    _caveForm.ShowPage(page);
                }
                if (_caveForm.WindowState == FormWindowState.Minimized)
                {
                    _caveForm.WindowState = FormWindowState.Normal;
                }
                _caveForm.Activate();
            }
        }

        /// <summary>Moves the cave / stamp sections of the side panel into the pages of the workshop.</summary>
        private void AdoptCaveSections(CaveToolForm form)
        {
            CollapsibleSection Take(string key)
            {
                CollapsibleSection s = SectionByKey(key);
                if (s?.Parent == null)
                {
                    return null;
                }
                _workshopMoved.Add((s, s.Parent, s.Parent.Controls.GetChildIndex(s), s.Collapsed));
                s.Parent.Controls.Remove(s);
                s.Collapsed = false;
                return s;
            }
            form.AddPage("Höhlen-Pinsel", Take("cave.brush"), Take("cave.tiles"));
            form.AddPage("Eingang-Pinsel", Take("cave.entrance"));
            form.AddPage("Höhlen-Stempel", Take("stamp.preview"), Take("stamp.tool"), Take("stamp.settings"), Take("stamp.view"));
            form.AddPage("Muster-Liste", Take("cave.patterns"), Take("stamp.saved"));
            form.AddPage("Auswerten & Farben", RebuildSection(), Take("stamp.tools"), Take("stamp.tocolor"));
            form.AddPage("Karten-Editor", EditorCaveSection());
            form.AddPage("Protokoll & Quellen", LogSection());
            form.AddPage("Hilfe", Take("cave.help"), Take("stamp.help"));

            // in the side panel: a note where the sections are now
            foreach (TabPage tab in new[] { tabCgiCave, tabCgiStamp })
            {
                Control col = tab.Controls.OfType<FlowLayoutPanel>().FirstOrDefault() ?? (Control)tab;
                var note = new Panel { Width = Math.Max(200, col.ClientSize.Width - 8), Height = 92, BackColor = Color.FromArgb(254, 243, 199), Margin = new Padding(2, 4, 2, 4) };
                var text = new Label
                {
                    Dock = DockStyle.Top, Height = 50, Padding = new Padding(6),
                    Text = L.T("Höhle, Eingang, Stempel und Muster sind gerade in der Höhlen-Werkstatt (eigenes Fenster). Schließen = alles kommt hierher zurück.")
                };
                var show = new Button { Dock = DockStyle.Top, Height = 30, Text = "⧉ " + L.T("Höhlen-Werkstatt zeigen"), FlatStyle = FlatStyle.Flat };
                show.Click += (s, e) => OpenCaveWorkshop(tab == tabCgiStamp ? "Höhlen-Stempel" : null);
                note.Controls.Add(show);
                note.Controls.Add(text);
                col.Controls.Add(note);
                col.Controls.SetChildIndex(note, 0);
                _workshopPlaceholders.Add(note);
            }
        }

        /// <summary>The workshop closes: every section back to its place (and folded as before).</summary>
        private void ReleaseCaveSections()
        {
            foreach (Control c in _workshopPlaceholders)
            {
                c.Parent?.Controls.Remove(c);
                c.Dispose();
            }
            _workshopPlaceholders.Clear();
            foreach ((CollapsibleSection s, Control parent, int index, bool collapsed) in _workshopMoved)
            {
                s.Parent?.Controls.Remove(s);
                parent.Controls.Add(s);
                parent.Controls.SetChildIndex(s, Math.Min(index, parent.Controls.Count - 1));
                s.Width = Math.Max(200, parent.ClientSize.Width - parent.Padding.Horizontal - 2);
                s.Margin = new Padding(3);
                s.Collapsed = collapsed;
            }
            _workshopMoved.Clear();
        }

        /// <summary>Page "Auswerten & Farben": rebuild the entrances of the marked / visible part with the stamp.</summary>
        private Control RebuildSection()
        {
            var s = new CollapsibleSection(L.T("Eingänge sauber nachbauen"), ColCave, 120);
            var text = new Label
            {
                Dock = DockStyle.Top, Height = 62, Padding = new Padding(4),
                Text = L.T("Alle Höhleneingänge im markierten Bereich (ohne Markierung: im sichtbaren Teil der CGI-Ansicht) werden herausgenommen und mit dem Höhlen-Stempel am Bergfuß neu gebaut – z. B. die Eingänge, die aus dem Karten-Editor (Farben) entstanden sind. Ein Rückgängig-Schritt.")
            };
            var go = new Button { Dock = DockStyle.Top, Height = 32, Text = "⟳ " + L.T("Eingänge mit dem Höhlen-Stempel neu bauen"), FlatStyle = FlatStyle.Flat };
            go.Click += (o, e) =>
            {
                if (_cgiMap == null)
                {
                    SetStatus(L.T("Erst eine CGI-Karte laden oder erzeugen."));
                    return;
                }
                ApplyCaveEntranceRules();
                isoView.RebuildEntrances();
            };
            var holes = new Button { Dock = DockStyle.Top, Height = 32, Text = "🩹 " + L.T("Löcher am Eingang schließen (Bereich)"), FlatStyle = FlatStyle.Flat };
            new ToolTip().SetToolTip(holes, L.T("Für Eingänge aus jedem Werkzeug (Pinsel, Karten-Editor, Stempel): Eingangs-Tiles mitten im Berg (ohne Mund daneben) werden wieder Berg, Berg-Felder, die eine Eingangs-Textur hochziehen, werden bündig gesetzt. Das Protokoll zeigt vorher / nachher."));
            holes.Click += (o, e) =>
            {
                if (_cgiMap == null)
                {
                    SetStatus(L.T("Erst eine CGI-Karte laden oder erzeugen."));
                    return;
                }
                ApplyCaveEntranceRules();
                isoView.CloseEntranceHoles();
            };
            s.Body.Controls.Add(holes);
            s.Body.Controls.Add(go);
            s.Body.Controls.Add(text);
            s.BodyHeight = 140;
            return s;
        }

        /// <summary>Page "Karten-Editor": the cave entrance of the colour map (settings + tool) and how it reaches the CGI view.</summary>
        private Control EditorCaveSection()
        {
            var s = new CollapsibleSection(L.T("Höhleneingang im Karten-Editor (Farben)"), ColCave, 460);
            _settings.CaveColor ??= new CaveColorOptions();
            var grid = new PropertyGrid { Dock = DockStyle.Top, Height = 300, ToolbarVisible = false, HelpVisible = true, SelectedObject = _settings.CaveColor };
            grid.PropertyValueChanged += (o, e) => SaveLayoutSoon();
            var text = new Label
            {
                Dock = DockStyle.Top, Height = 92, Padding = new Padding(4),
                Text = L.T("Im Karten-Editor: Werkzeug 'Höhleneingang' – Klick neben den Berg setzt den Eingang als Farben (Umschalt = unsichtbar, Rechtsklick = wieder Berg). Beim Bauen der CGI-Karte machen die Dragon-Regeln daraus Land-Tiles. " +
                           "Sauberer wird es mit 'Eingänge mit dem Höhlen-Stempel neu bauen' (Seite Auswerten & Farben): danach sehen sie aus wie der Stempel / ein Klick in der CGI-Ansicht.")
            };
            var tool = new Button { Dock = DockStyle.Top, Height = 32, Text = "🖌 " + L.T("Karten-Editor: Werkzeug Höhleneingang wählen"), FlatStyle = FlatStyle.Flat };
            tool.Click += (o, e) =>
            {
                tabMain.SelectedTab = tabEditor;
                SelectTool(MapTool.CaveStamp);
                mapCanvas.Focus();
                SetStatus(L.T("Karten-Editor: Höhleneingang – Klick neben den Berg = Eingang, Umschalt = unsichtbar, Rechtsklick = wieder Berg."));
            };
            var cgi = new Button { Dock = DockStyle.Top, Height = 32, Text = "🗻 " + L.T("CGI-Ansicht: Werkzeug Eingang (ein Klick) wählen"), FlatStyle = FlatStyle.Flat };
            cgi.Click += (o, e) =>
            {
                tabMain.SelectedTab = tabCgi;
                isoView.CaveEntranceClick = true;
                SelectCgiTool(IsoTool.CaveEntrance);
                isoView.Focus();
            };
            s.Body.Controls.Add(grid);
            s.Body.Controls.Add(cgi);
            s.Body.Controls.Add(tool);
            s.Body.Controls.Add(text);
            s.BodyHeight = 92 + 32 + 32 + 300 + 8;
            return s;
        }

        private TextBox _caveLogText;

        /// <summary>
        /// Page "Protokoll & Quellen": every cave edit writes before / after + hole check (file in the settings folder,
        /// to give to the developer); the marked area can be written as it is; where the cave tools take their tiles from.
        /// </summary>
        private Control LogSection()
        {
            var p = new Panel { Height = 760 };
            var auto = new CheckBox { Dock = DockStyle.Top, Height = 26, Text = L.T("Jede Höhlen-Änderung automatisch protokollieren (vorher / nachher + Prüfung auf Löcher)"), Checked = _settings.CaveLogging };
            auto.CheckedChanged += (s, e) =>
            {
                _settings.CaveLogging = auto.Checked;
                isoView.CaveLogging = auto.Checked;
                SaveLayoutSoon();
            };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 66, Padding = new Padding(2) };
            Button B(string text, Action a)
            {
                var b = new Button { Text = L.T(text), AutoSize = true, Height = 28, Margin = new Padding(2) };
                b.Click += (s, e) => a();
                bar.Controls.Add(b);
                return b;
            }
            B("📝 Markierten Bereich jetzt protokollieren", () =>
            {
                if (_cgiMap == null)
                {
                    SetStatus(L.T("Erst eine CGI-Karte laden oder erzeugen."));
                    return;
                }
                isoView.LogAreaNow();
            });
            B("📋 In die Zwischenablage", () =>
            {
                if (!string.IsNullOrEmpty(CaveLog.Last))
                {
                    Clipboard.SetText(CaveLog.Last);
                    SetStatus(L.T("Protokoll in der Zwischenablage."));
                }
            });
            B("📂 Protokoll-Ordner", () => OpenPath(CaveLog.Folder));
            B("📄 cave-enti2mountain.txt", () => OpenPath(System.IO.Path.Combine(_settings.ScriptFolder ?? string.Empty, "map", "cave-enti2mountain.txt")));
            B("📂 Eingangs-Muster (eigene)", () => OpenPath(CaveEntrancePresets.Folder));
            B("📂 Eingangs-Muster (mitgeliefert)", () => OpenPath(CaveEntrancePresets.ShippedFolder));
            var sources = new Label { Dock = DockStyle.Top, Height = 150, Padding = new Padding(4), Font = new Font("Segoe UI", 8.5f), Text = CaveLog.Sources.Replace("\r\n", Environment.NewLine) };
            _caveLogText = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                Font = new Font("Consolas", 8.5f), BackColor = Color.White,
                Text = string.IsNullOrEmpty(CaveLog.Last) ? L.T("Noch kein Protokoll – einen Eingang setzen / malen oder 'Markierten Bereich jetzt protokollieren'. Die Datei (Protokoll-Ordner) kannst du so weitergeben.") : CaveLog.Last
            };
            p.Controls.Add(_caveLogText);
            p.Controls.Add(sources);
            p.Controls.Add(bar);
            p.Controls.Add(auto);
            return p;
        }

        private void CaveLogWritten(string file)
        {
            if (_caveLogText != null && !_caveLogText.IsDisposed)
            {
                _caveLogText.Text = CaveLog.Last;
            }
            Log(L.T("Höhlen-Protokoll") + ": " + (string.IsNullOrEmpty(file) ? L.T("(Datei nicht geschrieben)") : file));
        }

        private void OpenPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }
                if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path))
                {
                    if (System.IO.Path.HasExtension(path))
                    {
                        SetStatus(L.T("Nicht gefunden") + ": " + path);
                        return;
                    }
                    System.IO.Directory.CreateDirectory(path);
                }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                SetStatus(L.T("Öffnen nicht möglich") + ": " + ex.Message);
            }
        }

        /// <summary>"Vorlage-Werkzeug" of the pattern editor: the pattern with land + heights where one clicks.</summary>
        private void UseCaveTemplate(MapTemplate t)
        {
            chkCgiTplLand.Checked = true;
            chkCgiTplLandZ.Checked = true;
            isoView.Template = t;
            SelectCgiTool(IsoTool.Template);
            isoView.Focus();
            SetStatus(L.T("Vorlage") + $" '{t.Name}': " + L.T("Klick setzt den Anker (Boden vor dem Mund) auf das Feld unter der Maus – Land + Höhen relativ dazu."));
        }
    }
}
