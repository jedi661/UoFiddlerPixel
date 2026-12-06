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
