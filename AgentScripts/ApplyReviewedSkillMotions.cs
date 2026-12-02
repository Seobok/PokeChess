using System;
using System.Linq;
using UnityEditor;
using PokeChess.Client.Data;
using PokeChess.Content;

public static class ApplyReviewedSkillMotions
{
    public static object Main()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode before authoring.");
        PokeChess.Editor.RegisterRosterAnimations.RegisterReviewedSkillMotions();
        var library=PokemonAnimationLibrary.Load();
        foreach(var id in new[]{"charizard","cloyster","snorlax"}) {
            var motion=id=="snorlax"?"Stomp":"Shoot";
            var a=library.Find(id,motion);
            if(a==null||a.Frames.Any(s=>s==null)||a.Frames.Length!=a.FrameCount*a.Directions||a.GroundOffsets.Length!=a.Frames.Length)
                throw new InvalidOperationException("Incomplete animation: "+id+"/"+motion);
        }
        var charizard=AssetDatabase.LoadAssetAtPath<PokemonVisualData>("Assets/_Project/Content/Visuals/charizard.asset");
        charizard.Skill="Shoot";charizard.SkillHitFrame=2;EditorUtility.SetDirty(charizard);
        var cloyster=AssetDatabase.LoadAssetAtPath<PokemonVisualData>("Assets/_Project/Content/Visuals/cloyster.asset");
        cloyster.Skill="Shoot";cloyster.SkillHitFrame=6;cloyster.SkillRepeatFromFrame=3;EditorUtility.SetDirty(cloyster);
        var snorlax=AssetDatabase.LoadAssetAtPath<PokemonVisualData>("Assets/_Project/Content/Visuals/snorlax.asset");
        snorlax.RestAnimation="Stomp";snorlax.RestLoopFromFrame=7;snorlax.RestLoopToFrame=10;EditorUtility.SetDirty(snorlax);
        var catalog=AssetDatabase.LoadAssetAtPath<SkillVisualCatalog>("Assets/_Project/Data/SkillVisualCatalog.asset");
        foreach(var name in new[]{"DigIn","DigOut","SkyAttackTakeoff","SkyAttackDive"})
            catalog.Entries.Single(e=>e.Name==name).HideUnitSprite=true;
        foreach(var name in new[]{"DigHidden","SkyAttackHidden"})
            catalog.Entries.Single(e=>e.Name==name).DelaySeconds=0;
        EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();GameContent.Reset();
        return new {registered=library.Animations.Where(a=>(a.PokemonId=="cloyster"&&a.Name=="Shoot")||
            (a.PokemonId=="snorlax"&&a.Name=="Stomp")).Select(a=>new{a.PokemonId,a.Name,a.FrameCount,a.Directions}).ToArray(),
            charizard="Shoot / frame 2",cloyster="Shoot / frame 6 / repeat from 3",snorlax="Rest: Stomp 7..10",wigglytuff="unchanged"};
    }
}
