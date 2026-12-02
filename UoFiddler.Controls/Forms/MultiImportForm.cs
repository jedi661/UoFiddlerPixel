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
        private static readonly string[] _formatNames =
        {
            "Automatisch erkennen", "TXT (0xID x y z flag)", "UOA Text", "UOA Binär", "WSC", "CSV (Punt's Multi Tool)", "UOX3", "XML (Entry / Item)"
        };

        private static readonly string _filter =
            "Alle Multi-Dateien|*.txt;*.uoa;*.wsc;*.csv;*.xml;*.uox3;*.dfn;*.scp|TXT (*.txt)|*.txt|UOA (*.uoa)|*.uoa|WSC (*.wsc)|*.wsc|CSV (*.csv)|*.csv|XML (*.xml)|*.xml|Alle Dateien|*.*";

        private readonly int _id;
        private readonly Action<int, MultiComponentList> _changeMultiAction;
        private readonly Action<int, string, int> _setName;

        private readonly ComboBox _formatBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        private readonly ComboBox _idModeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly TextBox _fileBox = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox _nameBox = new TextBox { Width = 260 };
        private readonly ComboBox _typeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        private readonly CheckBox _saveName = new CheckBox { Text = "Name in Multilist.xml speichern", AutoSize = true, Checked = true };
        private readonly CheckBox _hexView = new CheckBox { Text = "Binär als ASCII", AutoSize = true };
        private readonly TextBox _textView = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
        private readonly PictureBox _currentPreview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        private readonly PictureBox _newPreview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        private readonly Label _currentInfo = new Label { Dock = DockStyle.Bottom, Height = 36 };
        private readonly Label _newInfo = new Label { Dock = DockStyle.Bottom, Height = 36 };
        private readonly TextBox _messages = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Info };
        private readonly Button _importButton = new Button { Text = "Importieren", Width = 110, Enabled = false };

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

            _formatBox.Items.AddRange(_formatNames);
            _formatBox.SelectedIndex = 0;
            _idModeBox.Items.AddRange(new object[] { "IDs ohne 0x: automatisch", "IDs ohne 0x: hex", "IDs ohne 0x: dezimal" });
            _idModeBox.SelectedIndex = 0;
            _typeBox.Items.AddRange(new object[] { "0: Boat", "1: House", "2: Decoration", "3: Other" });
            _typeBox.SelectedIndex = 1;
            _nameBox.Text = currentName ?? string.Empty;
            _saveName.Enabled = _nameBox.Enabled = _typeBox.Enabled = setName != null;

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
            var browse = new Button { Text = "Durchsuchen…", Dock = DockStyle.Fill };
            browse.Click += (_, _) => Browse();
            fileRow.Controls.Add(new Label { Text = "Datei:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            fileRow.Controls.Add(_fileBox, 1, 0);
            fileRow.Controls.Add(browse, 2, 0);

            // row 2: format / ids
            var optRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, Padding = new Padding(6, 2, 6, 0) };
            optRow.Controls.AddRange(new Control[] { new Label { Text = "Format:", AutoSize = true, Margin = new Padding(0, 6, 2, 0) }, _formatBox, _idModeBox, _hexView });

            // row 3: name
            var nameRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, Padding = new Padding(6, 2, 6, 0) };
            nameRow.Controls.AddRange(new Control[] { new Label { Text = "Name:", AutoSize = true, Margin = new Padding(0, 6, 2, 0) }, _nameBox, new Label { Text = "Typ:", AutoSize = true, Margin = new Padding(8, 6, 2, 0) }, _typeBox, _saveName });

            // middle: previews | file text
            var current = new GroupBox { Text = "Jetzt im Slot", Dock = DockStyle.Fill };
            current.Controls.Add(_currentPreview);
            current.Controls.Add(_currentInfo);
            var neu = new GroupBox { Text = "Neu (Vorschau)", Dock = DockStyle.Fill };
            neu.Controls.Add(_newPreview);
            neu.Controls.Add(_newInfo);
            var previews = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            previews.Controls.Add(current, 0, 0);
            previews.Controls.Add(neu, 1, 0);

            var textGroup = new GroupBox { Text = "Datei (Anfang)", Dock = DockStyle.Fill };
            textGroup.Controls.Add(_textView);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(previews);
            split.Panel2.Controls.Add(textGroup);

            var msgPanel = new Panel { Dock = DockStyle.Bottom, Height = 70, Padding = new Padding(6, 0, 6, 0) };
            msgPanel.Controls.Add(_messages);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Abbrechen", Width = 90, DialogResult = DialogResult.Cancel };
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

            tip.SetToolTip(_idModeBox, "Wie IDs ohne 0x gelesen werden. Automatisch: nur Ziffern und nirgends 0x = dezimal, sonst hex (UoFiddler schreibt immer 0x).");
            tip.SetToolTip(_formatBox, "Automatisch erkennt das Format an Endung und Inhalt.");
            tip.SetToolTip(_saveName, "Name und Typ werden beim Importieren in Multilist.xml eingetragen und in der Liste angezeigt.");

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
                _currentInfo.Text = "leer";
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
                return "keine Teile";
            }

            int minX = tiles.Min(t => (int)t.OffsetX), maxX = tiles.Max(t => (int)t.OffsetX);
            int minY = tiles.Min(t => (int)t.OffsetY), maxY = tiles.Max(t => (int)t.OffsetY);
            int minZ = tiles.Min(t => (int)t.OffsetZ), maxZ = tiles.Max(t => (int)t.OffsetZ);
            return $"{tiles.Count} Teile · {maxX - minX + 1}×{maxY - minY + 1} Felder · z {minZ}..{maxZ}\r\nBereich {minX},{minY} bis {maxX},{maxY}";
        }

        private void Browse()
        {
            using var dialog = new OpenFileDialog { Filter = _filter, CheckFileExists = true, Title = "Multi-Datei wählen" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                SetFile(dialog.FileName);
            }
        }

        private void SetFile(string file)
        {
            _fileBox.Text = file;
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
                    _messages.Text = "Datei nicht gefunden.";
                }

                return;
            }

            int version = ++_parseVersion;
            var format = (Format)_formatBox.SelectedIndex;
            var idMode = (IdMode)_idModeBox.SelectedIndex;
            bool ascii = _hexView.Checked;
            _importButton.Enabled = false;
            _messages.Text = "Lese …";
            UseWaitCursor = true;

            ParseResult r;
            try
            {
                r = await Task.Run(() => Parse(file, format, idMode, ascii));
            }
            catch (Exception ex)
            {
                r = new ParseResult();
                r.Warnings.Add("Fehler: " + ex.Message);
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
                    r.Warnings.Add($"{unknown} IDs ohne Grafik in Art (werden unsichtbar sein).");
                }

                if (r.Tiles.Any(t => t.OffsetZ > 127 || t.OffsetZ < -128))
                {
                    r.Warnings.Add("Teile über z 127 / unter -128: werden gespeichert, die Vorschau zeigt sie aber falsch (sbyte).");
                }
            }
            else
            {
                _newInfo.Text = "nichts gelesen";
            }

            var msg = new StringBuilder();
            msg.Append($"Format: {_formatNames[(int)r.Format]}");
            if (r.Format == Format.Txt)
            {
                msg.Append(r.DecimalIds ? " · IDs dezimal" : " · IDs hex");
            }

            msg.Append($" · {r.Tiles.Count} Teile");
            if (r.Skipped > 0)
            {
                msg.Append($" · {r.Skipped} Zeilen übersprungen");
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
                MessageBox.Show(this, $"Slot {_id} (0x{_id:X}) ersetzen?", "Import", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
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
