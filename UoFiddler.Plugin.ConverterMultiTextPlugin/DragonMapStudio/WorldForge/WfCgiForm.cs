// /***************************************************************************
//  *
//  * WorldForge – CGI view of a built cut-out (real compiler, same settings) with error markers as text.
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
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfCgiForm : Form
    {
        private readonly IsoMapView _view = new IsoMapView { Dock = DockStyle.Fill };
        private readonly MapData _data;
        private readonly Rectangle _crop;
        private readonly IndexedMap _colours;
        private readonly DragonRuleSet _rules;
        private readonly StaticsLayer _layer;
        private readonly Dictionary<(int x, int y), (int z, int id)> _plan;
        private readonly WfWorld _world;
        private readonly BuildOptions _options;
        private readonly string _name;
        private readonly ToolStripStatusLabel _info = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

        public static string ErrorFile => Path.Combine(WfProject.Folder, "Protokolle", "worldforge-fehler.txt");

        public static void AppendError(string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ErrorFile) ?? WfProject.Folder);
            File.AppendAllText(ErrorFile, text);
            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception)
            {
                // clipboard busy
            }
        }

        public WfCgiForm(MapData data, Rectangle crop, IndexedMap colours, DragonRuleSet rules, StaticsLayer layer,
            Dictionary<(int x, int y), (int z, int id)> plan, WfWorld world, BuildOptions options, string name)
        {
            _data = data;
            _crop = crop;
            _colours = colours;
            _rules = rules;
            _layer = layer;
            _plan = plan;
            _world = world;
            _options = options;
            _name = name;
            Text = $"WorldForge – CGI {crop.Width}×{crop.Height} bei {crop.X},{crop.Y}";
            Width = 1200;
            Height = 850;
            StartPosition = FormStartPosition.CenterParent;

            var bar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
            var statics = new ToolStripButton("Statics") { CheckOnClick = true, Checked = true };
            statics.CheckedChanged += (s, e) => { _view.ShowStatics = statics.Checked; _view.Invalidate(); };
            bar.Items.Add(statics);
            bar.Items.Add(new ToolStripButton("Fehler-Datei öffnen", null, (s, e) => OpenErrors()));
            bar.Items.Add(new ToolStripLabel("  Rechtsklick auf eine Stelle: Fehler markieren (alle Daten der Umgebung als Text) · Mausrad: Zoom"));
            var status = new StatusStrip();
            status.Items.Add(_info);
            Controls.Add(_view);
            Controls.Add(bar);
            Controls.Add(status);

            _view.Tool = IsoTool.Select;
            _view.SetMap(data);
            Shown += (s, e) => _view.CenterOn(data.Width / 2.0, data.Height / 2.0);
            _view.HoverChanged += (s, e) =>
            {
                if (!data.InBounds(e.X, e.Y))
                {
                    return;
                }
                string st = string.Join(" ", data.StaticsAt(e.X, e.Y).Select(q => $"{q.Id:x4}@{q.Z}"));
                string plan0 = _plan != null && _plan.TryGetValue((e.X + crop.X, e.Y + crop.Y), out var p) ? $" · Küsten-Plan z {p.z} Static {p.id:x4}" : string.Empty;
                string wf = _world != null && _world.InBounds(e.X + crop.X, e.Y + crop.Y)
                    ? $" · WorldForge {WfTerrainInfo.Name(_world.Terrain[(e.Y + crop.Y) * _world.Width + e.X + crop.X])} z {Math.Round(_world.Alt[(e.Y + crop.Y) * _world.Width + e.X + crop.X])}"
                    : string.Empty;
                _info.Text = $"{e.X + crop.X},{e.Y + crop.Y}: Land {data.LandId(e.X, e.Y):x4} z {data.LandZ(e.X, e.Y)}  Statics: {st}{plan0}{wf}";
            };
            _view.ContextMenuRequested += (s, e) =>
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add($"Fehler hier markieren ({e.X + crop.X}, {e.Y + crop.Y}) …", null, (a, b) => Mark(e.X, e.Y));
                menu.Show(_view, _view.PointToClient(Control.MousePosition));
            };
        }

        private void Mark(int x, int y)
        {
            string note = null;
            using (var f = new Form { Text = "Fehler markieren", Width = 520, Height = 170, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var lbl = new Label { Text = $"Stelle {x + _crop.X}, {y + _crop.Y} – was ist falsch?", Left = 10, Top = 10, Width = 490 };
                var box = new TextBox { Left = 10, Top = 34, Width = 485, Multiline = true, Height = 50 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 340, Top = 92, Width = 75 };
                var cancel = new Button { Text = "Abbrechen", DialogResult = DialogResult.Cancel, Left = 420, Top = 92, Width = 75 };
                f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                note = box.Text;
            }
            string text = WfInspect.Describe(note, x, y, 5, _data, _colours, _rules, _layer, _plan, _world, _options,
                $"WorldForge '{_name}', CGI-Ausschnitt {_crop}", (_crop.X, _crop.Y));
            AppendError(text);
            _info.Text = $"Marker gespeichert: {ErrorFile} (auch in der Zwischenablage)";
        }

        private static void OpenErrors()
        {
            if (!File.Exists(ErrorFile))
            {
                MessageBox.Show("Noch keine Marker.", "WorldForge");
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = ErrorFile, UseShellExecute = true });
            }
            catch (Exception)
            {
                // no viewer
            }
        }
    }
}
