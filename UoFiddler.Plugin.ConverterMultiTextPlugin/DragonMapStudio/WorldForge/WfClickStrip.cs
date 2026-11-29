// /***************************************************************************
//  *
//  * WorldForge – tool strip for the quick bar that works on the FIRST click although the quick bar window is not active.
//  * A normal ToolStrip in an inactive window swallows the first click (it only activates the window). This strip answers
//  * WM_MOUSEACTIVATE with "do not activate": the studio window stays active, the map keeps its selection / area and the
//  * keyboard focus, and the button runs at once – like the old tool bar. Only over a hosted control (the pattern list)
//  * the window is activated so the list can open.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System;
using System.Windows.Forms;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public class WfClickStrip : ToolStrip
    {
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int MA_ACTIVATE = 1;
        private const int MA_NOACTIVATE = 3;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != WM_MOUSEACTIVATE || IsDisposed)
            {
                return;
            }
            ToolStripItem item = GetItemAt(PointToClient(Cursor.Position));
            m.Result = (IntPtr)(item is ToolStripControlHost ? MA_ACTIVATE : MA_NOACTIVATE);
        }
    }
}
