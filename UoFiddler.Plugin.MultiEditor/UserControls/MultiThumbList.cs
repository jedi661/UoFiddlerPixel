/***************************************************************************
 *
 * MultiEditor – all multis of multi.mul as thumbnails (used by the multi browser and by "Nach Vorlage bauen")
 *   · only the index of multi.mul is read to build the list; a multi is read when its thumbnail is drawn,
 *   · thumbnails are drawn little by little (the list stays usable), the visible ones first,
 *   · filter by id (decimal / 0x) or name, size 64–192, single click = Selected, double click / Enter = Activated.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Ultima;
using UoFiddler.Plugin.MultiEditor.Classes;

namespace UoFiddler.Plugin.MultiEditor.UserControls
{
    public sealed class MultiThumbList : UserControl
    {
        private readonly ListView _list;
        private readonly ImageList _images;
        private readonly TextBox _filter;
        private readonly ComboBox _size;
        private readonly Label _status;
        private readonly Timer _timer;
        private readonly Func<Dictionary<int, string>> _getNames;
        private readonly Dictionary<int, Bitmap> _thumbCache = new Dictionary<int, Bitmap>();
        private readonly HashSet<int> _done = new HashSet<int>();
        private Dictionary<int, string> _names;
        private List<int> _ids = new List<int>();
        private int _thumbSize = 96;
        private bool _built;

        /// <summary>A multi was clicked</summary>
        public event Action<int> MultiSelected;

        /// <summary>A multi was double clicked (or Enter)</summary>
        public event Action<int> MultiActivated;

        public MultiThumbList(Func<Dictionary<int, string>> getNames)
        {
            _getNames = getNames;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2), WrapContents = true };
            _filter = new TextBox { Width = 150 };
            _size = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60 };
            _size.Items.AddRange(new object[] { "64", "96", "128", "192" });
            _size.SelectedIndex = 1;
            _status = new Label { AutoSize = true, Margin = new Padding(8, 7, 3, 3) };
            top.Controls.Add(new Label { Text = L.T("Filter (ID / Name):", "Filter (id / name):"), AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            top.Controls.Add(_filter);
            top.Controls.Add(new Label { Text = L.T("Größe:", "Size:"), AutoSize = true, Margin = new Padding(8, 7, 3, 3) });
            top.Controls.Add(_size);
            top.Controls.Add(_status);

            _images = new ImageList { ImageSize = new Size(_thumbSize, _thumbSize), ColorDepth = ColorDepth.Depth32Bit };
            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.LargeIcon,
                LargeImageList = _images,
                MultiSelect = false,
                ShowItemToolTips = true,
                HideSelection = false,
                BackColor = Color.FromArgb(45, 45, 48),
                ForeColor = Color.White
            };
            _list.ItemActivate += (_, _) =>
            {
                if (_list.SelectedItems.Count > 0)
                {
                    MultiActivated?.Invoke((int)_list.SelectedItems[0].Tag);
                }
            };
            _list.SelectedIndexChanged += (_, _) =>
            {
                if (_list.SelectedItems.Count > 0)
                {
                    MultiSelected?.Invoke((int)_list.SelectedItems[0].Tag);
                }
            };

            Controls.Add(_list);
            Controls.Add(top);

            _timer = new Timer { Interval = 15 };
            _timer.Tick += (_, _) => LoadSome();
            _filter.TextChanged += (_, _) => Rebuild();
            _size.SelectedIndexChanged += (_, _) =>
            {
                _thumbSize = int.Parse(_size.SelectedItem.ToString());
                ClearThumbs();
                _images.ImageSize = new Size(_thumbSize, _thumbSize);
                if (_built)
                {
                    Rebuild();
                }
            };

            // build when shown the first time (a hidden tab costs nothing)
            VisibleChanged += (_, _) =>
            {
                if (Visible && !_built)
                {
                    Rebuild();
                }
            };
        }

        public int SelectedId => _list.SelectedItems.Count > 0 ? (int)_list.SelectedItems[0].Tag : -1;

        public string NameOf(int id)
        {
            _names ??= _getNames?.Invoke() ?? new Dictionary<int, string>();
            return _names.TryGetValue(id, out string n) ? n : string.Empty;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                ClearThumbs();
                _images.Dispose();
            }

            base.Dispose(disposing);
        }

        private void ClearThumbs()
        {
            foreach (Bitmap b in _thumbCache.Values)
            {
                b.Dispose();
            }

            _thumbCache.Clear();
            _done.Clear();
        }

        public void Rebuild()
        {
            _built = true;
            _timer.Stop();
            _names = _getNames?.Invoke() ?? new Dictionary<int, string>();
            string term = _filter.Text.Trim();
            _ids = new List<int>();
            for (int i = 0; i < Multis.MaximumMultiIndex; ++i)
            {
                // only the index – reading every multi made opening slow
                if (!Multis.Exists(i))
                {
                    continue;
                }

                if (term.Length > 0)
                {
                    _names.TryGetValue(i, out string name);
                    bool match = i.ToString().StartsWith(term, StringComparison.Ordinal) ||
                                 $"0x{i:X}".StartsWith(term, StringComparison.OrdinalIgnoreCase) ||
                                 (name?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!match)
                    {
                        continue;
                    }
                }

                _ids.Add(i);
            }

            _list.BeginUpdate();
            _list.Items.Clear();
            _images.Images.Clear();
            _images.Images.Add(Placeholder());
            _done.Clear();
            foreach (int id in _ids)
            {
                _names.TryGetValue(id, out string name);
                _list.Items.Add(new ListViewItem($"0x{id:X} {name}".Trim(), 0) { Tag = id, ToolTipText = $"{id} (0x{id:X}) {name}" });
            }

            _list.EndUpdate();
            _status.Text = $"{_ids.Count} Multis";
            _timer.Start();
        }

        private Bitmap Placeholder()
        {
            var b = new Bitmap(_thumbSize, _thumbSize);
            using Graphics g = Graphics.FromImage(b);
            g.Clear(Color.FromArgb(60, 60, 64));
            return b;
        }

        /// <summary>
        /// The next item without thumbnail: the visible ones first, then the rest in order
        /// </summary>
        private ListViewItem NextItem()
        {
            if (_list.Items.Count == 0)
            {
                return null;
            }

            ListViewItem top = null;
            try
            {
                top = _list.TopItem;
            }
            catch
            {
                top = null;
            }

            int start = top?.Index ?? 0;
            int visibleCount = Math.Max(1, (_list.ClientSize.Width / (_thumbSize + 16)) * ((_list.ClientSize.Height / (_thumbSize + 30)) + 2));
            for (int k = start; k < Math.Min(_list.Items.Count, start + visibleCount); ++k)
            {
                if (!_done.Contains(k))
                {
                    return _list.Items[k];
                }
            }

            for (int k = 0; k < _list.Items.Count; ++k)
            {
                if (!_done.Contains(k))
                {
                    return _list.Items[k];
                }
            }

            return null;
        }

        private void LoadSome()
        {
            DateTime start = DateTime.Now;
            while ((DateTime.Now - start).TotalMilliseconds < 40)
            {
                ListViewItem item = NextItem();
                if (item == null)
                {
                    break;
                }

                _done.Add(item.Index);
                int id = (int)item.Tag;
                if (!_thumbCache.TryGetValue(id, out Bitmap thumb))
                {
                    thumb = CreateThumb(id, out string info);
                    _thumbCache[id] = thumb;
                    item.ToolTipText = $"{id} (0x{id:X}) {NameOf(id)}\n{info}";
                }

                _images.Images.Add(thumb);
                item.ImageIndex = _images.Images.Count - 1;
            }

            _status.Text = $"{_ids.Count} Multis" + (_done.Count < _list.Items.Count ? $"  ({_done.Count}/{_list.Items.Count})" : string.Empty);
            if (_done.Count >= _list.Items.Count)
            {
                _timer.Stop();
            }
        }

        private Bitmap CreateThumb(int id, out string info)
        {
            var thumb = new Bitmap(_thumbSize, _thumbSize);
            info = string.Empty;
            try
            {
                MultiComponentList m = Multis.GetComponents(id);
                info = $"{m.Width} x {m.Height}, {m.SortedTiles?.Length ?? 0} " + L.T("Kacheln", "tiles");
                using Bitmap full = m.GetImage();
                using Graphics g = Graphics.FromImage(thumb);
                g.Clear(Color.FromArgb(60, 60, 64));
                if (full != null)
                {
                    double scale = Math.Min(1.0, Math.Min((double)_thumbSize / full.Width, (double)_thumbSize / full.Height));
                    int w = Math.Max(1, (int)(full.Width * scale));
                    int h = Math.Max(1, (int)(full.Height * scale));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(full, (_thumbSize - w) / 2, (_thumbSize - h) / 2, w, h);
                }
            }
            catch
            {
                // broken multi
            }

            return thumb;
        }
    }
}
