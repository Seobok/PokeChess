using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed class TorrentVisuals : ScriptableObject
    {
        [SerializeField] private Sprite[] impact, shield, shieldCreate, surge, field, fieldEbb, marker, guide;

        public Sprite gaugeFrame, gaugeWater;

        internal Sprite[] Frames(string clip)
        {
            switch(clip)
            {
                case "impact": return impact;
                case "shield": return shield;
                case "shield-create": return shieldCreate;
                case "marker": return marker;
                case "guide": return guide;
                case "surge": return surge;
                case "field": return field;
                case "field-ebb": return fieldEbb;
                default: return null;
            }
        }
    }

    internal sealed class TorrentBattleVisuals
    {
        private readonly Dictionary<(string clip,string unit,int column,int row,int team),(Image image,long start)> effects =
            new Dictionary<(string,string,int,int,int),(Image,long)>();
        private const double ShieldCreateSeconds = .25;
        private const double ShieldFadeSeconds = .15;
        private readonly Dictionary<string,double> shieldFadeStarts = new Dictionary<string,double>();
        private const double GuideArrivalSeconds=.5;
        private const double FieldRowSeconds=PokeChess.Core.Battle.SynergyOriginTuning.WaveRowSeconds;
        private const int FieldIntroFrame=6;
        private const int FieldGuideFrame=9;
        private static int RowOrder(int row,int team,bool returning) => (team==2)^returning?7-row:row;
        private readonly Dictionary<string,long> guideStarts=new Dictionary<string,long>();
        private readonly Dictionary<(int column,int row,int team),(int column,int row)> impactDestinations =
            new Dictionary<(int,int,int),(int,int)>();
        private readonly Dictionary<string,double> guideDelays=new Dictionary<string,double>();
        private TorrentVisuals catalog;
        private readonly Dictionary<int,TorrentSurgeGraphic> surges = new();

        public void Tile(Transform root,string clip,int column,int row,int team,long tick,string target,(int column,int row)? destination)
        {
            if(clip=="surge")
            {
                if(!surges.ContainsKey(team))surges.Add(team,TorrentSurgeGraphic.Create(root,team,tick));
                return;
            }
            if(clip=="field"||clip=="field-ebb")
            {
                for(int y=0;y<8;y++)
                    for(int x=0;x<7;x++)Trigger(root,(clip,null,x,y,team),tick);
                return;
            }
            if (clip == "impact" && destination.HasValue &&
                (!effects.TryGetValue((clip, null, column, row, team), out var hit) || tick > hit.start))
                impactDestinations[(column, row, team)] = destination.Value;
            if (clip == "guide" && target != null)
                Trigger(root, ("marker", target, column, row, team), tick);
            if(clip=="guide"&&target!=null)
            {
                if(!guideStarts.TryGetValue(target,out long previous)||tick>previous)
                {
                    guideStarts[target]=tick;
                    bool fieldEbb=effects.TryGetValue(("field-ebb",null,column,row,team),out var wave)&&wave.start==tick;
                    guideDelays[target]=fieldEbb?RowOrder(row,team,true)*FieldRowSeconds+(FieldGuideFrame-FieldIntroFrame)/12d:0;
                }
            }
            if (clip == "flood" || clip == "ebb" || clip == "arrow") return;
            Trigger(root,(clip,clip=="guide"?target:null,column,row,team),tick);
        }

        private readonly Dictionary<string, (long tick, float amount)> manaGains =
            new Dictionary<string, (long, float)>();

        public void Mana(string unit, long tick, float amount)
        {
            if (unit == null || amount <= 0) return;
            if (!manaGains.TryGetValue(unit, out var previous) || tick > previous.tick)
                manaGains[unit] = (tick, amount);
        }

        public (float amount, float alpha) ManaHighlight(string unit, double tick, int rate)
        {
            if (!manaGains.TryGetValue(unit, out var gain)) return default;
            double delay = guideStarts.TryGetValue(unit, out var start) && start == gain.tick
                ? GuideArrivalSeconds + guideDelays[unit] : 0;
            double age = (tick - gain.tick) / Math.Max(1, rate) - delay;
            return age >= 0 && age < .2 ? (gain.amount, 1f - (float)(age / .2)) : default;
        }

        private void Trigger(Transform root,(string clip,string unit,int column,int row,int team) key,long tick)
        {
            if(effects.TryGetValue(key,out var previous))
            {
                if(tick>previous.start)effects[key]=(previous.image,tick);
                return;
            }
            var image=new GameObject("Torrent_"+key.clip,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(root,false);
            image.raycastTarget=false;
            image.enabled=false;
            effects.Add(key,(image,tick));
        }

        public void Render(Transform root,SkillVisualUnit[] units,Func<int,int,Vector2> point,double tick,int rate,double impactTick)
        {
            if(point==null)return;
            foreach(var surge in surges.Values)surge.Draw(point,impactTick,Math.Max(1,rate));
            foreach(var unit in units)
            {
                var shield=unit.Alive?unit.Shields.FirstOrDefault(s=>s.group=="torrent"&&s.remaining>0&&s.endTick>tick):null;
                if(shield!=null)Trigger(root,("shield",unit.Id,0,0,0),0);
            }
            if(effects.Count==0)return;
            if(catalog==null)catalog=Resources.Load<TorrentVisuals>("TorrentVisuals");
            if(catalog==null)return;
            var forward=point(3,7)-point(3,0);
            float width=Vector2.Distance(point(0,0),point(1,0));
            var groundOffset=SkillVisualBattleView.GroundOffset(point);
            foreach(var entry in effects)
            {
                var (clip,id,column,row,team)=entry.Key;
                var (image,start)=entry.Value;
                var frames=catalog.Frames(clip);
                var unit=id==null?null:Array.Find(units,u=>u.Id==id&&u.Alive);
                bool shield=clip=="shield", marker=clip=="marker";
                double elapsed=((clip=="field"?impactTick:tick)-start)/Math.Max(1,rate);
                bool field=clip=="field"||clip=="field-ebb";
                if(field)elapsed-=RowOrder(row,team,clip=="field-ebb")*FieldRowSeconds;
                double guideDelay=0;
                if((clip=="guide" || marker) && effects.TryGetValue(("field-ebb",null,column,row,team),out var ebbWave)&&ebbWave.start==start)
                    guideDelay=RowOrder(row,team,true)*FieldRowSeconds+(FieldGuideFrame-FieldIntroFrame)/12d;
                if(clip=="guide" || marker)elapsed-=guideDelay;
                bool impact = clip == "impact";
                int frame = impact
                    ? (int)Math.Floor(elapsed / .28 * (frames?.Length ?? 0))
                    : (int)Math.Floor(elapsed * 12) + (field ? FieldIntroFrame : 0);
                if (shield)
                {
                    RenderShield(image, unit, id, tick, rate, width);
                    continue;
                }
                image.enabled = frames != null && frames.Length > 0 && frame >= 0 && elapsed >= 0
                    && (id == null || unit != null)
                    && (marker ? elapsed < GuideArrivalSeconds && guideStarts.TryGetValue(id, out var markerStart) && markerStart == start : frame < frames.Length);
                if(!image.enabled)continue;
                image.sprite=frames[frame%frames.Length];
                var rect=image.rectTransform;
                bool directed=field;
                var direction=team==2?-forward:forward;
                if(clip=="field-ebb")direction=-direction;
                var cell=point(column,row);
                if (impact && impactDestinations.TryGetValue((column, row, team), out var impactDestination))
                    direction = point(impactDestination.column, impactDestination.row) - cell;
                bool guide=clip=="guide";
                if(guide)direction=(unit?.Position??cell)-point(3,team==1?2:5);
                if(direction.sqrMagnitude<.01f)direction=-forward;
                float angle=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;
                rect.localRotation=Quaternion.Euler(0,0,directed||guide||impact?angle+(clip=="field-ebb"?-90:field?90:0):0);
                CombatDepthAnchor.SetLayer(rect, field || marker ? CombatDepthLayer.Ground : CombatDepthLayer.World);
                CombatDepthAnchor.SetGround(rect, unit?.GroundPosition ?? cell);
                rect.anchoredPosition=(guide || marker)?(unit?.Position??cell)+groundOffset:
                    unit!=null?unit.Position+Vector2.up*width*.3f:
                    cell+groundOffset;
                rect.sizeDelta=Vector2.one*width*(directed?2.5f:1.25f);
                if (marker) rect.sizeDelta = Vector2.one * width * .7f;
                if (impact) rect.sizeDelta = Vector2.one * width * 1.2f;
                if(field)
                {
                    rect.anchoredPosition=cell+groundOffset;
                    rect.sizeDelta=new Vector2(width*1.2f,width*1.25f);
                }

            }
        }

        private void RenderShield(Image image, SkillVisualUnit unit, string id, double tick, int rate, float width)
        {
            if (unit == null)
            {
                image.enabled = false;
                shieldFadeStarts.Remove(id);
                return;
            }

            bool active = unit.Shields.Any(s => s.group == "torrent" && s.remaining > 0 && s.endTick > tick);
            double safeRate = Math.Max(1, rate);
            if (active)
            {
                shieldFadeStarts.Remove(id);
                double age = guideStarts.TryGetValue(id, out var start)
                    ? (tick - start) / safeRate - GuideArrivalSeconds - guideDelays[id]
                    : double.PositiveInfinity;
                var create = catalog.Frames("shield-create");
                bool entering = age < ShieldCreateSeconds && create != null && create.Length > 0;
                var frames = entering ? create : catalog.Frames("shield");
                image.enabled = age >= 0 && frames != null && frames.Length > 0;
                if (image.enabled)
                {
                    int frame = entering ? (int)(age / ShieldCreateSeconds * frames.Length)
                        : (int)Math.Floor(tick * 12 / safeRate) % frames.Length;
                    image.sprite = frames[frame];
                    image.color = Color.white;
                }
            }
            else if (image.enabled)
            {
                if (!shieldFadeStarts.TryGetValue(id, out double start))
                    shieldFadeStarts[id] = start = tick;
                float alpha = 1f - Mathf.Clamp01((float)((tick - start) / safeRate / ShieldFadeSeconds));
                image.color = new Color(1, 1, 1, alpha);
                image.enabled = alpha > 0;
            }

            image.rectTransform.sizeDelta = Vector2.one * width * 1.25f;
            image.rectTransform.anchoredPosition = unit.Position + Vector2.up * width * .3f;
            CombatDepthAnchor.SetGround(image.rectTransform, unit.GroundPosition);
        }

        public void Clear()
        {
            foreach(var entry in effects.Values)
            {
                entry.image.enabled=false;
                UnityEngine.Object.Destroy(entry.image.gameObject);
            }
            foreach(var surge in surges.Values)
            {
                if(surge==null)continue;
                surge.enabled=false;
                if(Application.isPlaying)UnityEngine.Object.Destroy(surge.gameObject);
                else UnityEngine.Object.DestroyImmediate(surge.gameObject);
            }
            surges.Clear();
            effects.Clear();
            shieldFadeStarts.Clear();
            manaGains.Clear();
            guideStarts.Clear();
            guideDelays.Clear();
            impactDestinations.Clear();
        }
    }
}
