using System.Collections.Generic;
using PokeChess.Core.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TacticalPerkCombatGraphic : MaskableGraphic
    {
        private string kind;
        private Vector2 offset;
        private float progress;

        internal void Draw(string effect, Vector2 fromTarget, float age)
        {
            kind = effect;
            offset = fromTarget;
            progress = age;
            SetVerticesDirty();
        }

        internal static bool IsManaMeterEffect(string effect)
            => effect == TacticalPerkBattle.QuickPrepVisual || effect == TacticalPerkBattle.InvokerBreathVisual;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (kind == null) return;
            float fade = 1 - progress;
            if (kind == TacticalPerkBattle.EvolutionVisual || kind == TacticalPerkBattle.ComebackVisual)
            {
                var glow = kind == TacticalPerkBattle.EvolutionVisual
                    ? new Color(.63f, .83f, 1, fade) : new Color(1, .65f, .37f, fade);
                Ring(mesh, 15 + 15 * progress, .58f, glow);
                for (int side = -1; side <= 1; side += 2)
                {
                    var p = new Vector2(side * (13 + 5 * progress), 20 + 22 * progress);
                    Box(mesh, p, new Vector2(4, 12), glow);
                    Box(mesh, p, new Vector2(9, 3), glow);
                }
                return;
            }
            if (kind == TacticalPerkBattle.CommanderMarkVisual)
            {
                var mark = new Color(1, .81f, .38f, fade);
                var apex = new Vector2(10, 37);
                Line(mesh, apex + new Vector2(-7, -5), apex, 3, mark);
                Line(mesh, apex, apex + new Vector2(7, -5), 3, mark);
                Line(mesh, apex + new Vector2(-5, -9), apex + new Vector2(5, -9), 2, mark);
                return;
            }
            if (kind == TacticalPerkBattle.CommanderPulseVisual)
            {
                var gold = new Color(1, .78f, .32f, fade);
                if (offset == Vector2.zero)
                    Ring(mesh, 12 + 46 * progress, .57f, gold);
                else
                {
                    Vector2 end = Vector2.up * 18;
                    Vector2 start = end + offset;
                    float travel = Mathf.Clamp01(progress * 2);
                    Vector2 head = Vector2.Lerp(start, end, travel);
                    Line(mesh, Vector2.Lerp(start, end, Mathf.Max(0, travel - .35f)), head, 3, gold);
                    Box(mesh, head, new Vector2(7, 7), gold);
                    if (travel == 1) Ring(mesh, 14 + 8 * progress, .55f, gold);
                }
                return;
            }
            if (kind == TacticalPerkBattle.ShelterVisual)
            {
                var sand = new Color(.89f, .67f, .4f, fade);
                Ring(mesh, 14 + 14 * progress, .50f, sand);
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * .4f;
                    var center = new Vector2(Mathf.Cos(angle) * (15 + 18 * progress),
                        12 + Mathf.Sin(angle) * 9 + 18 * progress);
                    HexShard(mesh, center, i % 2 == 0 ? 5 : 3, sand);
                }
                return;
            }
            if (kind == TacticalPerkBattle.ForestVisual)
            {
                var leaf = new Color(.50f, 1, .48f, fade);
                float travel = Mathf.Clamp01(progress * 1.8f);
                Vector2 end = Vector2.up * 25;
                for (int i = 0; i < 3; i++)
                {
                    float t = Mathf.Clamp01(travel - i * .12f);
                    Vector2 point = end + offset * (1 - t) + Vector2.up * (16 * Mathf.Sin(t * Mathf.PI));
                    point += new Vector2((i - 1) * 5, i * 5);
                    Quad(mesh, point + new Vector2(-6, -4), point + new Vector2(-2, 4),
                        point + new Vector2(6, 6), point + new Vector2(2, -2), leaf);
                }
                Ring(mesh, 13 + progress * 15, .58f, leaf);
                return;
            }
            if (kind == TacticalPerkBattle.StormWakeVisual)
            {
                var glow = new Color(.66f, .83f, 1, fade * .85f);
                Ring(mesh, 17 + 14 * progress, .55f, glow);
                if (offset == Vector2.zero) Ring(mesh, 18 + 90 * progress, .50f, glow);
                for (int i = -1; i <= 1; i++)
                {
                    var p = new Vector2(i * 11, 13 + 24 * progress + 4 * Mathf.Abs(i));
                    Box(mesh, p, new Vector2(10, 2), glow);
                    Box(mesh, p, new Vector2(2, 6), glow);
                }
                return;
            }
            if (IsManaMeterEffect(kind))
            {
                var mana = new Color(.3f, .79f, 1, fade);
                Box(mesh, Vector2.zero, new Vector2(49, 4), mana);
                Box(mesh, new Vector2(Mathf.Lerp(-22, 22, progress), 0), new Vector2(9, 6),
                    new Color(.75f, .96f, 1, fade));
                return;
            }
            if (kind == TacticalPerkBattle.PartnersVisual)
            {
                var link = new Color(1, .71f, .35f, fade);
                var start = offset + Vector2.up * 14;
                var end = Vector2.up * 14;
                Line(mesh, start, end, 3, link);
                Box(mesh, start, new Vector2(7, 7), link);
                Box(mesh, end, new Vector2(7, 7), link);
                Box(mesh, Vector2.Lerp(start, end, progress), new Vector2(7, 7), new Color(1, .93f, .75f, fade));
                return;
            }
            if (kind == TacticalPerkBattle.FrontDrillVisual || kind == TacticalPerkBattle.BackupVisual)
            {
                RowPulse(mesh, fade);
                return;
            }
            if (kind == TacticalPerkBattle.BandageVisual)
            {
                var center = Vector2.up * (38 + 24 * progress);
                var lime = new Color(.37f, 1, .58f, fade);
                Box(mesh, center, new Vector2(24, 8), lime);
                Box(mesh, center, new Vector2(8, 24), lime);
                Box(mesh, center, new Vector2(5, 5), new Color(.9f, 1, .9f, fade));
                return;
            }

            if (kind == TacticalPerkBattle.LastPlanVisual)
            {
                var gold = new Color(1, .73f, .24f, fade);
                if (offset == Vector2.zero) Ring(mesh, 26 + 105 * progress, .55f, gold);
                Ring(mesh, 14 + 16 * progress, .48f, gold);
                Box(mesh, new Vector2(-9, 39 + progress * 15), new Vector2(4, 11), gold);
                Box(mesh, new Vector2(9, 42 + progress * 15), new Vector2(4, 11), gold);
                return;
            }

            var blue = new Color(.36f, .83f, 1, fade);
            if (kind == TacticalPerkBattle.RelayShieldVisual)
            {
                float travel = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress * 2.4f));
                Vector2 start = offset + Vector2.up * 23;
                Vector2 end = Vector2.up * 23;
                Vector2 head = Vector2.Lerp(start, end, travel);
                Line(mesh, Vector2.Lerp(start, head, .25f), head, 2, blue);
                Box(mesh, head, new Vector2(9, 5), blue);
                if (travel < 1) return;
            }
            bool secondBeat = kind == TacticalPerkBattle.SecondBeatVisual;
            var centerShield = Vector2.up * 29 + (secondBeat ? Vector2.right * 18 : Vector2.zero);
            float size = secondBeat ? .67f : 1;
            var top = centerShield + Vector2.up * (10 * size);
            var left = centerShield + new Vector2(-10, 5) * size;
            var right = centerShield + new Vector2(10, 5) * size;
            var bottom = centerShield + Vector2.down * (13 * size);
            Line(mesh, top, left, 2, blue);
            Line(mesh, top, right, 2, blue);
            Line(mesh, left, bottom, 2, blue);
            Line(mesh, right, bottom, 2, blue);
        }

        private static void HexShard(VertexHelper mesh, Vector2 center, float size, Color color)
        {
            int first = mesh.currentVertCount;
            for (int i = 0; i < 6; i++)
            {
                float angle = Mathf.PI / 3 * i;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size, color, Vector2.zero);
            }
            for (int i = 1; i < 5; i++) mesh.AddTriangle(first, first + i, first + i + 1);
        }

        private void RowPulse(VertexHelper mesh, float fade)
        {
            var ink = kind == TacticalPerkBattle.FrontDrillVisual
                ? new Color(.42f, .92f, 1, fade * .85f)
                : new Color(.77f, .74f, 1, fade * .78f);
            Vector2[] corners = { new(0, 25), new(31, 12), new(31, -12),
                new(0, -25), new(-31, -12), new(-31, 12) };
            for (int column = 0; column < 7; column++)
            {
                var center = offset * (1 - column / 6f);
                for (int edge = 0; edge < corners.Length; edge++)
                    Line(mesh, center + corners[edge], center + corners[(edge + 1) % corners.Length], 2.5f, ink);
            }
        }

        private static void Ring(VertexHelper mesh, float radius, float flatten, Color color)
        {
            const int segments = 16;
            var previous = new Vector2(radius, 0);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * 2 * Mathf.PI / segments;
                var next = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * flatten);
                Line(mesh, previous, next, 2.5f, color);
                previous = next;
            }
        }

        private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color color)
        {
            var delta = (b - a).normalized;
            var edge = new Vector2(-delta.y, delta.x) * width * .5f;
            Quad(mesh, a - edge, a + edge, b + edge, b - edge, color);
        }

        private static void Box(VertexHelper mesh, Vector2 center, Vector2 size, Color color)
        {
            var half = size / 2;
            Quad(mesh, center - half, center + new Vector2(-half.x, half.y),
                center + half, center + new Vector2(half.x, -half.y), color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }

    internal sealed class TacticalPerkCombatEffects
    {
        private sealed class Pulse
        {
            public TacticalPerkCombatGraphic Graphic;
            public Text Number;
            public string Kind;
            public string Target;
            public Vector2 Position;
            public Vector2 Offset;
            public long Tick;
        }

        private readonly List<Pulse> pulses = new List<Pulse>();
        private readonly HashSet<(string kind, string source, string target, long tick, int row)> seen = new();

        internal void Signal(Transform root, string kind, string source, string target,
            long tick, Vector2 origin, Vector2 destination, float value, int boardRow)
        {
            int row = kind == TacticalPerkBattle.FrontDrillVisual || kind == TacticalPerkBattle.BackupVisual ? boardRow : -1;
            if (!seen.Add((kind, source, target, tick, row))) return;
            var node = new GameObject("PerkFX_" + kind, typeof(RectTransform), typeof(TacticalPerkCombatGraphic));
            var rect = (RectTransform)node.transform;
            rect.SetParent(root, false);
            rect.sizeDelta = new Vector2(480, 320);
            rect.anchoredPosition = destination;
            var graphic = node.GetComponent<TacticalPerkCombatGraphic>();
            graphic.raycastTarget = false;
            if (TacticalPerkCombatGraphic.IsManaMeterEffect(kind))
                CombatDepthAnchor.SetLayer(rect, CombatDepthLayer.Overlay);
            var pulse = new Pulse { Graphic = graphic, Kind = kind, Target = target, Position = destination,
                Offset = origin - destination, Tick = tick };
            if (value > 0 && (kind == TacticalPerkBattle.BandageVisual || kind == TacticalPerkBattle.LastPlanVisual ||
                kind == TacticalPerkBattle.QuickPrepVisual || kind == TacticalPerkBattle.EvolutionVisual ||
                kind == TacticalPerkBattle.ComebackVisual))
            {
                var text = new GameObject("Amount", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(rect, false);
                text.rectTransform.sizeDelta = new Vector2(100, 24);
                text.font = UiFont.Default;
                text.fontSize = 16;
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleCenter;
                text.raycastTarget = false;
                text.text = $"+{Mathf.Max(1, Mathf.RoundToInt(value))}";
                pulse.Number = text;
            }
            pulses.Add(pulse);
        }

        internal void Render(double tick, int rate, System.Func<string, SkillVisualUnit> findUnit)
        {
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var pulse = pulses[i];
                if (pulse.Graphic == null) { pulses.RemoveAt(i); continue; }
                float age = (float)((tick - pulse.Tick) / Mathf.Max(1, rate));
                float duration = pulse.Kind switch
                {
                    TacticalPerkBattle.LastPlanVisual => .72f,
                    TacticalPerkBattle.InvokerBreathVisual => .34f,
                    TacticalPerkBattle.CommanderMarkVisual => 1.0f,
                    _ => .58f
                };
                if (age >= duration)
                {
                    Remove(pulse);
                    pulses.RemoveAt(i);
                    continue;
                }
                pulse.Graphic.gameObject.SetActive(age >= 0);
                float progress = Mathf.Clamp01(age / duration);
                bool manaMeter = TacticalPerkCombatGraphic.IsManaMeterEffect(pulse.Kind);
                if (manaMeter)
                {
                    var rect = pulse.Graphic.rectTransform;
                    var parent = rect.parent;
                    var hud = CombatDepthAnchor.HudFor(parent.Find("Fighter_" + pulse.Target)) as RectTransform;
                    var meter = hud?.Find("HealthBar/EnergyBar") as RectTransform;
                    var target = findUnit(pulse.Target);
                    var offset = meter != null
                        ? (Vector2)hud.InverseTransformPoint(meter.TransformPoint(meter.rect.center))
                        : Vector2.up * 41;
                    rect.anchoredPosition = (target?.Position ?? pulse.Position) + offset;
                }
                pulse.Graphic.Draw(pulse.Kind, pulse.Offset, progress);
                if (pulse.Number != null)
                {
                    bool heal = pulse.Kind == TacticalPerkBattle.BandageVisual;
                    pulse.Number.color = heal ? new Color(.54f, 1, .66f, 1 - progress) : new Color(.64f, .87f, 1, 1 - progress);
                    pulse.Number.rectTransform.anchoredPosition = Vector2.up * ((manaMeter ? 15 : 62) + 24 * progress);
                }
            }
        }

        internal void Clear()
        {
            foreach (var pulse in pulses) Remove(pulse);
            pulses.Clear();
            seen.Clear();
        }

        private static void Remove(Pulse pulse)
        {
            if (pulse.Graphic == null) return;
            pulse.Graphic.gameObject.SetActive(false);
            if (Application.isPlaying) Object.Destroy(pulse.Graphic.gameObject);
            else Object.DestroyImmediate(pulse.Graphic.gameObject);
        }
    }
}
