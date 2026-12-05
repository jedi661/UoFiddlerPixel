/***************************************************************************
 *
 * $Author: Turley
 * $Advanced: Nikodemus
 *
 * "THE BEER-WARE LICENSE"
 * As long as you retain this notice you can do whatever you want with
 * this stuff. If we meet some day, and you think this stuff is worth it,
 * you can buy me a beer in return.
 *
 * Multi import:
 *   · format detected from extension and content (TXT, UOA text / binary, WSC, CSV, UOX3, XML) or chosen by hand,
 *   · tolerant reading (blank lines, comments, tabs, missing flag column), ids with or without 0x (hex / decimal / auto),
 *   · read in the background, small preview of the multi in the slot and of the new one with size, height and warnings,
 *   · name and type for Multilist.xml set together with the import,
 *   · the slot is only replaced when the import worked.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using Ultima;
using UoFiddler.Controls.Classes;
using static UoFiddler.Controls.Classes.MultiImportReader;

namespace UoFiddler.Controls.Forms
{
    public partial class MultiImportForm : Form
    {
        private const string Memory = "MultiImport";

        private static string T(string de, string en) => UiLanguage.T(de, en);

        private static string[] FormatNames => new[]
        {
            T("Automatisch erkennen", "Detect automatically"), "TXT (0xID x y z flag)", "UOA Text", T("UOA Binär", "UOA binary"), "WSC", "CSV (Punt's Multi Tool)", "UOX3", "XML (Entry / Item)"
        };

        private static string Filter => 
            T("Alle Multi-Dateien", "All multi files") + "|*.txt;*.uoa;*.wsc;*.csv;*.xml;*.uox3;*.dfn;*.scp|TXT (*.txt)|*.txt|UOA (*.uoa)|*.uoa|WSC (*.wsc)|*.wsc|CSV (*.csv)|*.csv|XML (*.xml)|*.xml|" + T("Alle Dateien", "All files") + "|*.*";

        private readonly int _id;
        private readonly Action<int, MultiComponentList> _changeMultiAction;
        private readonly Action<int, string, int> _setName;

        private readonly ComboBox _formatBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        private readonly ComboBox _idModeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly TextBox _fileBox = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _nameBox = new TextBox { Width = 260 };
        private readonly ComboBox _typeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        private readonly CheckBox _saveName = new CheckBox { Text = T("Name in Multilist.xml speichern", "Save name in Multilist.xml"), AutoSize = true, Checked = true };
        private readonly CheckBox _hexView = new CheckBox { Text = T("Binär als ASCII", "Binary as ASCII"), AutoSize = true };
        private readonly TextBox _textView = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
        private readonly PictureBox _currentPreview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        private readonly PictureBox _newPreview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        private readonly Label _currentInfo = new Label { Dock = DockStyle.Bottom, Height = 36 };
        private readonly Label _newInfo = new Label { Dock = DockStyle.Bottom, Height = 36 };
        private readonly TextBox _messages = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Info };
        private readonly Button _importButton = new Button { Text = T("Importieren", "Import"), Width = 110, Enabled = false };

        private MultiComponentList _parsed = MultiComponentList.Empty;
        private int _parseVersion;

        public MultiImportForm(int id, Action<int, MultiComponentList> changeMultiAction)
            : this(id, changeMultiAction, null, null)
        {
        }

        /// <param name="id">slot</param>
        /// <param name="changeMultiAction">puts the imported multi into the slot</param>
        /// <param name="currentName">name of the slot in Multilist.xml (may be null)</param>
        /// <param name="setName">writes name and type into Multilist.xml (may be null)</param>
        public MultiImportForm(int id, Action<int, MultiComponentList> changeMultiAction, string currentName, Action<int, string, int> setName)
        {
            InitializeComponent();
            Icon = Options.GetFiddlerIcon();

            _id = id;
            _changeMultiAction = changeMultiAction;
            _setName = setName;

            Text = $"Multi Import – Slot {id} (0x{id:X})";
            BuildLayout();

            _formatBox.Items.AddRange(FormatNames);
            _formatBox.SelectedIndex = 0;
            _idModeBox.Items.AddRange(new object[] { T("IDs ohne 0x: automatisch", "Ids without 0x: automatic"), T("IDs ohne 0x: hex", "Ids without 0x: hex"), T("IDs ohne 0x: dezimal", "Ids without 0x: decimal") });
            _idModeBox.SelectedIndex = 0;
            _typeBox.Items.AddRange(new object[] { "0: Boat", "1: House", "2: Decoration", "3: Other" });
            _typeBox.SelectedIndex = 1;
            _nameBox.Text = currentName ?? string.Empty;
            _saveName.Enabled = _nameBox.Enabled = _typeBox.Enabled = setName != null;

            // remember the window and the last choices
            WindowMemory.Attach(this, Memory);
            _formatBox.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "Format", 0), 0, _formatBox.Items.Count - 1);
            _idModeBox.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "IdMode", 0), 0, _idModeBox.Items.Count - 1);
            _typeBox.SelectedIndex = Math.Clamp(WindowMemory.GetInt(Memory, "Type", 1), 0, _typeBox.Items.Count - 1);
            _saveName.Checked = WindowMemory.GetBool(Memory, "SaveName", true);
            _hexView.Checked = WindowMemory.GetBool(Memory, "Ascii", false);
            FormClosing += (_, _) =>
            {
                WindowMemory.Set(Memory, "Format", _formatBox.SelectedIndex);
                WindowMemory.Set(Memory, "IdMode", _idModeBox.SelectedIndex);
                WindowMemory.Set(Memory, "Type", _typeBox.SelectedIndex);
                WindowMemory.Set(Memory, "SaveName", _saveName.Checked);
                WindowMemory.Set(Memory, "Ascii", _hexView.Checked);
            };

            ShowCurrent();
        }

        private void BuildLayout()
        {
            var tip = new ToolTip(components);

            // row 1: file
            var fileRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 34, ColumnCount = 3, Padding = new Padding(6, 6, 6, 0) };
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            var browse = new Button { Text = T("Durchsuchen…", "Browse…"), Dock = DockStyle.Fill };
            browse.Click += (_, _) => Browse();
            fileRow.Controls.Add(new Label { Text = T("Datei:", "File:"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            fileRow.Controls.Add(_fileBox, 1, 0);
            fileRow.Controls.Add(browse, 2, 0);

            // row 2: format / ids
            var optRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, Padding = new Padding(6, 2, 6, 0) };
            optRow.Controls.AddRange(new Control[] { new Label { Text = "Format:", AutoSize = true, Margin = new Padding(0, 6, 2, 0) }, _formatBox, _idModeBox, _hexView });

            // row 3: name
            var nameRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, Padding = new Padding(6, 2, 6, 0) };
            nameRow.Controls.AddRange(new Control[] { new Label { Text = "Name:", AutoSize = true, Margin = new Padding(0, 6, 2, 0) }, _nameBox, new Label { Text = T("Typ:", "Type:"), AutoSize = true, Margin = new Padding(8, 6, 2, 0) }, _typeBox, _saveName });

            // middle: previews | file text
            var current = new GroupBox { Text = T("Jetzt im Slot", "Now in the slot"), Dock = DockStyle.Fill };
            current.Controls.Add(_currentPreview);
            current.Controls.Add(_currentInfo);
            var neu = new GroupBox { Text = T("Neu (Vorschau)", "New (preview)"), Dock = DockStyle.Fill };
            neu.Controls.Add(_newPreview);
            neu.Controls.Add(_newInfo);
            var previews = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            previews.Controls.Add(current, 0, 0);
            previews.Controls.Add(neu, 1, 0);

            var textGroup = new GroupBox { Text = T("Datei (Anfang)", "File (beginning)"), Dock = DockStyle.Fill };
            textGroup.Controls.Add(_textView);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(previews);
            split.Panel2.Controls.Add(textGroup);

            var msgPanel = new Panel { Dock = DockStyle.Bottom, Height = 70, Padding = new Padding(6, 0, 6, 0) };
            msgPanel.Controls.Add(_messages);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = T("Abbrechen", "Cancel"), Width = 90, DialogResult = DialogResult.Cancel };
            bar.Controls.Add(cancel);
            bar.Controls.Add(_importButton);
            CancelButton = cancel;
            AcceptButton = _importButton;

            Controls.Add(split);
            Controls.Add(msgPanel);
            Controls.Add(bar);
            Controls.Add(nameRow);
            Controls.Add(optRow);
            Controls.Add(fileRow);

            Load += (_, _) => split.SplitterDistance = Math.Max(150, (int)(split.Height * 0.62));

            tip.SetToolTip(_idModeBox, T("Wie IDs ohne 0x gelesen werden. Automatisch: nur Ziffern und nirgends 0x = dezimal, sonst hex (UoFiddler schreibt immer 0x).", "How ids without 0x are read. Automatic: only digits and no 0x anywhere = decimal, otherwise hex (UoFiddler always writes 0x)."));
            tip.SetToolTip(_formatBox, T("Automatisch erkennt das Format an Endung und Inhalt.", "Automatic detects the format by extension and content."));
            tip.SetToolTip(_saveName, T("Name und Typ werden beim Importieren in Multilist.xml eingetragen und in der Liste angezeigt.", "Name and type are written into Multilist.xml on import and shown in the list."));

            _importButton.Click += (_, _) => DoImport();
            _fileBox.Leave += (_, _) => StartParse();
            _fileBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    StartParse();
                    e.SuppressKeyPress = true;
                }
            };
            _formatBox.SelectedIndexChanged += (_, _) => StartParse();
            _idModeBox.SelectedIndexChanged += (_, _) => StartParse();
            _hexView.CheckedChanged += (_, _) => StartParse();

            AllowDrop = true;
            DragEnter += (_, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += (_, e) =>
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                {
                    SetFile(files[0]);
                }
            };
        }

        private void ShowCurrent()
        {
            MultiComponentList cur = Multis.GetComponents(_id);
            if (cur == MultiComponentList.Empty)
            {
                _currentInfo.Text = T("leer", "empty");
                return;
            }

            _currentPreview.Image = SafeImage(cur);
            _currentInfo.Text = Describe(cur.SortedTiles);
        }

        private static Bitmap SafeImage(MultiComponentList m)
        {
            try
            {
                return m.GetImage();
            }
            catch
            {
                return null;
            }
        }

        private static string Describe(IReadOnlyCollection<MultiComponentList.MultiTileEntry> tiles)
        {
            if (tiles == null || tiles.Count == 0)
            {
                return T("keine Teile", "no parts");
            }

            int minX = tiles.Min(t => (int)t.OffsetX), maxX = tiles.Max(t => (int)t.OffsetX);
            int minY = tiles.Min(t => (int)t.OffsetY), maxY = tiles.Max(t => (int)t.OffsetY);
            int minZ = tiles.Min(t => (int)t.OffsetZ), maxZ = tiles.Max(t => (int)t.OffsetZ);
            return T($"{tiles.Count} Teile · {maxX - minX + 1}×{maxY - minY + 1} Felder · z {minZ}..{maxZ}\r\nBereich {minX},{minY} bis {maxX},{maxY}", $"{tiles.Count} parts · {maxX - minX + 1}×{maxY - minY + 1} cells · z {minZ}..{maxZ}\r\nArea {minX},{minY} to {maxX},{maxY}");
        }

        private void Browse()
        {
            using var dialog = new OpenFileDialog { Filter = Filter, CheckFileExists = true, Title = T("Multi-Datei wählen", "Choose multi file") };
            string lastDir = WindowMemory.Get(Memory, "Folder", string.Empty);
            if (!string.IsNullOrEmpty(lastDir) && Directory.Exists(lastDir))
            {
                dialog.InitialDirectory = lastDir;
            }

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                SetFile(dialog.FileName);
            }
        }

        private void SetFile(string file)
        {
            _fileBox.Text = file;
            try
            {
                WindowMemory.Set(Memory, "Folder", Path.GetDirectoryName(file) ?? string.Empty);
            }
            catch
            {
                // path without folder
            }

            if (_setName != null && (string.IsNullOrWhiteSpace(_nameBox.Text) || _nameBox.Tag as string == _nameBox.Text))
            {
                // a readable default name from the file name, kept as long as it is not changed by hand
                string name = Path.GetFileNameWithoutExtension(file).Replace('_', ' ').Trim();
                _nameBox.Text = name;
                _nameBox.Tag = name;
            }

            StartParse();
        }

        // ---------- reading in the background ----------

        private async void StartParse()
        {
            string file = _fileBox.Text.Trim().Trim('"');
            if (file.Length == 0 || !File.Exists(file))
            {
                _importButton.Enabled = false;
                if (file.Length > 0)
                {
                    _messages.Text = T("Datei nicht gefunden.", "File not found.");
                }

                return;
            }

            int version = ++_parseVersion;
            var format = (Format)_formatBox.SelectedIndex;
            var idMode = (IdMode)_idModeBox.SelectedIndex;
            bool ascii = _hexView.Checked;
            _importButton.Enabled = false;
            _messages.Text = T("Lese …", "Reading …");
            UseWaitCursor = true;

            ParseResult r;
            try
            {
                r = await Task.Run(() => Parse(file, format, idMode, ascii));
            }
            catch (Exception ex)
            {
                r = new ParseResult();
                r.Warnings.Add(T("Fehler: ", "Error: ") + ex.Message);
            }

            if (version != _parseVersion || IsDisposed)
            {
                return;
            }

            UseWaitCursor = false;
            _textView.Text = r.Text;
            _newPreview.Image?.Dispose();
            _newPreview.Image = null;
            _parsed = MultiComponentList.Empty;

            if (r.Tiles.Count > 0)
            {
                _parsed = new MultiComponentList(new List<MultiComponentList.MultiTileEntry>(r.Tiles));
                _newPreview.Image = SafeImage(_parsed);
                _newInfo.Text = Describe(r.Tiles);

                int unknown = r.Tiles.Select(t => (int)t.ItemId).Distinct().Count(i => !SafeValid(i));
                if (unknown > 0)
                {
                    r.Warnings.Add(T($"{unknown} IDs ohne Grafik in Art (werden unsichtbar sein).", $"{unknown} ids without art graphic (will be invisible)."));
                }

                if (r.Tiles.Any(t => t.OffsetZ > 127 || t.OffsetZ < -128))
                {
                    r.Warnings.Add(T("Teile über z 127 / unter -128: werden gespeichert, die Vorschau zeigt sie aber falsch (sbyte).", "Parts above z 127 / below -128: they are saved, but the preview shows them wrong (sbyte)."));
                }
            }
            else
            {
                _newInfo.Text = T("nichts gelesen", "nothing read");
            }

            var msg = new StringBuilder();
            msg.Append($"Format: {FormatNames[(int)r.Format]}");
            if (r.Format == Format.Txt)
            {
                msg.Append(r.DecimalIds ? T(" · IDs dezimal", " · ids decimal") : T(" · IDs hex", " · ids hex"));
            }

            msg.Append(T($" · {r.Tiles.Count} Teile", $" · {r.Tiles.Count} parts"));
            if (r.Skipped > 0)
            {
                msg.Append(T($" · {r.Skipped} Zeilen übersprungen", $" · {r.Skipped} lines skipped"));
            }

            foreach (string w in r.Warnings)
            {
                msg.Append("\r\n").Append(w);
            }

            _messages.Text = msg.ToString();
            _importButton.Enabled = r.Tiles.Count > 0;
        }

        private static bool SafeValid(int id)
        {
            try
            {
                return Art.IsValidStatic(id);
            }
            catch
            {
                return true;
            }
        }

        // ---------- import ----------

        private void DoImport()
        {
            if (_parsed == MultiComponentList.Empty)
            {
                return;
            }

            if (Multis.GetComponents(_id) != MultiComponentList.Empty &&
                MessageBox.Show(this, T($"Slot {_id} (0x{_id:X}) ersetzen?", $"Replace slot {_id} (0x{_id:X})?"), "Import", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return;
            }

            Multis.Add(_id, _parsed);
            _changeMultiAction?.Invoke(_id, _parsed);
            Options.ChangedUltimaClass["Multis"] = true;

            if (_setName != null && _saveName.Checked && !string.IsNullOrWhiteSpace(_nameBox.Text))
            {
                _setName(_id, _nameBox.Text.Trim(), _typeBox.SelectedIndex);
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
