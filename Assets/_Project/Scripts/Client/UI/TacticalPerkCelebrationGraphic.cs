using System.Linq;
using PokeChess.Core.Match;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TacticalPerkCelebrationGraphic : MaskableGraphic
    {
        internal const float BurstSeconds = .16f;
        internal const float ArrivalSeconds = .52f;
        internal const float Duration = .76f;

        private Vector2 from, to;
        private Color tint, burstTint;
        private float age;

        internal void Draw(Vector2 source, Vector2 destination, Color tierColor, Color sourceBurstColor, float elapsed)
        {
            from = source;
            to = destination;
            tint = tierColor;
            burstTint = sourceBurstColor;
            age = elapsed;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (age < BurstSeconds)
            {
                Burst(mesh, from, age / BurstSeconds, 30, burstTint);
                return;
            }
            if (age >= ArrivalSeconds)
            {
                Burst(mesh, to, (age - ArrivalSeconds) / (Duration - ArrivalSeconds), 33, tint);
                return;
            }

            float progress = (age - BurstSeconds) / (ArrivalSeconds - BurstSeconds);
            for (int i = 5; i >= 0; i--)
            {
                float t = Mathf.Clamp01(progress - i * .045f);
                Vector2 point = Vector2.Lerp(from, to, Mathf.SmoothStep(0, 1, t));
                point.y += 63 * Mathf.Sin(t * Mathf.PI);
                float alpha = 1 - i / 6f;
                Star(mesh, point, 12 - i, alpha, tint);
            }
        }

        private void Burst(VertexHelper mesh, Vector2 center, float progress, float radius, Color palette)
        {
            float fade = Mathf.Clamp01(1 - progress);
            Star(mesh, center, 22 * (1 - progress * .55f), fade, palette);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Star(mesh, center + direction * Mathf.Lerp(6, radius, progress), i % 2 == 0 ? 8 : 5, fade, palette);
            }
        }

        private void Star(VertexHelper mesh, Vector2 center, float size, float alpha, Color palette)
        {
            center = new Vector2(Mathf.Round(center.x), Mathf.Round(center.y));
            var edge = new Color(palette.r, palette.g, palette.b, alpha);
            var core = Color.Lerp(palette, Color.white, .78f);
            core.a = alpha;
            Quad(mesh, center, new Vector2(size, size * .28f), edge);
            Quad(mesh, center, new Vector2(size * .28f, size), edge);
            Quad(mesh, center, Vector2.one * size * .32f, core);
        }

        private static void Quad(VertexHelper mesh, Vector2 center, Vector2 size, Color color)
        {
            int start = mesh.currentVertCount;
            Vector2 half = size * .5f;
            mesh.AddVert(center - half, color, Vector2.zero);
            mesh.AddVert(center + new Vector2(-half.x, half.y), color, Vector2.zero);
            mesh.AddVert(center + half, color, Vector2.zero);
            mesh.AddVert(center + new Vector2(half.x, -half.y), color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }

    public sealed partial class PlacementSandboxView
    {
        private TacticalPerkCelebrationGraphic perkCelebration;
        private string pendingCelebrationId;
        private int pendingCelebrationRound;
        private float pendingCelebrationUntil, perkCelebrationStart;
        private bool closePanelAfterBurst;
        private Vector2 perkCelebrationSource;
        private Color perkCelebrationTint, perkCelebrationBurstTint;
        private bool PerkCelebrationPlaying => perkCelebration != null && perkCelebration.gameObject.activeSelf;
        private bool PerkCelebrationBursting => PerkCelebrationPlaying &&
            Time.unscaledTime - perkCelebrationStart < TacticalPerkCelebrationGraphic.BurstSeconds;

        private static Color PerkTierColor(TacticalPerkTier tier) => tier switch
        {
            TacticalPerkTier.Bronze => new Color32(194, 126, 83, 255),
            TacticalPerkTier.Silver => new Color32(194, 211, 229, 255),
            _ => new Color32(250, 194, 74, 255)
        };

        private void QueuePerkCelebration(string id, int index)
        {
            if (!Application.isPlaying) return;
            if (boardObjectIcons[(int)BoardObjectWindow.TacticalPerks] == null) return;
            if (perkCelebration == null)
            {
                var rect = Rect("PerkCelebration", MatchLayer(MatchUiLayer.Modal), Vector2.zero, Vector2.zero);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                perkCelebration = rect.gameObject.AddComponent<TacticalPerkCelebrationGraphic>();
                perkCelebration.raycastTarget = false;
                rect.gameObject.SetActive(false);
            }
            pendingCelebrationId = id;
            pendingCelebrationRound = displayedPerks.selectionRound;
            pendingCelebrationUntil = Time.unscaledTime + 5;
            var tier = TacticalPerks.Get(id).Tier;
            perkCelebrationTint = PerkTierColor(tier);
            perkCelebrationBurstTint = tier == TacticalPerkTier.Silver
                ? new Color32(38, 116, 222, 255)
                : perkCelebrationTint;
            perkCelebrationSource = CelebrationPoint(perkCardBadges[index].rectTransform);
        }

        private Vector2 CelebrationPoint(RectTransform rect)
            => perkCelebration.rectTransform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));

        private void UpdatePerkCelebration(TacticalPerkView state)
        {
            if (pendingCelebrationId != null)
            {
                if (state == null || state.selectionRound != pendingCelebrationRound ||
                    Time.unscaledTime > pendingCelebrationUntil)
                    pendingCelebrationId = null;
                else if (state.selected?.Contains(pendingCelebrationId) == true)
                {
                    pendingCelebrationId = null;
                    perkCelebrationStart = Time.unscaledTime;
                    closePanelAfterBurst = state.componentChoices == 0;
                    perkCelebration.gameObject.SetActive(true);
                }
                else if (state.offers?.Contains(pendingCelebrationId) != true)
                    pendingCelebrationId = null;
            }
            if (!PerkCelebrationPlaying) return;
            float age = Time.unscaledTime - perkCelebrationStart;
            if (closePanelAfterBurst && !PerkCelebrationBursting)
            {
                closePanelAfterBurst = false;
                perksExpanded = false;
            }
            if (age >= TacticalPerkCelebrationGraphic.Duration)
            {
                perkCelebration.gameObject.SetActive(false);
                return;
            }
            perkCelebration.rectTransform.SetAsLastSibling();
            perkCelebration.Draw(perkCelebrationSource,
                CelebrationPoint(boardObjectIcons[(int)BoardObjectWindow.TacticalPerks]),
                perkCelebrationTint, perkCelebrationBurstTint, age);
        }

        private void ResetPerkCelebration()
        {
            pendingCelebrationId = null;
            closePanelAfterBurst = false;
            if (PerkCelebrationPlaying) perkCelebration.gameObject.SetActive(false);
        }
    }
}
