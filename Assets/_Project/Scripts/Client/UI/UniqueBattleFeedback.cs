using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Client.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    internal sealed class UniqueBattleFeedback
    {
        private readonly Dictionary<string,HardenImpactGraphic> impacts=new();
        private readonly Dictionary<string,Image> passengers=new();
        private readonly Dictionary<(string id,string kind),(string from,long tick,float value,Text label)> cues=new();
        private readonly List<(string id,string kind)> keys=new();

        public void Signal(string kind,string from,string target,float amount,long tick)
        {
            if (target==null || amount<=0 || (kind!="harden:REFLECT" && kind!="starter:MANA" && kind!="starter:HEAL" &&
                kind!="royal:LINK" && kind!="passenger:IMMUNE" && kind!="passenger:SHIELD")) return;
            var key=(target,kind);
            if (!cues.TryGetValue(key,out var prior)) keys.Add(key);
            else if (prior.tick>=tick) return;
            cues[key]=(from,tick,amount,prior.label);
        }

        public void Render(Transform root,SkillVisualUnit[] units,double tick,int rate)
        {
            foreach(var unit in units)
            {
                passengers.TryGetValue(unit.Id,out var portrait);
                if (!unit.Alive || string.IsNullOrEmpty(unit.PassengerSpecies))
                {
                    if (portrait!=null) portrait.enabled=false;
                    continue;
                }
                if (portrait==null)
                {
                    portrait=new GameObject("Embarked",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                    portrait.transform.SetParent(root,false);
                    portrait.raycastTarget=false;
                    portrait.preserveAspect=true;
                    portrait.rectTransform.sizeDelta=Vector2.one*24;
                    portrait.sprite=PokemonAnimationLibrary.Load()?.Find(unit.PassengerSpecies,"Idle")?.Frames?.FirstOrDefault();
                    passengers[unit.Id]=portrait;
                }
                portrait.enabled=portrait.sprite!=null;
                portrait.rectTransform.anchoredPosition=unit.Position+new Vector2(-32,48);
            }
            foreach(var key in keys)
            {
                var cue=cues[key];
                float age=(float)((tick-cue.tick)/rate);
                var label=cue.label;
                if (key.kind=="harden:REFLECT")
                {
                    if (age>=0 && age<.24f)
                    {
                        var from=Array.Find(units,u=>u.Id==cue.from);
                        var to=Array.Find(units,u=>u.Id==key.id);
                        if(from!=null && to!=null)
                        {
                            if(!impacts.TryGetValue(key.id,out var graphic))
                            {
                                graphic=new GameObject("HardenImpact",typeof(RectTransform),typeof(HardenImpactGraphic))
                                    .GetComponent<HardenImpactGraphic>();
                                graphic.transform.SetParent(root,false);
                                graphic.raycastTarget=false;
                                impacts.Add(key.id,graphic);
                            }
                            graphic.Show(from.Position,to.Position,age);
                        }
                    }
                    else if(impacts.TryGetValue(key.id,out var old)) old.enabled=false;
                }
                if(age<0 || age>=.85f)
                {
                    if(label!=null) label.enabled=false;
                    continue;
                }
                var target=Array.Find(units,u=>u.Id==key.id);
                if(target==null) continue;
                if(label==null)
                {
                    label=new GameObject(key.kind,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                    label.transform.SetParent(root,false);
                    label.font=UiFont.Default;
                    label.fontSize=13;
                    label.fontStyle=FontStyle.Bold;
                    label.alignment=TextAnchor.MiddleCenter;
                    label.raycastTarget=false;
                    label.rectTransform.sizeDelta=new Vector2(100,23);
                    label.gameObject.AddComponent<Outline>().effectColor=Color.black;
                    cues[key]=(cue.from,cue.tick,cue.value,label);
                }
                label.enabled=true;
                bool heal=key.kind=="starter:HEAL";
                var position=target.Position;
                if(key.kind=="royal:LINK")
                {
                    var source=Array.Find(units,u=>u.Id==cue.from);
                    if(source!=null) position=Vector2.Lerp(source.Position,position,age*3);
                }
                label.text=key.kind switch {
                    "harden:REFLECT"=>$"반사 {cue.value:0}",
                    "starter:MANA"=>$"마나 +{cue.value:0}", "starter:HEAL"=>$"회복 +{cue.value:0}",
                    "royal:LINK"=>"왕가의 결속", "passenger:IMMUNE"=>"이동 방어", _=>"산의 보호막"
                };
                var color=key.kind=="royal:LINK" ? new Color(1,.78f,.94f) :
                    key.kind=="starter:MANA" || key.kind=="harden:REFLECT" ? new Color(.44f,.86f,1) : new Color(.5f,1,.73f);
                color.a=Mathf.Clamp01((.85f-age)*4);
                label.color=color;
                label.rectTransform.anchoredPosition=position+Vector2.up*((heal?85:68)+age*25);
            }
        }

        public void Clear()
        {
            foreach(var image in passengers.Values) if(image!=null) EarthVisuals.Release(image.gameObject);
            foreach(var cue in cues.Values) if(cue.label!=null) EarthVisuals.Release(cue.label.gameObject);
            foreach(var graphic in impacts.Values) if(graphic!=null) EarthVisuals.Release(graphic.gameObject);
            impacts.Clear();
            passengers.Clear();
            cues.Clear();
            keys.Clear();
        }
    }
}
