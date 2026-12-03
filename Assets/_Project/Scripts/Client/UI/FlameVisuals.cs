using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    public sealed class FlameVisuals : ScriptableObject
    {
        [SerializeField] private Sprite[] tile, blast;

        internal Sprite[] Frames(string clip)
        {
            switch (clip)
            {
                case "tile": return tile;
                case "blast": return blast;
                default: return null;
            }
        }
    }

    internal sealed class FlameBattleVisuals
    {
        private readonly Dictionary<((int column,int row) cell,string clip),(Image image,long tick)> effects =
            new Dictionary<((int,int),string),(Image,long)>();
        private const double ExpireDuration = .2;
        private FlameVisuals catalog;
        private readonly Dictionary<(int,int),double> fadingSince = new Dictionary<(int,int),double>();
        private readonly Dictionary<(int column,int row),long> ignitions = new Dictionary<(int,int),long>();

        public void Trigger(Transform root,(int column,int row) cell,string clip,long tick)
        {
            if (clip == "expire") return;
            if (clip == "flash" || clip == "spread")
            {
                if (!ignitions.TryGetValue(cell, out var previous) || tick > previous)
                    ignitions[cell] = tick;
                return;
            }
            var key=(cell,clip);
            if(effects.TryGetValue(key,out var current))
            {
                if(tick>current.tick)effects[key]=(current.image,tick);
                return;
            }
            Image image;
            if (clip == "tile")
            {
                var ground = EarthRangeGraphic.Create(root, "FlameTile");
                ground.name = "Flame_tile";
                ground.EdgeColor = new Color(.30f, .09f, .04f, 1f);
                image = ground;
            }
            else
            {
                image = new GameObject("Flame_" + clip, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(root, false);
            }
            image.raycastTarget=false;
            image.enabled=false;
            effects.Add(key,(image,tick));
        }

        public void Render(Transform root,IEnumerable<(int column,int row)> tiles,Func<int,int,Vector2> point,double tick,int rate)
        {
            if(point==null || (!tiles.Any() && effects.Count==0))return;
            if(catalog==null)catalog=Resources.Load<FlameVisuals>("FlameVisuals");
            if(catalog==null)return;
            var active=new HashSet<(int,int)>(tiles);
            foreach(var cell in active)Trigger(root,cell,"tile",0);
            float cellWidth=Vector2.Distance(point(0,0),point(1,0));
            foreach(var entry in effects)
            {
                var (cell,clip)=entry.Key;
                var (image,start)=entry.Value;
                bool loop=clip=="tile";
                var frames=catalog.Frames(clip);
                int frame=(int)Math.Floor((tick-start)*12/Math.Max(1,rate));
                if (loop && !active.Contains(cell))
                {
                    if (!image.enabled) continue;
                    if (!fadingSince.TryGetValue(cell, out var fadeStart))
                        fadingSince[cell] = fadeStart = tick;

                    float progress = Mathf.Clamp01((float)((tick - fadeStart) / Math.Max(1, rate) / ExpireDuration));
                    var ground = (EarthRangeGraphic)image;
                    ground.EdgeColor = Color.clear;
                    ground.Place(root, cell.column, cell.row, point(cell.column, cell.row),
                        new Vector2(cellWidth, Mathf.Abs(point(0,1).y-point(0,0).y)*4/3));
                    ground.color = Color.Lerp(Color.white, new Color(.4f, .4f, .4f, 0), progress);
                    ground.enabled = progress < 1f;
                    continue;
                }
                image.enabled=frames!=null && frames.Length>0 && frame>=0 &&
                    (loop?active.Contains(cell):frame<frames.Length);
                if(!image.enabled)continue;
                image.sprite=frames[frame%frames.Length];
                if (loop)
                {
                    fadingSince.Remove(cell);
                    var ground = (EarthRangeGraphic)image;
                    double age = ignitions.TryGetValue(cell, out var ignition) ? (tick-ignition)/Math.Max(1,rate) : -1;
                    float emphasis = age >= 0 && age < .2 ? 1f-(float)(age/.2) : 0f;
                    ground.EdgeColor = Color.Lerp(new Color(.30f,.09f,.04f,1f),new Color(1f,.55f,.12f,1f),emphasis);
                    ground.Place(root,cell.column,cell.row,point(cell.column,cell.row),
                        new Vector2(cellWidth,Mathf.Abs(point(0,1).y-point(0,0).y)*4/3));
                    continue;
                }
                image.rectTransform.anchoredPosition=point(cell.column,cell.row)+SkillVisualBattleView.GroundOffset(point);
                image.rectTransform.sizeDelta=Vector2.one*cellWidth*(clip=="blast"?2.5f:1.2f);
            }
        }

        public IEnumerable<RectTransform> VisibleLayers => effects.Values
            .Where(effect=>effect.image.enabled && !(effect.image is EarthRangeGraphic)).Select(effect=>effect.image.rectTransform);

        public void Clear()
        {
            foreach(var entry in effects.Values)
            {
                entry.image.enabled=false;
                UnityEngine.Object.Destroy(entry.image.gameObject);
            }
            effects.Clear();
            ignitions.Clear();
            fadingSince.Clear();
        }
    }
}
