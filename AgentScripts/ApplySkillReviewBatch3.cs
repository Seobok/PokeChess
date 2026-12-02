using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using PokeChess.Client.Data;
using PokeChess.Content;
using PokeChess.Core.Battle;

public static class ApplySkillReviewBatch3
{
    public static object Main()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before authoring.");
        var input=JObject.Parse(File.ReadAllText("Documentation/AnimationReview/review-notes-batch3.original.json"));
        if((int)input["schema"]!=1)throw new InvalidOperationException("Unknown review schema.");
        var records=input["records"].Cast<JObject>().ToArray();
        if(records.Select(r=>(string)r["id"]).Distinct().Count()!=records.Length)throw new InvalidOperationException("Duplicate review IDs.");
        var library=PokemonAnimationLibrary.Load();var report=new List<object>();
        var catalog=AssetDatabase.LoadAssetAtPath<SkillVisualCatalog>("Assets/_Project/Data/SkillVisualCatalog.asset");
        // Import first. No gameplay or timing assets are written.
        foreach(var record in records) {
            string id=(string)record["id"],motion=(string)record["chosen"];
            if(string.IsNullOrEmpty(motion))continue;
            var visual=AssetDatabase.LoadAssetAtPath<PokemonVisualData>("Assets/_Project/Content/Visuals/"+id+".asset");
            if(visual==null)throw new InvalidOperationException("Unknown Pokemon: "+id);
            PokeChess.Editor.RegisterRosterAnimations.RegisterMotion(visual.AnimationId,motion);
            var a=library.Find(id,motion);
            int hit=(int?)record["hitFrames"]?[motion]??-1;
            if(a==null||a.Frames.Any(f=>f==null)||hit>=a.FrameCount||hit< -1)throw new InvalidOperationException("Invalid motion: "+id);
        }
        PokeChess.Editor.RegisterRosterAnimations.RegisterMotion("machamp","Punch");
        foreach(var record in records) {
            string id=(string)record["id"],motion=(string)record["chosen"];
            var visual=AssetDatabase.LoadAssetAtPath<PokemonVisualData>("Assets/_Project/Content/Visuals/"+id+".asset");
            if(visual==null)throw new InvalidOperationException("Unknown Pokemon: "+id);
            string before=visual.Skill;
            if(!string.IsNullOrEmpty(motion)&&id!="snorlax") {
                visual.Skill=motion;visual.SkillHitFrame=(int?)record["hitFrames"]?[motion]??-1;
                visual.SkillRepeatFromFrame=(string)record["event"]=="반복 타격"?0:-1;
                visual.SkillFirstFrame=0;visual.SkillLastFrame=-1;visual.SkillHitFrames=Array.Empty<int>();
                visual.SkillChargeFromFrame=visual.SkillChargeToFrame=visual.SkillFireFromFrame=visual.SkillFireToFrame=-1;
                visual.SkillPoseLeadSeconds=0;
                if((string)record["event"]=="투사체 발사") {
                    var skill=GameContent.FindPokemon(id).Skill.ToDefinitions().First();
                    bool physicalProjectile=skill.Steps.Any(s=>s.Effects.Any(e=>e.Type==SkillEffectType.ProjectileDamage||e.Type==SkillEffectType.PathProjectileDamage));
                    var flight=catalog.Entries.FirstOrDefault(e=>!e.Disabled&&e.Trigger==SkillVisualTrigger.BeforeEffect&&
                        e.SkillIds.Any(s=>s=="skill-"+id||s.StartsWith("skill-"+id+"-r",StringComparison.Ordinal)));
                    if(!physicalProjectile&&flight!=null)visual.SkillPoseLeadSeconds=Math.Min(skill.CastTime,flight.TravelSeconds);
                }
            }
            switch(id) {
                case "cloyster":visual.SkillHitFrame=6;visual.SkillRepeatFromFrame=3;break;
                case "snorlax":visual.RestAnimation="Stomp";visual.RestLoopFromFrame=7;visual.RestLoopToFrame=10;break;
                case "aerodactyl":Phases(visual,1,2,4,10);break;
                case "dragonite":Phases(visual,2,2,3,10);break;
                case "golduck":Phases(visual,1,2,3,9);break;
                case "seadra":Phases(visual,1,1,2,-1);break;
                case "blastoise":visual.SkillFireFromFrame=visual.SkillFireToFrame=2;break;
                case "articuno":visual.SkillFirstFrame=12;visual.SkillLastFrame=18;break;
                case "beedrill":visual.SkillHitFrames=new[]{5,9};visual.SkillRepeatFromFrame=-1;break;
                case "dodrio":visual.SkillHitFrames=new[]{5,7,9};visual.SkillRepeatFromFrame=-1;break;
                case "porygon":visual.SkillRepeatFromFrame=0;visual.SkillLastFrame=4;break;
                case "machamp":visual.Attack="Punch";visual.Skill="Idle";visual.SkillHitFrame=-1;break;
            }
            var a=library.Find(id,visual.Skill);
            foreach(int frame in new[]{visual.SkillHitFrame,visual.SkillFirstFrame,visual.SkillLastFrame,visual.SkillChargeFromFrame,
                visual.SkillChargeToFrame,visual.SkillFireFromFrame,visual.SkillFireToFrame}.Concat(visual.SkillHitFrames))
                if(a!=null&&(frame>=a.FrameCount||frame< -1))throw new InvalidOperationException("Invalid range: "+id+" / "+frame);
            EditorUtility.SetDirty(visual);
            report.Add(new {id,before,skill=visual.Skill,hit=visual.SkillHitFrame,attack=visual.Attack,
                repeatFrom=visual.SkillRepeatFromFrame,first=visual.SkillFirstFrame,last=visual.SkillLastFrame,
                chargeFrom=visual.SkillChargeFromFrame,chargeTo=visual.SkillChargeToFrame,
                fireFrom=visual.SkillFireFromFrame,fireTo=visual.SkillFireToFrame,markers=visual.SkillHitFrames,
                rest=visual.RestAnimation,poseLead=visual.SkillPoseLeadSeconds,sourceStatus=(string)record["status"],notes=(string)record["notes"]});
        }
        var disabled=new[]{"PsychicDefenseBreak","AcidDefenseBreak","AcidDefenseDown","SurfAttackSpeedDown","SkullBashDefense"};
        foreach(string name in disabled)catalog.Entries.Single(e=>e.Name==name).Disabled=true;
        EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();GameContent.Reset();
        var result=new {records=records.Length,selected=records.Count(r=>!string.IsNullOrEmpty((string)r["chosen"])),
            disabled,rows=report};
        Directory.CreateDirectory("TestResults/SkillReviewBatch3");
        File.WriteAllText("TestResults/SkillReviewBatch3/applied.json",JsonConvert.SerializeObject(result,Formatting.Indented));
        return new {result.records,result.selected,result.disabled,report="TestResults/SkillReviewBatch3/applied.json"};
    }
    private static void Phases(PokemonVisualData v,int chargeFrom,int chargeTo,int fireFrom,int fireTo)
    {v.SkillChargeFromFrame=chargeFrom;v.SkillChargeToFrame=chargeTo;v.SkillFireFromFrame=fireFrom;v.SkillFireToFrame=fireTo;}
}
