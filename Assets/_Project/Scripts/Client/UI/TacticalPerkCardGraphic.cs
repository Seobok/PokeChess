using System;
using UnityEngine;

namespace PokeChess.Client.UI
{
    // Presentation only. A future rarity system can supply a style without changing the card layout.
    [Serializable]
    public sealed class TacticalPerkCardStyle
    {
        public Color BorderColor = new Color32(74, 109, 153, 255);
        public Color BadgeColor = new Color32(222, 234, 248, 255);
        public Color BadgeTextColor = new Color32(25, 48, 83, 255);
        public Color SurfaceColor = new Color32(248, 250, 253, 255);
        public Color HoverSurfaceColor = new Color32(235, 244, 255, 255);
    }

    /// <summary>A dedicated clipped-corner tactical card, independent of shop sprites.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TacticalPerkCardGraphic : UnityEngine.UI.MaskableGraphic
    {
        public bool BadgeOnly;
        private Color border = new Color32(74, 109, 153, 255);
        private Color surface = new Color32(248, 250, 253, 255);
        private float revealSweep = -1;
        private Color revealLight;
        private bool revealGold;
        public Color BorderColor => border;
        public Color SurfaceColor => surface;

        public void SetColors(Color borderColor, Color surfaceColor)
        {
            if (border == borderColor && surface == surfaceColor) return;
            border = borderColor; surface = surfaceColor;
            SetVerticesDirty();
        }

        internal void SetRevealSweep(float progress, Color light, bool gold)
        {
            if (revealSweep == progress && revealLight == light && revealGold == gold) return;
            revealSweep = progress;
            revealLight = light;
            revealGold = gold;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
        {
            vertices.Clear();
            var rect = GetPixelAdjustedRect();
            if (rect.width <= 0 || rect.height <= 0) return;
            Polygon(vertices, rect, 0, border);
            Polygon(vertices, rect, BadgeOnly ? 1 : 2, surface);
            if (BadgeOnly) return;

            // Small angled index and lower edge establish a tactical dossier rather than a shop offer.
            Quad(vertices, rect.xMin + 13, rect.yMax - 16, 22, 3, border);
            Quad(vertices, rect.xMin + 13, rect.yMax - 22, 12, 2, WithAlpha(border, .5f));
            Quad(vertices, rect.xMin + 14, rect.yMin + 7, rect.width - 28, 1, WithAlpha(border, .35f));
            if (revealSweep >= 0) DrawRevealSweep(vertices, rect);
        }

        private void DrawRevealSweep(UnityEngine.UI.VertexHelper vertices, Rect rect)
        {
            var outline = Outline(rect, 2);
            float perimeter = 0;
            for (int i = 0; i < outline.Length; i++)
                perimeter += Vector2.Distance(outline[i], outline[(i + 1) % outline.Length]);
            float head = revealSweep * (perimeter + 72);
            for (int i = 8; i >= 0; i--)
            {
                float distance = head - i * 9;
                if (distance < 0 || distance >= perimeter) continue;
                float opacity = (1 - i / 9f) * Mathf.Clamp01((perimeter - distance) / 30);
                var point = PointOnOutline(outline, distance);
                float size = i == 0 ? 7 : 4;
                Quad(vertices, point.x - size / 2, point.y - size / 2, size, size, WithAlpha(revealLight, opacity));
                if (revealGold && i % 4 == 0)
                {
                    Quad(vertices, point.x - 1, point.y - 6, 2, 12, WithAlpha(revealLight, opacity));
                    Quad(vertices, point.x - 6, point.y - 1, 12, 2, WithAlpha(revealLight, opacity));
                }
            }
        }

        private static Vector2 PointOnOutline(Vector2[] outline, float distance)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 start = outline[i], end = outline[(i + 1) % outline.Length];
                float length = Vector2.Distance(start, end);
                if (distance < length) return Vector2.Lerp(start, end, distance / length);
                distance -= length;
            }
            return outline[0];
        }

        private void Polygon(UnityEngine.UI.VertexHelper vertices, Rect rect, float inset, Color fill)
        {
            var points = Outline(rect, inset);
            int first = vertices.currentVertCount;
            vertices.AddVert(rect.center, fill * color, Vector2.zero);
            foreach (var point in points) vertices.AddVert(point, fill * color, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
                vertices.AddTriangle(first, first + i + 1, first + (i + 1) % points.Length + 1);
        }

        private Vector2[] Outline(Rect rect, float inset)
        {
            float left = rect.xMin + inset, right = rect.xMax - inset;
            float bottom = rect.yMin + inset, top = rect.yMax - inset;
            float cut = Mathf.Min(BadgeOnly ? 5 : 8, Mathf.Min(right - left, top - bottom) * .2f);
            float indexCut = BadgeOnly ? cut : Mathf.Min(20, (right - left) * .15f);
            return new[] {
                new Vector2(left + cut, top), new Vector2(right - indexCut, top),
                new Vector2(right, top - indexCut), new Vector2(right, bottom + cut),
                new Vector2(right - cut, bottom), new Vector2(left + cut, bottom),
                new Vector2(left, bottom + cut), new Vector2(left, top - cut)
            };
        }

        private void Quad(UnityEngine.UI.VertexHelper vertices, float x, float y, float width, float height, Color fill)
        {
            int first = vertices.currentVertCount;
            vertices.AddVert(new Vector2(x, y), fill * color, Vector2.zero);
            vertices.AddVert(new Vector2(x, y + height), fill * color, Vector2.zero);
            vertices.AddVert(new Vector2(x + width, y + height), fill * color, Vector2.zero);
            vertices.AddVert(new Vector2(x + width, y), fill * color, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first + 2, first + 3, first);
        }

        private static Color WithAlpha(Color value, float alpha)
        { value.a *= alpha; return value; }
    }
}
