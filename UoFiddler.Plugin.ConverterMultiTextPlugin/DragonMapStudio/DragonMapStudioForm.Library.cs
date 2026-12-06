// /***************************************************************************
//  *
//  * Dragon Map Studio – the Sammelkasten in the CGI view: button '▦ Sammelkasten' and right click ▸ Sammelkasten. A piece goes
//  * to the tool 'Multi setzen' (click = middle of the piece); the selected statics (or the statics of the marked area) can be
//  * saved as an own piece (WorldForge\Sammelkasten\<Kategorie>\<Name>.xml).
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio
{
    public partial class DragonMapStudioForm
    {
        private WfLibraryForm _library;

        /// <summary>Once: the button '▦ Sammelkasten' in the CGI tool bar.</summary>
        private void InitCgiLibrary()
        {
            var b = new ToolStripButton(L.T("▦ Sammelkasten"))
            {
                ToolTipText = L.T("Fertige Bauteile (Brücken, Zelte, Brunnen, Burgmauern, Türme …) ansehen und in die Karte setzen; eigene aus der Auswahl speichern"),
                BackColor = Color.FromArgb(146, 64, 14),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            b.Click += (s, e) => ShowCgiLibrary();
            toolStripCgi.Items.Insert(0, b);
            var castle = new ToolStripButton(L.T("🏰 Burg / Haus"))
            {
                ToolTipText = L.T("Burg (Mauern, Ecktürme – auch eigene aus dem Sammelkasten –, Torhaus, Bergfried, Graben) oder Haus erzeugen und in die Karte setzen"),
                BackColor = Color.FromArgb(87, 83, 78),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            castle.Click += (s, e) => ShowBuildingForm();
            toolStripCgi.Items.Insert(1, castle);
            var roads = new ToolStripButton(L.T("🛤 Wegenetz"))
            {
                ToolTipText = L.T("Wege zwischen Städten / Punkten: Punkte klicken, Stil wählen (Erdweg, Pflaster, Holzsteg, eigener), bauen – Pfadsuche übers Gelände, Brücken über Flüsse, Laternen; danach per Klick ändern und neu bauen"),
                BackColor = Color.FromArgb(120, 85, 40),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            roads.Click += (s, e) => ShowRoadNet();
            toolStripCgi.Items.Insert(2, roads);
            var land = new ToolStripButton(L.T("⛰ Gelände-Bauten"))
            {
                ToolTipText = L.T("Bergpfad mit Serpentinen, Hängebrücke über Schluchten, Geländer an Abhängen, Wasserfälle an Flussstufen, Zeltlager"),
                BackColor = Color.FromArgb(63, 98, 18),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            land.Click += (s, e) => ShowLandmarks();
            toolStripCgi.Items.Insert(3, land);
        }

        private WfLandmarkForm _landmarks;

        private void ShowLandmarks()
        {
            if (_cgiMap == null)
            {
                SetStatus(L.T("Erst eine CGI-Karte bauen oder laden."));
                return;
            }
            if (_landmarks != null && !_landmarks.IsDisposed)
            {
                _landmarks.Activate();
                return;
            }
            _landmarks = new WfLandmarkForm(new WfLandmarkForm.Host
            {
                View = isoView,
                Change = ChangeCgiMap,
                LandTiles = () => isoView.PlaceLandIds != null && isoView.PlaceLandIds.Length > 0 ? isoView.PlaceLandIds : new[] { isoView.PlaceLandId },
                BridgePlan = () => isoView.CurrentBridgePlan(out _),
                Use = UsePieceInCgi,
                Say = SetStatus
            });
            _landmarks.Location = PointToScreen(new Point(Width - 660, 80));
            _landmarks.Show(this);
        }

        /// <summary>One change of the CGI map as one undo step (statics included).</summary>
        private void ChangeCgiMap(string name, System.Func<MapData, string> work)
        {
            MapData map = _cgiMap;
            if (map == null)
            {
                SetStatus(L.T("Erst eine CGI-Karte bauen oder laden."));
                return;
            }
            string report;
            map.BeginLand();
            try
            {
                report = work(map);
            }
            catch (System.Exception ex)
            {
                report = L.T("Fehler: ") + ex.Message;
            }
            finally
            {
                map.EndLand();
            }
            map.NameLastStep(name);
            isoView.MapChangedOutside(name + ": " + report + L.T(" – Strg+Z nimmt es zurück."));
        }

        private WfRoadNetForm _roadNet;
        private readonly System.Random _roadRnd = new System.Random();

        private void ShowRoadNet()
        {
            if (_cgiMap == null)
            {
                SetStatus(L.T("Erst eine CGI-Karte bauen oder laden."));
                return;
            }
            if (_roadNet != null && !_roadNet.IsDisposed)
            {
                _roadNet.Reload();
                _roadNet.Activate();
                return;
            }
            _roadNet = new WfRoadNetForm(new WfRoadNetForm.Host { View = isoView, Build = BuildRoadNet, Say = SetStatus });
            Point p = PointToScreen(new Point(Width - 540, 80));
            _roadNet.Location = p;
            _roadNet.Show(this);
        }

        /// <summary>Builds the roads of the network in the CGI map (one undo step); 'all' takes the last network build back first.</summary>
        private string BuildRoadNet(WfRoadNet net, bool all)
        {
            MapData map = _cgiMap;
            if (map == null)
            {
                return L.T("Erst eine CGI-Karte bauen oder laden.");
            }
            string undone = string.Empty;
            if (all)
            {
                if (net.BuiltAtUndo >= 0 && map.UndoCount == net.BuiltAtUndo && map.Undo())
                {
                    undone = L.T("Letzter Bau des Netzes zurückgenommen. ");
                }
                else if (net.Edges.Any(e => e.Built))
                {
                    undone = L.T("Der letzte Bau ist nicht mehr der neueste Schritt – die alten Wege bleiben liegen. ");
                }
                foreach (WfRoadEdge e in net.Edges)
                {
                    e.Built = false;
                }
            }
            List<WfRoadEdge> edges = net.Edges.Where(e => !e.Built).ToList();
            if (edges.Count == 0)
            {
                return undone + L.T("Wegenetz: nichts zu bauen (alle Wege sind gebaut).");
            }
            BridgeTemplate plan = isoView.CurrentBridgePlan(out _);
            ushort[] fallback = isoView.PlaceLandIds != null && isoView.PlaceLandIds.Length > 0 ? isoView.PlaceLandIds : new[] { isoView.PlaceLandId };
            string report;
            map.BeginLand();
            try
            {
                report = WfRoadBuilder.Build(map, net, edges, plan, isoView.BrushSettings.Bridge, fallback, isoView.LandTransitions, _roadRnd, out _);
            }
            finally
            {
                map.EndLand();
            }
            map.NameLastStep(L.T("Wegenetz"));
            net.BuiltAtUndo = map.UndoCount;
            string msg = undone + L.T("Wegenetz") + ": " + report + L.T(" – Strg+Z nimmt den Bau zurück.");
            isoView.MapChangedOutside(msg);
            return msg;
        }

        private WfBuildingForm _building;

        private void ShowBuildingForm()
        {
            if (_building != null && !_building.IsDisposed)
            {
                _building.Activate();
                return;
            }
            _building = new WfBuildingForm(new WfBuildingForm.Host
            {
                Area = () => isoView.Area,
                Use = UsePieceInCgi,
                PlaceAt = (parts, name, at) =>
                {
                    if (_cgiMap == null)
                    {
                        SetStatus(L.T("Erst eine CGI-Karte bauen oder laden."));
                        return;
                    }
                    SelectCgiTool(IsoTool.Multi);
                    isoView.PlacePieceAt(parts, name, at.X, at.Y);
                },
                Say = SetStatus,
                Saved = file => _library?.Fill(file)
            });
            _building.Show(this);
        }

        /// <summary>Parts on the tool 'Multi setzen' of the CGI view.</summary>
        private void UsePieceInCgi(List<MultiPart> parts, string name)
        {
            if (_cgiMap == null)
            {
                SetStatus(L.T("Erst eine CGI-Karte bauen oder laden."));
                return;
            }
            SelectCgiTool(IsoTool.Multi);
            isoView.SetPiece(parts, name);
            isoView.Focus();
            SetStatus($"'{name}': in die Karte klicken setzt das Bauteil (Mitte an der Maus). Esc / anderes Werkzeug beendet.");
        }

        private void ShowCgiLibrary()
        {
            if (_library != null && !_library.IsDisposed)
            {
                _library.Fill(null);
                _library.Activate();
                return;
            }
            _library = new WfLibraryForm(new WfLibraryForm.Host
            {
                Use = (parts, name) =>
                {
                    if (_cgiMap == null)
                    {
                        SetStatus(L.T("Erst eine CGI-Karte bauen oder laden."));
                        return;
                    }
                    SelectCgiTool(IsoTool.Multi);
                    isoView.SetPiece(parts, name);
                    isoView.Focus();
                    SetStatus($"Sammelkasten '{name}': in die Karte klicken setzt das Bauteil (Mitte an der Maus). Esc / anderes Werkzeug beendet.");
                },
                Pick = PickCgiStatics,
                LevelGround = () => isoView.PieceLevelGround,
                SetLevelGround = on => isoView.PieceLevelGround = on,
                Say = SetStatus
            });
            _library.Show(this);
        }

        /// <summary>The selected statics, else the statics in the marked area; ground = most common land height below them.</summary>
        private (List<StaticItem> statics, int ground, string what)? PickCgiStatics()
        {
            if (_cgiMap == null)
            {
                return null;
            }
            List<StaticItem> list = isoView.Selection.ToList();
            string what = L.T("Auswahl");
            if (list.Count == 0 && !isoView.Area.IsEmpty)
            {
                Rectangle a = isoView.Area;
                for (int y = a.Top; y < a.Bottom; y++)
                {
                    for (int x = a.Left; x < a.Right; x++)
                    {
                        list.AddRange(_cgiMap.StaticsAt(x, y));
                    }
                }
                what = L.T("markierter Bereich");
            }
            if (list.Count == 0)
            {
                return null;
            }
            var box = Rectangle.FromLTRB(list.Min(s => s.X), list.Min(s => s.Y), list.Max(s => s.X) + 1, list.Max(s => s.Y) + 1);
            return (list.Select(s => s.Copy()).ToList(), Workshop.GroundLevel(_cgiMap, box), what);
        }

        /// <summary>The menu 'Sammelkasten' of the CGI context menu.</summary>
        private ToolStripMenuItem CgiLibraryMenu()
        {
            var root = new ToolStripMenuItem(L.T("Sammelkasten (Bauteile)"));
            root.DropDownItems.Add(L.T("Sammelkasten öffnen …"), null, (s, e) => ShowCgiLibrary());
            root.DropDownItems.Add(L.T("Burg / Haus bauen …"), null, (s, e) => ShowBuildingForm());
            root.DropDownItems.Add(L.T("Wegenetz …"), null, (s, e) => ShowRoadNet());
            root.DropDownItems.Add(L.T("Gelände-Bauten (Bergpfad, Hängebrücke, Wasserfall, Zeltlager) …"), null, (s, e) => ShowLandmarks());
            bool any = isoView.Selection.Count > 0 || !isoView.Area.IsEmpty;
            root.DropDownItems.Add(new ToolStripMenuItem(L.T("Auswahl / Bereich als Bauteil speichern …"), null, (s, e) =>
            {
                ShowCgiLibrary();
                _library?.BeginInvoke((System.Action)(() => _library.SaveSelectionNow()));
            }) { Enabled = any });
            var recent = WfLibrary.Pieces();
            if (recent.Count > 0)
            {
                root.DropDownItems.Add(new ToolStripSeparator());
                foreach (IGrouping<string, WfPiece> cat in recent.GroupBy(p => p.Category))
                {
                    var c = new ToolStripMenuItem(cat.Key);
                    foreach (WfPiece p in cat)
                    {
                        WfPiece piece = p;
                        c.DropDownItems.Add(p.Name, null, (s, e) =>
                        {
                            List<MultiPart> parts = WfLibrary.Load(piece, out string error);
                            if (parts.Count == 0)
                            {
                                SetStatus($"'{piece.Name}': {error}");
                                return;
                            }
                            SelectCgiTool(IsoTool.Multi);
                            isoView.SetPiece(parts, piece.Name);
                            SetStatus($"Sammelkasten '{piece.Name}': in die Karte klicken setzt das Bauteil.");
                        });
                    }
                    root.DropDownItems.Add(c);
                }
            }
            return root;
        }
    }
}
