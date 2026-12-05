// /***************************************************************************
//  *
//  * WorldForge – drawn symbols (24×24) for the quick bar. A button gets its symbol from its Tag (key); unknown keys fall back
//  * to the tool icons of the studio and then to the first letter.
//  *
//  * "THE BEER-WINE-WARE LICENSE"
//  * As long as you retain this notice you can do whatever you want with
//  * this stuff. If we meet some day, and you think this stuff is worth it,
//  * you can buy me a beer and Wine in return.
//  *
//  ***************************************************************************/

using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.WorldForge
{
    public static class WfQuickIcons
    {
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();

        private static readonly Color Ink = Color.FromArgb(30, 41, 59);
        private static readonly Color Blue = Color.FromArgb(37, 99, 235);
        private static readonly Color Green = Color.FromArgb(22, 128, 61);
        private static readonly Color Red = Color.FromArgb(220, 38, 38);
        private static readonly Color Orange = Color.FromArgb(234, 88, 12);
        private static readonly Color Sand = Color.FromArgb(214, 170, 90);
        private static readonly Color Violet = Color.FromArgb(124, 58, 237);
        private static readonly Color Grass = Color.FromArgb(74, 140, 60);

        private static readonly HashSet<string> Studio = new HashSet<string>
        {
            "select", "area", "picker", "landset", "fill", "smooth", "delete", "place", "raise", "lower", "scatter"
        };

        public static Bitmap Get(string key)
        {
            key ??= "?";
            if (Cache.TryGetValue(key, out Bitmap b))
            {
                return b;
            }
            if (Studio.Contains(key))
            {
                return Cache[key] = ToolIcons.Get(key);
            }
            b = new Bitmap(24, 24);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Draw(g, key);
            }
            return Cache[key] = b;
        }

        private static Pen P(Color c, float w = 1.8f) => new Pen(c, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };

        private static void Arrow(Graphics g, Color c, float x1, float y1, float x2, float y2, float w = 2f)
        {
            using Pen p = P(c, w);
            p.CustomEndCap = new AdjustableArrowCap(3.2f, 3.2f, true);
            g.DrawLine(p, x1, y1, x2, y2);
        }

        private static void Text(Graphics g, string t, Color c, float x, float y, float size = 7.5f, FontStyle style = FontStyle.Bold)
        {
            using var f = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            using var br = new SolidBrush(c);
            g.DrawString(t, f, br, x, y);
        }

        /// <summary>Iso diamond of a land tile.</summary>
        private static void Tile(Graphics g, Color fill, float cx, float cy, float w = 18, float h = 9)
        {
            var pts = new[] { new PointF(cx, cy - h / 2), new PointF(cx + w / 2, cy), new PointF(cx, cy + h / 2), new PointF(cx - w / 2, cy) };
            using var br = new SolidBrush(fill);
            using Pen p = P(Color.FromArgb(120, Ink), 1f);
            g.FillPolygon(br, pts);
            g.DrawPolygon(p, pts);
        }

        /// <summary>Small static (a box standing on the ground).</summary>
        private static void Box(Graphics g, float x, float y, Color c)
        {
            using var br = new SolidBrush(c);
            using Pen p = P(Ink, 1.2f);
            g.FillRectangle(br, x, y, 8, 8);
            g.DrawRectangle(p, x, y, 8, 8);
        }

        private static void Page(Graphics g, float x, float y, Color c)
        {
            using var br = new SolidBrush(Color.White);
            using Pen p = P(c, 1.6f);
            g.FillRectangle(br, x, y, 10, 12);
            g.DrawRectangle(p, x, y, 10, 12);
        }

        private static void Drop(Graphics g, Color fill, float alpha)
        {
            using var path = new GraphicsPath();
            path.AddBezier(12, 2, 12, 2, 4, 12, 5, 15);
            path.AddArc(5, 9, 14, 13, 160, 220);
            path.AddBezier(19, 15, 20, 12, 12, 2, 12, 2);
            using var br = new SolidBrush(Color.FromArgb((int)(alpha * 255), fill));
            using Pen p = P(fill, 1.6f);
            g.FillPath(br, path);
            g.DrawPath(p, path);
        }

        private static void Tree(Graphics g, float x, float y, float s)
        {
            using var trunk = new SolidBrush(Color.FromArgb(120, 72, 30));
            using var leaf = new SolidBrush(Grass);
            g.FillRectangle(trunk, x - s * 0.12f, y + s * 0.55f, s * 0.24f, s * 0.45f);
            g.FillPolygon(leaf, new[] { new PointF(x, y), new PointF(x + s * 0.5f, y + s * 0.65f), new PointF(x - s * 0.5f, y + s * 0.65f) });
        }

        private static void Draw(Graphics g, string key)
        {
            switch (key)
            {
                case "zup":
                case "zdown":
                case "zup5":
                case "zdown5":
                    {
                        bool up = key.StartsWith("zup");
                        Box(g, 3, up ? 12 : 4, Sand);
                        Arrow(g, up ? Green : Red, 17, up ? 20 : 4, 17, up ? 5 : 19);
                        Text(g, key.EndsWith("5") ? "5" : "1", Ink, 2, up ? 1 : 13, 7f);
                        break;
                    }
                case "north":
                    Arrow(g, Blue, 6, 18, 18, 6);
                    Text(g, "N", Ink, 1, 1, 7f);
                    break;
                case "south":
                    Arrow(g, Blue, 18, 6, 6, 18);
                    Text(g, "S", Ink, 14, 13, 7f);
                    break;
                case "east":
                    Arrow(g, Blue, 6, 6, 18, 18);
                    Text(g, "O", Ink, 13, 1, 7f);
                    break;
                case "west":
                    Arrow(g, Blue, 18, 18, 6, 6);
                    Text(g, "W", Ink, 0, 13, 7f);
                    break;
                case "copy":
                    Page(g, 3, 3, Ink);
                    Page(g, 10, 9, Blue);
                    break;
                case "paste":
                    {
                        using var clip = new SolidBrush(Color.FromArgb(180, 130, 70));
                        g.FillRectangle(clip, 4, 4, 13, 17);
                        using var white = new SolidBrush(Color.White);
                        g.FillRectangle(white, 7, 2, 7, 4);
                        Page(g, 10, 9, Blue);
                        break;
                    }
                case "copyeast":
                    Box(g, 2, 4, Sand);
                    Box(g, 12, 13, Color.FromArgb(150, Sand));
                    Arrow(g, Blue, 8, 9, 15, 15, 1.6f);
                    break;
                case "copysouth":
                    Box(g, 13, 4, Sand);
                    Box(g, 3, 13, Color.FromArgb(150, Sand));
                    Arrow(g, Blue, 15, 10, 9, 15, 1.6f);
                    break;
                case "same":
                    Box(g, 2, 3, Sand);
                    Box(g, 13, 3, Sand);
                    Box(g, 7, 13, Sand);
                    {
                        using Pen p = P(Color.Cyan, 1.4f);
                        p.DashStyle = DashStyle.Dash;
                        g.DrawRectangle(p, 0.5f, 0.5f, 22, 22);
                    }
                    break;
                case "eye":
                    {
                        using Pen p = P(Ink, 1.6f);
                        g.DrawBezier(p, 2, 12, 7, 4, 17, 4, 22, 12);
                        g.DrawBezier(p, 2, 12, 7, 20, 17, 20, 22, 12);
                        using var br = new SolidBrush(Blue);
                        g.FillEllipse(br, 8.5f, 8.5f, 7, 7);
                        break;
                    }
                case "seethrough":
                    Tile(g, Sand, 12, 17, 20, 10);
                    Drop(g, Blue, 0.35f);
                    break;
                case "opaque":
                    Tile(g, Sand, 12, 17, 20, 10);
                    Drop(g, Blue, 1f);
                    break;
                case "waterview":
                    Tile(g, Color.FromArgb(120, Blue), 12, 9, 20, 10);
                    Tile(g, Color.FromArgb(200, Sand), 12, 16, 20, 10);
                    Text(g, "≈", Color.White, 6, 2, 9f);
                    break;
                case "itemcatalog":
                case "landcatalog":
                    {
                        Color c = key == "landcatalog" ? Grass : Sand;
                        using var br = new SolidBrush(c);
                        using Pen p = P(Ink, 1f);
                        for (int i = 0; i < 3; i++)
                        {
                            for (int j = 0; j < 3; j++)
                            {
                                g.FillRectangle(br, 2 + i * 7, 2 + j * 7, 6, 6);
                                g.DrawRectangle(p, 2 + i * 7, 2 + j * 7, 6, 6);
                            }
                        }
                        break;
                    }
                case "landup":
                case "landdown":
                case "landonlyup":
                case "landonlydown":
                    {
                        bool up = key.EndsWith("up");
                        Tile(g, Grass, 10, 17, 18, 9);
                        if (!key.StartsWith("landonly"))
                        {
                            Box(g, 6, 7, Sand);
                        }
                        Arrow(g, up ? Green : Red, 20, up ? 21 : 3, 20, up ? 4 : 20);
                        break;
                    }
                case "remember":
                    {
                        using var br = new SolidBrush(Ink);
                        g.FillRectangle(br, 2, 7, 20, 13);
                        g.FillRectangle(br, 7, 4, 8, 4);
                        using var lens = new SolidBrush(Color.White);
                        g.FillEllipse(lens, 7, 9, 10, 10);
                        using var inner = new SolidBrush(Blue);
                        g.FillEllipse(inner, 9.5f, 11.5f, 5, 5);
                        Text(g, "1", Orange, 15, -1, 7f);
                        break;
                    }
                case "learn":
                    {
                        using var bulb = new SolidBrush(Color.FromArgb(250, 204, 21));
                        using Pen p = P(Ink, 1.3f);
                        g.FillEllipse(bulb, 5, 2, 14, 14);
                        g.DrawEllipse(p, 5, 2, 14, 14);
                        using var foot = new SolidBrush(Color.Gray);
                        g.FillRectangle(foot, 9, 16, 6, 5);
                        Text(g, "2", Orange, 15, 12, 7f);
                        break;
                    }
                case "population":
                    Tile(g, Grass, 12, 18, 22, 10);
                    Tree(g, 7, 3, 12);
                    Tree(g, 16, 6, 10);
                    break;
                case "apply":
                case "applymap":
                    {
                        using Pen p = P(key == "apply" ? Color.DarkCyan : Ink, 1.4f);
                        if (key == "apply")
                        {
                            p.DashStyle = DashStyle.Dash;
                            g.DrawRectangle(p, 1.5f, 1.5f, 21, 21);
                        }
                        else
                        {
                            g.DrawEllipse(p, 1.5f, 1.5f, 21, 21);
                            g.DrawLine(p, 1.5f, 12, 22.5f, 12);
                            g.DrawEllipse(p, 7, 1.5f, 10, 21);
                        }
                        using var br = new SolidBrush(Green);
                        g.FillPolygon(br, new[] { new PointF(8, 6), new PointF(18, 12), new PointF(8, 18) });
                        break;
                    }
                case "active":
                    {
                        using var br = new SolidBrush(Violet);
                        g.FillEllipse(br, 1, 1, 22, 22);
                        using Pen p = P(Color.White, 2.4f);
                        g.DrawLines(p, new[] { new PointF(6, 12), new PointF(10, 17), new PointF(18, 7) });
                        break;
                    }
                case "follow":
                    {
                        using Pen p = P(Orange, 1.8f);
                        g.DrawEllipse(p, 3, 3, 18, 18);
                        g.DrawEllipse(p, 8, 8, 8, 8);
                        g.DrawLine(p, 12, 0, 12, 5);
                        g.DrawLine(p, 12, 19, 12, 24);
                        g.DrawLine(p, 0, 12, 5, 12);
                        g.DrawLine(p, 19, 12, 24, 12);
                        break;
                    }
                case "marks":
                    {
                        using Pen p = P(Color.FromArgb(255, 0, 200), 1.6f);
                        g.DrawPolygon(p, new[] { new PointF(8, 4), new PointF(14, 7), new PointF(8, 10), new PointF(2, 7) });
                        g.DrawPolygon(p, new[] { new PointF(16, 10), new PointF(22, 13), new PointF(16, 16), new PointF(10, 13) });
                        using Pen x = P(Red, 2.2f);
                        g.DrawLine(x, 6, 16, 14, 23);
                        g.DrawLine(x, 14, 16, 6, 23);
                        break;
                    }
                case "export":
                    {
                        using var br = new SolidBrush(Color.FromArgb(253, 230, 138));
                        using Pen p = P(Ink, 1.3f);
                        g.FillRectangle(br, 2, 8, 20, 13);
                        g.DrawRectangle(p, 2, 8, 20, 13);
                        g.DrawLines(p, new[] { new PointF(2, 8), new PointF(12, 15), new PointF(22, 8) });
                        Arrow(g, Green, 12, 9, 19, 1, 1.8f);
                        break;
                    }
                case "folder":
                    {
                        using var br = new SolidBrush(Color.FromArgb(250, 204, 21));
                        using Pen p = P(Color.FromArgb(161, 98, 7), 1.2f);
                        var pts = new[] { new PointF(2, 6), new PointF(9, 6), new PointF(11, 8), new PointF(22, 8), new PointF(22, 20), new PointF(2, 20) };
                        g.FillPolygon(br, pts);
                        g.DrawPolygon(p, pts);
                        break;
                    }
                case "deletepattern":
                    {
                        Page(g, 2, 3, Ink);
                        using Pen x = P(Red, 2.4f);
                        g.DrawLine(x, 12, 12, 21, 21);
                        g.DrawLine(x, 21, 12, 12, 21);
                        break;
                    }
                case "save":
                case "artsave":
                    {
                        using var br = new SolidBrush(key == "save" ? Blue : Violet);
                        g.FillRectangle(br, 2, 2, 20, 20);
                        using var white = new SolidBrush(Color.White);
                        g.FillRectangle(white, 6, 2, 12, 7);
                        g.FillRectangle(white, 5, 13, 14, 9);
                        if (key == "artsave")
                        {
                            Text(g, "A", Violet, 7, 12, 7f);
                        }
                        break;
                    }
                case "undo":
                case "redo":
                    {
                        bool undo = key == "undo";
                        using Pen p = P(Ink, 2f);
                        p.CustomEndCap = new AdjustableArrowCap(3.4f, 3.4f, true);
                        if (undo)
                        {
                            g.DrawBezier(p, 20, 19, 21, 8, 12, 5, 4, 10);
                        }
                        else
                        {
                            g.DrawBezier(p, 4, 19, 3, 8, 12, 5, 20, 10);
                        }
                        break;
                    }
                case "brushdown":
                case "brushup":
                case "brushlevel":
                    {
                        // round brush over three even land steps
                        Tile(g, Grass, 12, 19, 22, 9);
                        using Pen ring = P(Color.FromArgb(255, 255, 255), 1.6f);
                        using Pen ringInk = P(Ink, 1f);
                        g.DrawEllipse(ringInk, 3, 12, 18, 9);
                        if (key == "brushlevel")
                        {
                            using Pen flat = P(Orange, 2.2f);
                            g.DrawLine(flat, 4, 9, 20, 9);
                            g.DrawLine(flat, 4, 5, 20, 5);
                        }
                        else
                        {
                            bool up = key == "brushup";
                            Arrow(g, up ? Green : Red, 7, up ? 11 : 1, 7, up ? 1 : 11, 1.8f);
                            Arrow(g, up ? Green : Red, 17, up ? 11 : 1, 17, up ? 1 : 11, 1.8f);
                        }
                        break;
                    }
                case "osicoast":
                case "osisettings":
                    {
                        // cross section: land, cliff, brown sea bed rows, water surface
                        using var grass = new SolidBrush(Grass);
                        g.FillRectangle(grass, 1, 6, 6, 16);
                        Color[] browns = { Color.FromArgb(196, 160, 110), Color.FromArgb(150, 110, 70), Color.FromArgb(105, 72, 45) };
                        for (int k = 0; k < 3; k++)
                        {
                            using var br = new SolidBrush(browns[k]);
                            g.FillRectangle(br, 7 + k * 5, 15, 5, 7);
                        }
                        using var sea = new SolidBrush(Color.FromArgb(140, Blue));
                        g.FillRectangle(sea, 7, 10, 16, 5);
                        using Pen p = P(Ink, 1f);
                        g.DrawLine(p, 7, 6, 7, 15);
                        if (key == "osisettings")
                        {
                            using var gear = new SolidBrush(Color.FromArgb(71, 85, 105));
                            g.FillEllipse(gear, 14, 0, 9, 9);
                            using var hole = new SolidBrush(Color.White);
                            g.FillEllipse(hole, 16.5f, 2.5f, 4, 4);
                        }
                        break;
                    }
                case "coastregions":
                    {
                        // sea with an island, two coloured frames = two coast styles in one map
                        using var sea = new SolidBrush(Color.FromArgb(150, Blue));
                        g.FillRectangle(sea, 0, 0, 24, 24);
                        using var land = new SolidBrush(Grass);
                        g.FillEllipse(land, 3, 5, 18, 14);
                        using var beach = new SolidBrush(Sand);
                        g.FillPie(beach, 3, 5, 18, 14, -60, 150);
                        using Pen a = P(Orange, 2f);
                        g.DrawRectangle(a, 1, 1, 12, 12);
                        using Pen b = P(Violet, 2f);
                        g.DrawRectangle(b, 10, 10, 12, 12);
                        break;
                    }
                case "coastcheck":
                    {
                        using var sea = new SolidBrush(Color.FromArgb(150, Blue));
                        g.FillRectangle(sea, 1, 12, 22, 11);
                        using var sand = new SolidBrush(Sand);
                        g.FillPolygon(sand, new[] { new PointF(1, 12), new PointF(10, 6), new PointF(23, 12) });
                        using Pen ok = P(Green, 2.6f);
                        g.DrawLines(ok, new[] { new PointF(6, 6), new PointF(10, 11), new PointF(19, 1) });
                        break;
                    }
                case "rings":
                case "ringsapply":
                    {
                        // rings around an island, getting darker to the sea
                        Color[] c = { Color.FromArgb(120, 90, 60), Color.FromArgb(170, 130, 80), Color.FromArgb(214, 170, 90), Grass };
                        for (int k = 0; k < 4; k++)
                        {
                            using var br = new SolidBrush(c[k]);
                            float m = 1 + k * 3f;
                            g.FillEllipse(br, m, m * 0.7f + 2, 22 - 2 * m, (22 - 2 * m) * 0.75f);
                        }
                        if (key == "ringsapply")
                        {
                            using var play = new SolidBrush(Blue);
                            g.FillPolygon(play, new[] { new PointF(15, 14), new PointF(23, 18.5f), new PointF(15, 23) });
                        }
                        break;
                    }
                case "texreplace":
                    Tile(g, Color.FromArgb(214, 170, 90), 7, 7, 12, 7);
                    Tile(g, Color.FromArgb(160, 120, 70), 17, 17, 12, 7);
                    Arrow(g, Blue, 8, 12, 15, 17, 1.6f);
                    break;
                case "slopelight":
                    {
                        using var sun = new SolidBrush(Color.FromArgb(250, 204, 21));
                        g.FillEllipse(sun, 1, 1, 9, 9);
                        using var hill = new SolidBrush(Sand);
                        g.FillPolygon(hill, new[] { new PointF(2, 22), new PointF(13, 9), new PointF(23, 22) });
                        using var dark = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
                        g.FillPolygon(dark, new[] { new PointF(13, 9), new PointF(23, 22), new PointF(13, 22) });
                        break;
                    }
                case "alwaystex":
                    {
                        using var br = new SolidBrush(Sand);
                        using Pen p = P(Ink, 1f);
                        for (int i = 0; i < 3; i++)
                        {
                            for (int j = 0; j < 3; j++)
                            {
                                g.FillRectangle(br, 2 + i * 7, 2 + j * 7, 6, 6);
                            }
                        }
                        g.DrawRectangle(p, 1.5f, 1.5f, 21, 21);
                        break;
                    }
                case "waterswitch":
                    {
                        Tile(g, Sand, 12, 18, 22, 10);
                        using var left = new SolidBrush(Color.FromArgb(240, Blue));
                        using var right = new SolidBrush(Color.FromArgb(80, Blue));
                        g.FillPolygon(left, new[] { new PointF(1, 12), new PointF(12, 6), new PointF(12, 18) });
                        g.FillPolygon(right, new[] { new PointF(12, 6), new PointF(23, 12), new PointF(12, 18) });
                        Arrow(g, Ink, 7, 2, 17, 2, 1.4f);
                        break;
                    }
                case "watertwins":
                    Drop(g, Blue, 0.3f);
                    Text(g, "+", Green, 13, 8, 10f);
                    break;
                case "staticsmove":
                    Tile(g, Grass, 12, 18, 22, 10);
                    Tree(g, 12, 3, 12);
                    Arrow(g, Blue, 21, 20, 21, 4, 1.6f);
                    break;
                case "repeat":
                    {
                        using Pen p = P(Blue, 2f);
                        p.CustomEndCap = new AdjustableArrowCap(3.2f, 3.2f, true);
                        g.DrawArc(p, 3, 3, 18, 18, 200, 290);
                        using var br = new SolidBrush(Ink);
                        g.FillEllipse(br, 9.5f, 9.5f, 5, 5);
                        break;
                    }
                case "heightprofile":
                    {
                        // layers from the water up the beach
                        using var sea = new SolidBrush(Color.FromArgb(150, Blue));
                        g.FillRectangle(sea, 1, 16, 8, 7);
                        Color[] c = { Color.FromArgb(234, 196, 120), Sand, Color.FromArgb(180, 150, 80), Grass };
                        for (int k = 0; k < 4; k++)
                        {
                            using var br = new SolidBrush(c[k]);
                            g.FillRectangle(br, 7 + k * 4, 16 - k * 3, 4, 7 + k * 3);
                        }
                        using Pen p = P(Ink, 1.2f);
                        g.DrawLines(p, new[] { new PointF(1, 16), new PointF(7, 16), new PointF(11, 13), new PointF(15, 10), new PointF(19, 7), new PointF(23, 7) });
                        break;
                    }
                case "example":
                    {
                        using var br = new SolidBrush(Color.White);
                        using Pen p = P(Ink, 1.3f);
                        g.FillRectangle(br, 2, 3, 20, 18);
                        g.DrawRectangle(p, 2, 3, 20, 18);
                        using var sea = new SolidBrush(Color.FromArgb(160, Blue));
                        g.FillRectangle(sea, 3, 13, 18, 7);
                        Tile(g, Sand, 12, 13, 14, 6);
                        using var star = new SolidBrush(Orange);
                        g.FillEllipse(star, 16, 1, 7, 7);
                        break;
                    }
                case "examplefolder":
                    {
                        using var br = new SolidBrush(Color.FromArgb(250, 204, 21));
                        using Pen p = P(Color.FromArgb(161, 98, 7), 1.2f);
                        var pts = new[] { new PointF(2, 6), new PointF(9, 6), new PointF(11, 8), new PointF(22, 8), new PointF(22, 20), new PointF(2, 20) };
                        g.FillPolygon(br, pts);
                        g.DrawPolygon(p, pts);
                        using var sea = new SolidBrush(Color.FromArgb(170, Blue));
                        g.FillRectangle(sea, 6, 13, 12, 5);
                        break;
                    }
                default:
                    {
                        using var br = new SolidBrush(Color.FromArgb(226, 232, 240));
                        using Pen p = P(Ink, 1.2f);
                        g.FillEllipse(br, 1, 1, 22, 22);
                        g.DrawEllipse(p, 1, 1, 22, 22);
                        Text(g, key.Length > 0 ? key.Substring(0, 1).ToUpperInvariant() : "?", Ink, 6, 4, 9f);
                        break;
                    }
            }
        }
    }
}
