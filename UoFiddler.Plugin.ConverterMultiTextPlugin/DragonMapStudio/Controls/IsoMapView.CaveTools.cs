/***************************************************************************
 *
 *  * Dragon Map Studio – quick cave building in the view:
 *  *   Höhle:   while the mouse button is held, the mouse wheel moves the floor of this stroke up / down (±5, Umschalt ±1)
 *  *            – everything painted in the stroke follows at once.
 *  *   Eingang: one click = a whole entrance: "Standard" (the cave stamp, height + wheel) or a saved entrance
 *  *            (land + statics, anchored on the ground in front). Mouse wheel = next entrance (preview at the mouse),
 *  *            Umschalt + wheel = height, Strg + wheel = zoom, R = direction of the standard entrance.
 *  *            "Malen" (CaveEntranceClick off) = the old painting of the mouth.
 *
 ***************************************************************************/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Core;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    public partial class IsoMapView
    {
        /// <summary>Eingang: one click places a whole entrance (else: paint the mouth like before).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CaveEntranceClick
        {
            get => _caveEntranceClick;
            set
            {
                if (_caveEntranceClick == value)
                {
                    return;
                }
                _caveEntranceClick = value;
                Invalidate();
                CaveToolChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // default: paint the mouth by hand (the way that has always worked); the choice is remembered in the settings
        private bool _caveEntranceClick;

        /// <summary>Eingang: 0 = standard (cave stamp), 1… = saved entrance number.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CaveEntranceIndex { get; set; }

        /// <summary>Eingang: height added to the mountain part (mouth, frame, arch) – mouse wheel with Umschalt.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CaveEntranceHeight { get; set; }

        /// <summary>The saved entrances (from the form).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<List<MapTemplate>> CaveEntrancePresets { get; set; }

        /// <summary>Entrance / height / cave floor changed by the mouse wheel (the window shows it).</summary>
        public event EventHandler CaveToolChanged;

        private List<MapTemplate> Presets() => CaveEntrancePresets?.Invoke() ?? new List<MapTemplate>();

        private string EntranceName()
        {
            List<MapTemplate> p = Presets();
            int i = Math.Clamp(CaveEntranceIndex, 0, p.Count);
            return i == 0 ? L.T("Standard-Eingang") + " (" + L.T(CaveStamp?.Facing switch { CaveFacing.South => "Süden", CaveFacing.East => "Osten", _ => "Richtung automatisch" }) + ")" : p[i - 1].Name;
        }

        /// <summary>Mouse wheel of the cave tools. True = used (no zoom).</summary>
        private bool CaveWheel(MouseEventArgs e)
        {
            int dir = e.Delta > 0 ? 1 : -1;
            Keys mods = ModifierKeys;
            if ((mods & Keys.Control) != 0)
            {
                return false; // Strg + wheel = zoom as always
            }
            if (Tool == IsoTool.Cave && _landStroke && (MouseButtons & MouseButtons.Left) != 0)
            {
                int step = (mods & Keys.Shift) != 0 ? 1 : 5;
                _strokeZ = Math.Clamp(_strokeZ + dir * step, -128, 127);
                // everything painted in this stroke follows the new floor height
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
                foreach (int i in _strokeCells)
                {
                    int x = i % _map.Width, y = i / _map.Width;
                    _map.SetLand(x, y, _map.LandId(x, y), _strokeZ);
                    x0 = Math.Min(x0, x);
                    y0 = Math.Min(y0, y);
                    x1 = Math.Max(x1, x);
                    y1 = Math.Max(y1, y);
                }
                if (CaveRaiseWalls && x0 <= x1)
                {
                    var c = new Point((x0 + x1) / 2, (y0 + y1) / 2);
                    RaiseCaveWalls(c, Math.Max(x1 - x0, y1 - y0) / 2 + 2);
                }
                Refresh(true);
                Message?.Invoke(this, L.T("Höhlen-Boden") + $" z {_strokeZ} (" + L.T("Mausrad ±5, Umschalt ±1, Taste loslassen = fertig") + ")");
                CaveToolChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }
            if (Tool == IsoTool.CaveEntrance && CaveEntranceClick)
            {
                if ((mods & Keys.Shift) != 0)
                {
                    CaveEntranceHeight = Math.Clamp(CaveEntranceHeight + dir * 5, -60, 60);
                }
                else
                {
                    int n = Presets().Count + 1;
                    CaveEntranceIndex = ((CaveEntranceIndex - dir) % n + n) % n;
                }
                Message?.Invoke(this, L.T("Eingang") + $": {EntranceName()} · " + L.T("Höhe") + $" {CaveEntranceHeight:+0;-0;0} · " +
                                      L.T("Mausrad = nächster, Umschalt+Mausrad = Höhe, Strg+Mausrad = Zoom, R = Richtung"));
                Invalidate();
                CaveToolChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }
            return false;
        }

        /// <summary>R with the entrance tool: direction of the standard entrance (automatic → south → east).</summary>
        private bool CaveKey(KeyEventArgs e)
        {
            if (Tool == IsoTool.CaveEntrance && CaveEntranceClick && e.KeyCode == Keys.R && !e.Control)
            {
                CaveStamp ??= new CaveStampSettings();
                CaveStamp.Facing = CaveStamp.Facing switch { CaveFacing.Auto => CaveFacing.South, CaveFacing.South => CaveFacing.East, _ => CaveFacing.Auto };
                Message?.Invoke(this, L.T("Eingang") + $": {EntranceName()}");
                Invalidate();
                CaveToolChanged?.Invoke(this, EventArgs.Empty);
                return true;
            }
            return false;
        }

        /// <summary>One click with "Eingang": the chosen entrance at the tile.</summary>
        private void PlaceEntrance(Point tile)
        {
            List<MapTemplate> presets = Presets();
            int i = Math.Clamp(CaveEntranceIndex, 0, presets.Count);
            if (i == 0)
            {
                // the cave stamp (variant / width / heights of the tab "Höhlen-Stempel") at the foot of the mountain near the
                // mouse; Umschalt + Mausrad lifts mouth, frame and top row together
                CaveStampSettings s = JsonSerializer.Deserialize<CaveStampSettings>(JsonSerializer.Serialize(CaveStamp ?? new CaveStampSettings()));
                s.MouthHeight += CaveEntranceHeight;
                s.FrameHeight += CaveEntranceHeight;
                s.ArchHeight += CaveEntranceHeight;
                CaveStampSettings keep = CaveStamp;
                CaveStamp = s;
                try
                {
                    PlaceCaveStamp(tile.X, tile.Y, null);
                }
                finally
                {
                    CaveStamp = keep;
                }
                return;
            }
            MapTemplate t = presets[i - 1];
            tile = PresetAnchor(t, tile);
            int gz = _map.LandZ(tile.X, tile.Y);
            int h = CaveEntranceHeight;
            _map.BeginLand();
            PlacePresetCore(t, tile, h);
            int n = _map.EndLand();
            Refresh(true);
            if (n > 0)
            {
                MapChanged?.Invoke(this, EventArgs.Empty);
            }
            LogCave("Eingangs-Muster '" + t.Name + "'", tile, $"Muster-Datei: {t.File}\r\nAnker auf ({tile.X}, {tile.Y}), Boden z {gz}, Höhe {h:+0;-0;0}, {t.LandWidth}×{t.LandHeight} Land ab ({t.LandX}, {t.LandY}), {t.Statics.Count} Statics", n);
            Message?.Invoke(this, L.T("Eingang gesetzt") + $": '{t.Name}' " + L.T("bei") + $" ({tile.X}, {tile.Y}), " + L.T("Höhe") + $" {h:+0;-0;0} – Strg+Z " + L.T("nimmt ihn zurück") + ".");
        }

        /// <summary>Land (heights relative to the anchor, raised parts + <paramref name="h"/>) and statics of a saved entrance – inside BeginLand / EndLand.</summary>
        private void PlacePresetCore(MapTemplate t, Point tile, int h)
        {
            int gz = _map.LandZ(tile.X, tile.Y);
            if (t.HasLand)
            {
                for (int y = 0; y < t.LandHeight; y++)
                {
                    for (int x = 0; x < t.LandWidth; x++)
                    {
                        int k = y * t.LandWidth + x;
                        int rel = t.LandZ != null && k < t.LandZ.Length ? t.LandZ[k] : 0;
                        if (_map.InBounds(tile.X + t.LandX + x, tile.Y + t.LandY + y))
                        {
                            _map.SetLand(tile.X + t.LandX + x, tile.Y + t.LandY + y, t.LandTiles[k], Math.Clamp(gz + rel + (rel > 0 ? h : 0), -128, 127));
                        }
                    }
                }
            }
            var statics = t.Statics.Select(s => new StaticItem { Id = s.Id, Hue = s.Hue, X = tile.X + s.X, Y = tile.Y + s.Y, Z = Math.Clamp(gz + s.Z + (s.Z > 0 ? h : 0), -128, 127) })
                           .Where(s => _map.InBounds(s.X, s.Y)).Select(MapData.Add).ToList();
            _map.ApplyStatics(statics);
        }

        /// <summary>
        /// Karten-Editor → CGI: the entrance the Dragon rules built from the colours near <paramref name="p"/> is taken out and
        /// replaced by the chosen one – the cave stamp at the foot (<paramref name="preset"/> = null) or a saved entrance –
        /// exactly as with one click in the CGI view; the transitions are guarded. One undo step, with protocol.
        /// Returns false when there is no entrance near <paramref name="p"/>.
        /// </summary>
        public bool ReplaceEntrance(Point p, MapTemplate preset, int height, out string message)
        {
            message = string.Empty;
            if (_map == null || !_map.InBounds(p.X, p.Y))
            {
                return false;
            }
            CaveEntranceOptions o = EntranceOptions(0x0002);
            _map.BeginLand();
            Rectangle removed = CaveEntranceBuilder.Remove(_map, p.X, p.Y, MountainTiles(), o.IsMountain, _rnd, out string rm);
            if (removed.IsEmpty)
            {
                _map.EndLand();
                message = rm;
                return false;
            }
            var at = new Point(removed.X + removed.Width / 2, removed.Y + removed.Height / 2);
            Rectangle region = removed;
            string what;
            if (preset == null)
            {
                CaveStampSettings s = JsonSerializer.Deserialize<CaveStampSettings>(JsonSerializer.Serialize(CaveStamp ?? new CaveStampSettings()));
                s.MouthHeight += height;
                s.FrameHeight += height;
                s.ArchHeight += height;
                CaveStampResult res = CaveEntranceBuilder.Stamp(_map, at.X, at.Y, s, o, _rnd);
                if (res.Ok)
                {
                    region = Rectangle.Union(region, res.Region);
                }
                what = L.T("Höhlen-Stempel") + ": " + res.Message;
                if (res.Ok && s.Transitions && LandTransitions != null)
                {
                    Rectangle r = region;
                    CaveEntranceBuilder.GuardTransitions(_map, r, () => LandTransitions.Apply(_map, r, _rnd), o.IsMountain);
                }
            }
            else
            {
                Point tile = PresetAnchor(preset, at);
                PlacePresetCore(preset, tile, height);
                what = L.T("Muster") + $" '{preset.Name}' " + L.T("bei") + $" ({tile.X}, {tile.Y})";
            }
            int n = _map.EndLand();
            LogCave(L.T("Karten-Editor-Eingang ersetzen"), p, $"Markierung ({p.X}, {p.Y}) → {what}\r\nVon den Regeln gebauter Eingang entfernt: {rm}", n);
            Refresh(true);
            message = what;
            return true;
        }

        /// <summary>
        /// Where a saved entrance goes: its anchor is the ground in front of the mouth, so it is put on the foot of the mountain
        /// near the mouse (facing from the pattern: mouth north of the anchor = south, west of it = east) – not on the tile the
        /// mouse hit up on the face. Without a foot nearby: the tile under the mouse.
        /// </summary>
        private Point PresetAnchor(MapTemplate t, Point tile)
        {
            if (t == null || !t.HasLand)
            {
                return tile;
            }
            double sx = 0, sy = 0;
            int n = 0;
            for (int y = 0; y < t.LandHeight; y++)
            {
                for (int x = 0; x < t.LandWidth; x++)
                {
                    ushort id = t.LandTiles[y * t.LandWidth + x];
                    if (id >= 0x01D3 && id <= 0x01DB)
                    {
                        sx += t.LandX + x;
                        sy += t.LandY + y;
                        n++;
                    }
                }
            }
            if (n == 0)
            {
                return tile;
            }
            var s = new CaveStampSettings { Facing = Math.Abs(sy) >= Math.Abs(sx) ? CaveFacing.South : CaveFacing.East, Width = 1 };
            return CaveEntranceBuilder.FindFoot(_map, tile.X, tile.Y, s, EntranceOptions(0x0002), out Point foot, out _, 4) ? foot : tile;
        }

        /// <summary>
        /// All entrances in the marked area (or the visible part of the map) built again with the cave stamp at the foot of
        /// the mountain – e.g. the entrances the Dragon rules made from the colour map. One undo step.
        /// </summary>
        public void RebuildEntrances()
        {
            if (_map == null)
            {
                return;
            }
            Rectangle area = !_area.IsEmpty ? _area : Rectangle.Round(ViewRect);
            _map.BeginLand();
            int n = CaveEntranceBuilder.RebuildAll(_map, area, CaveStamp ?? new CaveStampSettings(), EntranceOptions(0x0002), MountainTiles(), _rnd, out Rectangle changed);
            if (n > 0 && (CaveStamp?.Transitions ?? true) && LandTransitions != null)
            {
                Rectangle tr = Rectangle.Inflate(changed, 1, 1);
                CaveEntranceBuilder.GuardTransitions(_map, tr, () => LandTransitions.Apply(_map, tr, _rnd), EntranceOptions(0x0002).IsMountain);
            }
            int c = _map.EndLand();
            LogCave("Eingänge nachbauen", new Point(area.X + area.Width / 2, area.Y + area.Height / 2), $"Bereich {area}, {n} Eingänge neu\r\n" + StampDetails(CaveStamp ?? new CaveStampSettings()), c);
            Refresh(true);
            if (c > 0)
            {
                MapChanged?.Invoke(this, EventArgs.Empty);
            }
            Message?.Invoke(this, n > 0
                ? $"{n} " + L.T("Eingänge mit dem Höhlen-Stempel neu gebaut") + " (" + L.T(_area.IsEmpty ? "sichtbarer Teil" : "markierter Bereich") + ") – Strg+Z " + L.T("nimmt alles zurück") + "."
                : L.T("Keine Eingänge (01D3–01E7) im") + " " + L.T(_area.IsEmpty ? "sichtbaren Teil" : "markierten Bereich") + ".");
        }

        /// <summary>Cave edits write a protocol (before / after, hole check) – see <see cref="CaveLog"/>.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CaveLogging { get; set; } = true;

        /// <summary>A protocol was written (file path, empty if it could not be written).</summary>
        public event Action<string> CaveLogged;

        /// <summary>Protocol of the last edit (<paramref name="n"/> = changes of EndLand; 0 = nothing was changed).</summary>
        private void LogCave(string operation, Point click, string details, int n)
        {
            if (!CaveLogging || _map == null)
            {
                return;
            }
            try
            {
                IList<EditStep> steps = n > 0 ? _map.RecentSteps(1) : new List<EditStep>();
                string file = CaveLog.Write(_map, steps, operation + (n > 0 ? string.Empty : " (" + L.T("nichts geändert") + ")"), details, click,
                    EntranceOptions(0x0002).IsMountain, id => UoArtCache.LandName(id));
                CaveLogged?.Invoke(file);
            }
            catch (Exception ex)
            {
                Message?.Invoke(this, L.T("Protokoll nicht möglich") + ": " + ex.Message);
            }
        }

        /// <summary>Protocol of the marked area (or the tile under the mouse ± 8) as it is now.</summary>
        public string LogAreaNow()
        {
            if (_map == null)
            {
                return string.Empty;
            }
            Rectangle r = !_area.IsEmpty ? _area : new Rectangle((_map.InBounds(_hover.X, _hover.Y) ? _hover : CameraTile).X - 8, (_map.InBounds(_hover.X, _hover.Y) ? _hover : CameraTile).Y - 8, 17, 17);
            string file = CaveLog.Snapshot(_map, r, _area.IsEmpty ? L.T("Ausschnitt um die Mitte") : L.T("Markierter Bereich"), EntranceOptions(0x0002).IsMountain, id => UoArtCache.LandName(id));
            CaveLogged?.Invoke(file);
            return file;
        }

        private string StampDetails(CaveStampSettings s) =>
            $"Stempel-Einstellungen: Variante {s.Variant}, Richtung {s.Facing}, Breite {s.Width}, Mund +{s.MouthHeight}, Rahmen +{s.FrameHeight}, oben +{s.ArchHeight}, Berg dahinter +{s.WallAbove}, " +
            $"Weg {s.PathLength} (+{s.PathExtraWidth}), NODRAW {s.NoDrawStatics} {s.NoDrawStaticId}, Übergänge {s.Transitions}" +
            (CaveEntranceHeight != 0 ? $", Umschalt+Mausrad-Höhe {CaveEntranceHeight:+0;-0}" : string.Empty);

        /// <summary>"Löcher schließen" in the marked area (or the visible part) – see <see cref="CaveEntranceBuilder.CloseHoles"/>. One undo step.</summary>
        public void CloseEntranceHoles()
        {
            if (_map == null)
            {
                return;
            }
            Rectangle area = !_area.IsEmpty ? _area : Rectangle.Round(ViewRect);
            _map.BeginLand();
            (int lonely, int flush) = CaveEntranceBuilder.CloseHoles(_map, area, EntranceOptions(0x0002).IsMountain);
            int c = _map.EndLand();
            LogCave("Löcher am Eingang schließen", new Point(area.X + area.Width / 2, area.Y + area.Height / 2), $"Bereich {area}: {lonely} Eingangs-Tiles im Berg → Berg, {flush} Berg-Felder bündig gesetzt", c);
            Refresh(true);
            if (c > 0)
            {
                MapChanged?.Invoke(this, EventArgs.Empty);
            }
            Message?.Invoke(this, $"{L.T("Löcher am Eingang")}: {lonely} {L.T("Eingangs-Tiles im Berg wieder Berg")}, {flush} {L.T("Berg-Felder bündig gesetzt")} – Strg+Z {L.T("nimmt alles zurück")}.");
        }

        /// <summary>Width of the one-click entrance (mouth + frames).</summary>
        private int ClickWidth => Math.Max(1, CaveStamp?.Width ?? 3) + 2;

        /// <summary>
        /// The marked area as an entrance: land with heights and statics, anchored on the lowest tile at the front
        /// (the ground in front of the mouth, where one clicks later).
        /// </summary>
        public MapTemplate CaptureEntrance()
        {
            if (_map == null || _area.IsEmpty)
            {
                return null;
            }
            Point anchor = new Point(_area.X, _area.Bottom - 1);
            int best = int.MaxValue;
            for (int y = _area.Top; y < _area.Bottom; y++)
            {
                for (int x = _area.Left; x < _area.Right; x++)
                {
                    // lowest ground, at the same height the one nearest to the camera (south-east)
                    int score = _map.LandZ(x, y) * 1000 - (x + y);
                    if (score < best)
                    {
                        best = score;
                        anchor = new Point(x, y);
                    }
                }
            }
            int gz = _map.LandZ(anchor.X, anchor.Y);
            var t = new MapTemplate
            {
                LandX = _area.X - anchor.X, LandY = _area.Y - anchor.Y, LandWidth = _area.Width, LandHeight = _area.Height,
                LandTiles = new ushort[_area.Width * _area.Height], LandZ = new int[_area.Width * _area.Height],
                OriginX = anchor.X, OriginY = anchor.Y, OriginZ = gz, Category = "Höhleneingang"
            };
            for (int y = 0; y < _area.Height; y++)
            {
                for (int x = 0; x < _area.Width; x++)
                {
                    t.LandTiles[y * _area.Width + x] = _map.LandId(_area.X + x, _area.Y + y);
                    t.LandZ[y * _area.Width + x] = _map.LandZ(_area.X + x, _area.Y + y) - gz;
                    foreach (StaticItem s in _map.StaticsAt(_area.X + x, _area.Y + y))
                    {
                        t.Statics.Add(new TemplateStatic { Id = s.Id, Hue = s.Hue, X = s.X - anchor.X, Y = s.Y - anchor.Y, Z = s.Z - gz });
                    }
                }
            }
            return t;
        }

        private PointF CornerAtZ(int x, int y, int z)
        {
            PointF t = TileTop(x, y);
            return new PointF(t.X, t.Y - z * ZStep);
        }

        /// <summary>Preview of the entrance tool at the mouse (outline of the land at its new heights).</summary>
        private void DrawEntranceGhost(Graphics g)
        {
            if (Tool != IsoTool.CaveEntrance || !CaveEntranceClick || _map == null || !_map.InBounds(_hover.X, _hover.Y) || _topDown)
            {
                return;
            }
            List<MapTemplate> presets = Presets();
            int i = Math.Clamp(CaveEntranceIndex, 0, presets.Count);
            int gz = _map.LandZ(_hover.X, _hover.Y);
            using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            using var text = new SolidBrush(Color.FromArgb(251, 191, 36));
            PointF at = CornerAtZ(_hover.X + 1, _hover.Y, gz);
            if (i == 0)
            {
                CaveStampSettings st = CaveStamp ?? new CaveStampSettings();
                int w = ClickWidth;
                if (!CaveEntranceBuilder.FindFoot(_map, _hover.X, _hover.Y, st, EntranceOptions(0x0002), out Point foot, out CaveFacing facing))
                {
                    using var red = new Pen(Color.FromArgb(230, 239, 68, 68), 2f);
                    g.DrawPolygon(red, LandPoly(_hover.X, _hover.Y));
                    g.DrawString(L.T("Kein Bergfuß in der Nähe (Berg mit Boden davor nach Süden / Osten)"), font, text, at.X + 6, at.Y - 18);
                    return;
                }
                // exactly the cells the click will build: front row, mouth row, top row – at their new heights
                bool south = facing == CaveFacing.South;
                int gz0 = _map.LandZ(foot.X, foot.Y);
                int along = south ? foot.X : foot.Y, first = along - (w - 3) / 2 - 1;
                using var fillMouth = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
                using var edgePen = new Pen(Color.FromArgb(230, 251, 191, 36), 1.5f);
                for (int row = 0; row <= 2; row++)
                {
                    for (int a = first; a < first + w; a++)
                    {
                        Point c = south ? new Point(a, foot.Y - row) : new Point(foot.X - row, a);
                        bool edge = a == first || a == first + w - 1;
                        int h = CaveEntranceHeight;
                        int z = row == 0 ? gz0 : row == 1 ? gz0 + (edge ? st.FrameHeight : st.MouthHeight) + h : gz0 + st.ArchHeight + h;
                        PointF[] poly = { CornerAtZ(c.X, c.Y, z), CornerAtZ(c.X + 1, c.Y, z), CornerAtZ(c.X + 1, c.Y + 1, z), CornerAtZ(c.X, c.Y + 1, z) };
                        if (row == 1 && !edge)
                        {
                            g.FillPolygon(fillMouth, poly);
                        }
                        g.DrawPolygon(edgePen, poly);
                    }
                }
                PointF lab = CornerAtZ(foot.X + 1, foot.Y, gz0);
                g.DrawString(EntranceName() + $" · {w}× · " + L.T(south ? "nach Süden" : "nach Osten") + " · " + L.T("Höhe") + $" {CaveEntranceHeight:+0;-0;0}", font, text, lab.X + 6, lab.Y - 18);
                return;
            }
            MapTemplate t = presets[i - 1];
            Point anchor = PresetAnchor(t, _hover);
            gz = _map.LandZ(anchor.X, anchor.Y);
            at = CornerAtZ(anchor.X + 1, anchor.Y, gz);
            if (t.HasLand)
            {
                using var fill = new SolidBrush(Color.FromArgb(70, 251, 191, 36));
                using var edge = new Pen(Color.FromArgb(200, 251, 191, 36), 1f);
                for (int y = 0; y < t.LandHeight; y++)
                {
                    for (int x = 0; x < t.LandWidth; x++)
                    {
                        int k = y * t.LandWidth + x;
                        int rel = t.LandZ != null && k < t.LandZ.Length ? t.LandZ[k] : 0;
                        int z = gz + rel + (rel > 0 ? CaveEntranceHeight : 0);
                        int mx = anchor.X + t.LandX + x, my = anchor.Y + t.LandY + y;
                        PointF[] poly = { CornerAtZ(mx, my, z), CornerAtZ(mx + 1, my, z), CornerAtZ(mx + 1, my + 1, z), CornerAtZ(mx, my + 1, z) };
                        if (CaveEntranceBuilder.IsEntranceTile(t.LandTiles[k], 0x01DB))
                        {
                            g.FillPolygon(fill, poly);
                        }
                        g.DrawPolygon(edge, poly);
                    }
                }
            }
            g.DrawString($"{t.Name} · " + L.T("Höhe") + $" {CaveEntranceHeight:+0;-0;0} · " + L.T("Mausrad = nächster"), font, text, at.X + 6, at.Y - 18);
        }
    }
}
