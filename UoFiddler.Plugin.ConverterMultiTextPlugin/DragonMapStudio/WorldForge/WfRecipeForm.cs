// /***************************************************************************
//  *
//  * WorldForge – window of the world recipe: set the numbers and shapes, 'Erzeugen + Vorschau' makes the elements and shows the
//  * preview in WorldForge, 'Aufbau zeigen' runs the phases one after another (ground, water, towns, plants, dungeons),
//  * 'Neu würfeln' the same recipe with another seed; recipes are saved / loaded (WorldForge\Rezepte).
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public sealed class WfRecipeForm : Form
    {
        private readonly Func<WfProject> _current;
        private readonly Action<WfProject, string> _apply;
        private readonly Action _buildUp;
        private readonly PropertyGrid _grid = new PropertyGrid { Dock = DockStyle.Fill, PropertySort = PropertySort.Categorized, ToolbarVisible = false };
        private readonly ComboBox _list = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label _info = new Label { Dock = DockStyle.Bottom, Height = 36, ForeColor = Color.DimGray, Padding = new Padding(6, 2, 6, 2) };
        private WfRecipe _recipe;

        public WfRecipeForm(Func<WfProject> current, Action<WfProject, string> apply, Action buildUp)
        {
            _current = current;
            _apply = apply;
            _buildUp = buildUp;
            Text = "Welt-Rezept – Inseln, Kontinente, Themen, Berge, Flüsse, Städte, Dungeons, eigene Vorlagen";
            Width = 640;
            Height = 760;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 6, 6, 0) };
            top.Controls.Add(new Label { Text = "Rezept:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            top.Controls.Add(_list);
            var load = new Button { Text = "Laden", Width = 70 };
            var file = new Button { Text = "Datei …", Width = 70 };
            var std = new Button { Text = "Standard", Width = 80 };
            top.Controls.AddRange(new Control[] { load, file, std });

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(6) };
            var make = new Button { Text = "Erzeugen + Vorschau", Width = 150, Font = new Font(Font, FontStyle.Bold) };
            var reroll = new Button { Text = "Neu würfeln", Width = 100 };
            var build = new Button { Text = "Aufbau zeigen", Width = 110 };
            var save = new Button { Text = "Speichern", Width = 90 };
            var saveAs = new Button { Text = "Speichern als …", Width = 110 };
            bar.Controls.AddRange(new Control[] { make, reroll, build, save, saveAs });
            var tip = new ToolTip();
            tip.SetToolTip(make, "Macht aus dem Rezept die Elemente der Welt (Inseln, Gebirgszüge, Seen, Dungeons, Vorlagen) und zeigt die Vorschau in WorldForge.");
            tip.SetToolTip(reroll, "Dasselbe Rezept mit einem neuen Seed: andere Lage, andere Küsten.");
            tip.SetToolTip(build, "Zeigt Schritt für Schritt, wie die Welt entsteht: Grund → Wasser → Orte & Wege → Bewuchs → Höhlen & Dungeons.");

            Controls.Add(_grid);
            Controls.Add(_info);
            Controls.Add(top);
            Controls.Add(bar);

            load.Click += (s, e) =>
            {
                if (_list.SelectedItem is string name)
                {
                    SetRecipe(WfRecipe.Load(Path.Combine(WfRecipe.Folder, name + ".wfrezept.json")));
                }
            };
            file.Click += (s, e) =>
            {
                using var dlg = new OpenFileDialog { Filter = "Welt-Rezept|*.wfrezept.json|Alle|*.*", InitialDirectory = WfRecipe.Folder };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SetRecipe(WfRecipe.Load(dlg.FileName));
                }
            };
            std.Click += (s, e) => SetRecipe(WfRecipe.Default());
            make.Click += (s, e) => Make(false);
            reroll.Click += (s, e) => Make(true);
            build.Click += (s, e) => _buildUp();
            save.Click += (s, e) => Say("Gespeichert: " + _recipe.Save());
            saveAs.Click += (s, e) =>
            {
                string name = Microsoft.VisualBasic.Interaction.InputBox("Name des Rezepts", Text, _recipe.Name + " 2");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    _recipe.Name = name.Trim();
                    Say("Gespeichert: " + _recipe.Save());
                    FillList(_recipe.Name);
                }
            };

            FillList(null);
            SetRecipe(WfRecipe.Default());
        }

        private void FillList(string select)
        {
            _list.Items.Clear();
            foreach (string f in WfRecipe.All())
            {
                _list.Items.Add(Path.GetFileName(f).Replace(".wfrezept.json", string.Empty));
            }
            int at = select == null ? -1 : _list.Items.IndexOf(select);
            _list.SelectedIndex = at >= 0 ? at : (_list.Items.Count > 0 ? 0 : -1);
        }

        private void SetRecipe(WfRecipe r)
        {
            _recipe = r;
            _grid.SelectedObject = r;
            Say($"Rezept '{r.Name}': {r.Groups.Count} Land-Gruppen, {r.Dungeons} Dungeons, {r.Stamps.Count} Vorlagen. 'Erzeugen + Vorschau' baut daraus die Welt.");
        }

        private void Make(bool reroll)
        {
            int keep = _recipe.Seed;
            if (reroll)
            {
                _recipe.Seed = 0;
            }
            WfProject p = _recipe.Make(_current(), out int seed);
            if (reroll && keep != 0)
            {
                _recipe.Seed = seed;   // a fixed seed stays fixed – the new one
            }
            _grid.Refresh();
            _apply(p, $"Welt-Rezept '{_recipe.Name}', Seed {seed}: {p.Features.Count} Elemente.");
            Say($"Seed {seed}: {p.Features.Count} Elemente. Gleicher Seed im Rezept = gleiche Welt. Danach: Welt bauen (F6) und übernehmen.");
        }

        private void Say(string text) => _info.Text = text;
    }
}
