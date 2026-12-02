#if UNITY_EDITOR
using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using PokeChess.Client.Data;
using PokeChess.Client.UI;
using PokeChess.Content;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;

namespace PokeChess.Core.Tests
{
    public sealed class ReviewedSkillMotionTests
    {
        [Test] public void CharizardUsesReviewedPoseAtEffectInLocalTimingAndPlayback()
        {
            var animation=PokemonAnimationLibrary.Load().Find("charizard","Shoot");
            var visual=GameContent.FindPokemon("charizard").Visual;
            Assert.That(visual.Skill,Is.EqualTo("Shoot"));
            double time=SkillMotionTiming.Sample(animation,visual,null,12,0,12,24,30);
            Assert.That(animation.FrameAt(time,false),Is.EqualTo(2));
            var node=new GameObject("review-test",typeof(RectTransform));
            try {
                var actor=node.AddComponent<PokemonSpriteView>();actor.Initialize("charizard","caster");
                actor.ShowPlayback(new CombatUnitView{id="caster",definitionId="charizard",onBoard=true,hp=100,maxHP=100,
                    action=CombatActionState.Casting,skillId="skill-charizard-r1",startTick=0,effectTick=12,endTick=24},12,30,Vector2.zero);
                Assert.That(actor.CharacterImage.sprite,Is.SameAs(animation.Frames[2]));
            }finally{UnityEngine.Object.DestroyImmediate(node);}
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void CloysterHitsSixForEveryRealLaunchAndNeverRepeatsIntro(int rank)
        {
            var animation=PokemonAnimationLibrary.Load().Find("cloyster","Shoot");
            var visual=GameContent.FindPokemon("cloyster").Visual;
            GameContent.CreateSkills().TryGet("skill-cloyster-r"+rank,out var skill);
            Assert.That(skill,Is.Not.Null);
            var launches=skill.Steps.Select(s=>(long)BattleSimulation.ToTicks((double)skill.CastTime+s.Delay,30,false)).Distinct().OrderBy(t=>t).ToArray();
            Assert.That(launches.Length,Is.EqualTo(4));
            long end=launches.Last()+BattleSimulation.ToTicks(skill.PostCastTime,30,false);
            foreach(long launch in launches) {
                double time=SkillMotionTiming.Sample(animation,visual,skill,launch,0,launches[0],end,30);
                Assert.That(animation.FrameAt(time+.0000001,false),Is.EqualTo(6),"launch "+launch);
            }
            for(double tick=launches[0];tick<=launches.Last();tick+=.25) {
                int frame=animation.FrameAt(SkillMotionTiming.Sample(animation,visual,skill,tick,0,launches[0],end,30),false);
                Assert.That(frame,Is.GreaterThanOrEqualTo(3),"repeated intro at "+tick);
            }
            Assert.That(animation.FrameAt(SkillMotionTiming.Sample(animation,visual,skill,0,0,launches[0],end,30),false),Is.Zero);
            Assert.That(animation.FrameAt(SkillMotionTiming.Sample(animation,visual,skill,end,0,launches[0],end,30),false),Is.EqualTo(animation.FrameCount-1));
        }
        [Test] public void PausedCastShiftsEveryRepeatedLaunch()
        {
            var a=PokemonAnimationLibrary.Load().Find("cloyster","Shoot");
            var v=GameContent.FindPokemon("cloyster").Visual;GameContent.CreateSkills().TryGet("skill-cloyster-r1",out var skill);
            foreach(int tick in new[]{15,21,27,33})Assert.That(a.FrameAt(SkillMotionTiming.Sample(a,v,skill,tick,0,15,45,30)+.0000001,false),Is.EqualTo(6));
        }
        [Test] public void RestPoseLoopsOnlySevenThroughTenAndClearsOnExpiryDeathAndCompletion()
        {
            var a=PokemonAnimationLibrary.Load().Find("snorlax","Stomp");
            for(double time=0;time<5;time+=.01)Assert.That(a.FrameAt(a.LoopRangeTime(time,7,10),false),Is.InRange(7,10));
            var node=new GameObject("rest-review",typeof(RectTransform));
            try {
                var actor=node.AddComponent<PokemonSpriteView>();actor.Initialize("snorlax","rest");
                var unit=new CombatUnitView{id="rest",definitionId="snorlax",hp=100,maxHP=100,onBoard=true,
                    statusDetails=new[]{new CombatStatusView{behavior=(int)StatusBehavior.RestSleep,startTick=0,endTick=60}}};
                actor.ShowPlayback(unit,15,30,Vector2.zero);
                Assert.That(a.Frames.Skip(7).Take(4),Does.Contain(actor.CharacterImage.sprite));
                actor.ShowPlayback(unit,60,30,Vector2.zero);
                Assert.That(PokemonAnimationLibrary.Load().Find("snorlax","Idle").Frames,Does.Contain(actor.CharacterImage.sprite));
                actor.ShowPlayback(unit,15,30,Vector2.zero,battleComplete:true);
                Assert.That(PokemonAnimationLibrary.Load().Find("snorlax","Idle").Frames,Does.Contain(actor.CharacterImage.sprite));
                unit.hp=0;actor.ShowPlayback(unit,20,30,Vector2.zero);
                Assert.That(PokemonAnimationLibrary.Load().Find("snorlax","Hurt").Frames,Does.Contain(actor.CharacterImage.sprite));
                actor.ShowIdle(0);Assert.That(actor.Visible,Is.True);
            }finally{UnityEngine.Object.DestroyImmediate(node);}
        }
        [Test] public void WigglytuffRemainsCharge()=>Assert.That(GameContent.FindPokemon("wigglytuff").Visual.Skill,Is.EqualTo("Charge"));
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void SkyAttackHidesFromTakeoffThroughDiveAndRestoresAfterward(int rank)
        {
            var root=new GameObject("sky-review",typeof(RectTransform));
            try {
                var catalog=AssetDatabase.LoadAssetAtPath<SkillVisualCatalog>("Assets/_Project/Data/SkillVisualCatalog.asset");
                var visual=SkillVisualBattleView.Get(root.transform,catalog);
                var node=new GameObject("caster",typeof(RectTransform));node.transform.SetParent(root.transform,false);
                var actor=node.AddComponent<PokemonSpriteView>();actor.Initialize("moltres","caster");actor.ShowIdle(0);
                var unit=new CombatUnitView{id="caster",definitionId="moltres",hp=100,onBoard=true,column=2,row=2,
                    skillId="skill-moltres-r"+rank,castId=1,target="target",
                    statusDetails=new[]{new CombatStatusView{definition="status-moltres-r"+rank+"-s1",startTick=0,endTick=45}}};
                var frame=new CombatFrame{battleId="sky-test",tickRate=30,units=new[]{unit},events=new[]{
                    new CombatEventView{kind="StatusApplied",source="caster",target="caster",detail="status-moltres-r"+rank+"-s1",tick=0,sequence=1}}};
                Func<int,int,Vector2> point=(c,r)=>new Vector2(c*60,-r*35);
                visual.RenderPlayback(frame,0,point);visual.UpdateSpriteVisibility();Assert.That(actor.Visible,Is.False);
                frame.events=Array.Empty<CombatEventView>();visual.RenderPlayback(frame,20,point);visual.UpdateSpriteVisibility();Assert.That(actor.Visible,Is.False);
                frame.events=new[]{new CombatEventView{kind="MovementArrived",tick=45,castId=1,sequence=2,
                    movement=new CombatMovementView{id=1,unit="caster",kind=(int)SkillMovementKind.JumpToCluster,
                        path=new[]{new CombatCellView{column=3,row=2}}}}};
                visual.RenderPlayback(frame,45,point);visual.UpdateSpriteVisibility();Assert.That(actor.Visible,Is.False);
                frame.events=Array.Empty<CombatEventView>();visual.RenderPlayback(frame,60,point);visual.UpdateSpriteVisibility();Assert.That(actor.Visible,Is.True);
                unit.hp=0;visual.RenderPlayback(frame,61,point);visual.UpdateSpriteVisibility();
                visual.Configure(null);actor.ShowIdle(0);Assert.That(actor.Visible,Is.True);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase("charizard",1)] [TestCase("charizard",2)] [TestCase("charizard",3)]
        [TestCase("cloyster",1)] [TestCase("cloyster",2)] [TestCase("cloyster",3)]
        [TestCase("snorlax",1)] [TestCase("snorlax",2)] [TestCase("snorlax",3)]
        [TestCase("diglett",1)] [TestCase("diglett",2)] [TestCase("diglett",3)]
        [TestCase("moltres",1)] [TestCase("moltres",2)] [TestCase("moltres",3)]
        [TestCase("wigglytuff",1)] [TestCase("wigglytuff",2)] [TestCase("wigglytuff",3)]
        public void RealLabCastUsesSameBodyFramesInLocalAndSnapshotPlayback(string species,int rank)
        {
            var lab=new EffectLabSession(GameContent.Roster);lab.ReplaceCaster(species);
            lab.SelectSkill("skill-"+species+"-r"+rank);lab.SetPreserveHealth(true);
            var one=new GameObject("local-motion",typeof(RectTransform));var two=new GameObject("snapshot-motion",typeof(RectTransform));
            try {
                var local=one.AddComponent<PokemonSpriteView>();local.Initialize(species,lab.CasterId);
                var remote=two.AddComponent<PokemonSpriteView>();remote.Initialize(species,lab.CasterId);
                lab.Cast();bool castObserved=false;
                for(int i=0;i<110;i++) {
                    var u=lab.Unit(lab.CasterId);var a=lab.Simulation.GetRuntime(lab.CasterId);var cast=a.SkillCast;
                    castObserved|=cast!=null;
                    var snapshot=new CombatUnitView{id=u.UnitInstanceId,definitionId=u.DefinitionId,hp=u.CurrentHP,maxHP=u.Stats.MaxHP,
                        onBoard=u.IsOnBoard,action=u.ActionState,skillId=cast?.Definition.Id,castId=cast?.CastId??0,
                        startTick=cast?.StartTick??a.StartTick,effectTick=cast?.EffectTick??a.EffectTick,endTick=cast?.EndTick??a.EndTick,
                        statusDetails=lab.Battle.StatusEffects.Active.Where(s=>s.TargetId==u.UnitInstanceId).Select(s=>new CombatStatusView{
                            definition=s.Definition.Id,startTick=s.StartTick,endTick=s.ExpireTick,behavior=(int)s.Definition.Behavior,crowdControl=(int)s.Definition.CrowdControl}).ToArray()};
                    local.ShowCombat(lab.Battle,u,a,Vector2.zero);
                    remote.ShowPlayback(snapshot,lab.Battle.CurrentTick,30,Vector2.zero,1.5f);
                    Assert.That(remote.CharacterImage.sprite,Is.SameAs(local.CharacterImage.sprite),species+" tick "+lab.Battle.CurrentTick);
                    lab.Step();
                }
                Assert.That(castObserved,Is.True,"skill never started");
            }finally{UnityEngine.Object.DestroyImmediate(one);UnityEngine.Object.DestroyImmediate(two);}
        }
    }
}
#endif
