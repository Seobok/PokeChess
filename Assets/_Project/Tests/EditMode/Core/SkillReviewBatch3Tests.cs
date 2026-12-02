#if UNITY_EDITOR
using System;
using System.Collections;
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
    public sealed class SkillReviewBatch3Tests
    {
        [TestCase("aerodactyl",1,2,4,10)]
        [TestCase("dragonite",2,2,3,10)]
        [TestCase("golduck",1,2,3,9)]
        [TestCase("seadra",1,1,2,-1)]
        public void ChargeAndFireStayWithinReviewedRanges(string id,int chargeFrom,int chargeTo,int fireFrom,int fireTo)
        {
            var v=GameContent.FindPokemon(id).Visual;var a=PokemonAnimationLibrary.Load().Find(id,v.Skill);
            GameContent.CreateSkills().TryGet("skill-"+id+"-r1",out var skill);
            for(double tick=0;tick<24;tick+=.2) {
                int frame=a.FrameAt(SkillMotionTiming.Sample(a,v,skill,tick,0,12,24,30),false);
                Assert.That(frame,tick<12?Is.InRange(chargeFrom,chargeTo):Is.InRange(fireFrom,fireTo<0?a.FrameCount-1:fireTo),id+" tick "+tick);
            }
        }
        [TestCase("beedrill",1)] [TestCase("beedrill",2)] [TestCase("beedrill",3)]
        [TestCase("dodrio",1)] [TestCase("dodrio",2)] [TestCase("dodrio",3)]
        public void MultiHitMarkersAlignToActualStepTimes(string id,int rank)
        {
            var v=GameContent.FindPokemon(id).Visual;var a=PokemonAnimationLibrary.Load().Find(id,v.Skill);
            GameContent.CreateSkills().TryGet("skill-"+id+"-r"+rank,out var skill);
            long effect=BattleSimulation.ToTicks(skill.CastTime,30,false);
            var times=SkillMotionTiming.EffectTicks(skill,0,effect,30);
            Assert.That(times.Length,Is.EqualTo(v.SkillHitFrames.Length));
            for(int i=0;i<times.Length;i++)Assert.That(a.FrameAt(SkillMotionTiming.Sample(a,v,skill,times[i],0,effect,times.Last()+12,30)+.000000001,false),Is.EqualTo(v.SkillHitFrames[i]));
        }
        [TestCase("articuno",12,18)] [TestCase("porygon",0,4)]
        public void CroppedMotionsNeverShowExcludedFrames(string id,int first,int last)
        {
            var v=GameContent.FindPokemon(id).Visual;var a=PokemonAnimationLibrary.Load().Find(id,v.Skill);
            GameContent.CreateSkills().TryGet("skill-"+id+"-r1",out var skill);
            for(double tick=0;tick<=42;tick+=.1)Assert.That(a.FrameAt(SkillMotionTiming.Sample(a,v,skill,tick,0,12,42,30),false),Is.InRange(first,last));
        }
        [Test] public void BlastoiseHoldsFiringPose()
        {
            var v=GameContent.FindPokemon("blastoise").Visual;var a=PokemonAnimationLibrary.Load().Find("blastoise","Shoot");
            for(double tick=12;tick<24;tick+=.1)Assert.That(a.FrameAt(SkillMotionTiming.Sample(a,v,null,tick,0,12,24,30),false),Is.EqualTo(2));
        }
        [Test] public void DecorativeProjectilePoseAlignsToDepartureInsteadOfArrival()
        {
            var v=GameContent.FindPokemon("caterpie").Visual;var a=PokemonAnimationLibrary.Load().Find("caterpie",v.Skill);
            Assert.That(v.SkillPoseLeadSeconds,Is.GreaterThan(0));
            double departure=12-v.SkillPoseLeadSeconds*30;
            Assert.That(a.FrameAt(SkillMotionTiming.Sample(a,v,null,departure,0,12,24,30)+.000000001,false),Is.EqualTo(v.SkillHitFrame));
        }
        [Test] public void DisabledPresentationEntriesNoLongerMatchTheirGameplayStatuses()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<SkillVisualCatalog>("Assets/_Project/Data/SkillVisualCatalog.asset");
            foreach(string name in new[]{"PsychicDefenseBreak","AcidDefenseBreak","AcidDefenseDown","SurfAttackSpeedDown","SkullBashDefense"}) {
                var e=catalog.Entries.Single(x=>x.Name==name);Assert.That(e.Disabled,Is.True);
                foreach(var status in e.StatusIds)Assert.That(e.Matches(e.Trigger,null,status,-1,0),Is.False,name);
            }
        }
        [Test] public void MachampUsesPunchForBasicAttackAndHasNoSeparateSkillPose()
        {
            var v=GameContent.FindPokemon("machamp").Visual;Assert.That(v.Attack,Is.EqualTo("Punch"));Assert.That(v.Skill,Is.EqualTo("Idle"));
            Assert.That(PokemonAnimationLibrary.Load().Find("machamp","Punch"),Is.Not.Null);
        }
        public static IEnumerable RosterCases()
        {
            foreach(var p in GameContent.Roster.Pokemon)foreach(int rank in new[]{1,2,3})yield return new TestCaseData(p.Id,rank);
        }
        [TestCaseSource(nameof(RosterCases))]
        public void AuthoredSkillBodyRendersAndMatchesLocalSnapshotFrames(string species,int rank)
        {
            var lab=new EffectLabSession(GameContent.Roster);lab.ReplaceCaster(species);
            var authored=GameContent.FindPokemon(species).Skill;
            lab.SetRank(lab.CasterId,(PokeChess.Core.Pokemon.UnitRank)rank);
            lab.SelectSkill(authored.Ranked?authored.RankId(rank):authored.Id);lab.SetPreserveHealth(true);
            var one=new GameObject("local-batch3",typeof(RectTransform));var two=new GameObject("snapshot-batch3",typeof(RectTransform));
            try {
                var local=one.AddComponent<PokemonSpriteView>();local.Initialize(species,lab.CasterId);
                var remote=two.AddComponent<PokemonSpriteView>();remote.Initialize(species,lab.CasterId);
                if(lab.Unit(lab.CasterId).Stats.MaxEnergy>0)lab.Cast();
                for(int i=0;i<90;i++) {
                    var u=lab.Unit(lab.CasterId);var action=lab.Simulation.GetRuntime(lab.CasterId);var cast=action.SkillCast;
                    var snapshot=new CombatUnitView{id=u.UnitInstanceId,definitionId=u.DefinitionId,hp=u.CurrentHP,maxHP=u.Stats.MaxHP,
                        onBoard=u.IsOnBoard,action=u.ActionState,skillId=cast?.Definition.Id,castId=cast?.CastId??0,
                        startTick=cast?.StartTick??action.StartTick,effectTick=cast?.EffectTick??action.EffectTick,endTick=cast?.EndTick??action.EndTick,
                        statusDetails=lab.Battle.StatusEffects.Active.Where(s=>s.TargetId==u.UnitInstanceId).Select(s=>new CombatStatusView{
                            definition=s.Definition.Id,startTick=s.StartTick,endTick=s.ExpireTick,behavior=(int)s.Definition.Behavior,crowdControl=(int)s.Definition.CrowdControl}).ToArray()};
                    local.ShowCombat(lab.Battle,u,action,Vector2.zero);remote.ShowPlayback(snapshot,lab.Battle.CurrentTick,30,Vector2.zero,1.5f);
                    Assert.That(local.CharacterImage.sprite,Is.Not.Null);
                    Assert.That(remote.CharacterImage.sprite,Is.SameAs(local.CharacterImage.sprite),species+" / "+lab.Battle.CurrentTick);
                    lab.Step();
                }
            }finally{UnityEngine.Object.DestroyImmediate(one);UnityEngine.Object.DestroyImmediate(two);}
        }
    }
}
#endif
