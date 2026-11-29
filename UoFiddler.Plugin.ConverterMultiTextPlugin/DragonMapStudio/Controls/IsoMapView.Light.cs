// /***************************************************************************
//  *
//  * Dragon Map Studio – CGI view: terrain light like CentrED# (CentrED/Map/LandObject.cs, Renderer/Shaders/MapEffect.fx), which
//  * draws the map like the client:
//  *   · a normal per CORNER of a land tile (from the 4 neighbours of that corner), the light runs smoothly over the tile,
//  *   · light direction (0, 1, 1) (from the south and above), factor = base + 0.5 · (base − 0.8536), base = max(n·l, 0) / 2 + 0.5,
//  *     so a flat texture gets 0.8536, a slope towards the light up to 1.07, a slope away down to 0.32,
//  *   · only textures (texmaps) get light – the land art has its light baked in,
//  *   · two normal models: "original client" (default of CentrED#) and "ClassicUO",
//  *   · a global light level 0–30 (30 = day).
//  *
//  ***************************************************************************/

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace UoFiddler.Plugin.ConverterMultiTextPlugin.DragonMapStudio.Controls
{
    public enum TerrainLight
    {
        [Description("Original-Client (wie CentrED# ab Werk)")] Original,
        [Description("ClassicUO")] ClassicUO,
        [Description("Aus (keine Neigungs-Helligkeit)")] Off
    }

    public partial class IsoMapView
    {
        private const float TileSizeWorld = 44f * 0.70710678f;   // CentrED# TILE_SIZE
        private const float TileZScale = 4f;                       // CentrED# TILE_Z_SCALE
        private static readonly Vector3 LightDirection = Vector3.Normalize(new Vector3(0f, 1f, 1f));

        /// <summary>Normals of the terrain light (like CentrED#: original client / ClassicUO), or off.</summary>
        [Category("Dragon"), DefaultValue(TerrainLight.Original)]
        public TerrainLight LightModel { get; set; } = TerrainLight.Original;

        /// <summary>Global light 0–30 (30 = day, like CentrED# 'Light Level').</summary>
        [Category("Dragon"), DefaultValue(30)]
        public int GlobalLightLevel { get; set; } = 30;

        private bool LightOn => LightModel != TerrainLight.Off && SlopeLight > 0;

        /// <summary>Normal at the corner tile (x, y) from its 4 neighbours (CentrED# CalculateNormal).</summary>
        private Vector3 CornerNormal(int x, int y)
        {
            int z = _map.LandZ(x, y);
            int top = _map.InBounds(x, y - 1) ? _map.LandZ(x, y - 1) : z;
            int right = _map.InBounds(x + 1, y) ? _map.LandZ(x + 1, y) : z;
            int bottom = _map.InBounds(x, y + 1) ? _map.LandZ(x, y + 1) : z;
            int left = _map.InBounds(x - 1, y) ? _map.LandZ(x - 1, y) : z;
            if (z == top && z == right && z == bottom && z == left)
            {
                return Vector3.UnitZ;
            }
            if (LightModel == TerrainLight.ClassicUO)
            {
                Vector3 ret = Vector3.Cross(new Vector3(-22, 22, (bottom - z) * 4), new Vector3(-22, -22, (left - z) * 4));
                ret += Vector3.Cross(new Vector3(22, 22, (right - z) * 4), new Vector3(-22, 22, (bottom - z) * 4));
                ret += Vector3.Cross(new Vector3(22, -22, (top - z) * 4), new Vector3(22, 22, (right - z) * 4));
                ret += Vector3.Cross(new Vector3(-22, -22, (left - z) * 4), new Vector3(22, -22, (top - z) * 4));
                return Vector3.Normalize(ret);
            }
            // original client: the four triangles around the corner (left/top, top/right, right/bottom, bottom/left)
            Vector3 Off(int dx, int dy, int nz) => new Vector3(dx * TileSizeWorld, dy * TileSizeWorld, (nz - z) * TileZScale);
            Vector3 l = Off(-1, 0, left), t = Off(0, -1, top), r = Off(1, 0, right), b = Off(0, 1, bottom);
            return Vector3.Normalize(Vector3.Cross(l, t) + Vector3.Cross(t, r) + Vector3.Cross(r, b) + Vector3.Cross(b, l));
        }

        /// <summary>Brightness factor of a normal (MapEffect.fx get_light, Brightlight 1.5).</summary>
        private static float LightFactor(Vector3 n)
        {
            float b = Math.Max(Vector3.Dot(Vector3.Normalize(n), LightDirection), 0f) / 2f + 0.5f;
            return b + 0.5f * (b - 0.85355339f);
        }

        /// <summary>The four corner factors of the tile (top, right, bottom, left = tiles (x,y), (x+1,y), (x+1,y+1), (x,y+1)).</summary>
        private float[] CornerFactors(int x, int y)
        {
            if (!LightOn)
            {
                return null;
            }
            return new[]
            {
                LightFactor(CornerNormal(x, y)), LightFactor(CornerNormal(x + 1, y)),
                LightFactor(CornerNormal(x + 1, y + 1)), LightFactor(CornerNormal(x, y + 1))
            };
        }

        /// <summary>Colour that turns a texture drawn at full brightness into 'factor' (black to darken, white to brighten).</summary>
        private static Color Shade(float factor)
        {
            return factor <= 1f
                ? Color.FromArgb((int)Math.Clamp((1f - factor) * 255f, 0f, 255f), 0, 0, 0)
                : Color.FromArgb((int)Math.Clamp((factor - 1f) * 255f, 0f, 255f), 255, 255, 255);
        }

        /// <summary>Light over a textured tile, running smoothly from corner to corner (like the per-pixel light of CentrED#).</summary>
        private static void DrawLightOverlay(Graphics g, PointF[] poly, float[] f)
        {
            if (f == null)
            {
                return;
            }
            if (Math.Abs(f[0] - f[1]) < 0.01f && Math.Abs(f[1] - f[2]) < 0.01f && Math.Abs(f[2] - f[3]) < 0.01f)
            {
                using var flat = new SolidBrush(Shade(f[0]));
                g.FillPolygon(flat, poly);
                return;
            }
            using var path = new GraphicsPath();
            path.AddPolygon(poly);
            using var brush = new PathGradientBrush(path)
            {
                CenterColor = Shade((f[0] + f[1] + f[2] + f[3]) / 4f),
                CenterPoint = new PointF((poly[0].X + poly[1].X + poly[2].X + poly[3].X) / 4f, (poly[0].Y + poly[1].Y + poly[2].Y + poly[3].Y) / 4f),
                SurroundColors = new[] { Shade(f[0]), Shade(f[1]), Shade(f[2]), Shade(f[3]) }
            };
            g.FillPolygon(brush, poly);
        }

        /// <summary>The whole view darker by the global light level (30 = day).</summary>
        private void DrawGlobalLight(Graphics g, int width, int height)
        {
            if (GlobalLightLevel >= 30)
            {
                return;
            }
            float v = Math.Clamp((GlobalLightLevel + 2) * 0.03125f, 0f, 1f);
            using var night = new SolidBrush(Color.FromArgb((int)((1f - v) * 255f), 0, 0, 0));
            g.FillRectangle(night, 0, 0, width, height);
        }
    }
}
