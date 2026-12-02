/***************************************************************************
 *
 * $Author: Turley
 * Advanced: Nikodemus
 * 
 * "THE BEER-WARE LICENSE"
 * As long as you retain this notice you can do whatever you want with 
 * this stuff. If we meet some day, and you think this stuff is worth it,
 * you can buy me a beer in return.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using Ultima;
using UoFiddler.Controls.Classes;
using UoFiddler.Controls.Forms;
using UoFiddler.Controls.Helpers;

namespace UoFiddler.Controls.UserControls
{
    public partial class MultisControl : UserControl
    {
        //private readonly string _multiXmlFileName = Path.Combine(Options.AppDataPath, "Multilist.xml");
        private readonly string _multiXmlFileName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Multilist.xml");
        private XmlDocument _xmlDocument;
        //private readonly XmlElement _xmlElementMultis;
        private XmlElement _xmlElementMultis; // Readonly removed

        private int selectedId; // Stores the ID of the selected multi
        private string selectedMultiName; // Stores the name of the selected multi
        private int selectedMultiType;

        private PictureBox _pictureBox;
        private int _previousLineIndex = -1; // Stores the index of the previous line

        private readonly HashSet<int> _hiddenComponentIndices = new HashSet<int>(); // Stores the indices of hidden components

        private List<MultiComponentList.MultiTileEntry> _workingTiles;
        private int _sourceMultiId; // Stores the ID of the source multi for working tiles
        private ushort? _graphicClipboard; // Stores the graphic ID of the copied component

        private TextBox searchTextBox; // TextBox for searching components
        private PictureBox previewPictureBox; // PictureBox for previewing components
        private TextBox hexIdTextBox; // TextBox for displaying the hex ID of the selected component
        private PictureBox hexPreviewPictureBox; // PictureBox for previewing the hex ID of the selected component
        private TextBox targetIdTextBox; // TextBox for displaying the target ID of the selected component

        private readonly Stack<(int index, ushort previousItemId)> _undoStack = new Stack<(int, ushort)>(); // Stack for undo functionality

        private PictureBox referencePreviewPictureBox; // PictureBox for previewing the reference component
        private CheckBox blackTransparentCheckBox; // CheckBox for enabling/disabling black transparency
        private CheckBox whiteTransparentCheckBox; // CheckBox for enabling/disabling white transparency
        private Bitmap _referenceBitmapRaw; // Stores the raw bitmap of the reference component
        private SplitContainer _componentToggleSplitContainer; // SplitContainer for the component toggle layout
        private static readonly string _componentToggleLayoutFile =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GraphicsEditorLayout.xml"); // File path for saving the component toggle layout

        #region [ MultisControl ]
        public MultisControl()
        {
            InitializeComponent();
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            _refMarker = this;

            if (!File.Exists(_multiXmlFileName))
            {
                return;
            }

            _xmlDocument = new XmlDocument();
            _xmlDocument.Load(_multiXmlFileName);
            _xmlElementMultis = _xmlDocument["Multis"];

            // Initialize the selectedId variable.
            if (TreeViewMulti.SelectedNode != null)
            {
                selectedId = int.Parse(TreeViewMulti.SelectedNode.Name);
            }

            // Initialize the selectedMultiName variable.
            if (TreeViewMulti.SelectedNode != null)
            {
                selectedMultiName = TreeViewMulti.SelectedNode.Text;
            }

            // Event handler for the KeyUp event of the ToolStripTextBoxSearch
            ToolStripTextBoxSearch.KeyUp += ToolStripTextBoxSearch_KeyUp;

            InitializePictureBox(); // Visual highlighting Picturebox
        }
        #endregion

        #region [ ComponentListEntry ] // Helper class to represent a component entry in the list
        private sealed class ComponentListEntry
        {
            public int Index { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }
        #endregion

        private bool _loaded; // Flag to indicate if the control has been loaded
        private bool _showFreeSlots; // Flag to indicate if free slots should be shown in the TreeView
        private readonly MultisControl _refMarker; // Reference to the current instance of the MultisControl
        private Color _backgroundImageColor = Color.White; // Background color for exported images
        private bool _useTransparencyForPng = true; // Flag to indicate if transparency should be used for PNG exports

        #region [ Names / tree ]
        private sealed class MultiName
        {
            public string Name;
            public int Type = 3;
            public string ToolTip;
        }

        private Dictionary<int, MultiName> _names;

        /// <summary>
        /// Names and tooltips of Multilist.xml, read once (instead of two XPath searches per multi)
        /// </summary>
        private Dictionary<int, MultiName> Names
        {
            get
            {
                if (_names != null)
                {
                    return _names;
                }

                _names = new Dictionary<int, MultiName>();
                if (_xmlElementMultis == null)
                {
                    return _names;
                }

                foreach (XmlNode n in _xmlElementMultis.ChildNodes)
                {
                    if (n is not XmlElement el || !int.TryParse(el.GetAttribute("id"), out int id))
                    {
                        continue;
                    }

                    if (!_names.TryGetValue(id, out MultiName entry))
                    {
                        _names[id] = entry = new MultiName();
                    }

                    if (el.Name == "Multi")
                    {
                        entry.Name = el.GetAttribute("name");
                        if (int.TryParse(el.GetAttribute("type"), out int type))
                        {
                            entry.Type = type;
                        }
                    }
                    else if (el.Name == "ToolTip")
                    {
                        entry.ToolTip = el.GetAttribute("text");
                    }
                }

                return _names;
            }
        }

        /// <summary>
        /// Name of a multi from Multilist.xml (empty if none)
        /// </summary>
        public string GetMultiName(int id)
        {
            return Names.TryGetValue(id, out MultiName n) ? n.Name ?? string.Empty : string.Empty;
        }

        private string NodeText(int id)
        {
            return Names.TryGetValue(id, out MultiName n) && !string.IsNullOrEmpty(n.Name) ? $"{id,5} (0x{id:X}) {n.Name}" : $"{id,5} (0x{id:X})";
        }

        private string NodeToolTip(int id)
        {
            if (!Names.TryGetValue(id, out MultiName n))
            {
                return string.Empty;
            }

            return string.IsNullOrEmpty(n.ToolTip) ? n.Name ?? string.Empty : $"{n.Name}\r\n{n.ToolTip}";
        }

        private TreeNode NewNode(int id, MultiComponentList multi)
        {
            return new TreeNode(NodeText(id)) { Name = id.ToString(), Tag = multi, ToolTipText = NodeToolTip(id) };
        }

        /// <summary>
        /// The multi of a tree node; read from multi.mul only when it is needed
        /// </summary>
        private static MultiComponentList MultiOf(TreeNode node)
        {
            if (node == null)
            {
                return MultiComponentList.Empty;
            }

            if (node.Tag is MultiComponentList m)
            {
                return m;
            }

            m = int.TryParse(node.Name, out int id) ? Multis.GetComponents(id) : MultiComponentList.Empty;
            node.Tag = m;
            return m;
        }

        /// <summary>
        /// Builds the list fast: only the index of multi.mul is checked, the multis themselves are read when selected
        /// </summary>
        private void BuildTree()
        {
            TreeViewMulti.BeginUpdate();
            try
            {
                TreeViewMulti.Nodes.Clear();
                var cache = new List<TreeNode>();
                for (int i = 0; i < Multis.MaximumMultiIndex; ++i)
                {
                    bool exists = Multis.Exists(i);
                    if (!exists && !_showFreeSlots)
                    {
                        continue;
                    }

                    TreeNode node = NewNode(i, exists ? null : MultiComponentList.Empty);
                    if (!exists)
                    {
                        node.ForeColor = Color.Red;
                    }

                    cache.Add(node);
                }

                TreeViewMulti.Nodes.AddRange(cache.ToArray());
            }
            finally
            {
                TreeViewMulti.EndUpdate();
            }
        }

        private void SelectId(int id)
        {
            TreeNode node = id >= 0 ? FindNodeById(TreeViewMulti.Nodes, id) : null;
            if (node != null)
            {
                TreeViewMulti.SelectedNode = node;
                node.EnsureVisible();
            }
            else if (TreeViewMulti.Nodes.Count > 0)
            {
                TreeViewMulti.SelectedNode = TreeViewMulti.Nodes[0];
            }
        }
        #endregion

        #region [ Reload ]
        /// <summary>
        /// ReLoads if loaded
        /// </summary>
        private void Reload()
        {
            if (_loaded)
            {
                OnLoad(this, EventArgs.Empty);
            }
        }
        #endregion

        #region [ OnLoad ]
        private void OnLoad(object sender, EventArgs e)
        {
            if (IsAncestorSiteInDesignMode || FormsDesignerHelper.IsInDesignMode())
            {
                return;
            }

            Cursor.Current = Cursors.WaitCursor;

            Options.LoadedUltimaClass["TileData"] = true;
            Options.LoadedUltimaClass["Art"] = true;
            Options.LoadedUltimaClass["Multis"] = true;
            Options.LoadedUltimaClass["Hues"] = true;

            BuildTree();

            if (TreeViewMulti.Nodes.Count > 0)
            {
                TreeViewMulti.SelectedNode = TreeViewMulti.Nodes[0];
            }

            if (!_loaded)
            {
                ControlEvents.FilePathChangeEvent += OnFilePathChangeEvent;
                ControlEvents.MultiChangeEvent += OnMultiChangeEvent;
            }

            _loaded = true;
            Cursor.Current = Cursors.Default;
        }
        #endregion

        #region [ OnFilePathChangeEvent ]
        private void OnFilePathChangeEvent()
        {
            Reload();
        }
        #endregion

        #region [ OnMultiChangeEvent ]
        private void OnMultiChangeEvent(object sender, int id)
        {
            if (!_loaded)
            {
                return;
            }

            if (sender.Equals(this))
            {
                return;
            }

            MultiComponentList multi = Multis.GetComponents(id);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            bool done = false;
            for (int i = 0; i < TreeViewMulti.Nodes.Count; ++i)
            {
                if (id == int.Parse(TreeViewMulti.Nodes[i].Name))
                {
                    TreeViewMulti.Nodes[i].Tag = multi;
                    TreeViewMulti.Nodes[i].ForeColor = Color.Black;
                    if (i == TreeViewMulti.SelectedNode.Index)
                    {
                        AfterSelect_Multi(this, null);
                    }

                    done = true;
                    break;
                }

                if (id >= int.Parse(TreeViewMulti.Nodes[i].Name))
                {
                    continue;
                }

                TreeNode node = NewNode(id, multi);
                TreeViewMulti.Nodes.Insert(i, node);
                done = true;
                break;
            }

            if (!done)
            {
                TreeNode node = NewNode(id, multi);
                TreeViewMulti.Nodes.Add(node);
            }
        }
        #endregion

        #region [ ChangeMulti ]
        public void ChangeMulti(int id, MultiComponentList multi)
        {
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int index = _refMarker.TreeViewMulti.SelectedNode.Index;
            if (int.Parse(_refMarker.TreeViewMulti.SelectedNode.Name) != id)
            {
                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    if (int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name) != id)
                    {
                        continue;
                    }

                    index = i;
                    break;
                }
            }
            _refMarker.TreeViewMulti.Nodes[index].Tag = multi;
            _refMarker.TreeViewMulti.Nodes[index].ForeColor = Color.Black;
            if (index != _refMarker.TreeViewMulti.SelectedNode.Index)
            {
                _refMarker.TreeViewMulti.SelectedNode = _refMarker.TreeViewMulti.Nodes[index];
            }

            AfterSelect_Multi(this, null);
            ControlEvents.FireMultiChangeEvent(this, id);
        }
        #endregion

        #region [ AfterSelect_Multi ]
        private void AfterSelect_Multi(object sender, TreeViewEventArgs e)
        {
            _hiddenComponentIndices.Clear();

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                HeightChangeMulti.Maximum = 0;
                toolTip.SetToolTip(HeightChangeMulti, "MaxHeight: 0");
                StatusMultiText.Text = "Size: 0,0 MaxHeight: 0 MultiRegion: 0,0,0,0";
            }
            else
            {
                HeightChangeMulti.Maximum = multi.MaxHeight;
                toolTip.SetToolTip(HeightChangeMulti,
                    $"MaxHeight: {HeightChangeMulti.Maximum - HeightChangeMulti.Value}");
                StatusMultiText.Text =
                    $"Size: {multi.Width},{multi.Height} MaxHeight: {multi.MaxHeight} MultiRegion: {multi.Min.X},{multi.Min.Y},{multi.Max.X},{multi.Max.Y} Surface: {multi.Surface}";
            }

            if (_componentToggleForm != null && _componentToggleForm.Visible && multi != MultiComponentList.Empty)
            {
                // Beim Multi-Wechsel muss auch die Arbeitskopie neu geladen werden, sonst zeigt der Editor die alte Multi
                _sourceMultiId = int.Parse(TreeViewMulti.SelectedNode.Name);
                _workingTiles = multi.SortedTiles.ToList();
                PopulateComponentToggleList(searchTextBox.Text);
            }

            ChangeComponentList(multi);
            MultiPictureBox.Invalidate();
        }
        #endregion

        #region [ OnPaint_MultiPic ]
        private void OnPaint_MultiPic(object sender, PaintEventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            if (MultiOf(TreeViewMulti.SelectedNode) == MultiComponentList.Empty)
            {
                e.Graphics.Clear(Color.White);
                return;
            }
            int h = HeightChangeMulti.Maximum - HeightChangeMulti.Value;

            IReadOnlyList<MultiComponentList.MultiTileEntry> tiles = (_workingTiles != null && _componentToggleForm != null && _componentToggleForm.Visible)
                ? _workingTiles
                : MultiOf(TreeViewMulti.SelectedNode).SortedTiles;

            // render only when something changed - before, every repaint (window moved, tooltip, mouse) drew all parts again
            // and the old picture was never freed
            Bitmap mMainPictureMulti = GetRenderedMulti(tiles, h);

            if (mMainPictureMulti == null)
            {
                e.Graphics.Clear(Color.White);
                return;
            }
            Point location = Point.Empty;
            Size size = MultiPictureBox.Size;
            Rectangle destRect;
            if (mMainPictureMulti.Height < size.Height && mMainPictureMulti.Width < size.Width)
            {
                location.X = (MultiPictureBox.Width - mMainPictureMulti.Width) / 2;
                location.Y = (MultiPictureBox.Height - mMainPictureMulti.Height) / 2;
                destRect = new Rectangle(location, mMainPictureMulti.Size);
            }
            else if (mMainPictureMulti.Height < size.Height)
            {
                location.X = 0;
                location.Y = (MultiPictureBox.Height - mMainPictureMulti.Height) / 2;
                destRect = mMainPictureMulti.Width > size.Width
                    ? new Rectangle(location, new Size(size.Width, mMainPictureMulti.Height))
                    : new Rectangle(location, mMainPictureMulti.Size);
            }
            else if (mMainPictureMulti.Width < size.Width)
            {
                location.X = (MultiPictureBox.Width - mMainPictureMulti.Width) / 2;
                location.Y = 0;
                destRect = mMainPictureMulti.Height > size.Height
                    ? new Rectangle(location, new Size(mMainPictureMulti.Width, size.Height))
                    : new Rectangle(location, mMainPictureMulti.Size);
            }
            else
            {
                destRect = new Rectangle(new Point(0, 0), size);
            }

            if (destRect.Size == mMainPictureMulti.Size)
            {
                e.Graphics.DrawImageUnscaled(mMainPictureMulti, destRect.Location);
            }
            else
            {
                e.Graphics.DrawImageUnscaled(GetScaledMulti(mMainPictureMulti, destRect.Size), destRect.Location);
            }
        }

        private Bitmap _renderCache;
        private long _renderKey;
        private Bitmap _scaledCache;
        private Size _scaledSize;

        /// <summary>
        /// A key over the parts, the height and the hidden parts - changes when anything that is drawn changes
        /// </summary>
        private long RenderKey(IReadOnlyList<MultiComponentList.MultiTileEntry> tiles, int height)
        {
            unchecked
            {
                long k = (long)1469598103934665603;
                k = (k ^ tiles.Count) * 1099511628211;
                k = (k ^ height) * 1099511628211;
                for (int i = 0; i < tiles.Count; ++i)
                {
                    var t = tiles[i];
                    k = (k ^ (((long)t.ItemId << 32) | (uint)((t.OffsetX & 0xFFF) | ((t.OffsetY & 0xFFF) << 12) | ((t.OffsetZ & 0xFF) << 24)))) * 1099511628211;
                }

                long hidden = 0;
                foreach (int i in _hiddenComponentIndices)
                {
                    hidden += (i + 1) * 2654435761L;
                }

                return (k ^ hidden ^ (_hiddenComponentIndices.Count * 40503L)) * 1099511628211;
            }
        }

        private Bitmap GetRenderedMulti(IReadOnlyList<MultiComponentList.MultiTileEntry> tiles, int height)
        {
            long key = RenderKey(tiles, height);
            if (_renderCache != null && key == _renderKey)
            {
                return _renderCache;
            }

            _renderCache?.Dispose();
            _scaledCache?.Dispose();
            _scaledCache = null;
            _renderCache = RenderMultiImage(tiles, height);
            _renderKey = key;
            return _renderCache;
        }

        private Bitmap GetScaledMulti(Bitmap source, Size size)
        {
            if (_scaledCache != null && _scaledSize == size)
            {
                return _scaledCache;
            }

            _scaledCache?.Dispose();
            _scaledCache = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height));
            using (Graphics g = Graphics.FromImage(_scaledCache))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, new Rectangle(Point.Empty, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
            }

            _scaledSize = size;
            return _scaledCache;
        }
        #endregion


        #region [ OnValue_HeightChangeMulti ]
        private void OnValue_HeightChangeMulti(object sender, EventArgs e)
        {
            toolTip.SetToolTip(HeightChangeMulti, $"MaxHeight: {HeightChangeMulti.Maximum - HeightChangeMulti.Value}");
            MultiPictureBox.Invalidate();
        }
        #endregion

        #region [ ChangeComponentList ]
        private MultiComponentList _componentListPending;
        private MultiComponentList _componentListShown;
        private string[] _componentLines = Array.Empty<string>();

        /// <summary>
        /// Lines of the component list, kept once (RichTextBox.Lines splits the whole text on every call -
        /// with 20000 parts that made every mouse move slow)
        /// </summary>
        private string[] ComponentLines
        {
            get
            {
                FillComponentList();
                return _componentLines;
            }
        }

        private void ChangeComponentList(MultiComponentList multi)
        {
            // the list is only built when its tab is shown: 20000 lines into a RichTextBox take a while
            _componentListPending = multi;
            if (tabControl3.SelectedTab == tabPage6)
            {
                FillComponentList();
            }
        }

        private void FillComponentList()
        {
            if (ReferenceEquals(_componentListShown, _componentListPending))
            {
                return;
            }

            MultiComponentList multi = _componentListPending;
            _componentListShown = multi;
            _previousLineIndex = -1;
            if (multi == null || multi == MultiComponentList.Empty)
            {
                _componentLines = Array.Empty<string>();
                MultiComponentBox.Clear();
                return;
            }

            bool isUohsa = Art.IsUOAHS();
            var lines = new List<string>(multi.SortedTiles?.Length ?? 0);
            for (int x = 0; x < multi.Width; ++x)
            {
                for (int y = 0; y < multi.Height; ++y)
                {
                    foreach (var mTile in multi.Tiles[x][y])
                    {
                        lines.Add(isUohsa
                            ? $"0x{mTile.Id:X4} {x,3} {y,3} {mTile.Z,2} {mTile.Flag,2} {mTile.Unk1,2}"
                            : $"0x{mTile.Id:X4} {x,3} {y,3} {mTile.Z,2} {mTile.Flag,2}");
                    }
                }
            }

            _componentLines = lines.ToArray();
            Cursor old = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            MultiComponentBox.SuspendLayout();
            MultiComponentBox.Text = string.Join("\n", _componentLines) + (_componentLines.Length > 0 ? "\n" : string.Empty);
            MultiComponentBox.ResumeLayout();
            Cursor.Current = old;
        }
        #endregion

        #region [ Extract_Image_ClickBmp ]
        private void Extract_Image_ClickBmp(object sender, EventArgs e)
        {
            ExtractMultiImage(ImageFormat.Bmp, _backgroundImageColor);
        }
        #endregion

        #region [ Extract_Image_ClickTiff ]
        private void Extract_Image_ClickTiff(object sender, EventArgs e)
        {
            ExtractMultiImage(ImageFormat.Tiff, _backgroundImageColor);
        }
        #endregion

        #region [ Extract_Image_ClickJpg ]
        private void Extract_Image_ClickJpg(object sender, EventArgs e)
        {
            ExtractMultiImage(ImageFormat.Jpeg, _backgroundImageColor);
        }
        #endregion

        #region [ Extract_Image_ClickPng ]
        private void Extract_Image_ClickPng(object sender, EventArgs e)
        {
            ExtractMultiImage(ImageFormat.Png, _useTransparencyForPng ? Color.Transparent : _backgroundImageColor);
        }
        #endregion

        #region [ ExtractMultiImage ]
        private void ExtractMultiImage(ImageFormat imageFormat, Color backgroundColor)
        {
            string fileExtension = Utils.GetFileExtensionFor(imageFormat);
            string floorSuffix = HeightChangeMulti.Value > 0
                ? $"_Z{HeightChangeMulti.Value:000}"
                : string.Empty;

            string fileName = Path.Combine(Options.OutputPath, $"Multi 0x{int.Parse(TreeViewMulti.SelectedNode.Name):X4}{floorSuffix}.{fileExtension}");

            int selectedMaxHeight = HeightChangeMulti.Maximum - HeightChangeMulti.Value;

            using (Bitmap multiBitmap = MultiOf(TreeViewMulti.SelectedNode)?.GetImage(selectedMaxHeight))
            {
                if (multiBitmap == null)
                {
                    return;
                }

                SaveImage(multiBitmap, fileName, imageFormat, backgroundColor);

                MessageBox.Show($"Multi saved to {fileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region [ SaveImage ]
        private static void SaveImage(Image sourceImage, string fileName, ImageFormat imageFormat, Color backgroundColor)
        {
            using (Bitmap newBitmap = new Bitmap(sourceImage.Width, sourceImage.Height))
            using (Graphics newGraph = Graphics.FromImage(newBitmap))
            {
                newGraph.Clear(backgroundColor);
                newGraph.DrawImage(sourceImage, new Point(0, 0));
                newGraph.Save();

                newBitmap.Save(fileName, imageFormat);
            }
        }
        #endregion

        #region [ OnClickFreeSlots ]
        private void OnClickFreeSlots(object sender, EventArgs e)
        {
            _showFreeSlots = !_showFreeSlots;
            int selected = TreeViewMulti.SelectedNode != null ? int.Parse(TreeViewMulti.SelectedNode.Name) : -1;
            BuildTree();
            SelectId(selected);
        }
        #endregion

        #region [ OnExportTextFile ]
        private void OnExportTextFile(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int id = int.Parse(TreeViewMulti.SelectedNode.Name);

            string path = Options.OutputPath;
            string fileName = Path.Combine(path, $"Multi 0x{id:X}.txt");
            multi.ExportToTextFile(fileName);
            MessageBox.Show($"Multi saved to {fileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
        }
        #endregion

        #region [ OnExportWscFile ]
        private void OnExportWscFile(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int id = int.Parse(TreeViewMulti.SelectedNode.Name);

            string path = Options.OutputPath;
            string fileName = Path.Combine(path, $"Multi 0x{id:X}.wsc");
            multi.ExportToWscFile(fileName);
            MessageBox.Show($"Multi saved to {fileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
        }
        #endregion

        #region [ OnExportUOAFile ]
        private void OnExportUOAFile(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int id = int.Parse(TreeViewMulti.SelectedNode.Name);

            string path = Options.OutputPath;
            string fileName = Path.Combine(path, $"Multi 0x{id:X}.uoa");
            multi.ExportToUOAFile(fileName);
            MessageBox.Show($"Multi saved to {fileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
        }
        #endregion

        #region [ OnClickSave ]
        private void OnClickSave(object sender, EventArgs e)
        {
            Multis.Save(Options.OutputPath);
            MessageBox.Show($"Saved to {Options.OutputPath}", "Save", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
            Options.ChangedUltimaClass["Multis"] = false;
        }
        #endregion

        #region [ OnClickRemove ]
        private void OnClickRemove(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int id = int.Parse(TreeViewMulti.SelectedNode.Name);
            DialogResult result = MessageBox.Show(string.Format("Are you sure to remove {0} (0x{0:X})", id), "Remove",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
            {
                return;
            }

            Multis.Remove(id);
            TreeViewMulti.SelectedNode.Remove();
            Options.ChangedUltimaClass["Multis"] = true;
            ControlEvents.FireMultiChangeEvent(this, id);
        }
        #endregion

        #region [ OnClickImport ]
        private void OnClickImport(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            // the dialog shows the multi in the slot and the new one and asks before replacing
            int id = int.Parse(TreeViewMulti.SelectedNode.Name);
            using (var dialog = new MultiImportForm(id, ChangeMulti, GetMultiName(id), SetMultiName))
            {
                dialog.ShowDialog(this);
            }
        }
        #endregion

        #region [ OnClick_SaveAllBmp ]
        private void OnClick_SaveAllBmp(object sender, EventArgs e)
        {
            ExportAllMultis(ImageFormat.Bmp, _backgroundImageColor);
        }
        #endregion

        #region [ OnClick_SaveAllTiff ]
        private void OnClick_SaveAllTiff(object sender, EventArgs e)
        {
            ExportAllMultis(ImageFormat.Tiff, _backgroundImageColor);
        }
        #endregion

        #region [ OnClick_SaveAllJpg ]
        private void OnClick_SaveAllJpg(object sender, EventArgs e)
        {
            ExportAllMultis(ImageFormat.Jpeg, _backgroundImageColor);
        }
        #endregion

        #region [ OnClick_SaveAllPng ]
        private void OnClick_SaveAllPng(object sender, EventArgs e)
        {
            ExportAllMultis(ImageFormat.Png, _useTransparencyForPng ? Color.Transparent : _backgroundImageColor);
        }
        #endregion

        #region [ ExportAllMulti ]
        private void ExportAllMultis(ImageFormat imageFormat, Color backgroundColor)
        {
            string fileExtension = Utils.GetFileExtensionFor(imageFormat);

            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select directory";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; i++)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    const int maximumMultiHeight = 127;
                    string fileName = Path.Combine(dialog.SelectedPath, $"Multi 0x{index:X4}.{fileExtension}");

                    using (Bitmap multiBitmap = MultiOf(_refMarker.TreeViewMulti.Nodes[i])?.GetImage(maximumMultiHeight))
                    {
                        if (multiBitmap != null)
                        {
                            SaveImage(multiBitmap, fileName, imageFormat, backgroundColor);
                        }
                    }
                }

                MessageBox.Show($"All Multis saved to {dialog.SelectedPath}", "Saved", MessageBoxButtons.OK,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region  [ OnClick_SaveAllText ]
        private void OnClick_SaveAllText(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select directory";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    MultiComponentList multi = MultiOf(_refMarker.TreeViewMulti.Nodes[i]);
                    if (multi == MultiComponentList.Empty)
                    {
                        continue;
                    }

                    string fileName = Path.Combine(dialog.SelectedPath, $"Multi 0x{index:X4}.txt");
                    multi.ExportToTextFile(fileName);
                }
                MessageBox.Show($"All Multis saved to {dialog.SelectedPath}", "Saved", MessageBoxButtons.OK,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region [ OnClick_SaveAllUOA ]
        private void OnClick_SaveAllUOA(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select directory";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    MultiComponentList multi = MultiOf(_refMarker.TreeViewMulti.Nodes[i]);
                    if (multi == MultiComponentList.Empty)
                    {
                        continue;
                    }

                    string fileName = Path.Combine(dialog.SelectedPath, $"Multi 0x{index:X4}.uoa");
                    multi.ExportToUOAFile(fileName);
                }
                MessageBox.Show($"All Multis saved to {dialog.SelectedPath}", "Saved", MessageBoxButtons.OK,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region [ OnClick_SaveAllWSC ]
        private void OnClick_SaveAllWSC(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select directory";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    MultiComponentList multi = MultiOf(_refMarker.TreeViewMulti.Nodes[i]);
                    if (multi == MultiComponentList.Empty)
                    {
                        continue;
                    }

                    string fileName = Path.Combine(dialog.SelectedPath, $"Multi 0x{index:X4}.wsc");
                    multi.ExportToWscFile(fileName);
                }
                MessageBox.Show($"All Multis saved to {dialog.SelectedPath}", "Saved", MessageBoxButtons.OK,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region [ OnClick_SaveAllCSV ]
        private void OnClick_SaveAllCSV(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select directory";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    MultiComponentList multi = MultiOf(_refMarker.TreeViewMulti.Nodes[i]);
                    if (multi == MultiComponentList.Empty)
                    {
                        continue;
                    }

                    string fileName = Path.Combine(dialog.SelectedPath, $"{index:D4}.csv");
                    multi.ExportToCsvFile(fileName);
                }
                MessageBox.Show($"All Multis saved to {dialog.SelectedPath}", "Saved", MessageBoxButtons.OK,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region [ OnClick_SaveAllUox3 ]
        private void OnClick_SaveAllUox3(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select directory";
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    MultiComponentList multi = MultiOf(_refMarker.TreeViewMulti.Nodes[i]);
                    if (multi == MultiComponentList.Empty)
                    {
                        continue;
                    }

                    string fileName = Path.Combine(dialog.SelectedPath, $"Multi 0x{index:X4}.uox3");
                    multi.ExportToUox3File(fileName);
                }
                MessageBox.Show($"All Multis saved to {dialog.SelectedPath}", "Saved", MessageBoxButtons.OK,
                    MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            }
        }
        #endregion

        #region [ OnExportCsvFile ]
        private void OnExportCsvFile(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int id = int.Parse(TreeViewMulti.SelectedNode.Name);

            string path = Options.OutputPath;
            string fileName = Path.Combine(path, $"{id:D4}.csv");
            multi.ExportToCsvFile(fileName);
            MessageBox.Show($"Multi saved to {fileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
        }
        #endregion

        #region [ OnExportUox3File ]
        private void OnExportUox3File(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            int id = int.Parse(TreeViewMulti.SelectedNode.Name);

            string path = Options.OutputPath;
            string fileName = Path.Combine(path, $"Multi 0x{id:X4}.uox3");
            multi.ExportToUox3File(fileName);
            MessageBox.Show($"Multi saved to {fileName}", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
        }
        #endregion

        #region [ ChangeBackgroundColorToolStripMenuItem ]
        private void ChangeBackgroundColorToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (colorDialog.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            _backgroundImageColor = colorDialog.Color;
            MultiPictureBox.BackColor = _backgroundImageColor;
        }
        #endregion

        #region [ UseTransparencyForPNGToolStripMenuItem ]
        private void UseTransparencyForPNGToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            _useTransparencyForPng = UseTransparencyForPNGToolStripMenuItem.Checked;
        }
        #endregion  

        #region [ Edit ] Old

        /*private void editToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Überprüfe, ob ein Knoten ausgewählt ist
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            // Hole die ausgewählte ID
            int selectedID = int.Parse(TreeViewMulti.SelectedNode.Name);

            // Öffne das Bearbeitungsfenster für das ausgewählte Multi
            EditMultiForm editForm = new EditMultiForm(selectedMultiName, selectedID, selectedMultiType);
            if (editForm.ShowDialog() == DialogResult.OK)
            {
                // Speichere die Änderungen in der Multilist.xml Datei
                string newName = editForm.MultiName;
                int newId = editForm.MultiID;
                int newType = editForm.SelectedMultiType;
                int idToFind = selectedID; // Verwende die ausgewählte ID als ID zum Suchen
                SaveChangesToXml(newName, newId, newType, idToFind);
            }
        }*/

        #region  editToolStripMenuItem
        private void editToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            RenameMulti(int.Parse(TreeViewMulti.SelectedNode.Name));
        }

        /// <summary>
        /// Name and type of a multi in Multilist.xml; the tree shows the new name at once
        /// </summary>
        public void RenameMulti(int id)
        {
            Names.TryGetValue(id, out MultiName entry);
            using (var editForm = new EditMultiForm(entry?.Name ?? string.Empty, id, Math.Clamp(entry?.Type ?? 3, 0, 3)))
            {
                if (editForm.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                SetMultiName(id, editForm.MultiName, editForm.SelectedMultiType);
            }
        }

        /// <summary>
        /// Writes name and type into Multilist.xml (next to UOFiddler.exe) and updates the tree
        /// </summary>
        public void SetMultiName(int id, string name, int type)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                return;
            }

            try
            {
                SaveChangesToXml(name, id, type, id);
                _xmlDocument ??= new XmlDocument();
                _xmlDocument.Load(_multiXmlFileName);
                _xmlElementMultis = _xmlDocument["Multis"];
                _names = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Multilist.xml", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            TreeNode node = FindNodeById(TreeViewMulti.Nodes, id);
            if (node != null)
            {
                node.Text = NodeText(id);
                node.ToolTipText = NodeToolTip(id);
            }
        }
        #endregion

        #region SaveChangesToXml
        private void SaveChangesToXml(string newName, int newId, int newType, int idToFind)
        {
            // Load the XML file
            XmlDocument doc = new XmlDocument();
            if (File.Exists(_multiXmlFileName))
            {
                doc.Load(_multiXmlFileName);
            }
            else
            {
                doc.AppendChild(doc.CreateElement("Multis"));
            }

            // Find the multi-element with the selected ID
            XmlNode multiNode = null;
            XmlNodeList multiNodes = doc.SelectNodes("/Multis/Multi");
            foreach (XmlNode node in multiNodes)
            {
                if (node.Attributes?["id"]?.Value == idToFind.ToString())
                {
                    multiNode = node;
                    break;
                }
            }

            if (multiNode != null)
            {
                // If the multi-element exists, update the name, id and type attribute
                ((XmlElement)multiNode).SetAttribute("name", newName);
                ((XmlElement)multiNode).SetAttribute("id", newId.ToString());
                ((XmlElement)multiNode).SetAttribute("type", newType.ToString());
            }
            else
            {
                // If the multi element does not exist, create it
                XmlNode multisNode = doc.SelectSingleNode("/Multis");
                XmlNode newNode = doc.CreateElement("Multi");

                XmlAttribute nameAttr = doc.CreateAttribute("name");
                nameAttr.Value = newName;
                newNode.Attributes.Append(nameAttr);

                XmlAttribute idAttr = doc.CreateAttribute("id");
                idAttr.Value = newId.ToString();
                newNode.Attributes.Append(idAttr);

                XmlAttribute typeAttr = doc.CreateAttribute("type");
                typeAttr.Value = newType.ToString();
                newNode.Attributes.Append(typeAttr);

                // Add the new multi-element in the correct place
                XmlNode previousNode = null;
                foreach (XmlNode node in multiNodes)
                {
                    if (int.TryParse(node.Attributes?["id"]?.Value, out int nodeId) && nodeId > newId)
                    {
                        break;
                    }

                    previousNode = node;
                }

                if (previousNode != null)
                {
                    multisNode.InsertAfter(newNode, previousNode);
                }
                else
                {
                    multisNode.PrependChild(newNode);
                }
            }

            // Save the changes to the XML file
            doc.Save(_multiXmlFileName);
        }
        #endregion

        #region AddNewEntryToXm
        private void AddNewEntryToXml(int id, string name, int type)
        {
            // Load the XML file
            XmlDocument doc = new XmlDocument();
            if (File.Exists(_multiXmlFileName))
            {
                doc.Load(_multiXmlFileName);
            }
            else
            {
                doc.AppendChild(doc.CreateElement("Multis"));
            }

            // Create a new multi-element
            XmlElement multiElement = doc.CreateElement("Multi");
            multiElement.SetAttribute("id", id.ToString());
            multiElement.SetAttribute("name", name);
            multiElement.SetAttribute("type", type.ToString());

            // Find the multis element
            XmlNode multisElement = doc.SelectSingleNode("/Multis");
            if (multisElement == null)
            {
                // If the Multis element doesn't exist, create it
                multisElement = doc.CreateElement("Multis");
                doc.AppendChild(multisElement);
            }

            // Insert the new multi-element in the correct place
            XmlNodeList multiNodes = multisElement.SelectNodes("/Multis/Multi");
            bool inserted = false;
            foreach (XmlNode multiNode in multiNodes)
            {
                int currentId = int.Parse(multiNode.Attributes["id"].Value);
                if (currentId > id)
                {
                    multisElement.InsertBefore(multiElement, multiNode);
                    inserted = true;
                    break;
                }
            }

            if (!inserted)
            {
                // If the new multi element has not been inserted, add it at the end
                multisElement.AppendChild(multiElement);
            }

            // Save the changes to the XML file
            doc.Save(_multiXmlFileName);
        }
        #endregion

        #endregion

        #region [ copy Multilist.xml ]
        // Reload the Multilist.xml file.
        private void reloadToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Check if the Multilist.xml file exists.
            if (!File.Exists(_multiXmlFileName))
            {
                return;
            }

            // Reload the Multilist.xml file.
            _xmlDocument ??= new XmlDocument();
            _xmlDocument.Load(_multiXmlFileName);
            _xmlElementMultis = _xmlDocument["Multis"];
            _names = null;

            // Update the display.
            Reload();
        }

        // Copy the Multilist.xml file to the OLDScript directory.
        private void saveToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Check if the Multilist.xml file exists.
            if (!File.Exists(_multiXmlFileName))
            {
                return;
            }

            // Check if the OLDScript directory exists.
            string oldScriptDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "OLDScript");
            if (!Directory.Exists(oldScriptDirectory))
            {
                // Create the OLDScript directory.
                Directory.CreateDirectory(oldScriptDirectory);
            }

            // Copy the Multilist.xml file to the OLDScript directory.
            string destinationFileName = Path.Combine(oldScriptDirectory, "Multilist.xml");
            File.Copy(_multiXmlFileName, destinationFileName, true);
        }
        #endregion

        #region [ copyToolStripMenuItem ]
        private void copyToolStripMenuItem_Click(object sender, EventArgs e)
        {
            FillComponentList();
            if (!string.IsNullOrEmpty(MultiComponentBox.Text))
            {
                Clipboard.SetText(MultiComponentBox.Text);
            }
        }
        #endregion

        #region [ TabControl3_SelectedIndexChanged ]
        private void TabControl3_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (tabControl3.SelectedTab == tabPage5)
            {
                MultiComponentBox.ContextMenuStrip = contextMenuStrip1;
                _pictureBox.Visible = false; // Hide the PictureBox when on tabPage5
            }
            else if (tabControl3.SelectedTab == tabPage6)
            {
                FillComponentList();
                MultiComponentBox.ContextMenuStrip = contextMenuStrip3;
                // Do nothing, allow the PictureBox to be controlled by MouseMove and other events
            }
            else
            {
                _pictureBox.Visible = false; // Hide the PictureBox for other tabs
            }
        }
        #endregion

        #region [ Copy Image Clipboard ]
        private void copyclipboardToolStripMenuItem1_Click(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode != null)
            {
                MultiComponentList selectedComponent = MultiOf(TreeViewMulti.SelectedNode);
                if (selectedComponent != MultiComponentList.Empty)
                {
                    Bitmap image = selectedComponent.GetImage(HeightChangeMulti.Maximum - HeightChangeMulti.Value);
                    if (image != null)
                    {
                        try
                        {
                            Clipboard.SetImage(image);
                            MessageBox.Show("The image was successfully copied to the clipboard.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("An error occurred while copying the image to the clipboard.: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        finally
                        {
                            image.Dispose(); // Release the image to free up resources.
                        }
                        return;
                    }
                }
            }

            MessageBox.Show("There is no image available to copy to the clipboard.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

        }
        #endregion

        #region [ New Search KeyUp event of ToolStripTextBoxSearch ]
        // Event handler for the KeyUp event of ToolStripTextBoxSearch.
        private void ToolStripTextBoxSearch_KeyUp(object sender, KeyEventArgs e)
        {
            string text = ToolStripTextBoxSearch.Text.Trim();
            if (text.Length == 0)
            {
                return;
            }

            // id (decimal or 0x hex) or a part of the name; Enter jumps to the next hit
            int searchId;
            bool isId = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? int.TryParse(text.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out searchId)
                : int.TryParse(text, out searchId);
            if (!isId)
            {
                int startAt = TreeViewMulti.SelectedNode != null ? TreeViewMulti.SelectedNode.Index + (e.KeyCode == Keys.Enter ? 1 : 0) : 0;
                for (int k = 0; k < TreeViewMulti.Nodes.Count; ++k)
                {
                    TreeNode n = TreeViewMulti.Nodes[(startAt + k) % TreeViewMulti.Nodes.Count];
                    if (n.Text.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        TreeViewMulti.SelectedNode = n;
                        n.EnsureVisible();
                        break;
                    }
                }

                return;
            }

            {
                // Search for the ID in the TreeViewMulti.
                TreeNode node = FindNodeById(TreeViewMulti.Nodes, searchId);
                if (node != null)
                {
                    // Select and make the found node visible in the TreeViewMulti.
                    TreeViewMulti.SelectedNode = node;
                    node.EnsureVisible();
                }
            }
        }
        private TreeNode FindNodeById(TreeNodeCollection nodes, int searchId)
        {
            foreach (TreeNode node in nodes)
            {
                if (int.TryParse(node.Name, out int nodeId) && nodeId == searchId)
                    return node;

                if (node.Nodes.Count > 0)
                {
                    TreeNode foundNode = FindNodeById(node.Nodes, searchId);
                    if (foundNode != null)
                        return foundNode;
                }
            }

            return null;
        }
        #endregion

        #region [ toolStripButtonMultiScript ]
        private UoFiddler.Controls.Forms.MultiScript multiScriptForm;
        private void toolStripButtonMultiScript_Click(object sender, EventArgs e)
        {
            // Check if the form is already open
            if (multiScriptForm == null || multiScriptForm.IsDisposed)
            {
                // If not, create a new instance of the shape and open it
                multiScriptForm = new UoFiddler.Controls.Forms.MultiScript();
                multiScriptForm.Show();
            }
        }
        #endregion

        #region [ fillMultiScripterToolStripMenuItem ]
        private static MultiScript currentInstance = null;
        private void fillMultiScripterToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Check whether an instance of MultiScript already exists
            if (currentInstance == null || currentInstance.IsDisposed)
            {
                // Create a new instance of MultiScript if one does not exist
                currentInstance = new MultiScript();

                // Transfer the component information from MultiComponentBox to tbIndexImage
                currentInstance.IndexImageText = GetComponentsFromMultiComponentBox();
            }

            // Bring the MultiScript form to the foreground
            currentInstance.BringToFront();

            // Open the MultiScript form
            currentInstance.Show();
        }

        private string GetComponentsFromMultiComponentBox()
        {
            // MultiComponentBox: "0xID X Y Z Flag [Unk1]". The 5th column of the Multi Script is the hue,
            // so the flag must not be passed on (otherwise every part gets hue 1)
            var result = new System.Text.StringBuilder();
            foreach (string line in ComponentLines)
            {
                string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4)
                {
                    continue;
                }

                result.Append(parts[0]).Append(' ').Append(parts[1]).Append(' ').Append(parts[2]).Append(' ').Append(parts[3]).Append(" 0").Append("\r\n");
            }

            return result.ToString();
        }
        #endregion

        #region [ OnClick_SaveAllToXML ]
        private void OnClick_SaveAllToXML(object sender, EventArgs e)
        {
            string path = Options.OutputPath;
            string fileName = Path.Combine(path, "TilesEntry.xml");
            string groupFileName = Path.Combine(path, "TilesGroup-Multis.xml");

            using (XmlWriter writer = XmlWriter.Create(fileName, new XmlWriterSettings { Indent = true }))
            using (XmlWriter groupWriter = XmlWriter.Create(groupFileName, new XmlWriterSettings { Indent = true }))
            {
                writer.WriteStartDocument();
                groupWriter.WriteStartDocument();

                writer.WriteStartElement("TilesEntry");
                groupWriter.WriteStartElement("TilesGroup");

                groupWriter.WriteStartElement("Group");
                groupWriter.WriteAttributeString("Name", "Exported Multis");

                for (int i = 0; i < _refMarker.TreeViewMulti.Nodes.Count; ++i)
                {
                    int index = int.Parse(_refMarker.TreeViewMulti.Nodes[i].Name);
                    if (index < 0)
                    {
                        continue;
                    }

                    MultiComponentList multi = MultiOf(_refMarker.TreeViewMulti.Nodes[i]);
                    if (multi == MultiComponentList.Empty)
                    {
                        continue;
                    }

                    groupWriter.WriteStartElement("Entry");
                    groupWriter.WriteAttributeString("ID", index.ToString());
                    groupWriter.WriteAttributeString("Name", _refMarker.TreeViewMulti.Nodes[i].Text.Trim());

                    writer.WriteStartElement("Entry");
                    writer.WriteAttributeString("ID", index.ToString());
                    writer.WriteAttributeString("Name", _refMarker.TreeViewMulti.Nodes[i].Text.Trim());

                    for (int x = 0; x < multi.Width; x++)
                    {
                        for (int y = 0; y < multi.Height; y++)
                        {
                            foreach (var tile in multi.Tiles[x][y])
                            {
                                writer.WriteStartElement("Item");
                                writer.WriteAttributeString("X", x.ToString());
                                writer.WriteAttributeString("Y", y.ToString());
                                writer.WriteAttributeString("Z", tile.Z.ToString());
                                writer.WriteAttributeString("ID", $"0x{tile.Id:X4}");
                                writer.WriteEndElement(); // Item
                            }
                        }
                    }

                    writer.WriteEndElement(); // Entry
                    groupWriter.WriteEndElement(); // Entry (group)
                }

                writer.WriteEndElement(); // TilesEntry
                groupWriter.WriteEndElement(); // Group
                groupWriter.WriteEndElement(); // TilesGroup

                writer.WriteEndDocument();
                groupWriter.WriteEndDocument();
            }

            MessageBox.Show($"All Multis saved to {fileName}", "Saved", MessageBoxButtons.OK,
                MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
        }
        #endregion

        #region [ InitializePictureBox ]
        private void InitializePictureBox()
        {
            _pictureBox = new PictureBox
            {
                Size = new Size(200, 200),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                Visible = false  // Hide PictureBox first
            };
            Controls.Add(_pictureBox);
            _pictureBox.BringToFront();
        }
        #endregion

        #region [ MultiComponentBox_MouseMove ]
        private void MultiComponentBox_MouseMove(object sender, MouseEventArgs e)
        {
            if (ComponentLines.Length == 0) return; // Exit if there are no lines

            int index = MultiComponentBox.GetCharIndexFromPosition(e.Location);
            int lineIndex = MultiComponentBox.GetLineFromCharIndex(index);

            // Ensure lineIndex is within the valid range
            if (lineIndex < 0 || lineIndex >= ComponentLines.Length) return;

            HighlightLine(lineIndex);
            ShowGraphicForLine(lineIndex, e.Location);
        }
        #endregion

        #region [ MultiComponentBox_SelectionChanged ]
        private void MultiComponentBox_SelectionChanged(object sender, EventArgs e)
        {
            int lineIndex = MultiComponentBox.GetLineFromCharIndex(MultiComponentBox.SelectionStart);
            ShowGraphicForLine(lineIndex, MultiComponentBox.GetPositionFromCharIndex(MultiComponentBox.SelectionStart));
        }
        #endregion

        #region [ MultiComponentBox_MouseLeave ]
        private void MultiComponentBox_MouseLeave(object sender, EventArgs e)
        {
            _pictureBox.Visible = false; // Hide the PictureBox when the mouse leaves the MultiComponentBox
            ClearHighlight(); // Remove the highlighting when the mouse leaves the MultiComponentBox
        }
        #endregion

        #region [ HighlightLine ]
        private void HighlightLine(int lineIndex)
        {
            if (ComponentLines.Length == 0) return; // Exit if there are no lines

            // Ensure lineIndex is within the valid range
            if (lineIndex < 0 || lineIndex >= ComponentLines.Length) return;

            if (lineIndex != _previousLineIndex)
            {
                ClearHighlight(); // Unhighlight the previous line

                // Highlight the current line
                int start = MultiComponentBox.GetFirstCharIndexFromLine(lineIndex);
                int length = ComponentLines[lineIndex].Length;

                MultiComponentBox.Select(start, length);
                MultiComponentBox.SelectionBackColor = Color.LightGray;
                MultiComponentBox.DeselectAll();

                _previousLineIndex = lineIndex;
            }
        }
        #endregion

        #region [ ClearHighligh ]
        private void ClearHighlight()
        {
            if (_previousLineIndex != -1 && _previousLineIndex < ComponentLines.Length)
            {
                int start = MultiComponentBox.GetFirstCharIndexFromLine(_previousLineIndex);
                int length = ComponentLines[_previousLineIndex].Length;

                MultiComponentBox.Select(start, length);
                MultiComponentBox.SelectionBackColor = MultiComponentBox.BackColor;
                MultiComponentBox.DeselectAll();

                _previousLineIndex = -1;
            }
        }
        #endregion

        #region [ ShowGraphicForLine ]
        private void ShowGraphicForLine(int lineIndex, Point mousePosition)
        {
            if (MultiComponentBox == null || ComponentLines.Length == 0)
            {
                return;
            }

            if (lineIndex < 0 || lineIndex >= ComponentLines.Length)
            {
                return;
            }

            string line = ComponentLines[lineIndex];
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return;
            }

            string hexAddress = parts[0];
            if (string.IsNullOrEmpty(hexAddress))
            {
                return;
            }

            Bitmap graphic = LoadGraphic(hexAddress);
            if (graphic != null)
            {
                _pictureBox.Image = graphic;
                _pictureBox.Size = graphic.Size; // Adjust the size of the PictureBox to the size of the graphic

                // Convert mouse position to screen coordinates
                Point screenPoint = MultiComponentBox.PointToScreen(mousePosition);

                // Set the position of the PictureBox relative to the shape
                _pictureBox.Location = new Point(screenPoint.X + 60 - this.ParentForm.Location.X, screenPoint.Y - 80 - this.ParentForm.Location.Y); // Position directly to the right of the mouse pointer with + X 60 and - Y 80
                _pictureBox.Visible = true;
            }
            else
            {
                _pictureBox.Visible = false;
            }
        }
        #endregion

        #region [ LoadGraphic ]
        private Bitmap LoadGraphic(string hexAddress)
        {
            try
            {
                int id = Convert.ToInt32(hexAddress, 16); // Convert the hex address to an integer
                Bitmap graphic = Art.GetStatic(id); // Use Art.GetStatic to load the graphic
                return graphic;
            }
            catch (Exception ex)
            {
                // Debugging: output the error
                MessageBox.Show($"Error loading graphic: {ex.Message}");
                return null;
            }
        }
        #endregion

        #region [ greenToolStripMenuItem ]
        private void greenToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Image grassImage = Properties.Resources.Grass;
            MultiPictureBox.BackgroundImage = grassImage;
        }
        #endregion

        #region [ waterToolStripMenuItem ]
        private void waterToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Image waterImage = Properties.Resources.Water;
            MultiPictureBox.BackgroundImage = waterImage;
        }
        #endregion

        #region [ backgroundOffToolStripMenuItem ]
        private void backgroundOffToolStripMenuItem_Click(object sender, EventArgs e)
        {
            MultiPictureBox.BackgroundImage = null;
        }
        #endregion

        #region [ GetImageWithHiddenComponents ]
        private Bitmap GetImageWithHiddenComponents(MultiComponentList multi, int maximumHeight)
        {
            if (multi == null || multi == MultiComponentList.Empty || multi.Width == 0 || multi.Height == 0)
            {
                return null;
            }

            int xMin = 1000, yMin = 1000;
            int xMax = -1000, yMax = -1000;

            // Bounding Box immer über ALLE Komponenten, sonst "springt" das Bild beim Toggle
            for (int x = 0; x < multi.Width; ++x)
            {
                for (int y = 0; y < multi.Height; ++y)
                {
                    foreach (var mTile in multi.Tiles[x][y])
                    {
                        Bitmap bmp = Art.GetStatic(mTile.Id);
                        if (bmp == null)
                        {
                            continue;
                        }

                        int px = (x - y) * 22;
                        int py = (x + y) * 22;

                        px -= bmp.Width / 2;
                        py -= mTile.Z << 2;
                        py -= bmp.Height;

                        if (px < xMin) xMin = px;
                        if (py < yMin) yMin = py;

                        px += bmp.Width;
                        py += bmp.Height;

                        if (px > xMax) xMax = px;
                        if (py > yMax) yMax = py;
                    }
                }
            }

            if (xMax <= xMin || yMax <= yMin)
            {
                return null;
            }

            var canvas = new Bitmap(xMax - xMin, yMax - yMin);
            using (Graphics gfx = Graphics.FromImage(canvas))
            {
                gfx.Clear(Color.Transparent);

                int componentIndex = 0;
                for (int x = 0; x < multi.Width; ++x)
                {
                    for (int y = 0; y < multi.Height; ++y)
                    {
                        foreach (var mTile in multi.Tiles[x][y])
                        {
                            int currentIndex = componentIndex++;

                            if (_hiddenComponentIndices.Contains(currentIndex))
                            {
                                continue; // ausgeblendet
                            }

                            if (mTile.Z > maximumHeight)
                            {
                                continue;
                            }

                            Bitmap bmp = Art.GetStatic(mTile.Id);
                            if (bmp == null)
                            {
                                continue;
                            }

                            int px = (x - y) * 22;
                            int py = (x + y) * 22;

                            px -= bmp.Width / 2;
                            py -= mTile.Z << 2;
                            py -= bmp.Height;
                            px -= xMin;
                            py -= yMin;

                            gfx.DrawImageUnscaled(bmp, px, py, bmp.Width, bmp.Height);
                        }
                    }
                }
            }

            return canvas;
        }
        #endregion


        #region [ Component Visibility Toggle ]
        private Form _componentToggleForm; // Form for toggling component visibility
        private CheckedListBox _componentToggleListBox; // CheckedListBox for component visibility

        private void CreateComponentToggleForm()
        {
            _componentToggleListBox = new CheckedListBox
            {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                IntegralHeight = false
            };
            _componentToggleListBox.ItemCheck += ComponentToggleListBox_ItemCheck;
            _componentToggleListBox.SelectedIndexChanged += ComponentToggleListBox_SelectedIndexChanged;

            searchTextBox = new TextBox { Dock = DockStyle.Top };
            searchTextBox.TextChanged += SearchTextBox_TextChanged;

            var leftPanel = new Panel { Dock = DockStyle.Fill };
            leftPanel.Controls.Add(_componentToggleListBox);
            leftPanel.Controls.Add(searchTextBox);

            // --- Bearbeiten ---
            previewPictureBox = new PictureBox { Size = new Size(64, 64), BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom };
            hexIdTextBox = new TextBox { Width = 100 };
            hexIdTextBox.TextChanged += HexIdTextBox_TextChanged;
            hexPreviewPictureBox = new PictureBox { Size = new Size(64, 64), BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom };

            var applyHexButton = new Button { Text = "Anwenden", AutoSize = true };
            applyHexButton.Click += ApplyHexIdButton_Click;

            var copyButton = new Button { Text = "Kopieren", AutoSize = true };
            copyButton.Click += CopyGraphicButton_Click;

            var pasteButton = new Button { Text = "Einfügen", AutoSize = true };
            pasteButton.Click += PasteGraphicButton_Click;

            var undoButton = new Button { Text = "Rückgängig", AutoSize = true };
            undoButton.Click += UndoButton_Click;

            var showAllButton = new Button { Text = "Alle anzeigen", AutoSize = true };
            showAllButton.Click += (s, e) =>
            {
                _hiddenComponentIndices.Clear();
                PopulateComponentToggleList(searchTextBox.Text);
                MultiPictureBox.Invalidate();
            };

            // --- Reference image (display only; not saved anywhere) ---
            referencePreviewPictureBox = new PictureBox
            {
                Size = new Size(96, 96),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Gray // so that hidden (transparent) areas are visible, instead of disappearing against a white background
            };

            var loadFromFileButton = new Button { Text = "Von Datei..", AutoSize = true };
            loadFromFileButton.Click += LoadReferenceFromFileButton_Click;

            var loadFromClipboardButton = new Button { Text = "Aus Zwischenablage", AutoSize = true };
            loadFromClipboardButton.Click += LoadReferenceFromClipboardButton_Click;

            blackTransparentCheckBox = new CheckBox { Text = "Schwarz ausblenden", AutoSize = true };
            blackTransparentCheckBox.CheckedChanged += (s, e) => UpdateReferencePreview();

            whiteTransparentCheckBox = new CheckBox { Text = "Weiß ausblenden", AutoSize = true };
            whiteTransparentCheckBox.CheckedChanged += (s, e) => UpdateReferencePreview();

            // --- Speichern/Export ---
            targetIdTextBox = new TextBox { Width = 100 };

            var saveAsIdButton = new Button { Text = "Speichern als ID", AutoSize = true };
            saveAsIdButton.Click += SaveAsIdButton_Click;

            var exportButton = new Button { Text = "Export..", AutoSize = true };
            exportButton.Click += ExportSettingsButton_Click;

            var importButton = new Button { Text = "Import..", AutoSize = true };
            importButton.Click += ImportSettingsButton_Click;

            var rightPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(8)
            };

            rightPanel.Controls.Add(BuildRow("Aktuell:", previewPictureBox));
            rightPanel.Controls.Add(BuildRow("Hex-ID:", hexIdTextBox));
            rightPanel.Controls.Add(BuildRow("Vorschau:", hexPreviewPictureBox));
            rightPanel.Controls.Add(BuildButtonRow(applyHexButton, copyButton, pasteButton, undoButton, showAllButton));

            rightPanel.Controls.Add(new Label { Text = "— Referenzbild (nur Vorschau, wird nicht gespeichert) —", AutoSize = true, Margin = new Padding(0, 14, 0, 4) });
            rightPanel.Controls.Add(BuildRow("", referencePreviewPictureBox));
            rightPanel.Controls.Add(BuildButtonRow(loadFromFileButton, loadFromClipboardButton));
            rightPanel.Controls.Add(BuildButtonRow(blackTransparentCheckBox, whiteTransparentCheckBox));

            rightPanel.Controls.Add(new Label { Text = "— Speichern —", AutoSize = true, Margin = new Padding(0, 14, 0, 4) });
            rightPanel.Controls.Add(BuildRow("Ziel-ID:", targetIdTextBox));
            rightPanel.Controls.Add(BuildButtonRow(saveAsIdButton, exportButton, importButton));

            var splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 300 // Initial width of the left panel
            };
            _componentToggleSplitContainer = splitContainer;
            splitContainer.Panel1.Controls.Add(leftPanel);
            splitContainer.Panel2.Controls.Add(rightPanel);

            _componentToggleForm = new Form
            {
                Text = "Graphics-Editor",
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                MinimizeBox = false,
                MaximizeBox = true,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimumSize = new Size(640, 480),
                Size = new Size(720, 600)
            };
            _componentToggleForm.Controls.Add(splitContainer);

            if (TryLoadComponentToggleLayout(out Rectangle savedBounds, out int savedSplitterDistance))
            {
                _componentToggleForm.StartPosition = FormStartPosition.Manual;
                _componentToggleForm.Bounds = savedBounds;
                if (savedSplitterDistance > 0)
                {
                    try
                    {
                        splitContainer.SplitterDistance = savedSplitterDistance;
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                    }
                }
            }
            else
            {
                Point anchor = MultiPictureBox.PointToScreen(new Point(MultiPictureBox.Width + 4, 0));
                _componentToggleForm.Location = anchor;
            }
            
            _componentToggleForm.ResizeEnd += (s, e) => SaveComponentToggleLayout();
            splitContainer.SplitterMoved += (s, e) => SaveComponentToggleLayout();

            _componentToggleForm.FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    SaveComponentToggleLayout();
                    _componentToggleForm.Hide();
                }
            };
        }
        #endregion

        #region [ SaveComponentToggleLayout ]
        private void SaveComponentToggleLayout() // "nice to have" – an error here should not prevent closing
        {
            try
            {
                using (var writer = XmlWriter.Create(_componentToggleLayoutFile, new XmlWriterSettings { Indent = true }))
                {
                    writer.WriteStartDocument();
                    writer.WriteStartElement("Layout");
                    writer.WriteAttributeString("X", _componentToggleForm.Location.X.ToString());
                    writer.WriteAttributeString("Y", _componentToggleForm.Location.Y.ToString());
                    writer.WriteAttributeString("Width", _componentToggleForm.Width.ToString());
                    writer.WriteAttributeString("Height", _componentToggleForm.Height.ToString());
                    writer.WriteAttributeString("SplitterDistance", _componentToggleSplitContainer.SplitterDistance.ToString());
                    writer.WriteEndElement();
                    writer.WriteEndDocument();
                }
            }
            catch
            {
                // Saving the layout is "nice to have" – an error here should not prevent closing.
            }
        }
        #endregion

        #region [ TryLoadComponentToggleLayout ] 
        private bool TryLoadComponentToggleLayout(out Rectangle bounds, out int splitterDistance)
        {
            bounds = Rectangle.Empty;
            splitterDistance = -1;

            if (!File.Exists(_componentToggleLayoutFile))
            {
                return false;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(_componentToggleLayoutFile);
                XmlNode node = doc.SelectSingleNode("/Layout");
                if (node == null)
                {
                    return false;
                }

                int x = GetIntAttribute(node, "X", 0);
                int y = GetIntAttribute(node, "Y", 0);
                int width = GetIntAttribute(node, "Width", 720);
                int height = GetIntAttribute(node, "Height", 600);
                splitterDistance = GetIntAttribute(node, "SplitterDistance", -1);

                bounds = new Rectangle(x, y, width, height);
                return true;
            }
            catch
            {
                return false;
            }
        }
        #endregion

        #region [ GetIntAttribute ]
        private static int GetIntAttribute(XmlNode node, string name, int defaultValue)
        {
            var attr = node.Attributes?[name];
            if (attr == null || !int.TryParse(attr.Value, out int value))
            {
                return defaultValue;
            }
            return value;
        }
        #endregion

        #region [ FlowLayoutPanel BuildRow ]
        private static FlowLayoutPanel BuildRow(string labelText, Control control)
        {
            var row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                WrapContents = false,
                Margin = new Padding(0, 4, 0, 4)
            };

            if (!string.IsNullOrEmpty(labelText))
            {
                row.Controls.Add(new Label { Text = labelText, AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
            }

            row.Controls.Add(control);
            return row;
        }
        #endregion

        #region [ FlowLayoutPanel BuildButtonRow ]
        private static FlowLayoutPanel BuildButtonRow(params Control[] controls)
        {
            var row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                WrapContents = true,
                MaximumSize = new Size(320, 0),
                Margin = new Padding(0, 2, 0, 2)
            };

            foreach (var c in controls)
            {
                row.Controls.Add(c);
            }

            return row;
        }
        #endregion

        #region [ SetTileGraphic ] // Sets the graphic of a tile and updates the display.
        private void SetTileGraphic(int index, ushort newItemId)
        {
            if (index < 0 || index >= _workingTiles.Count)
            {
                return;
            }

            var entry = _workingTiles[index];
            entry.ItemId = newItemId;
            _workingTiles[index] = entry;

            MultiPictureBox.Invalidate();
            PopulateComponentToggleList(searchTextBox.Text);
            ReselectComponent(index);
        }
        #endregion

        #region [ ApplyGraphicToPosition ] // Applies a new graphic to a specific position and saves the previous state for undo.
        private void ApplyGraphicToPosition(int index, ushort newItemId)
        {
            if (index < 0 || index >= _workingTiles.Count)
            {
                return;
            }

            _undoStack.Push((index, _workingTiles[index].ItemId)); // Save the old value before the change.
            SetTileGraphic(index, newItemId); // Update the graphic at the specified index.
        }
        #endregion

        #region [ UndoButton_Click ] // Handles the undo action by restoring the previous graphic state.
        private void UndoButton_Click(object sender, EventArgs e)
        {
            if (_undoStack.Count == 0)
            {
                MessageBox.Show("Nichts zum Rückgängigmachen.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var (index, previousItemId) = _undoStack.Pop();
            SetTileGraphic(index, previousItemId); // kein erneutes Pushen auf den Stack!
        }
        #endregion

        #region [ ReselectComponent ] // Reselects a component in the list box based on its index.
        private void ReselectComponent(int index)
        {
            for (int i = 0; i < _componentToggleListBox.Items.Count; ++i)
            {
                if (_componentToggleListBox.Items[i] is ComponentListEntry entry && entry.Index == index)
                {
                    _componentToggleListBox.SelectedIndex = i;
                    break;
                }
            }
        }
        #endregion

        #region [ LoadReferenceFromFileButton_Click and LoadReferenceFromClipboardButton_Click ] // Loads a reference image from a file or clipboard.
        private void LoadReferenceFromFileButton_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Filter = "Bilder|*.bmp;*.png;*.jpg;*.jpeg;*.gif" })
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    _referenceBitmapRaw?.Dispose();
                    _referenceBitmapRaw = new Bitmap(dialog.FileName);
                    UpdateReferencePreview();
                }
            }
        }

        private void LoadReferenceFromClipboardButton_Click(object sender, EventArgs e)
        {
            if (!Clipboard.ContainsImage())
            {
                MessageBox.Show("Kein Bild in der Zwischenablage.", "Hinweis", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _referenceBitmapRaw?.Dispose();
            _referenceBitmapRaw = new Bitmap(Clipboard.GetImage());
            UpdateReferencePreview();
        }
        #endregion

        #region 
        private void UpdateReferencePreview()
        {
            if (_referenceBitmapRaw == null)
            {
                referencePreviewPictureBox.Image = null;
                return;
            }

            // For display purposes only: create a copy; the original remains unchanged.
            var display = new Bitmap(_referenceBitmapRaw);

            if (blackTransparentCheckBox.Checked)
            {
                display.MakeTransparent(Color.Black);
            }

            if (whiteTransparentCheckBox.Checked)
            {
                display.MakeTransparent(Color.White);
            }

            referencePreviewPictureBox.Image?.Dispose();
            referencePreviewPictureBox.Image = display;
        }
        #endregion

        #region [ PopulateComponentToggleList ] // Populates the component toggle list based on the current working tiles and filter.
        private void PopulateComponentToggleList(string filter = "")
        {
            filter = filter?.Trim() ?? string.Empty;

            _componentToggleListBox.BeginUpdate();
            _componentToggleListBox.Items.Clear();

            for (int i = 0; i < _workingTiles.Count; ++i)
            {
                var entry = _workingTiles[i];
                string label = $"[{i}] 0x{entry.ItemId:X4}  X:{entry.OffsetX} Y:{entry.OffsetY} Z:{entry.OffsetZ}";

                if (filter.Length > 0 && label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                bool visible = !_hiddenComponentIndices.Contains(i);
                _componentToggleListBox.Items.Add(new ComponentListEntry { Index = i, Label = label }, visible);
            }

            _componentToggleListBox.EndUpdate();
            _componentToggleForm.Text = $"Graphics-Editor ({_workingTiles.Count} gesamt)";
        }
        #endregion

        #region [ SearchTextBox_TextChanged and ComponentToggleListBox Events ] // Handles search filtering and component selection.
        private void SearchTextBox_TextChanged(object sender, EventArgs e)
        {
            PopulateComponentToggleList(searchTextBox.Text);
        }        

        private void ComponentToggleListBox_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            var entry = (ComponentListEntry)_componentToggleListBox.Items[e.Index];
            bool willBeVisible = e.NewValue == CheckState.Checked;

            if (willBeVisible)
            {
                _hiddenComponentIndices.Remove(entry.Index);
            }
            else
            {
                _hiddenComponentIndices.Add(entry.Index);
            }

            MultiPictureBox.Invalidate();
        }
        #endregion

        #region [ ComponentToggleListBox_SelectedIndexChanged ] // Updates the preview image when a different component is selected.
        private void ComponentToggleListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!(_componentToggleListBox.SelectedItem is ComponentListEntry entry))
            {
                previewPictureBox.Image = null;
                return;
            }

            previewPictureBox.Image = Art.GetStatic(_workingTiles[entry.Index].ItemId);
        }
        #endregion

        #region [ ApplyHexIdButton_Click and HexIdTextBox_TextChanged ] // Applies a new hex ID to the selected component and updates the preview.
        private void ApplyHexIdButton_Click(object sender, EventArgs e)
        {
            if (!(_componentToggleListBox.SelectedItem is ComponentListEntry entry))
            {
                return;
            }

            string text = hexIdTextBox.Text.Trim().Replace("0x", "");
            if (!ushort.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out ushort newId))
            {
                MessageBox.Show("Ungültige Hex-ID.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            ApplyGraphicToPosition(entry.Index, newId);
        }
        #endregion

        #region [ HexIdTextBox_TextChanged ] // Updates the preview image based on the hex ID entered in the text box, providing a live preview before applying changes.        
        private void HexIdTextBox_TextChanged(object sender, EventArgs e)
        {
            string text = hexIdTextBox.Text.Trim().Replace("0x", "");
            hexPreviewPictureBox.Image = ushort.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out ushort id)
                ? Art.GetStatic(id)
                : null;
        }
        #endregion

        #region [ CopyGraphicButton_Click and PasteGraphicButton_Click ] // Handles copying and pasting graphics between components.
        private void CopyGraphicButton_Click(object sender, EventArgs e)
        {
            if (!(_componentToggleListBox.SelectedItem is ComponentListEntry entry))
            {
                return;
            }

            _graphicClipboard = _workingTiles[entry.Index].ItemId;
            hexIdTextBox.Text = $"{_graphicClipboard:X4}"; // löst HexIdTextBox_TextChanged aus -> Vorschau aktualisiert sich automatisch
        }

        private void PasteGraphicButton_Click(object sender, EventArgs e)
        {
            if (_graphicClipboard == null || !(_componentToggleListBox.SelectedItem is ComponentListEntry entry))
            {
                return;
            }

            hexIdTextBox.Text = $"{_graphicClipboard:X4}"; // Vorschau zeigt immer, was gerade eingefügt wird
            ApplyGraphicToPosition(entry.Index, _graphicClipboard.Value);
        }
        #endregion

        #region [ ExportComponentSettings and ImportComponentSettings ] // Exports and imports component settings to/from an XML file.
        private void ExportComponentSettings(string fileName)
        {
            using (var writer = XmlWriter.Create(fileName, new XmlWriterSettings { Indent = true }))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("MultiComponentSettings");
                writer.WriteAttributeString("SourceId", _sourceMultiId.ToString());

                foreach (var entry in _workingTiles)
                {
                    writer.WriteStartElement("Item");
                    writer.WriteAttributeString("Id", $"0x{entry.ItemId:X4}");
                    writer.WriteAttributeString("X", entry.OffsetX.ToString());
                    writer.WriteAttributeString("Y", entry.OffsetY.ToString());
                    writer.WriteAttributeString("Z", entry.OffsetZ.ToString());
                    writer.WriteAttributeString("Flags", entry.Flags.ToString());
                    writer.WriteEndElement();
                }

                writer.WriteStartElement("Hidden");
                foreach (int index in _hiddenComponentIndices)
                {
                    writer.WriteElementString("Index", index.ToString());
                }
                writer.WriteEndElement();

                writer.WriteEndElement();
                writer.WriteEndDocument();
            }
        }

        private void ImportComponentSettings(string fileName)
        {
            var doc = new XmlDocument();
            doc.Load(fileName);

            var newTiles = new List<MultiComponentList.MultiTileEntry>();
            foreach (XmlNode node in doc.SelectNodes("/MultiComponentSettings/Item"))
            {
                newTiles.Add(new MultiComponentList.MultiTileEntry
                {
                    ItemId = Convert.ToUInt16(node.Attributes["Id"].Value.Replace("0x", ""), 16),
                    OffsetX = short.Parse(node.Attributes["X"].Value),
                    OffsetY = short.Parse(node.Attributes["Y"].Value),
                    OffsetZ = short.Parse(node.Attributes["Z"].Value),
                    Flags = int.Parse(node.Attributes["Flags"].Value)
                });
            }

            _workingTiles = newTiles;
            _hiddenComponentIndices.Clear();

            foreach (XmlNode node in doc.SelectNodes("/MultiComponentSettings/Hidden/Index"))
            {
                _hiddenComponentIndices.Add(int.Parse(node.InnerText));
            }

            PopulateComponentToggleList();
            MultiPictureBox.Invalidate();
        }
        #endregion

        #region [ SaveWorkingTilesToId and SaveAsIdButton_Click ] // Saves the current working tiles to a specified multi ID.
        private void SaveWorkingTilesToId(int targetId)
        {
            // Kopie übergeben, der Ctor leert die übergebene Liste!
            var newMulti = new MultiComponentList(new List<MultiComponentList.MultiTileEntry>(_workingTiles));

            Multis.Add(targetId, newMulti);
            Options.ChangedUltimaClass["Multis"] = true;

            ControlEvents.FireMultiChangeEvent(this, targetId);

            MessageBox.Show($"Als Multi 0x{targetId:X} gespeichert.", "Gespeichert",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        #endregion

        #region [ SaveAsIdButton_Click ] // Handles the click event for saving the current working tiles to a specified multi ID.
        private void SaveAsIdButton_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(targetIdTextBox.Text, out int targetId) || targetId < 0 || targetId >= Multis.MaximumMultiIndex)
            {
                MessageBox.Show("Ungültige Ziel-ID.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            SaveWorkingTilesToId(targetId);
        }
        #endregion

        #region [ openingToolStripMenuItem_Click and ToggleComponentVisibility_Click ] // Handles the opening of the component toggle form and toggling component visibility.
        private void openingToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (TreeViewMulti.SelectedNode == null)
            {
                return;
            }

            MultiComponentList multi = MultiOf(TreeViewMulti.SelectedNode);
            if (multi == MultiComponentList.Empty)
            {
                return;
            }

            bool firstShow = _componentToggleForm == null || _componentToggleForm.IsDisposed;
            if (firstShow)
            {
                CreateComponentToggleForm();
            }

            _sourceMultiId = int.Parse(TreeViewMulti.SelectedNode.Name);
            _workingTiles = multi.SortedTiles.ToList(); // Heads up! The MultiComponentList(List<>) constructor clears the passed list.

            PopulateComponentToggleList();
            targetIdTextBox.Text = _sourceMultiId.ToString(); // Default target ID = current multi (overwrite); can be changed.

           

            _componentToggleForm.Show(FindForm());
            _componentToggleForm.BringToFront();
        }
        #endregion

        #region [ ToggleComponentVisibility_Click ] // Toggles the visibility of a component based on the menu item click.
        private void ToggleComponentVisibility_Click(object sender, EventArgs e)
        {
            if (!(sender is ToolStripMenuItem item) || !(item.Tag is int index))
            {
                return;
            }

            if (!_hiddenComponentIndices.Add(index))
            {
                _hiddenComponentIndices.Remove(index);
            }

            item.Checked = !_hiddenComponentIndices.Contains(index);
            MultiPictureBox.Invalidate();
        }
        #endregion

        #region [ RenderMultiImage ] // Render the multi image with hidden components considered
        private Bitmap RenderMultiImage(IReadOnlyList<MultiComponentList.MultiTileEntry> tiles, int maximumHeight)
        {
            if (tiles == null || tiles.Count == 0)
            {
                return null;
            }

            var bitmaps = new Bitmap[tiles.Count];
            int xMin = 1000, yMin = 1000, xMax = -1000, yMax = -1000;

            for (int i = 0; i < tiles.Count; ++i)
            {
                var entry = tiles[i];
                Bitmap bmp = Art.GetStatic(entry.ItemId);
                bitmaps[i] = bmp;
                if (bmp == null)
                {
                    continue;
                }

                int px = (entry.OffsetX - entry.OffsetY) * 22 - bmp.Width / 2;
                int py = (entry.OffsetX + entry.OffsetY) * 22 - (entry.OffsetZ << 2) - bmp.Height;

                if (px < xMin) xMin = px;
                if (py < yMin) yMin = py;

                px += bmp.Width;
                py += bmp.Height;

                if (px > xMax) xMax = px;
                if (py > yMax) yMax = py;
            }

            if (xMax <= xMin || yMax <= yMin)
            {
                return null;
            }

            var canvas = new Bitmap(xMax - xMin, yMax - yMin);
            using (Graphics gfx = Graphics.FromImage(canvas))
            {
                gfx.Clear(Color.Transparent);

                int[] drawOrder = BuildDrawOrder(tiles);

                foreach (int i in drawOrder)
                {
                    if (_hiddenComponentIndices.Contains(i))
                    {
                        continue;
                    }

                    var entry = tiles[i];
                    if (entry.OffsetZ > maximumHeight || bitmaps[i] == null)
                    {
                        continue;
                    }

                    Bitmap bmp = bitmaps[i];
                    int px = (entry.OffsetX - entry.OffsetY) * 22 - bmp.Width / 2 - xMin;
                    int py = (entry.OffsetX + entry.OffsetY) * 22 - (entry.OffsetZ << 2) - bmp.Height - yMin;

                    gfx.DrawImageUnscaled(bmp, px, py, bmp.Width, bmp.Height);
                }
            }

            return canvas;
        }
        #endregion

        #region [ ExportSettingsButton_Click and ImportSettingsButton_Click ] // Handles exporting and importing component settings to/from XML files.
        private void ExportSettingsButton_Click(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog { Filter = "XML-Datei|*.xml", FileName = $"Multi_0x{_sourceMultiId:X}_Components.xml" })
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    ExportComponentSettings(dialog.FileName);
                }
            }
        }

        private void ImportSettingsButton_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Filter = "XML-Datei|*.xml" })
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    ImportComponentSettings(dialog.FileName);
                }
            }
        }
        #endregion

        #region [ BuildDrawOrder and CompareDrawOrder ] // Determines the order in which tiles should be drawn based on their offsets and properties.
        private static int[] BuildDrawOrder(IReadOnlyList<MultiComponentList.MultiTileEntry> tiles)
        {
            // Grouped by cell (OffsetX/OffsetY) so that multiple graphics at the same position
            // are drawn stacked in the same order as in the original renderer.
            var buckets = new Dictionary<(short, short), List<int>>();

            for (int i = 0; i < tiles.Count; ++i)
            {
                var key = (tiles[i].OffsetX, tiles[i].OffsetY);
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    buckets[key] = list;
                }
                list.Add(i);
            }

            var order = new List<int>(tiles.Count);

            foreach (var group in buckets.OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2))
            {
                var indices = group.Value;
                if (indices.Count > 1)
                {
                    indices.Sort((a, b) => CompareDrawOrder(tiles[a], a, tiles[b], b));
                }
                order.AddRange(indices);
            }

            return order.ToArray();
        }

        private static int CompareDrawOrder(MultiComponentList.MultiTileEntry a, int aIndex, MultiComponentList.MultiTileEntry b, int bIndex)
        {            
            ItemData da = TileData.ItemTable[a.ItemId];
            ItemData db = TileData.ItemTable[b.ItemId];

            int aThreshold = 0;
            if (da.Height > 0) ++aThreshold;
            if (!da.Background) ++aThreshold;

            int bThreshold = 0;
            if (db.Height > 0) ++bThreshold;
            if (!db.Background) ++bThreshold;

            int res = (a.OffsetZ + aThreshold) - (b.OffsetZ + bThreshold);
            if (res == 0) res = aThreshold - bThreshold;
            if (res == 0) res = aIndex - bIndex; // corresponds to "Solver" in the original: original order as a tie-breaker
            return res;
        }
        #endregion
    }
}
