// /***************************************************************************
//  *
//  * WorldForge – "Meine Sets": the own sets of Dragon Map Studio in WorldForge.
//  *   · colour stamps of the map editor (*.dmstamp.json) and WorldForge templates (*.wftemplate.json): placed as they are
//  *     (colours, heights, statics),
//  *   · scatter sets (brush 'Streuen': own sets and the Dragon item files): an area of the chosen radius gets that set.
//  * Mark one or several in the list, press 'Platzieren' and click into the preview – every click puts the next one there
//  * (right click / Esc ends). 'Zufällig verteilen' puts a number of them on random land.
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
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfSetsHost
    {
        public WfPreviewControl Preview { get; set; }
        public Action<WfFeature> Add { get; set; }
        public Func<Random, Point?> RandomLand { get; set; }
        public Action<string> Log { get; set; }
    }

    public sealed class WfSetsForm : Form
    {
        /// <summary>Folder of the colour stamps of the map editor (set by the studio).</summary>
        public static Func<string> StampFolder { get; set; }

        private sealed class Entry
        {
            public string Kind;      // Stempel / Vorlage / Streu-Set
            public string Name;
            public string File;      // stamp / template file, null for scatter sets
            public Size Size;

            public override string ToString() => $"{Kind} · {Name}" + (Size.IsEmpty ? string.Empty : $"  ({Size.Width}×{Size.Height})");
        }

        private readonly WfSetsHost _host;
        private readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended, IntegralHeight = false };
        private readonly ComboBox _filter = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly NumericUpDown _radius = new NumericUpDown { Minimum = 4, Maximum = 600, Value = 40, Width = 60 };
        private readonly NumericUpDown _density = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 25, Width = 50 };
        private readonly NumericUpDown _count = new NumericUpDown { Minimum = 1, Maximum = 500, Value = 5, Width = 55 };
        private readonly CheckBox _statics = new CheckBox { Text = "Statics mit", Checked = true, AutoSize = true };
        private readonly CheckBox _water = new CheckBox { Text = "Wasser der Vorlage mit", AutoSize = true };
        private readonly Label _info = new Label { Dock = DockStyle.Bottom, Height = 48, ForeColor = Color.DimGray, Padding = new Padding(6, 2, 6, 2) };
        private readonly List<Entry> _all = new List<Entry>();
        private int _next;
        private int _placed;

        public WfSetsForm(WfSetsHost host)
        {
            _host = host;
            Text = "Meine Sets – Farb-Stempel, Vorlagen, Streu-Sets aus Dragon";
            Width = 520;
            Height = 620;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(6, 6, 6, 0) };
            _filter.Items.AddRange(new object[] { "Alle", "Farb-Stempel", "Vorlagen", "Streu-Sets", "Multis / Burgen" });
            _filter.SelectedIndex = 0;
            var reload = new Button { Text = "Neu einlesen", Width = 100 };
            top.Controls.AddRange(new Control[] { new Label { Text = "Zeigen:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) }, _filter, reload });

            var opts = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(6, 4, 6, 0) };
            opts.Controls.AddRange(new Control[]
            {
                new Label { Text = "Streu-Fläche: Radius", AutoSize = true, Margin = new Padding(0, 6, 2, 0) }, _radius,
                new Label { Text = "Dichte %", AutoSize = true, Margin = new Padding(8, 6, 2, 0) }, _density,
                _statics, _water
            });
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(6) };
            var place = new Button { Text = "Platzieren (in die Vorschau klicken)", Width = 220, Font = new Font(Font, FontStyle.Bold) };
            var random = new Button { Text = "Zufällig verteilen:", Width = 125 };
            bar.Controls.AddRange(new Control[] { place, random, _count });
            var tip = new ToolTip();
            tip.SetToolTip(place, "Eins oder mehrere in der Liste markieren (Strg / Umschalt), dann in die Vorschau klicken: jeder Klick setzt das nächste an diese Stelle. Rechtsklick oder Esc beendet.");
            tip.SetToolTip(random, "So viele der markierten an zufällige Stellen auf Land setzen (Vorschau vorher gerechnet).");
            tip.SetToolTip(_radius, "Größe einer Streu-Fläche (Tiles).");

            Controls.Add(_list);
            Controls.Add(top);
            Controls.Add(opts);
            Controls.Add(_info);
            Controls.Add(bar);

            reload.Click += (s, e) => Fill();
            _filter.SelectedIndexChanged += (s, e) => ShowList();
            place.Click += (s, e) => StartPlacing();
            random.Click += (s, e) => PlaceRandom();
            _list.DoubleClick += (s, e) => StartPlacing();
            _host.Preview.PlacingEnded += OnPlacingEnded;
            FormClosed += (s, e) =>
            {
                _host.Preview.PlacingEnded -= OnPlacingEnded;
                _host.Preview.EndPlacing();
            };
            Fill();
        }

        private void OnPlacingEnded(object sender, EventArgs e) => Say($"Platzieren beendet – {_placed} gesetzt. Die Elemente stehen in der Liste links und lassen sich verschieben / ändern.");

        private void Say(string text) => _info.Text = text;

        private void Fill()
        {
            _all.Clear();
            string stamps = null;
            try
            {
                stamps = StampFolder?.Invoke();
            }
            catch (Exception)
            {
                stamps = null;
            }
            if (!string.IsNullOrEmpty(stamps) && Directory.Exists(stamps))
            {
                foreach (ColorStamp c in ColorStampTools.LoadAll(stamps, null))
                {
                    _all.Add(new Entry { Kind = "Farb-Stempel", Name = string.IsNullOrWhiteSpace(c.Category) ? c.Name : c.Category + " / " + c.Name, File = c.File, Size = new Size(c.Width, c.Height) });
                }
            }
            if (Directory.Exists(WfTemplate.Folder))
            {
                foreach (string f in Directory.GetFiles(WfTemplate.Folder, "*.wftemplate.json").OrderBy(f => f))
                {
                    _all.Add(new Entry { Kind = "Vorlage", Name = Path.GetFileName(f).Replace(".wftemplate.json", string.Empty), File = f });
                }
            }
            try
            {
                foreach (ScatterSet set in WfFlora.OwnScatterSets?.Invoke() ?? Enumerable.Empty<ScatterSet>())
                {
                    _all.Add(new Entry { Kind = "Streu-Set", Name = set.Name });
                }
            }
            catch (Exception)
            {
                // sets not available
            }
            foreach (string n in WfMultis.TemplateNames())
            {
                _all.Add(new Entry { Kind = "Multi", Name = n, File = WfMultis.TemplatePrefix + n });
            }

            foreach (string f in WfMultis.FolderFiles())
            {
                _all.Add(new Entry { Kind = "Multi", Name = Path.GetFileNameWithoutExtension(f), File = f });
            }

            ShowList();
            Say($"{_all.Count(e => e.Kind == "Multi")} Multis / Burgen, {_all.Count(e => e.Kind == "Farb-Stempel")} Farb-Stempel ({stamps ?? "Ordner unbekannt"}), {_all.Count(e => e.Kind == "Vorlage")} Vorlagen, " +
                $"{_all.Count(e => e.Kind == "Streu-Set")} Streu-Sets. Markieren, dann 'Platzieren' und in die Vorschau klicken.");
        }

        private void ShowList()
        {
            string want = _filter.SelectedIndex switch { 1 => "Farb-Stempel", 2 => "Vorlage", 3 => "Streu-Set", 4 => "Multi", _ => null };
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (Entry e in _all.Where(e => want == null || e.Kind == want))
            {
                _list.Items.Add(e);
            }
            _list.EndUpdate();
        }

        private List<Entry> Marked() => _list.SelectedItems.Cast<Entry>().ToList();

        private WfFeature Make(Entry e, Point at)
        {
            if (e.Kind == "Multi")
            {
                var parts = WfMultis.Load(e.File, out _);
                int mw = parts.Count > 0 ? parts.Max(q => q.Dx) + 1 : 8, mh = parts.Count > 0 ? parts.Max(q => q.Dy) + 1 : 8;
                return new WfFeature
                {
                    Name = "Multi " + e.Name, Kind = WfFeatureKind.Multi, MultiSource = e.File, X = at.X, Y = at.Y,
                    RadiusX = Math.Max(2, mw / 2 + 1), RadiusY = Math.Max(2, mh / 2 + 1)
                };
            }

            if (e.Kind == "Streu-Set")
            {
                int r = (int)_radius.Value;
                return new WfFeature
                {
                    Name = "Streu-Fläche " + e.Name, Kind = WfFeatureKind.Region, RegionAction = WfRegionAction.Scatter, ScatterSet = e.Name,
                    ScatterDensity = (double)_density.Value / 100.0, RegionRound = true, X = at.X, Y = at.Y, RadiusX = r, RadiusY = r, SeedOffset = Environment.TickCount & 0xFFF
                };
            }
            Size size = e.Size;
            if (size.IsEmpty)
            {
                try
                {
                    WfTemplate t = WfTemplate.Load(e.File);
                    size = t == null ? new Size(32, 32) : new Size(t.Width, t.Height);
                    e.Size = size;
                }
                catch (Exception)
                {
                    size = new Size(32, 32);
                }
            }
            return new WfFeature
            {
                Name = (e.Kind == "Farb-Stempel" ? "Stempel " : "Vorlage ") + e.Name, Kind = WfFeatureKind.Template, TemplateFile = e.File,
                TemplateStatics = _statics.Checked, TemplateWater = _water.Checked, X = at.X, Y = at.Y,
                RadiusX = Math.Max(4, size.Width / 2), RadiusY = Math.Max(4, size.Height / 2)
            };
        }

        private void StartPlacing()
        {
            List<Entry> marked = Marked();
            if (marked.Count == 0)
            {
                Say("Erst eins oder mehrere in der Liste markieren.");
                return;
            }
            _next = 0;
            _placed = 0;
            _host.Preview.Placing = at =>
            {
                Entry e = marked[_next % marked.Count];
                _next++;
                _host.Add(Make(e, at));
                _placed++;
                Say($"{e} bei {at.X},{at.Y} gesetzt ({_placed}). Weiter klicken – Rechtsklick / Esc beendet.");
            };
            _host.Preview.Cursor = Cursors.Cross;
            _host.Preview.Focus();
            Say($"In die Vorschau klicken: setzt {(marked.Count == 1 ? marked[0].ToString() : marked.Count + " markierte der Reihe nach")}. Rechtsklick / Esc beendet.");
        }

        private void PlaceRandom()
        {
            List<Entry> marked = Marked();
            if (marked.Count == 0)
            {
                Say("Erst eins oder mehrere in der Liste markieren.");
                return;
            }
            var rnd = new Random(Environment.TickCount);
            int done = 0;
            for (int k = 0; k < (int)_count.Value; k++)
            {
                Point? at = _host.RandomLand(rnd);
                if (at == null)
                {
                    Say("Keine Vorschau / kein Land gefunden – erst die Vorschau rechnen (F5).");
                    break;
                }
                _host.Add(Make(marked[rnd.Next(marked.Count)], at.Value));
                done++;
            }
            if (done > 0)
            {
                Say($"{done} zufällig auf Land gesetzt. In der Vorschau verschieben oder in der Liste links ändern / löschen.");
            }
        }
    }
}
