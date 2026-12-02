using UnityEngine;
using UnityEngine.UI;
using Kiva.Core;

namespace Kiva.UI
{
    // All coordinates below use a top-left origin like the rest of the settings layout.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsGraphic : MaskableGraphic
    {
        internal const string SymbolsAddress = "NightUi/SettingsSymbols";

        // UV tiles 15 and 18 belong to the level and module card RawImages.
        public enum Part { Background, Row, Pill, Screen, Speaker, Controls, Interface, Close, Reset, Arrow, Mark, Plaque, Exit, Play, Power,
            DialogSurface = 16, DialogEdge, GroundShadow = 19, ProfileRibbon, ProfileGrid, SkillDial,
            LobbyShade, ModeKey, ModeFocus, ActionChevron }
        public Part part;
        [SerializeField] bool hideBackgroundStripe;
        [SerializeField] float gridOriginY = -22;
        internal void UseGridBackground()
        {
            part = Part.Background;
            hideBackgroundStripe = true;
            gridOriginY = 0;
            SetAllDirty();
        }
        public override Material defaultMaterial => part == Part.Background ? base.defaultMaterial :
            GameAssets.Get<Material>(SymbolsAddress);
        Rect bounds;
        Vector2 scale;
        VertexHelper mesh;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            bounds = GetPixelAdjustedRect();
            if (bounds.width <= 0 || bounds.height <= 0) return;
            mesh = vh;
            scale = Vector2.one;
            if (part == Part.Background)
                Background();
            else
            {
                // Each two-unit UV tile selects one distance field in SettingsSymbols.shader.
                float tile = 2 * (int)part;
                float w = bounds.width, h = bounds.height;
                Color32 top = part == Part.Row ? new Color32(60, 62, 62, 252) : (Color32)color;
                Color32 bottom = part == Part.Row ? new Color32(43, 45, 46, 247) : (Color32)color;
                vh.AddVert(At(0, 0), top, new Vector2(tile, 0));
                vh.AddVert(At(w, 0), top, new Vector2(tile + 1, 0));
                vh.AddVert(At(w, h), bottom, new Vector2(tile + 1, 1));
                vh.AddVert(At(0, h), bottom, new Vector2(tile, 1));
                vh.AddTriangle(0, 1, 2);
                vh.AddTriangle(0, 2, 3);
                if (part == Part.Row)
                {
                    Line(4, .7f, w - 4, .7f, 1, new Color32(255, 255, 255, 62));
                    for (int i = 0; i < 8; i++)
                        Line(w - 155 + i * 8, h - 1, w - 155 + i * 8 + h - 2, 1, .7f, new Color32(255, 255, 255, 10));
                }
            }
            mesh = null;
        }

        Vector2 At(float x, float y) => new Vector2(bounds.xMin + x * scale.x, bounds.yMax - y * scale.y);

        void Quad(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, Color top, Color bottom)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(At(x0, y0), top, Vector2.zero);
            mesh.AddVert(At(x1, y1), top, Vector2.zero);
            mesh.AddVert(At(x2, y2), bottom, Vector2.zero);
            mesh.AddVert(At(x3, y3), bottom, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }

        void Box(float x, float y, float w, float h, Color ink) =>
            Quad(x, y, x + w, y, x + w, y + h, x, y + h, ink, ink);

        void Line(float x, float y, float endX, float endY, float thickness, Color ink)
        {
            var side = new Vector2(endY - y, x - endX).normalized * (thickness / 2);
            Quad(x + side.x, y + side.y, endX + side.x, endY + side.y,
                endX - side.x, endY - side.y, x - side.x, y - side.y, ink, ink);
        }

        void Background()
        {
            float w = bounds.width, h = bounds.height;
            Quad(0, 0, w, 0, w, h, 0, h, new Color32(185, 186, 183, 255), new Color32(222, 222, 217, 255));
            // Use the same pitch on both axes even when the canvas is ultrawide.
            const float cell = 120, originX = 18;
            float pixel = 1f / canvas.scaleFactor;
            var grid = new Color32(38, 42, 42, 35);
            var cross = new Color32(38, 42, 42, 19);
            for (float x = originX; x < w; x += cell)
                GridLine(x, 0, x, h, .95f, pixel, grid);
            for (float y = gridOriginY; y < h; y += cell)
            {
                if (y > 0) GridLine(0, y, w, y, .95f, pixel, grid);
                for (float x = originX - cell; x < w; x += cell)
                {
                    GridLine(x, y, x + cell, y + cell, .7f, pixel, cross);
                    GridLine(x + cell, y, x, y + cell, .7f, pixel, cross);
                }
            }
            // A faint hatched diagonal and a solid safety-yellow stripe at the right edge.
            scale = new Vector2(w / 1280, h / 720);
            for (int i = 0; i < 65; i++)
            {
                float x = 360 + i * 3.4f;
                Line(x, 0, x - 355, 720, .85f, new Color32(63, 65, 63, 12));
            }
            if (hideBackgroundStripe) return;
            var yellow = new Color32(255, 214, 0, 255);
            Quad(1280, 16, 1280, 446, 1134, 720, 902, 720, yellow, yellow);
            for (int y = 0; y < 720; y += 48)
                Box(1266, y, y % 144 == 0 ? 14 : 7, 1, new Color32(41, 43, 41, 74));
        }

        // Taper fine strokes to transparent over at least a screen pixel, including at 45 degrees.
        void GridLine(float x, float y, float endX, float endY, float width, float pixel, Color ink)
        {
            float radius = Mathf.Max(pixel, width);
            var side = new Vector2(endY - y, x - endX).normalized * radius;
            ink.a *= width / radius;
            var edge = new Color(ink.r, ink.g, ink.b, 0);
            Quad(x + side.x, y + side.y, endX + side.x, endY + side.y, endX, endY, x, y, edge, ink);
            Quad(x, y, endX, endY, endX - side.x, endY - side.y, x - side.x, y - side.y, ink, edge);
        }
    }
}
