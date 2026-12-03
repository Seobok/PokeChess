using UnityEngine;
using UnityEngine.Sprites;

namespace PokeChess.Client.UI
{
    // Sample the existing artwork through the exact board hex, without a stencil mask.
    public sealed class EarthRangeGraphic : UnityEngine.UI.Image
    {
        private PlacementHexGraphic outline;
        internal static readonly Color OutlineColor = new Color(.20f, .20f, .23f, 1f);
        public Color EdgeColor = OutlineColor;
        public static EarthRangeGraphic Create(Transform root, string name)
        {
            var image = new GameObject("Earth_" + name, typeof(RectTransform)).AddComponent<EarthRangeGraphic>();
            image.transform.SetParent(root, false);
            image.raycastTarget = false;
            image.color = Color.white;
            var edge = new GameObject("Outline", typeof(RectTransform));
            edge.transform.SetParent(image.transform, false);
            var rect = (RectTransform)edge.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.outline = edge.AddComponent<PlacementHexGraphic>();
            image.outline.OutlineOnly = true;
            image.outline.LineWidth = 2;
            image.outline.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        public void Place(Transform root, int column, int row, Vector2 position, Vector2 fallbackSize)
        {
            // CombatCell objects are hidden layout references in the table UI.
            // Keep combat overlays on the active combat root, never under those cells.
            var combatCell = root.Find("CombatCell_" + column + "_" + row) as RectTransform;
            if (combatCell != null)
            {
                if (transform.parent != root) transform.SetParent(root, false);
                rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(.5f,.5f);
                rectTransform.pivot = new Vector2(.5f,.5f);
                rectTransform.anchoredPosition = position;
                rectTransform.sizeDelta = combatCell.rect.size;
                var art = root.parent != null ? root.parent.Find("PlacementArt") : null;
                RectTransform visibleTile = null;
                float closest = float.PositiveInfinity;
                if (art != null)
                    foreach (Transform child in art)
                    {
                        if (!child.name.StartsWith("BoardTile_")) continue;
                        var tile = child as RectTransform;
                        if (tile == null) continue;
                        var center = (Vector2)root.InverseTransformPoint(tile.TransformPoint(tile.rect.center));
                        float distance = (center-position).sqrMagnitude;
                        if (distance < closest) { closest = distance; visibleTile = tile; }
                    }
                if (visibleTile != null)
                    rectTransform.sizeDelta = root.InverseTransformVector(visibleTile.TransformVector(visibleTile.rect.size));
                int index = 0;
                for (int i=0;i<root.childCount;i++)
                    if (root.GetChild(i).name.StartsWith("CombatCell_")) index = i+1;
                transform.SetSiblingIndex(index);
            }
            else
            {
                var cell = root.Find("PlacementArt/BoardTile_" + column + "_" + row) as RectTransform;
                if (cell == null) cell = root.Find("Board_" + column + "_" + row) as RectTransform;
                var parent = cell != null ? cell : root;
                if (transform.parent != parent) transform.SetParent(parent,false);
                rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(.5f,.5f);
                rectTransform.pivot = new Vector2(.5f,.5f);
                rectTransform.anchoredPosition = cell != null ? Vector2.zero : position;
                rectTransform.sizeDelta = cell != null ? cell.rect.size : fallbackSize;
                if (cell != null) transform.SetAsFirstSibling();
                else transform.SetAsLastSibling();
            }
            color = Color.white;
            outline.color = EdgeColor;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (outline != null) outline.enabled = true;
        }
        protected override void OnDisable()
        {
            if (outline != null) outline.enabled = false;
            base.OnDisable();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vh)
        {
            vh.Clear();
            if (sprite == null) return;
            var rect = rectTransform.rect;
            var uv = DataUtility.GetOuterUV(sprite);
            // Center-crop rather than stretching the non-square source into the board cell.
            float sourceAspect = sprite.rect.width / sprite.rect.height;
            float targetAspect = rect.width / rect.height;
            var extent = new Vector2(.5f, .5f);
            if (sourceAspect > targetAspect) extent.x *= targetAspect / sourceAspect;
            else extent.y *= sourceAspect / targetAspect;
            var points = new[] { Vector2.zero, new Vector2(0,.5f), new Vector2(.5f,.25f),
                new Vector2(.5f,-.25f), new Vector2(0,-.5f), new Vector2(-.5f,-.25f), new Vector2(-.5f,.25f) };
            foreach (var point in points)
            {
                var sample = new Vector2(.5f + point.x * extent.x * 2, .5f + point.y * extent.y * 2);
                var texcoord = new Vector2(Mathf.Lerp(uv.x, uv.z, sample.x), Mathf.Lerp(uv.y, uv.w, sample.y));
                vh.AddVert(rect.center + Vector2.Scale(point, rect.size), color, texcoord);
            }
            for (int i = 0; i < 6; i++) vh.AddTriangle(0, i + 1, (i + 1) % 6 + 1);
        }
    }
}
