/***************************************************************************
 *
 * MultiEditor – browse all multis of multi.mul as thumbnails
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using UoFiddler.Plugin.MultiEditor.Classes;
using UoFiddler.Plugin.MultiEditor.UserControls;

namespace UoFiddler.Plugin.MultiEditor.Forms
{
    public sealed class MultiBrowserForm : Form
    {
        public MultiBrowserForm(Dictionary<int, string> names, Action<int> open)
        {
            Text = L.T("Multi-Browser (multi.mul)", "Multi browser (multi.mul)");
            Size = new Size(1000, 700);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            var list = new MultiThumbList(() => names ?? new Dictionary<int, string>()) { Dock = DockStyle.Fill };
            list.MultiActivated += id => open?.Invoke(id);

            var bottom = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 20,
                ForeColor = SystemColors.GrayText,
                Text = L.T("Doppelklick = im Editor öffnen", "Double click = open in the editor")
            };

            Controls.Add(list);
            Controls.Add(bottom);
        }
    }
}
