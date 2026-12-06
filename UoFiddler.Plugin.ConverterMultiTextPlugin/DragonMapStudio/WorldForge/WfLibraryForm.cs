// /***************************************************************************
//  *
//  * WorldForge – the window "Sammelkasten": ready pieces (bridges, tents, wells, castle walls, towers …) by category with a
//  * picture, size and height. "In die Karte setzen" gives the piece to the tool 'Multi setzen' of the CGI view (click =
//  * middle of the piece). Own pieces: save the selected statics (or the statics of the marked area) of the CGI view, or add
//  * files (text multi, static export XML, UOA, CSV). Also the multis of multi.mul and the templates of the MultiEditor.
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
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfLibraryForm : Form
    {
        /// <summary>What the window needs from the CGI view.</summary>
        public sealed class Host
        {
            /// <summary>Use the parts for the tool 'Multi setzen' (name for the messages).</summary>
            public Action<List<MultiPart>, string> Use;

            /// <summary>The statics to save (selection, else the marked area) and the ground height below them; null = nothing.</summary>
            public Func<(List<StaticItem> statics, int ground, string what)?> Pick;

            public Func<bool> LevelGround;
            public Action<bool> SetLevelGround;
            public Action<string> Say;
        }

        private readonly Host _host;
        private readonly TreeView _tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false, Font = new Font("Segoe UI", 9f) };
        private readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(28, 32, 38) };
        private readonly Label _info = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(4), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        private readonly TextBox _note = new TextBox { Dock = DockStyle.Bottom, Height = 58, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None };
        private readonly NumericUpDown _mulId = new NumericUpDown { Width = 80, Minimum = 0, Maximum = 0x3FFF, Hexadecimal = true };
        private readonly CheckBox _level = new CheckBox { Text = "Boden unter dem Bauteil ebnen", AutoSize = true, Margin = new Padding(8, 8, 4, 0) };
        private readonly Button _use = new Button { Text = "▶ In die CGI-Karte setzen", AutoSize = true, Height = 30, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        private readonly Button _delete = new Button { Text = "Löschen", AutoSize = true, Height = 30 };

        private List<MultiPart> _parts = new List<MultiPart>();
        private List<WfAnchor> _anchors = new List<WfAnchor>();
        private string _source;
        private string _name;
        private WfPiece _piece;

        public WfLibraryForm(Host host)
        {
            _host = host;
            Text = "Sammelkasten – Bauteile für die Karte";
            Width = 980;
            Height = 700;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;

            var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 300 };
            var treeTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(4, 4, 4, 0), WrapContents = false };
            treeTop.Controls.Add(new Label { Text = "multi.mul 0x", AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            treeTop.Controls.Add(_mulId);
            var showMul = new Button { Text = "Zeigen", AutoSize = true, Height = 26 };
            showMul.Click += (s, e) => ShowSource(((int)_mulId.Value).ToString("X4").Insert(0, "0x"), $"multi.mul 0x{(int)_mulId.Value:X4}", null);
            treeTop.Controls.Add(showMul);
            split.Panel1.Controls.Add(_tree);
            split.Panel1.Controls.Add(treeTop);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 78, Padding = new Padding(4), WrapContents = true };
            _use.Click += (s, e) => UsePiece();
            var save = new Button { Text = "Auswahl der CGI-Ansicht speichern …", AutoSize = true, Height = 30 };
            save.Click += (s, e) => SaveSelection();
            var add = new Button { Text = "Import …", AutoSize = true, Height = 30 };
            var export = new Button { Text = "Export …", AutoSize = true, Height = 30 };
            export.Click += (s, e) => ExportPieces();
            var colour = new Button { Text = "🎨 Einfärben …", AutoSize = true, Height = 30 };
            colour.Click += (s, e) => ColourPiece();
            var unhide = new Button { Text = "Ausgeblendete zeigen", AutoSize = true, Height = 30 };
            unhide.Click += (s, e) =>
            {
                int n = WfLibrary.UnhideAll();
                Fill(_piece?.Source);
                _host.Say?.Invoke(n == 0 ? "Es war nichts ausgeblendet." : $"{n} mitgelieferte(s) Bauteil(e) wieder sichtbar.");
            };
            add.Click += (s, e) => AddFile();
            _delete.Click += (s, e) => DeletePiece();
            var folder = new Button { Text = "Ordner öffnen", AutoSize = true, Height = 30 };
            folder.Click += (s, e) => OpenFolder();
            var reload = new Button { Text = "Neu einlesen", AutoSize = true, Height = 30 };
            reload.Click += (s, e) => Fill(_piece?.Source);
            _level.Checked = _host.LevelGround?.Invoke() ?? true;
            _level.CheckedChanged += (s, e) => _host.SetLevelGround?.Invoke(_level.Checked);
            var tips = new ToolTip();
            tips.SetToolTip(_use, "Das Bauteil kommt auf das Werkzeug 'Multi setzen': in die Karte klicken = die Mitte des Bauteils dort. Danach ist es ausgewählt (Pfeiltasten verschieben, Bild ↑/↓ Höhe). Strg+Z nimmt es zurück.");
            tips.SetToolTip(_level, "Die Felder, auf denen ein Teil am Boden steht, bekommen die Höhe der Klickstelle. Felder unter einer Brückenbahn bleiben, wie sie sind.");
            tips.SetToolTip(save, "Die ausgewählten Statics der CGI-Ansicht (oder alle Statics im markierten Bereich) als Bauteil speichern – z. B. eine runde Burgmauer, die du von Hand gebaut hast. Höhen relativ zum Boden darunter, Farbton bleibt.");
            tips.SetToolTip(add, "Bauteil-Dateien (Text-Multi 0xID x y z flag, Static-Export XML, UOA, CSV) oder ein Sammelkasten-ZIP (Ordner = Kategorien) in den eigenen Sammelkasten holen.");
            tips.SetToolTip(export, "Gewähltes Bauteil als Datei (XML mit Andockpunkten, Text-Multi, CSV) – oder, wenn eine Kategorie gewählt ist, die ganze Kategorie als ZIP; ohne Auswahl den ganzen Sammelkasten als ZIP.");
            tips.SetToolTip(colour, "Das Bauteil mit einem Farbton (Hue) einfärben und als eigenes Bauteil speichern. Einzelne Teile färbst du im Editor (✎ Bearbeiten ▸ Einfärben).");
            tips.SetToolTip(_delete, "Eigenes Bauteil löschen; ein mitgeliefertes wird ausgeblendet ('Ausgeblendete zeigen' holt es zurück). Ist eine Kategorie gewählt: alle Bauteile darin. Taste Entf.");
            tips.SetToolTip(unhide, "Ausgeblendete mitgelieferte Bauteile wieder zeigen.");
            var edit = new Button { Text = "✎ Bearbeiten / ausrichten …", AutoSize = true, Height = 30 };
            edit.Click += (s, e) => EditPiece();
            var protocol = new Button { Text = "Protokoll kopieren", AutoSize = true, Height = 30 };
            protocol.Click += (s, e) =>
            {
                if (_parts.Count > 0)
                {
                    Clipboard.SetText(WfLibrary.Protocol(_name, _source, _parts, _anchors));
                    _host.Say?.Invoke($"Protokoll von '{_name}' in der Zwischenablage.");
                }
            };
            tips.SetToolTip(edit, "Die Teile des Bauteils einzeln verschieben, in der Höhe ändern, kopieren, löschen; Andockpunkte setzen; Protokoll für Rückfragen. Ein mitgeliefertes Bauteil wird als eigenes gespeichert.");
            tips.SetToolTip(protocol, "Aufbau des Bauteils als Text (Plan je Höhe, alle Teile, Andockpunkte) – zum Verschicken.");
            buttons.Controls.AddRange(new Control[] { _use, _level, edit, colour, protocol, save, add, export, _delete, unhide, folder, reload });
            buttons.Height = 112;
            _tree.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete)
                {
                    DeletePiece();
                    e.Handled = true;
                }
            };

            split.Panel2.Controls.Add(_picture);
            split.Panel2.Controls.Add(_note);
            split.Panel2.Controls.Add(_info);
            Controls.Add(split);
            Controls.Add(buttons);

            _tree.AfterSelect += (s, e) =>
            {
                if (e.Node?.Tag is WfPiece p)
                {
                    ShowSource(p.Source, p.Name, p);
                }
                else if (e.Node?.Tag is string template)
                {
                    ShowSource(template, template.Substring(WfMultis.TemplatePrefix.Length).Trim(), null);
                }
            };
            _tree.NodeMouseDoubleClick += (s, e) =>
            {
                if (e.Node?.Tag != null)
                {
                    UsePiece();
                }
            };
            Fill(null);
        }

        /// <summary>Fills the tree (categories → pieces, MultiEditor templates) and selects 'select' (a source) if given.</summary>
        public void Fill(string select)
        {
            _tree.BeginUpdate();
            _tree.Nodes.Clear();
            TreeNode toSelect = null;
            foreach (IGrouping<string, WfPiece> cat in WfLibrary.Pieces().GroupBy(p => p.Category))
            {
                TreeNode c = _tree.Nodes.Add(cat.Key);
                foreach (WfPiece p in cat)
                {
                    TreeNode n = c.Nodes.Add(p.Name + (p.Shipped ? string.Empty : "  ★"));
                    n.Tag = p;
                    n.ToolTipText = p.Note ?? p.Source;
                    if (select != null && string.Equals(p.Source, select, StringComparison.OrdinalIgnoreCase))
                    {
                        toSelect = n;
                    }
                }
                c.Expand();
            }
            List<string> templates = WfMultis.TemplateNames();
            if (templates.Count > 0)
            {
                TreeNode t = _tree.Nodes.Add(WfLibrary.TemplateCategory);
                foreach (string name in templates)
                {
                    t.Nodes.Add(name).Tag = WfMultis.TemplatePrefix + " " + name;
                }
            }
            _tree.ShowNodeToolTips = true;
            _tree.EndUpdate();
            if (toSelect != null)
            {
                _tree.SelectedNode = toSelect;
            }
            else if (_tree.Nodes.Count == 0)
            {
                _info.Text = "Noch keine Bauteile. Eigene: in der CGI-Ansicht auswählen ▸ 'Auswahl … speichern', oder 'Datei hinzufügen'.";
            }
        }

        private void ShowSource(string source, string name, WfPiece piece)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                _piece = piece;
                _name = name;
                _source = source;
                string error;
                if (piece != null)
                {
                    (_parts, _anchors) = WfLibrary.LoadFull(piece, out error);
                }
                else
                {
                    _parts = Center(WfMultis.Load(source, out error));
                    _anchors = new List<WfAnchor>();
                }
                _picture.Image?.Dispose();
                _picture.Image = WfLibrary.Render(_parts);
                _info.Text = name + "  ·  " + (_parts.Count > 0 ? WfLibrary.Describe(_parts) : "nicht lesbar: " + (error ?? "keine Teile"));
                _note.Text = (piece?.Note != null ? piece.Note + Environment.NewLine : string.Empty) + (piece != null ? (piece.Shipped ? "Mitgeliefert: " : "Eigenes Bauteil: ") + piece.Source : source);
                _use.Enabled = _parts.Count > 0;
                _delete.Enabled = piece != null;
                _delete.Text = piece != null && piece.Shipped ? "Ausblenden" : "Löschen";
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private static List<MultiPart> Center(List<MultiPart> parts)
        {
            if (parts.Count == 0)
            {
                return parts;
            }
            int w = parts.Max(q => q.Dx) + 1, h = parts.Max(q => q.Dy) + 1;
            return parts.Select(q => new MultiPart { Id = q.Id, Dx = q.Dx - w / 2, Dy = q.Dy - h / 2, Dz = q.Dz, Hue = q.Hue, Visible = true }).ToList();
        }

        private void EditPiece()
        {
            if (_parts.Count == 0)
            {
                _host.Say?.Invoke("Erst ein Bauteil wählen.");
                return;
            }
            var f = new WfPieceEditorForm(_name, _piece?.Category ?? (_source != null && _source.StartsWith("0x") ? "multi.mul" : "Allgemein"), _piece?.Note, _source, _parts, _anchors);
            f.Saved = file => Fill(file);
            f.Show(this);
        }

        private void UsePiece()
        {
            if (_parts.Count == 0)
            {
                _host.Say?.Invoke("Erst ein Bauteil wählen.");
                return;
            }
            _host.Use?.Invoke(_parts, _name);
        }

        /// <summary>Asks for name / category and saves the statics of the CGI view.</summary>
        public void SaveSelectionNow() => SaveSelection();

        private void SaveSelection()
        {
            (List<StaticItem> statics, int ground, string what)? pick = _host.Pick?.Invoke();
            if (pick == null || pick.Value.statics.Count == 0)
            {
                MessageBox.Show(this, "In der CGI-Ansicht erst Statics auswählen (Werkzeug 'Auswahl') oder einen Bereich markieren (Werkzeug 'Bereich').", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dlg = new Form { Text = "Bauteil speichern", Width = 460, Height = 250, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
            var name = new TextBox { Left = 110, Top = 14, Width = 320 };
            var cat = new ComboBox { Left = 110, Top = 46, Width = 320 };
            cat.Items.AddRange(WfLibrary.Categories().ToArray());
            cat.Text = _piece?.Category ?? "Burgmauern";
            var note = new TextBox { Left = 110, Top = 78, Width = 320, Height = 60, Multiline = true };
            var info = new Label { Left = 12, Top = 146, Width = 420, Height = 20, Text = $"{pick.Value.statics.Count} Statics ({pick.Value.what}), Boden Z {pick.Value.ground}" };
            var ok = new Button { Text = "Speichern", Left = 254, Top = 172, Width = 86, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Abbrechen", Left = 346, Top = 172, Width = 86, DialogResult = DialogResult.Cancel };
            dlg.Controls.AddRange(new Control[]
            {
                new Label { Text = "Name:", Left = 12, Top = 17, AutoSize = true }, name,
                new Label { Text = "Kategorie:", Left = 12, Top = 49, AutoSize = true }, cat,
                new Label { Text = "Hinweis:", Left = 12, Top = 81, AutoSize = true }, note, info, ok, cancel
            });
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;
            if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(name.Text))
            {
                return;
            }
            try
            {
                string file = WfLibrary.Save(cat.Text, name.Text.Trim(), note.Text.Trim(), pick.Value.statics, pick.Value.ground);
                Fill(file);
                _host.Say?.Invoke($"Bauteil '{name.Text.Trim()}' gespeichert ({pick.Value.statics.Count} Statics): {file}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Nicht gespeichert: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void AddFile()
        {
            using var open = new OpenFileDialog { Title = "Bauteile importieren", Filter = "Bauteile und Sammelkasten-ZIP (*.txt;*.xml;*.uoa;*.csv;*.zip)|*.txt;*.xml;*.uoa;*.csv;*.zip|Sammelkasten-ZIP (*.zip)|*.zip|Alle Dateien (*.*)|*.*", Multiselect = true };
            if (open.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            List<string> zips = open.FileNames.Where(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToList();
            if (zips.Count > 0)
            {
                DialogResult ow = MessageBox.Show(this, "Gibt es ein Bauteil schon (gleiche Kategorie, gleicher Name): ersetzen?" + Environment.NewLine + "Ja = ersetzen, Nein = vorhandenes behalten.", "Import", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (ow == DialogResult.Cancel)
                {
                    return;
                }
                int added = 0, skipped = 0;
                string lastZip = null;
                foreach (string z in zips)
                {
                    try
                    {
                        (int a, int sk, string l) = WfLibrary.ImportZip(z, "Allgemein", ow == DialogResult.Yes);
                        added += a;
                        skipped += sk;
                        lastZip = l ?? lastZip;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, Path.GetFileName(z) + ": " + ex.Message, "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                Fill(lastZip);
                _host.Say?.Invoke($"Import: {added} Bauteil(e) übernommen" + (skipped > 0 ? $", {skipped} übersprungen (schon vorhanden)." : "."));
                if (zips.Count == open.FileNames.Length)
                {
                    return;
                }
            }
            string category = Microsoft.VisualBasic.Interaction.InputBox("Kategorie für die Bauteile (z. B. Brücken, Zelte, Brunnen, Burgmauern, Türme):", "Kategorie", _piece?.Category ?? "Allgemein");
            if (string.IsNullOrWhiteSpace(category))
            {
                return;
            }
            string last = null;
            var bad = new List<string>();
            foreach (string f in open.FileNames.Where(f => !f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    last = WfLibrary.Import(f, category.Trim());
                    if (WfMultis.Load(last, out _).Count == 0)
                    {
                        bad.Add(Path.GetFileName(f));
                    }
                }
                catch (Exception ex)
                {
                    bad.Add(Path.GetFileName(f) + ": " + ex.Message);
                }
            }
            Fill(last);
            if (bad.Count > 0)
            {
                MessageBox.Show(this, "Ohne lesbare Teile:" + Environment.NewLine + string.Join(Environment.NewLine, bad), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void DeletePiece()
        {
            // a category node: everything in it
            if (_tree.SelectedNode?.Tag == null && _tree.SelectedNode?.Parent == null && _tree.SelectedNode != null && _tree.SelectedNode.Text != WfLibrary.TemplateCategory)
            {
                string cat = _tree.SelectedNode.Text;
                List<WfPiece> all = WfLibrary.Pieces().Where(p => p.Category == cat).ToList();
                if (all.Count == 0)
                {
                    return;
                }
                int own = all.Count(p => !p.Shipped);
                if (MessageBox.Show(this, $"Kategorie '{cat}': {own} eigene(s) Bauteil(e) löschen, {all.Count - own} mitgelieferte(s) ausblenden?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }
                RemoveAll(all);
                return;
            }
            if (_piece == null)
            {
                return;
            }
            string what = _piece.Shipped
                ? $"Mitgeliefertes Bauteil '{_piece.Name}' ausblenden?{Environment.NewLine}(Die Datei bleibt; 'Ausgeblendete zeigen' holt es zurück.)"
                : $"Bauteil '{_piece.Name}' löschen?{Environment.NewLine}{_piece.Source}";
            if (MessageBox.Show(this, what, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
            RemoveAll(new List<WfPiece> { _piece });
        }

        private void RemoveAll(List<WfPiece> pieces)
        {
            var bad = new List<string>();
            int deleted = 0, hidden = 0;
            foreach (WfPiece p in pieces)
            {
                try
                {
                    if (WfLibrary.Remove(p) == "ausgeblendet")
                    {
                        hidden++;
                    }
                    else
                    {
                        deleted++;
                    }
                }
                catch (Exception ex)
                {
                    bad.Add(p.Name + ": " + ex.Message);
                }
            }
            _piece = null;
            _parts = new List<MultiPart>();
            _anchors = new List<WfAnchor>();
            _picture.Image?.Dispose();
            _picture.Image = null;
            Fill(null);
            _host.Say?.Invoke($"Sammelkasten: {deleted} gelöscht, {hidden} ausgeblendet.");
            if (bad.Count > 0)
            {
                MessageBox.Show(this, "Nicht gelöscht:" + Environment.NewLine + string.Join(Environment.NewLine, bad), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Export: the chosen piece as a file, a chosen category or everything as a ZIP.</summary>
        private void ExportPieces()
        {
            TreeNode node = _tree.SelectedNode;
            if (node?.Tag is WfPiece piece)
            {
                using var dlg = new SaveFileDialog
                {
                    Title = "Bauteil exportieren",
                    FileName = WfLibrary.SafeName(piece.Name),
                    Filter = "Static-Export mit Andockpunkten (*.xml)|*.xml|Text-Multi für UoFiddler / MultiEditor (*.txt)|*.txt|CSV (*.csv)|*.csv|Als Sammelkasten-ZIP (*.zip)|*.zip"
                };
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    if (dlg.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        WfLibrary.ExportZip(new[] { piece }, dlg.FileName);
                    }
                    else
                    {
                        WfLibrary.ExportPiece(piece, dlg.FileName);
                    }
                    _host.Say?.Invoke($"'{piece.Name}' exportiert: {dlg.FileName}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Nicht exportiert: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }
            string cat = node != null && node.Parent == null && node.Tag == null && node.Text != WfLibrary.TemplateCategory ? node.Text : null;
            List<WfPiece> list = WfLibrary.Pieces().Where(p => cat == null || p.Category == cat).ToList();
            if (list.Count == 0)
            {
                _host.Say?.Invoke("Nichts zu exportieren.");
                return;
            }
            bool ownOnly = false;
            if (cat == null && list.Any(p => p.Shipped) && list.Any(p => !p.Shipped))
            {
                DialogResult r = MessageBox.Show(this, "Ganzen Sammelkasten als ZIP exportieren." + Environment.NewLine + "Ja = nur eigene Bauteile, Nein = auch die mitgelieferten.", "Export", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel)
                {
                    return;
                }
                ownOnly = r == DialogResult.Yes;
            }
            using var zipDlg = new SaveFileDialog { Title = "Sammelkasten exportieren", FileName = "Sammelkasten" + (cat != null ? "-" + WfLibrary.SafeName(cat) : string.Empty) + ".zip", Filter = "Sammelkasten-ZIP (*.zip)|*.zip" };
            if (zipDlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            try
            {
                int n = WfLibrary.ExportZip(list.Where(p => !ownOnly || !p.Shipped), zipDlg.FileName);
                _host.Say?.Invoke($"{n} Bauteil(e) exportiert: {zipDlg.FileName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Nicht exportiert: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Colours the whole piece with one hue and saves it as an own piece "Name (Farbe)".</summary>
        private void ColourPiece()
        {
            if (_parts.Count == 0)
            {
                _host.Say?.Invoke("Erst ein Bauteil wählen.");
                return;
            }
            using var pick = new UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Dialogs.HuePickerForm(_parts[0].Hue, new List<ushort>());
            if (pick.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            ushort hue = pick.Hue;
            string suggest = $"{_name} ({(hue == 0 ? "ohne Farbe" : UoArtCache.HueName(hue) is { Length: > 0 } hn ? hn : "Farbe " + hue)})";
            string name = Microsoft.VisualBasic.Interaction.InputBox("Name des eingefärbten Bauteils:", "Einfärben", suggest);
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            try
            {
                string file = WfLibrary.SaveParts(_piece?.Category ?? "Allgemein", name.Trim(), _piece?.Note,
                    _parts.Select(q => new MultiPart { Id = q.Id, Dx = q.Dx, Dy = q.Dy, Dz = q.Dz, Hue = hue, Visible = true }), _anchors);
                Fill(file);
                _host.Say?.Invoke($"Eingefärbt gespeichert: {file}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Nicht gespeichert: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(WfLibrary.OwnFolder);
                Process.Start(new ProcessStartInfo { FileName = WfLibrary.OwnFolder, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _host.Say?.Invoke("Ordner nicht geöffnet: " + ex.Message);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _picture.Image?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
