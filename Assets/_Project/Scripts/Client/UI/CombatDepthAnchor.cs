using UnityEngine;

namespace PokeChess.Client.UI
{
    internal enum CombatDepthLayer { Tile, Ground, World, Wave, Hud, Overlay }

    internal sealed class CombatDepthAnchor : MonoBehaviour
    {
        internal CombatDepthLayer Layer { get; private set; } = CombatDepthLayer.World;
        internal float? GroundY { get; private set; }
        private RectTransform hud;

        private static CombatDepthAnchor Get(RectTransform rect) =>
            rect.GetComponent<CombatDepthAnchor>() ?? rect.gameObject.AddComponent<CombatDepthAnchor>();

        internal static void SetLayer(RectTransform rect, CombatDepthLayer layer) => Get(rect).Layer = layer;

        internal static void SetGround(RectTransform rect, Vector2 ground)
        {
            if (rect == null) return;
            var anchor = Get(rect);
            anchor.GroundY = ground.y;
        }

        internal static void Place(RectTransform rect, Vector2 position, Vector2 offset)
        {
            rect.anchoredPosition = position + offset;
            SetGround(rect, position);
        }

        internal static RectTransform BindHud(RectTransform fighter, RectTransform hudLayer)
        {
            var anchor = Get(fighter);
            if (anchor.hud == null)
            {
                anchor.hud = new GameObject(fighter.name + "_Hud", typeof(RectTransform)).GetComponent<RectTransform>();
                anchor.hud.SetParent(hudLayer, false);
                anchor.hud.sizeDelta = Vector2.zero;
            }
            return anchor.hud;
        }

        internal static Transform HudFor(Transform fighter)
        {
            if (fighter == null) return null;
            var anchor = fighter.GetComponent<CombatDepthAnchor>();
            return anchor != null && anchor.hud != null ? anchor.hud : fighter;
        }

        internal void SyncHud(RectTransform fighter, int sibling)
        {
            if (hud == null) return;
            hud.anchoredPosition = fighter.anchoredPosition;
            if (sibling >= 0 && hud.GetSiblingIndex() != sibling) hud.SetSiblingIndex(sibling);
            hud.gameObject.SetActive(fighter.gameObject.activeSelf);
        }

        private void OnDisable()
        {
            if (hud != null) hud.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (hud == null) return;
            if (Application.isPlaying) Destroy(hud.gameObject);
            else DestroyImmediate(hud.gameObject);
        }
    }
}
