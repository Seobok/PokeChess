using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Board;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed class StormVisuals : ScriptableObject
    {
        public Sprite chargeEmpty, chargeFull;
        public Sprite[] current;

        internal static Image Create(Transform root,string name)
        {
            var image=new GameObject("Storm_"+name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(root,false);
            image.raycastTarget=false;
            image.enabled=false;
            return image;
        }

        internal Image[] CreateChargeSlots(Transform parent, Vector2 center)
        {
            var slots = new Image[4];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = Create(parent, "ChargeSlot" + i);
                slot.rectTransform.anchoredPosition = center + Vector2.right * ((i - 1.5f) * 26f);
                slot.rectTransform.sizeDelta = new Vector2(24, 16.5f);
                slots[i] = slot;
            }
            DrawCharge(slots, 0);
            return slots;
        }

        internal void DrawCharge(Image[] slots, int count)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].sprite = i < count ? chargeFull : chargeEmpty;
                slots[i].enabled = slots[i].sprite != null;
            }
        }

        internal static void Line(Image image,Vector2 from,Vector2 to,float height,float span)
        {
            var delta=to-from;
            var rect=image.rectTransform;
            rect.anchoredPosition=(from+to)*.5f;
            rect.sizeDelta=new Vector2(delta.magnitude*64/span,height);
            rect.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        }
    }

    internal sealed class StormDischargeLine : MaskableGraphic
    {
        private Vector2 from, to;
        private float width, opacity, impact;
        private int phase;

        public void Draw(Vector2 start, Vector2 end, float thickness, float alpha, int flicker, float impactStrength)
        {
            from = start;
            to = end;
            width = thickness;
            opacity = alpha;
            phase = flicker;
            impact = impactStrength;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var direction = to - from;
            if (direction.sqrMagnitude < .01f) return;
            var normal = Vector2.Perpendicular(direction.normalized);
            const int segments = 7;
            var points = new Vector2[segments + 1];
            points[0] = from;
            points[segments] = to;
            for (int i = 1; i < segments; i++)
            {
                float zigzag = ((i + phase) % 2 == 0 ? 1 : -1) * (.75f + .25f * Mathf.Sin(i * 2 + phase));
                points[i] = Vector2.Lerp(from, to, i / (float)segments) + normal * width * .42f * zigzag;
            }

            AddStroke(mesh, points, width * 1.7f, new Color(.12f, .31f, 1f, opacity * .22f));
            AddStroke(mesh, points, width * 1.28f, new Color(.26f, .52f, 1f, opacity * .55f));
            AddStroke(mesh, points, width, new Color(.39f, .72f, 1f, opacity));
            AddStroke(mesh, points, width * Mathf.Lerp(.48f, .63f, impact),
                Color.Lerp(new Color(.86f, .97f, 1f, opacity), new Color(1f, 1f, 1f, opacity), impact));

            if (impact <= 0) return;

            AddImpactFlash(mesh, to, width * .86f, impact * opacity);
            var forward = direction.normalized;
            for (int branch = -2; branch <= 2; branch++)
            {
                float angle = branch * 38f + (phase % 2 == 0 ? -12f : 12f);
                var ray = (Vector2)(Quaternion.Euler(0, 0, angle) * forward);
                float length = width * (branch == 0 ? .65f : .95f);
                var fork = new[]
                {
                    to,
                    to + ray * length * .5f + Vector2.Perpendicular(ray) * width * .12f,
                    to + ray * length
                };
                AddStroke(mesh, fork, width * .25f, new Color(.55f, .79f, 1f, opacity * impact));
            }
        }

        private static void AddImpactFlash(VertexHelper mesh, Vector2 center, float radius, float alpha)
        {
            const int rays = 8;
            int first = mesh.currentVertCount;
            mesh.AddVert(center, new Color(1f, 1f, 1f, alpha), Vector2.zero);
            for (int i = 0; i < rays * 2; i++)
            {
                float angle = i * Mathf.PI / rays;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float distance = radius * (i % 2 == 0 ? 1f : .32f);
                mesh.AddVert(center + direction * distance, new Color(.45f, .79f, 1f, 0f), Vector2.zero);
            }
            for (int i = 0; i < rays * 2; i++)
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % (rays * 2));
        }

        private static void AddStroke(VertexHelper mesh, Vector2[] points, float thickness, Color32 color)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var offset = Vector2.Perpendicular((points[i] - points[i - 1]).normalized) * (thickness * .5f);
                int index = mesh.currentVertCount;
                mesh.AddVert(points[i - 1] - offset, color, Vector2.zero);
                mesh.AddVert(points[i - 1] + offset, color, Vector2.zero);
                mesh.AddVert(points[i] + offset, color, Vector2.zero);
                mesh.AddVert(points[i] - offset, color, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index, index + 2, index + 3);
            }
        }
    }

    internal sealed class StormCircuitGraphic : MaskableGraphic
    {
        private Vector2 from, to;
        private bool connected, advanced;
        private float pulse;

        public static StormCircuitGraphic Create(Transform parent, string name, int sibling)
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer))
                .AddComponent<StormCircuitGraphic>();
            graphic.transform.SetParent(parent, false);
            graphic.transform.SetSiblingIndex(sibling);
            graphic.rectTransform.anchoredPosition = Vector2.zero;
            graphic.raycastTarget = false;
            graphic.enabled = false;
            return graphic;
        }

        public void Draw(Vector2 start, Vector2 end, bool isLink, bool higherTier, float pulseProgress = -1)
        {
            from = start;
            to = end;
            connected = isLink;
            advanced = higherTier;
            pulse = pulseProgress;
            enabled = true;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Color32 cyan = new Color32(92, 238, 255, 255);
            Color32 gold = new Color32(255, 221, 121, 255);
            if (!connected)
            {
                if (advanced)
                {
                    Dot(mesh, from + Vector2.left * 4, 3, gold);
                    Dot(mesh, from + Vector2.right * 4, 3, gold);
                }
                else Dot(mesh, from, 3.5f, cyan);
                return;
            }

            var normal = Vector2.Perpendicular((to - from).normalized);
            Stroke(mesh, from, to, normal * (advanced ? 4.5f : 2.5f), new Color32(12, 49, 88, 230));
            if (advanced)
            {
                Stroke(mesh, from - normal * 2.5f, to - normal * 2.5f, normal, cyan);
                Stroke(mesh, from + normal * 2.5f, to + normal * 2.5f, normal, gold);
            }
            else Stroke(mesh, from, to, normal * 1.35f, cyan);

            Dot(mesh, from, 3.5f, advanced ? gold : cyan);
            Dot(mesh, to, 3.5f, advanced ? gold : cyan);
            if (pulse >= 0 && pulse < 1)
                Dot(mesh, Vector2.Lerp(from, to, pulse), 5f, Color.white);
        }

        private static void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, Vector2 offset, Color32 color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(start - offset, color, Vector2.zero);
            mesh.AddVert(start + offset, color, Vector2.zero);
            mesh.AddVert(end + offset, color, Vector2.zero);
            mesh.AddVert(end - offset, color, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }

        private static void Dot(VertexHelper mesh, Vector2 center, float radius, Color32 color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            const int sides = 8;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }
            for (int i = 0; i < sides; i++)
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % sides);
        }
    }

    internal sealed class StormBattleVisuals
    {
        private sealed class Arc { public UnityEngine.UI.Image Image; public StormDischargeLine Line; public long Tick; public float Delay,Strength=1; }
        private sealed class TeamHud {
            public RectTransform Root; public Image[] Slots; public Image Flash;
            public UnityEngine.UI.Text Label; public long Burst=long.MinValue;
        }
        private readonly Dictionary<(string clip,string from,string to),Arc> arcs=new Dictionary<(string,string,string),Arc>();
        private readonly Dictionary<string, StormCircuitGraphic> circuitMarkers = new Dictionary<string, StormCircuitGraphic>();
        private readonly Dictionary<int,TeamHud> teams=new Dictionary<int,TeamHud>();
        private readonly Dictionary<string,long> bursts=new Dictionary<string,long>();
        private StormVisuals art;
        private RectTransform hudParent;
        private int hudTeam;
        public void SetHud(RectTransform parent, int team) { hudParent = parent; hudTeam = team; }
        public void Signal(Transform root,string clip,string from,string to,int count,long tick)
        {
            if(from==null||to==null)return;
            if(clip!="ARC"&&clip!="CHAIN"&&clip!="DISCHARGE")return;
            var key=(clip,from,to);
            if (!arcs.TryGetValue(key, out var arc))
            {
                arc = new Arc { Tick = long.MinValue };
                if (clip == "DISCHARGE")
                {
                    arc.Line = new GameObject("Storm_DischargeLine", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<StormDischargeLine>();
                    arc.Line.transform.SetParent(root, false);
                    arc.Line.rectTransform.anchoredPosition = Vector2.zero;
                    arc.Line.raycastTarget = false;
                    arc.Line.enabled = false;
                }
                else arc.Image = StormVisuals.Create(root, clip);
                arcs.Add(key, arc);
            }
            if(tick<=arc.Tick)return;
            arc.Tick=tick;arc.Delay=0;arc.Strength=1;
            if(clip=="CHAIN") {
                var parent=arcs.Where(p=>p.Key.to==from&&p.Key.clip!="DISCHARGE"&&p.Value.Tick==tick)
                    .OrderByDescending(p=>p.Value.Delay).Select(p=>p.Value).FirstOrDefault();
                arc.Delay=(parent?.Delay??0)+1f/12;arc.Strength=(parent?.Strength??1)*.7f;
            }
            if(clip=="DISCHARGE")bursts[from]=tick;
        }
        private static bool Frame(UnityEngine.UI.Image image,Sprite[] frames,int index)
        {
            image.enabled=frames!=null&&index>=0&&index<frames.Length&&frames[index]!=null;
            if(image.enabled)image.sprite=frames[index];
            return image.enabled;
        }
        private TeamHud Hud(Transform root,int team)
        {
            if(teams.TryGetValue(team,out var hud))return hud;
            var background=StormVisuals.Create(root,"Team"+team+"Hud");background.enabled=true;background.color=new Color(.035f,.08f,.13f,.9f);
            var rect=background.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.sizeDelta=new Vector2(134,58);rect.anchoredPosition=Vector2.zero;
            var label=new GameObject("Label",typeof(RectTransform),typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            label.transform.SetParent(rect,false);label.raycastTarget=false;
            label.font=hudParent.parent.GetComponentInChildren<UnityEngine.UI.Text>(true).font;label.fontSize=12;label.alignment=TextAnchor.MiddleCenter;label.color=new Color(.65f,.9f,1);
            label.rectTransform.anchorMin=label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.sizeDelta=new Vector2(143,20);label.rectTransform.anchoredPosition=new Vector2(-72.5f,-44);
            var flash = StormVisuals.Create(rect, "ChargeFlash");
            flash.rectTransform.anchoredPosition = new Vector2(0, 10);
            flash.rectTransform.sizeDelta = new Vector2(102, 16.5f);
            hud = new TeamHud
            {
                Root = rect, Label = label, Slots = art.CreateChargeSlots(rect, new Vector2(0, 10)), Flash = flash
            };
            teams.Add(team,hud);return hud;
        }
        public void Render(Transform root,SkillVisualUnit[] units,double tick,int rate,Func<int,int,Vector2> point)
        {
            if(point==null)return;
            if(art==null)art=Resources.Load<StormVisuals>("StormVisuals");
            if(art==null)return;
            rate=Math.Max(1,rate);float width=Vector2.Distance(point(0,0),point(1,0));
            const float readySeconds = 5f / 12f;
            foreach(var entry in arcs) {
                var key=entry.Key;var arc=entry.Value;
                var from=Array.Find(units,u=>u.Id==key.from);var to=Array.Find(units,u=>u.Id==key.to);
                var offset = Vector2.up * width * .25f;
                if (arc.Line != null)
                {
                    const double duration = .42;
                    double age = (tick - arc.Tick) / rate - readySeconds;
                    arc.Line.enabled = from != null && to != null && age >= 0 && age < duration;
                    if (arc.Line.enabled)
                    {
                        float alpha = 1f - Mathf.InverseLerp(.20f, (float)duration, (float)age);
                        float seconds = (float)age;
                        float thickness = width * Mathf.Lerp(.66f, .28f, Mathf.InverseLerp(.09f, .30f, seconds));
                        float impact = 1f - Mathf.InverseLerp(.045f, .20f, seconds);
                        arc.Line.Draw(from.Position + offset, to.Position + offset, thickness, alpha,
                            (int)(seconds * 18), impact);
                        CombatDepthAnchor.SetGround(arc.Line.rectTransform, to.GroundPosition);
                    }
                    continue;
                }
                int frame = (int)Math.Floor(((tick - arc.Tick) / rate - arc.Delay) * 12);
                if (!Frame(arc.Image, art.current, frame) || from == null || to == null)
                {
                    arc.Image.enabled = false;
                    continue;
                }
                StormVisuals.Line(arc.Image, from.Position + offset, to.Position + offset, width * .85f * Mathf.Sqrt(arc.Strength), 48);
                arc.Image.color=new Color(1,1,1,Mathf.Lerp(.45f,1,arc.Strength));
                CombatDepthAnchor.SetGround(arc.Image.rectTransform, to.GroundPosition);
            }
            foreach (var marker in circuitMarkers.Values) marker.enabled = false;
            foreach(var unit in units) {
                if(!unit.Alive)continue;
                if(unit.StormBonus>0) {
                    if (!circuitMarkers.TryGetValue(unit.Id, out var marker))
                    {
                        int groundIndex = 0;
                        for (int index = 0; index < root.childCount; index++)
                            if (root.GetChild(index).name.StartsWith("CombatCell_", StringComparison.Ordinal))
                                groundIndex = index + 1;
                        marker = StormCircuitGraphic.Create(root, "StormCircuitFootprint", groundIndex);
                        CombatDepthAnchor.SetLayer(marker.rectTransform, CombatDepthLayer.Ground);
                        circuitMarkers.Add(unit.Id, marker);
                    }
                    marker.Draw(unit.Position + Vector2.down * width * .18f, Vector2.zero,
                        false, unit.StormBonus >= .25f);
                }
            }
            foreach(var hud in teams.Values)hud.Root.gameObject.SetActive(false);
            foreach(var group in units.Where(u=>u.StormTier>=6 && hudParent!=null && u.Team==hudTeam).GroupBy(u=>u.Team)) {
                var member=group.First();var hud=Hud(hudParent,group.Key);hud.Root.SetParent(hudParent,false);hud.Root.gameObject.SetActive(true);
                foreach(var burst in bursts)if(units.Any(u=>u.Id==burst.Key&&u.Team==group.Key)&&burst.Value>hud.Burst)hud.Burst=burst.Value;
                double elapsed=hud.Burst==long.MinValue?double.PositiveInfinity:(tick-hud.Burst)/rate;
                bool ready=member.StormTier>=6&&elapsed>=0&&elapsed<readySeconds;
                int count=ready?4:member.StormEnergy;
                art.DrawCharge(hud.Slots, count);
                hud.Label.text = "폭풍 · " + count + "/4";
                float flash = ready ? 1f - Mathf.Clamp01((float)(elapsed / .13)) : 0;
                hud.Flash.enabled = flash > 0;
                hud.Flash.color = new Color(.85f, .96f, 1f, flash * .55f);
                hud.Root.SetAsLastSibling();
            }
        }
        private static void Release(UnityEngine.Object value){if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        public void Clear()
        {
            foreach(var arc in arcs.Values)Release(arc.Line != null ? arc.Line.gameObject : arc.Image.gameObject);
            foreach (var marker in circuitMarkers.Values) Release(marker.gameObject);
            foreach(var hud in teams.Values)Release(hud.Root.gameObject);
            arcs.Clear();circuitMarkers.Clear();teams.Clear();bursts.Clear();
        }
    }

    public sealed partial class PlacementSandboxView
    {
        private sealed class StormLink
        {
            public StormCircuitGraphic Graphic;
            public bool Advanced;
            public double PulseStart;
        }

        private readonly Dictionary<(string from, string to), StormLink> stormLinks =
            new Dictionary<(string, string), StormLink>();

        private void RefreshStormLinks(IEnumerable<UnitInstance> roster)
        {
            var members=roster.Where(u=>u.Placement.Kind==PlacementKind.Board&&
                SynergyPreparation.Traits(u,catalog).Contains(SynergyTraits.Storm)).ToArray();
            var desired=new HashSet<(string from,string to)>();
            if(members.Select(u=>SynergyTraits.Family(u.DefinitionId)).Distinct().Count()>=2)
                for(int i=0;i<members.Length;i++)
                    for(int j=i+1;j<members.Length;j++)
                        if(HexCoordinates.Distance(members[i].Placement.Position.Value,members[j].Placement.Position.Value)==1)
                            desired.Add((members[i].InstanceId,members[j].InstanceId));
            var grades=new Dictionary<string,int>();
            var pending=new HashSet<string>(members.Select(u=>u.InstanceId));
            foreach(var first in members) {
                if(!pending.Remove(first.InstanceId))continue;
                var group=new List<UnitInstance>{first};var queue=new Queue<UnitInstance>();queue.Enqueue(first);
                while(queue.Count>0) {
                    var at=queue.Dequeue();
                    foreach(var next in members.Where(u=>pending.Contains(u.InstanceId)&&HexCoordinates.Distance(at.Placement.Position.Value,u.Placement.Position.Value)==1)) {
                        pending.Remove(next.InstanceId);group.Add(next);queue.Enqueue(next);
                    }
                }
                int families=group.Select(u=>SynergyTraits.Family(u.DefinitionId)).Distinct().Count();
                if(families>=2)foreach(var member in group)grades[member.InstanceId]=families;
            }
            desired.RemoveWhere(link => !grades.ContainsKey(link.from));
            foreach (var stale in stormLinks.Keys.Where(key => !desired.Contains(key)).ToArray())
            {
                stormLinks[stale].Graphic.enabled = false;
                EarthVisuals.Release(stormLinks[stale].Graphic.gameObject);
                stormLinks.Remove(stale);
            }

            var board = canvasRect.Find("PlacementArt");
            int sibling = board != null ? board.GetSiblingIndex() + 1 : 0;
            foreach (var link in desired)
            {
                bool advanced = grades[link.from] >= 3;
                if (!stormLinks.TryGetValue(link, out var state))
                {
                    state = new StormLink
                    {
                        Graphic = StormCircuitGraphic.Create(canvasRect, "StormCircuitLink", sibling),
                        PulseStart = Time.unscaledTimeAsDouble
                    };
                    stormLinks.Add(link, state);
                }
                else if (advanced && !state.Advanced) state.PulseStart = Time.unscaledTimeAsDouble;
                state.Advanced = advanced;
            }
        }

        private void AnimateStormLinks()
        {
            foreach (var pair in stormLinks)
            {
                var state = pair.Value;
                if (!tokens.TryGetValue(pair.Key.from, out var from) || !tokens.TryGetValue(pair.Key.to, out var to)
                    || !from.gameObject.activeInHierarchy || !to.gameObject.activeInHierarchy
                    || dragged == pair.Key.from || dragged == pair.Key.to)
                {
                    state.Graphic.enabled = false;
                    continue;
                }

                var groundOffset = Vector2.down * 8;
                float pulse = (float)((Time.unscaledTimeAsDouble - state.PulseStart) / .35);
                state.Graphic.Draw(from.anchoredPosition + groundOffset, to.anchoredPosition + groundOffset,
                    true, state.Advanced, pulse);
            }
        }
    }
}
