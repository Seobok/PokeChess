using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Board;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using UnityEngine;

namespace PokeChess.Client.UI
{
    public sealed class NatureVisuals : ScriptableObject
    {
        public Sprite[] summon, worldtreeSummon;
        public Sprite[] rootEnter, rootLoop;
        public Sprite[] shieldEnter, shieldLoop;
        public Sprite[] pulse, pulseTile, pulseHit, judgmentHit;
    }

    internal sealed class NatureTauntOutline : UnityEngine.UI.MaskableGraphic
    {
        private static readonly Vector2[] Corners =
        {
            new Vector2(0, .5f), new Vector2(.5f, .25f), new Vector2(.5f, -.25f),
            new Vector2(0, -.5f), new Vector2(-.5f, -.25f), new Vector2(-.5f, .25f)
        };

        private readonly List<(Vector2 from, Vector2 to)> edges = new();
        private float opacity;

        public void Draw(BoardPosition origin, int radius, Func<int, int, Vector2> point, float progress)
        {
            edges.Clear();
            var center = point(origin.Column, origin.Row);
            var cellSize = new Vector2(Vector2.Distance(point(0, 0), point(1, 0)),
                Mathf.Abs(point(0, 1).y - point(0, 0).y) * 4f / 3f);
            var cells = HexBoardBounds.Combat.Cells().Where(cell => HexCoordinates.Distance(origin, cell) <= radius).ToArray();
            float expansion = Mathf.Lerp(.2f, 1f, Mathf.Clamp01(progress / .62f));
            opacity = 1f - Mathf.InverseLerp(.62f, 1f, progress);
            foreach (var cell in cells)
            {
                var at = point(cell.Column, cell.Row);
                int internalEdges = 0;
                foreach (var neighbor in cells)
                {
                    if (HexCoordinates.Distance(cell, neighbor) != 1) continue;
                    var direction = (point(neighbor.Column, neighbor.Row) - at).normalized;
                    int closest = 0;
                    float best = float.NegativeInfinity;
                    for (int i = 0; i < Corners.Length; i++)
                    {
                        var edgeDirection = (Corners[i] + Corners[(i + 1) % Corners.Length]).normalized;
                        float score = Vector2.Dot(edgeDirection, direction);
                        if (score > best) { best = score; closest = i; }
                    }
                    internalEdges |= 1 << closest;
                }
                for (int i = 0; i < Corners.Length; i++)
                {
                    if ((internalEdges & (1 << i)) != 0) continue;
                    var from = at + Vector2.Scale(Corners[i], cellSize);
                    var to = at + Vector2.Scale(Corners[(i + 1) % Corners.Length], cellSize);
                    edges.Add((Vector2.Lerp(center, from, expansion), Vector2.Lerp(center, to, expansion)));
                }
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            foreach (var edge in edges) Stroke(mesh, edge.from, edge.to, 5f, new Color(.10f, .25f, .06f, opacity));
            foreach (var edge in edges) Stroke(mesh, edge.from, edge.to, 2.5f, new Color(.88f, 1f, .30f, opacity));
        }

        private static void Stroke(UnityEngine.UI.VertexHelper mesh, Vector2 from, Vector2 to, float width, Color32 color)
        {
            var direction = (to - from).normalized;
            var outset = Vector2.Perpendicular(direction) * (width * .5f);
            var cap = direction * (width * .5f);
            int index = mesh.currentVertCount;
            mesh.AddVert(from - cap - outset, color, Vector2.zero);
            mesh.AddVert(from - cap + outset, color, Vector2.zero);
            mesh.AddVert(to + cap + outset, color, Vector2.zero);
            mesh.AddVert(to + cap - outset, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }

    internal sealed class WorldtreePulseWave : UnityEngine.UI.MaskableGraphic
    {
        private Vector2 center;
        private float radius, width, dim, glow;

        public void Draw(Vector2 localCenter, float waveRadius, float waveWidth, float darkness, float brightness)
        {
            center = localCenter;
            radius = waveRadius;
            width = waveWidth;
            dim = darkness;
            glow = brightness;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (dim > 0)
                Quad(mesh, rect.min, new Vector2(rect.xMin, rect.yMax), rect.max,
                    new Vector2(rect.xMax, rect.yMin), new Color(.035f, .08f, .035f, dim));
            if (glow <= 0) return;

            Ring(mesh, width * 1.65f, new Color(1f, .53f, .08f, glow * .26f));
            Ring(mesh, width, new Color(1f, .78f, .20f, glow * .76f));
            Ring(mesh, width * .36f, new Color(1f, .97f, .70f, glow));
        }

        private void Ring(UnityEngine.UI.VertexHelper mesh, float thickness, Color32 tint)
        {
            const int segments = 48;
            float inner = Mathf.Max(0, radius - thickness);
            for (int i = 0; i < segments; i++)
            {
                float a = i * 2 * Mathf.PI / segments;
                float b = (i + 1) * 2 * Mathf.PI / segments;
                var from = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .72f);
                var to = new Vector2(Mathf.Cos(b), Mathf.Sin(b) * .72f);
                Quad(mesh, center + from * inner, center + from * radius,
                    center + to * radius, center + to * inner, tint);
            }
        }

        private static void Quad(UnityEngine.UI.VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }

    internal sealed class WorldtreeJudgmentBeam : UnityEngine.UI.MaskableGraphic
    {
        private float age, tileWidth;

        public void Draw(Vector2 target, float width, float seconds)
        {
            rectTransform.anchoredPosition = target;
            tileWidth = width;
            age = seconds;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            if (age < 0)
            {
                float charge = Mathf.Clamp01(1 + age / .2f);
                Diamond(mesh, tileWidth * Mathf.Lerp(.10f, .23f, charge), new Color(1f, .73f, .15f, charge));
                return;
            }

            float fade = 1 - Mathf.Clamp01(age / .15f);
            float width = tileWidth * Mathf.Lerp(.25f, .88f, fade);
            float length = tileWidth * Mathf.Lerp(1.5f, 4.2f, fade);
            Column(mesh, width, length, new Color(1f, .64f, .1f, fade * .68f));
            Column(mesh, width * .55f, length, new Color(1f, .96f, .65f, fade));
            Diamond(mesh, tileWidth * (.28f + age * 2f), new Color(1f, .82f, .24f, fade));
        }

        private static void Column(UnityEngine.UI.VertexHelper mesh, float width, float height, Color32 tint)
        {
            Quad(mesh, new Vector2(-width * .5f, 0), new Vector2(-width * .32f, height),
                new Vector2(width * .32f, height), new Vector2(width * .5f, 0), tint);
        }

        private static void Diamond(UnityEngine.UI.VertexHelper mesh, float radius, Color32 tint)
        {
            Quad(mesh, Vector2.left * radius, Vector2.up * radius * .45f,
                Vector2.right * radius, Vector2.down * radius * .45f, tint);
        }

        private static void Quad(UnityEngine.UI.VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }

    internal sealed class NatureBattleVisuals
    {
        private const double Fps = 12;
        private const double JudgmentWindup = SynergyOriginTuning.JudgmentDelay;
        private const double JudgmentBeamDuration = .15;
        private const double PulseImpactDelay = SynergyOriginTuning.PulseDelay;
        private const string RootStatus = "synergy-control-Root";

        private enum ShieldPhase { None, Enter, Hold, Break, Expire }

        private sealed class Burst
        {
            public UnityEngine.UI.Image Image;
            public NatureTauntOutline Outline;
            public WorldtreePulseWave Wave;
            public WorldtreeJudgmentBeam JudgmentBeam;
            public UnityEngine.UI.Image JudgmentDim;
            public string Source;
            public Dictionary<BoardPosition, UnityEngine.UI.Image> PulseTiles;
            public BoardPosition Cell;
            public long Tick;
            public int Tier;
        }

        private sealed class UnitLayers
        {
            public UnityEngine.UI.Image Root, Shield;
            public long RootEnd = -1, ShieldEnd;
            public long ShieldTick = -1;
            public ShieldPhase ShieldPhase;
            public bool HadShield;
        }

        private readonly Dictionary<(string Clip, string Unit), Burst> bursts = new();
        private readonly Dictionary<string, UnitLayers> layers = new(StringComparer.Ordinal);
        private NatureVisuals art;
        private readonly Dictionary<string, (long tick, float amount)> heals = new(StringComparer.Ordinal);

        public void Signal(Transform root, string detail, string unit, BoardPosition cell, long tick, int tier, string source = null, float amount = 0)
        {
            switch (detail)
            {
                case "SUMMON":
                    // Summon effects belong to preparation roster changes.
                    break;
                case "GUARDIAN_CAST":
                    BurstAt(root, "TauntWave", unit, cell, tick, tier);
                    if (tier >= 10) BurstAt(root, "Judgment", unit, cell, tick, tier);
                    break;
                case "PULSE": BurstAt(root, "Pulse", unit, cell, tick, tier); break;
                case "PULSE_HIT": BurstAt(root, "PulseHit", unit, cell, tick, tier, source); break;
                case "JUDGMENT_CHARGE": BurstAt(root, "JudgmentCharge", unit, cell, tick, tier); break;
                case "JUDGMENT_HIT": BurstAt(root, "JudgmentHit", unit, cell, tick, tier); break;
                case "HEAL":
                    if (unit != null && amount > 0 && (!heals.TryGetValue(unit, out var previous) || tick > previous.tick))
                        heals[unit] = (tick, amount);
                    break;
            }
        }

        public (float amount, float alpha) HealHighlight(string unit, double tick, int rate)
        {
            if (!heals.TryGetValue(unit, out var heal)) return default;
            double age = (tick - heal.tick) / Math.Max(1, rate) - JudgmentBeamDuration;
            return age >= 0 && age < .2 ? (heal.amount, 1f - (float)(age / .2)) : default;
        }

        private void BurstAt(Transform root, string clip, string unit, BoardPosition cell, long tick, int tier, string source = null)
        {
            if (string.IsNullOrEmpty(unit)) return;
            var key = (clip, unit);
            if (!bursts.TryGetValue(key, out var burst))
            {
                burst = new Burst { Tick = -1 };
                if (clip == "TauntWave")
                {
                    burst.Outline = new GameObject("Nature_TauntOutline", typeof(RectTransform), typeof(CanvasRenderer))
                        .AddComponent<NatureTauntOutline>();
                    burst.Outline.transform.SetParent(root, false);
                    burst.Outline.rectTransform.anchoredPosition = Vector2.zero;
                    CombatDepthAnchor.SetLayer(burst.Outline.rectTransform, CombatDepthLayer.Ground);
                    burst.Outline.raycastTarget = false;
                    burst.Outline.enabled = false;
                    int groundIndex = 0;
                    for (int i = 0; i < root.childCount; i++)
                        if (root.GetChild(i).name.StartsWith("CombatCell_", StringComparison.Ordinal)) groundIndex = i + 1;
                    burst.Outline.transform.SetSiblingIndex(groundIndex);
                }
                else if (clip == "Judgment") burst.JudgmentDim = Image(root, "JudgmentDim");
                else burst.Image = Image(root, clip);
                bursts.Add(key, burst);
            }
            if (tick <= burst.Tick) return;
            burst.Tick = tick;
            burst.Cell = cell;
            burst.Tier = tier;
            burst.Source = source;
        }

        public void ShieldSignal(Transform root, string unit, string kind, float remaining, long tick)
        {
            if (string.IsNullOrEmpty(unit)) return;
            var phase = kind switch
            {
                "Applied" or "Replaced" => ShieldPhase.Enter,
                "Absorbed" when remaining <= 0 => ShieldPhase.Break,
                "Expired" or "Removed" => ShieldPhase.Expire,
                _ => ShieldPhase.None
            };
            if (phase == ShieldPhase.None) return;
            var state = Layers(unit);
            if (tick < state.ShieldTick) return;
            state.Shield ??= Image(root, "Shield");
            state.ShieldTick = tick;
            state.ShieldPhase = phase;
        }

        public void Render(Transform root, SkillVisualUnit[] units, Func<int, int, Vector2> point, double tick, int rate, bool complete, double impactTick)
        {
            if (complete && !bursts.Any(b => (b.Key.Clip == "Pulse" || b.Key.Clip == "Judgment" || b.Key.Clip == "JudgmentHit" || b.Key.Clip == "PulseHit") && tick - b.Value.Tick < rate * 1.45)) { Clear(); return; }
            if (point == null || bursts.Count == 0 && layers.Count == 0 && !units.Any(unit => unit.NatureTier > 0)) return;
            art ??= Resources.Load<NatureVisuals>("NatureVisuals");
            if (art == null) return;

            float width = Vector2.Distance(point(0, 0), point(1, 0));
            rate = Math.Max(1, rate);
            var roster = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
            foreach (var entry in bursts.OrderBy(entry => entry.Key.Clip == "Judgment" ? 0 : 1))
            {
                bool timed = entry.Key.Clip is "Pulse" or "PulseHit" or "Judgment" or "JudgmentCharge" or "JudgmentHit";
                RenderBurst(entry.Key.Clip, entry.Value, point, timed ? impactTick : tick, rate, width);
            }

            foreach (var entry in layers)
            {
                Hide(entry.Value.Root);
                Hide(entry.Value.Shield);
            }
            foreach (var unit in units)
            {
                if (!unit.Alive) continue;
                var statuses = unit.Statuses ?? Array.Empty<CombatStatusView>();
                var rootStatus = statuses.Where(s => s.definition == RootStatus && s.startTick <= tick && s.endTick > tick)
                    .Where(s => s.source != null && roster.TryGetValue(s.source, out var source) && source.NatureTier > 0)
                    .OrderByDescending(s => s.endTick).FirstOrDefault();
                var shield = (unit.Shields ?? Array.Empty<CombatShieldView>())
                    .FirstOrDefault(s => s.group == SynergyTraits.Nature && s.remaining > 0 && s.endTick > tick);

                if (!layers.TryGetValue(unit.Id, out var state))
                {
                    if (rootStatus == null && shield == null) continue;
                    state = Layers(unit.Id);
                }
                RenderRoot(root, state, unit.Position, rootStatus, tick, rate, width);
                RenderShield(root, state, unit, shield, tick, rate, width);
            }
        }

        private void RenderBurst(string clip, Burst burst,
            Func<int, int, Vector2> point, double tick, int rate, float width)
        {
            if (burst.Outline != null)
            {
                double age = (tick - burst.Tick) / rate;
                const double duration = .25;
                burst.Outline.enabled = age >= 0 && age < duration;
                if (burst.Outline.enabled)
                    burst.Outline.Draw(burst.Cell, burst.Tier >= 10 ? 2 : 1, point, (float)(age / duration));
                return;
            }

            if (clip == "Pulse")
            {
                RenderPulse(burst, point, (tick - burst.Tick) / rate, width);
                return;
            }

            var frames = clip switch
            {
                "Summon" => art.summon,
                "WorldtreeSummon" => art.worldtreeSummon,
                "PulseHit" => art.pulseHit,
                "JudgmentHit" => art.judgmentHit,
                _ => null
            };
            var image = burst.Image;
            double spriteAge = (tick - burst.Tick) / rate;
            if (clip == "Judgment")
            {
                RenderJudgmentDim(burst, point, spriteAge, width);
                return;
            }
            if (clip == "JudgmentCharge")
            {
                if (spriteAge < JudgmentWindup)
                    RenderJudgmentBeam(burst, point(burst.Cell.Column, burst.Cell.Row), spriteAge - JudgmentWindup, width);
                else Hide(burst.JudgmentBeam);
                return;
            }
            if (clip == "JudgmentHit")
                RenderJudgmentBeam(burst, point(burst.Cell.Column, burst.Cell.Row), spriteAge, width);
            if (!Draw(image, frames, spriteAge)) return;
            var position = point(burst.Cell.Column, burst.Cell.Row);
            float scale = clip switch
            {
                "Summon" => 1.85f,
                "WorldtreeSummon" => 3f,
                "JudgmentHit" => 1.45f,
                _ => 1f
            };
            var groundPosition = position;
            if (clip == "JudgmentHit") position += Vector2.up * width * .28f;
            Place(image, position, width * scale);
            CombatDepthAnchor.SetGround(image.rectTransform, groundPosition);
        }

        private static void RenderJudgmentDim(Burst burst, Func<int, int, Vector2> point, double age, float width)
        {
            if (age < 0 || age >= JudgmentWindup + JudgmentBeamDuration)
            {
                Hide(burst.JudgmentDim);
                return;
            }

            Vector2 min = point(0, 0), max = min;
            foreach (var cell in HexBoardBounds.Combat.Cells())
            {
                var position = point(cell.Column, cell.Row);
                min = Vector2.Min(min, position);
                max = Vector2.Max(max, position);
            }
            var dim = burst.JudgmentDim;
            dim.rectTransform.anchoredPosition = (min + max) * .5f;
            dim.rectTransform.sizeDelta = max - min + new Vector2(width, width * .86f);
            dim.color = new Color(.06f, .09f, .035f, .36f * (age < JudgmentWindup
                ? Mathf.Clamp01((float)(age / JudgmentWindup))
                : 1f - Mathf.Clamp01((float)((age - JudgmentWindup) / JudgmentBeamDuration))));
            dim.enabled = true;
            CombatDepthAnchor.SetLayer(dim.rectTransform, CombatDepthLayer.Ground);
        }

        private static void RenderJudgmentBeam(Burst burst, Vector2 position, double age, float width)
        {
            if (age < -JudgmentWindup || age >= JudgmentBeamDuration)
            {
                Hide(burst.JudgmentBeam);
                return;
            }

            if (burst.JudgmentBeam == null)
            {
                var node = new GameObject("Nature_JudgmentBeam", typeof(RectTransform), typeof(CanvasRenderer));
                node.transform.SetParent(burst.Image.transform.parent, false);
                burst.JudgmentBeam = node.AddComponent<WorldtreeJudgmentBeam>();
                burst.JudgmentBeam.raycastTarget = false;
            }
            burst.JudgmentBeam.enabled = true;
            burst.JudgmentBeam.Draw(position, width, (float)age);
            CombatDepthAnchor.SetGround(burst.JudgmentBeam.rectTransform, position);
        }

        private const double PulseTileStep = SynergyOriginTuning.PulseStep;
        private const double PulseTileDuration = .32;

        private void RenderPulse(Burst burst, Func<int, int, Vector2> point, double age, float width)
        {
            var origin = point(burst.Cell.Column, burst.Cell.Row);
            RenderPulseWave(burst, point, origin, age, width);
            if (Draw(burst.Image, art.pulse, age))
            {
                Place(burst.Image, origin + Vector2.up * width * .35f, width * 4.4f);
                CombatDepthAnchor.SetGround(burst.Image.rectTransform, origin);
            }

            var frames = art.pulseTile;
            if (age < PulseImpactDelay || frames == null || frames.Length == 0)
            {
                if (burst.PulseTiles != null)
                    foreach (var tile in burst.PulseTiles.Values) Hide(tile);
                return;
            }

            if (burst.PulseTiles == null)
            {
                var parent = burst.Image.transform.parent;
                burst.PulseTiles = new Dictionary<BoardPosition, UnityEngine.UI.Image>();
                foreach (var cell in HexBoardBounds.Combat.Cells())
                {
                    var tile = Image(parent, "PulseTile");
                    CombatDepthAnchor.SetLayer(tile.rectTransform, CombatDepthLayer.Ground);
                    burst.PulseTiles.Add(cell, tile);
                }
            }

            foreach (var entry in burst.PulseTiles)
            {
                double tileAge = age - (PulseImpactDelay + HexCoordinates.Distance(burst.Cell, entry.Key) * PulseTileStep);
                if (tileAge < 0 || tileAge >= PulseTileDuration)
                {
                    Hide(entry.Value);
                    continue;
                }

                Draw(entry.Value, frames, tileAge * frames.Length / (Fps * PulseTileDuration));
                if (entry.Value.enabled)
                    Place(entry.Value, point(entry.Key.Column, entry.Key.Row), width * 1.5f);
            }
        }

        private static void RenderPulseWave(Burst burst, Func<int, int, Vector2> point, Vector2 origin, double age, float width)
        {
            const float travelSeconds = .42f;
            if (age < 0 || age >= PulseImpactDelay + travelSeconds)
            {
                if (burst.Wave != null) burst.Wave.gameObject.SetActive(false);
                return;
            }

            if (burst.Wave == null)
            {
                var node = new GameObject("Nature_WorldtreeWave", typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(UnityEngine.UI.RectMask2D));
                node.transform.SetParent(burst.Image.transform.parent, false);
                burst.Wave = node.AddComponent<WorldtreePulseWave>();
                burst.Wave.raycastTarget = false;
                CombatDepthAnchor.SetLayer(burst.Wave.rectTransform, CombatDepthLayer.Ground);
            }

            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            float reach = width;
            foreach (var cell in HexBoardBounds.Combat.Cells())
            {
                var at = point(cell.Column, cell.Row);
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
                var delta = at - origin;
                reach = Mathf.Max(reach, new Vector2(delta.x, delta.y / .72f).magnitude + width);
            }

            burst.Wave.gameObject.SetActive(true);
            var rect = burst.Wave.rectTransform;
            rect.anchoredPosition = (min + max) * .5f;
            rect.sizeDelta = max - min + new Vector2(width, width * .86f);
            rect.SetAsLastSibling();
            float elapsed = (float)(age - PulseImpactDelay);
            float progress = Mathf.Clamp01(elapsed / travelSeconds);
            float dim = elapsed < 0
                ? Mathf.InverseLerp(.05f, (float)PulseImpactDelay, (float)age) * .42f
                : (1f - Mathf.Clamp01(elapsed / .18f)) * .42f;
            float glow = elapsed < 0 ? 0 : 1f - Mathf.InverseLerp(.24f, travelSeconds, elapsed);
            burst.Wave.Draw(origin - rect.anchoredPosition, Mathf.Lerp(width * .6f, reach, progress),
                width * .52f, dim, glow);
        }

        private void RenderRoot(Transform root, UnitLayers state, Vector2 position, CombatStatusView status,
            double tick, int rate, float width)
        {
            const double enterDuration = .15;
            const double exitDuration = .15;
            float sink = 0;
            if (status != null)
            {
                state.Root ??= Image(root, "Root");
                double age = (tick - status.startTick) / rate;
                if (age < enterDuration && art.rootEnter?.Length > 0)
                    Draw(state.Root, art.rootEnter, age * art.rootEnter.Length / (Fps * enterDuration));
                else Draw(state.Root, art.rootLoop, 0);
                state.RootEnd = status.endTick;
                state.Root.color = Color.white;
            }
            else
            {
                if (state.Root == null || state.RootEnd < 0) return;
                if (tick < state.RootEnd) state.RootEnd = (long)tick;
                sink = Mathf.Clamp01((float)((tick - state.RootEnd) / rate / exitDuration));
                if (sink >= 1f) return;
                Draw(state.Root, art.rootLoop, 0);
                state.Root.color = new Color(1, 1, 1, 1f - sink);
            }
            Place(state.Root, position + Vector2.down * width * (.16f + .22f * sink), width);
            state.Root.transform.SetAsLastSibling();
        }

        private void RenderShield(Transform root, UnitLayers state, SkillVisualUnit unit, CombatShieldView shield,
            double tick, int rate, float width)
        {
            if (shield != null)
            {
                state.Shield ??= Image(root, "Shield");
                if (state.ShieldPhase is ShieldPhase.None or ShieldPhase.Break or ShieldPhase.Expire)
                {
                    state.ShieldPhase = tick <= 1 ? ShieldPhase.Enter : ShieldPhase.Hold;
                    state.ShieldTick = (long)tick;
                }
                state.ShieldEnd = shield.endTick;
            }
            else if (state.HadShield && state.ShieldPhase is ShieldPhase.Enter or ShieldPhase.Hold)
            {
                state.ShieldPhase = tick >= state.ShieldEnd ? ShieldPhase.Expire : ShieldPhase.Break;
                state.ShieldTick = (long)tick;
            }
            state.HadShield = shield != null;
            if (state.Shield == null) return;

            double age = (tick - state.ShieldTick) / rate;
            const double enterDuration = .2;
            const double exitDuration = .16;
            float scale = unit.NatureTier >= 10 ? 1.9f : unit.NatureTier >= 6 ? 1.55f : 1.4f;
            var position = unit.Position + Vector2.up * width * .33f;
            float alpha = 1f;
            float spread = 1f;
            if (shield != null)
            {
                bool entering = state.ShieldPhase == ShieldPhase.Enter && age < enterDuration
                    && art.shieldEnter?.Length > 0;
                if (entering)
                    Draw(state.Shield, art.shieldEnter, age * art.shieldEnter.Length / (Fps * enterDuration));
                else Draw(state.Shield, art.shieldLoop, 0);
            }
            else if (state.ShieldPhase is ShieldPhase.Break or ShieldPhase.Expire && age >= 0 && age < exitDuration)
            {
                float progress = (float)(age / exitDuration);
                Draw(state.Shield, art.shieldLoop, 0);
                alpha = 1f - progress;
                if (state.ShieldPhase == ShieldPhase.Break)
                    spread = Mathf.Lerp(1f, 1.4f, progress);
                else
                    position += Vector2.down * width * .22f * progress;
            }
            else return;

            state.Shield.color = new Color(1, 1, 1, alpha);
            Place(state.Shield, position, width * scale);
            state.Shield.rectTransform.sizeDelta = new Vector2(width * scale * spread, width * scale);
            CombatDepthAnchor.SetGround(state.Shield.rectTransform, unit.GroundPosition);
        }

        private UnitLayers Layers(string id)
        {
            if (!layers.TryGetValue(id, out var state)) layers.Add(id, state = new UnitLayers());
            return state;
        }

        private static UnityEngine.UI.Image Image(Transform root, string name)
        {
            var image = new GameObject("Nature_" + name, typeof(RectTransform), typeof(UnityEngine.UI.Image))
                .GetComponent<UnityEngine.UI.Image>();
            image.transform.SetParent(root, false);
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private static void Place(UnityEngine.UI.Image image, Vector2 position, float width)
        {
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = Vector2.one * width;
        }

        private static bool Draw(UnityEngine.UI.Image image, Sprite[] frames, double age, bool loop = false)
        {
            int frame = (int)Math.Floor(age * Fps);
            image.enabled = frames != null && frames.Length > 0 && frame >= 0 && (loop || frame < frames.Length);
            if (image.enabled) image.sprite = frames[frame % frames.Length];
            return image.enabled;
        }

        private static void Hide(UnityEngine.UI.Graphic image)
        {
            if (image != null) image.enabled = false;
        }

        private static void Release(UnityEngine.UI.Graphic image)
        {
            if (image == null) return;
            Hide(image);
            if (Application.isPlaying) UnityEngine.Object.Destroy(image.gameObject);
            else UnityEngine.Object.DestroyImmediate(image.gameObject);
        }

        public void Clear()
        {
            foreach (var burst in bursts.Values)
            {
                Release(burst.Image);
                Release(burst.Outline);
                Release(burst.Wave);
                Release(burst.JudgmentBeam);
                Release(burst.JudgmentDim);
                if (burst.PulseTiles != null)
                    foreach (var tile in burst.PulseTiles.Values) Release(tile);
            }
            foreach (var state in layers.Values)
            {
                Release(state.Root);
                Release(state.Shield);
            }
            heals.Clear();
            bursts.Clear();
            layers.Clear();
        }
    }
}
