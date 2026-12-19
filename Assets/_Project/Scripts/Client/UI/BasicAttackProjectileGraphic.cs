using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using PokeChess.Core.Match;

namespace PokeChess.Client.UI
{
    // One canvas mesh per battlefield. Sample the trail by distance, not frame count.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BasicAttackProjectileGraphic : MaskableGraphic
    {
        sealed class Shot
        {
            public long id;
            public double tick, finish;
            public Vector2 head;
            public readonly Vector2[] trail = new Vector2[10];
            public int count;
            public bool seen, fading, hit;
            public float age;

            public void Move(Vector2 destination, double now, long arrival)
            {
                float step = (float)((now - tick) / Math.Max(.0001, arrival - tick));
                head = Vector2.Lerp(head, destination, step);
                tick = now;
                Vector2 delta = head - trail[0];
                int samples = Mathf.FloorToInt(delta.magnitude / 4);
                if (samples == 0) return;
                Vector2 start = trail[0], stride = delta.normalized * 4;
                for (int i = Math.Max(1, samples - trail.Length + 1); i <= samples; i++)
                {
                    count = Math.Min(trail.Length, count + 1);
                    Array.Copy(trail, 0, trail, 1, count - 1);
                    trail[0] = start + stride * i;
                }
            }
        }

        readonly List<Shot> shots = new();
        readonly Stack<Shot> pool = new();
        readonly Dictionary<long, Shot> active = new();
        readonly HashSet<(string source,string target,long tick)> contacts = new();
        readonly HashSet<long> completed = new();

        internal static BasicAttackProjectileGraphic Create(Transform parent)
        {
            var go = new GameObject("BasicAttackMeteors", typeof(RectTransform), typeof(BasicAttackProjectileGraphic));
            var g = go.GetComponent<BasicAttackProjectileGraphic>();
            g.raycastTarget = false;
            g.rectTransform.SetParent(parent, false);
            g.rectTransform.sizeDelta = new Vector2(2048,2048);
            CombatDepthAnchor.SetLayer(g.rectTransform, CombatDepthLayer.Hud);
            return g;
        }

        internal void ClearShots()
        {
            foreach (var s in shots) pool.Push(s);
            shots.Clear();
            active.Clear();
            contacts.Clear();
            completed.Clear();
            SetVerticesDirty();
        }

        internal void Contact(string source, string target, long tick) => contacts.Add((source,target,tick));

        internal void Impact(long id, string source, string target, long tick, Vector2 position)
        {
            if (!contacts.Contains((source,target,tick)) || !completed.Add(id)) return;
            if (!active.TryGetValue(id, out var s)) s = Rent(id, position, tick);
            s.Move(position, tick, tick);
            s.head = position;
            s.fading = s.hit = true;
            s.finish = tick;
        }

        Shot Rent(long id, Vector2 start, long tick)
        {
            var s = pool.Count == 0 ? new Shot() : pool.Pop();
            s.id = id;
            s.head = s.trail[0] = start;
            s.tick = tick;
            s.count = 1;
            s.age = 0;
            s.fading = s.hit = false;
            shots.Add(s);
            active.Add(id,s);
            return s;
        }

        internal void Draw(CombatProjectileView[] projectiles, SkillVisualUnit[] units,
            Func<int,int,Vector2> point, double tick, int rate)
        {
            foreach (var s in shots) s.seen = false;
            foreach (var p in projectiles)
            {
                if (!string.IsNullOrEmpty(p.skillId) || tick < p.spawnTick || tick >= p.arrivalTick) continue;
                SkillVisualUnit target = null;
                foreach (var u in units) if (u.Id == p.target) { target = u; break; }
                if (target == null || !target.Alive) continue;
                if (!active.TryGetValue(p.id, out var s))
                    s = Rent(p.id, point(p.column,p.row), p.spawnTick);
                s.seen = true;
                if (!s.fading) s.Move(target.Position,tick,p.arrivalTick);
            }
            if (shots.Count == 0) return;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                if (!s.seen && !s.fading) { s.fading = true; s.finish = tick; }
                if (!s.fading) continue;
                s.age = Mathf.Clamp01((float)((tick - s.finish) / (Math.Max(1,rate) * (s.hit ? .14 : .08))));
                if (s.age < 1) continue;
                active.Remove(s.id);
                shots.RemoveAt(i);
                pool.Push(s);
            }
            SetVerticesDirty();
        }

        static readonly Color ice = new Color32(116,217,255,255);
        static readonly Color blue = new Color32(67,142,255,255);
        static readonly Color frost = new Color32(214,247,255,255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (var s in shots)
            {
                float fade = 1 - s.age;
                for (int i = s.count - 1; i >= 0; i--)
                {
                    float t = 1 - (i + 1) * .095f;
                    Vector2 pos = s.trail[i];
                    Dot(mesh,pos,1 + 4*t,Color.Lerp(blue,ice,t),t*fade*.85f,true);
                    Dot(mesh,pos,2*t,frost,t*fade*.9f,false);
                    if (i % 3 == 2)
                        Dot(mesh,pos + Vector2.up * (i % 2 == 0 ? 4 : -4),1,ice,t*fade,false);
                }
                Dot(mesh,s.head,s.hit ? 11 + 9*s.age : 9,ice,.85f*fade,true);
                Dot(mesh,s.head,4.5f*fade,ice,fade,false);
                Dot(mesh,s.head,3*fade,Color.white,fade,false);
                if (!s.hit) continue;
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3 + .35f;
                    Vector2 offset = new Vector2(Mathf.Cos(a),Mathf.Sin(a)) * (4 + 11*s.age);
                    Dot(mesh,s.head + offset,1.6f*fade,frost,fade,false);
                }
            }
        }

        static void Dot(VertexHelper mesh, Vector2 center, float radius, Color tint, float alpha, bool glow)
        {
            int first = mesh.currentVertCount;
            tint.a = alpha;
            mesh.AddVert(center,tint,Vector2.zero);
            if (glow) tint.a = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = (i + .5f) * Mathf.PI / 4;
                mesh.AddVert(center + radius * new Vector2(Mathf.Cos(a),Mathf.Sin(a)),tint,Vector2.zero);
                mesh.AddTriangle(first,first + 1 + (i+1)%8,first + 1 + i);
            }
        }
    }
}
