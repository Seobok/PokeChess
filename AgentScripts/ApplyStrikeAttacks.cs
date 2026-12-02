using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using PokeChess.Client.Data;
using PokeChess.Client.UI;
using PokeChess.Content;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;

public static class ApplyStrikeAttacks
{
    [Serializable] public sealed class Row {public string id,animationId,before,after,source,reason;public bool changed,verified;}
    [Serializable] public sealed class Report {public int changed,eligible,untouched,verified;public Row[] rows;}
    private static string Key(string value)=>new string(value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    public static object Main()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Run in Edit Mode.");
        var folders=Directory.GetDirectories("Assets/_Project/Sprites/Pokemons/1gen").ToDictionary(p=>Key(Path.GetFileName(p)));
        var plans=new List<(PokemonVisualData Visual,Row Row)>();
        var report=new List<Row>();
        foreach(var guid in AssetDatabase.FindAssets("t:PokemonVisualData")) {
            var path=AssetDatabase.GUIDToAssetPath(guid);var visual=AssetDatabase.LoadAssetAtPath<PokemonVisualData>(path);
            var row=new Row{id=Path.GetFileNameWithoutExtension(path),animationId=visual.AnimationId,before=visual.Attack,after=visual.Attack};
            report.Add(row);
            if(!folders.TryGetValue(Key(visual.AnimationId),out var folder)){row.reason="No source folder";continue;}
            var nodes=XDocument.Load(Path.Combine(folder,"AnimData.xml")).Root.Element("Anims").Elements("Anim").ToDictionary(n=>(string)n.Element("Name"));
            if(!nodes.ContainsKey("Strike")){row.reason="No Strike clip";continue;}
            string resolved="Strike";var seen=new HashSet<string>();
            while(nodes[resolved].Element("CopyOf")!=null) {
                if(!seen.Add(resolved))throw new InvalidOperationException("Cyclic alias: "+row.id);
                resolved=(string)nodes[resolved].Element("CopyOf");
            }
            row.source=Path.Combine(folder,resolved+"-Anim.png").Replace('\\','/');
            if(!File.Exists(row.source)){row.reason="Strike image missing";continue;}
            if(!File.Exists(Path.Combine(folder,resolved+"-Shadow.png")))throw new InvalidOperationException("Missing ground sheet: "+row.id);
            row.reason="Strike available";plans.Add((visual,row));
        }
        PokeChess.Editor.RegisterRosterAnimations.RegisterStrikeAnimations(plans.Select(p=>p.Visual.AnimationId).Distinct());
        var library=PokemonAnimationLibrary.Load();
        // Preflight every frame reference before switching any attack bindings.
        foreach(var plan in plans) {
            var a=library.Find(plan.Visual.AnimationId,"Strike");
            if(a==null||a.Frames.Length!=a.FrameCount*a.Directions||a.Frames.Any(s=>s==null)||
                a.GroundOffsets.Length!=a.Frames.Length||a.Durations.Length!=a.FrameCount||a.Durations.Any(d=>d<=0))
                throw new InvalidOperationException("Incomplete Strike: "+plan.Row.id);
        }
        foreach(var plan in plans) {
            plan.Row.changed=plan.Visual.Attack!="Strike";plan.Visual.Attack="Strike";plan.Row.after="Strike";
            EditorUtility.SetDirty(plan.Visual);
        }
        AssetDatabase.SaveAssets();GameContent.Reset();
        // Exercise the actual attack renderer for every authored playable unit, in all directions.
        foreach(var plan in plans) {
            if(GameContent.FindPokemon(plan.Row.id)==null)continue;
            var animation=library.Find(plan.Row.id,"Strike");
            var root=new GameObject("strike-verify",typeof(RectTransform));
            try {
                var actor=root.AddComponent<PokemonSpriteView>();actor.Initialize(plan.Row.id,"verify");
                var unit=new CombatUnitView{id="verify",definitionId=plan.Row.id,hp=100,maxHP=100,onBoard=true,
                    action=CombatActionState.Attacking,startTick=0,effectTick=6,endTick=30};
                for(int direction=0;direction<animation.Directions;direction++) {
                    double angle=direction*Math.PI/4;
                    actor.ShowPlayback(unit,6,30,new Vector2((float)Math.Sin(angle),-(float)Math.Cos(angle)));
                    int hit=animation.HitFrame>=0?animation.HitFrame:animation.FrameAt(animation.DurationSeconds*.5,false);
                    if(actor.CharacterImage.sprite!=animation.Frames[direction*animation.FrameCount+hit])
                        throw new InvalidOperationException("Attack hit alignment failed: "+plan.Row.id+" / "+direction);
                }
                plan.Row.verified=true;
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        var result=new Report{changed=report.Count(r=>r.changed),eligible=plans.Count,untouched=report.Count-plans.Count,
            verified=report.Count(r=>r.verified),rows=report.OrderBy(r=>r.id).ToArray()};
        Directory.CreateDirectory("TestResults/StrikeAttacks");
        File.WriteAllText("TestResults/StrikeAttacks/applied.json",Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));
        return new {result.changed,result.eligible,result.untouched,result.verified,report="TestResults/StrikeAttacks/applied.json"};
    }
}
