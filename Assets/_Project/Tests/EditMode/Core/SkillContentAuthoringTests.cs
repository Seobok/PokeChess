#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using PokeChess.Content;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;
namespace PokeChess.Core.Tests
{
    public sealed class SkillContentAuthoringTests
    {
        private static RosterData Roster=>Resources.Load<RosterData>("GameRoster");
        public static IEnumerable EveryPokemonAndRank()
        {
            foreach(var p in Roster.Pokemon)foreach(var rank in new[]{UnitRank.One,UnitRank.Two,UnitRank.Three})
                yield return new TestCaseData(p.Id,rank).SetName("Skill_"+p.Id+"_"+(int)rank);
        }
        private sealed class OnlyCaster:SkillCombatBehaviorPolicy
        {
            public OnlyCaster(SkillCatalog catalog):base(catalog){}
            public override bool CanAttack(BattleState b,UnitCombatState u)=>false;
            public override bool CanMove(BattleState b,UnitCombatState u)=>false;
            public override bool TryGetSkillDefinition(BattleState b,UnitCombatState u,out SkillDefinition s)
            {if(u.UnitInstanceId=="a")return base.TryGetSkillDefinition(b,u,out s);s=null;return false;}
        }
        [TestCase("alakazam",5)] [TestCase("dragonite",5)] [TestCase("porygon",5)] [TestCase("articuno",5)]
        [TestCase("pikachu",4)] [TestCase("raichu",4)] [TestCase("magneton",4)] [TestCase("seadra",4)]
        [TestCase("butterfree",4)] [TestCase("kadabra",4)] [TestCase("zapdos",4)] [TestCase("mewtwo",4)]
        [TestCase("pidgey",3)]
        public void RangeRevisionCastsAtLastAttackCell(string id,int range)
        {
            var c = new PokemonCatalog(Roster.Pokemon.Select(p=>p.ToCore()).Concat(new[]{
                new PokemonDefinition("dummy","Dummy",1,new PokemonStats(1000000,0,0,.1f,0,0,1,1,0,0,0),"test","none")}));
            var skills = Roster.CreateSkills();
            var statuses = Roster.CreateStatuses();
            foreach (var rank in new[]{UnitRank.One,UnitRank.Two,UnitRank.Three})
            {
                var b = BattleStateFactory.Create("reach",1,123,30,c,new[]{
                    new BattleUnitSetup(c.CreateUnit("a",id,"p1",rank,0,UnitPlacement.Unplaced),1,new BoardPosition(0,3)),
                    new BattleUnitSetup(c.CreateUnit("d","dummy","p2",UnitRank.One,0,UnitPlacement.Unplaced),2,new BoardPosition(range,3))});
                var caster = b.Units.Single(u=>u.UnitInstanceId=="a");
                var enemy = b.Units.Single(u=>u.UnitInstanceId=="d");
                Assert.That(caster.Stats.AttackRange,Is.EqualTo(range));
                caster.SetVitals(caster.Stats.MaxHP,caster.Stats.MaxEnergy);
                var sim = new BattleSimulation(b,new OnlyCaster(skills),statusCatalog:statuses);
                sim.Step();
                Assert.That(sim.GetRuntime("a").SkillCast,Is.Not.Null,id+"/"+rank);
                for(int i=0;i<120;i++) sim.Step();
                if(id!="butterfree") Assert.That(enemy.CurrentHP,Is.LessThan(enemy.Stats.MaxHP),id+"/"+rank);
            }
        }

        [TestCaseSource(nameof(EveryPokemonAndRank))]
        public void EveryAuthoredSkillCastsAtEveryRankWithoutInvalidParticipants(string id,UnitRank rank)
        {
            var definitions=Roster.Pokemon.Select(p=>p.ToCore()).Concat(new[]{new PokemonDefinition("dummy","Dummy",1,
                new PokemonStats(1000000,0,0,.1f,0,0,1,1,0,0,0),"test","none")});
            var c=new PokemonCatalog(definitions);var a=c.CreateUnit("a",id,"p1",rank,0,UnitPlacement.Unplaced);
            var positions=new[]{new BoardPosition(2,3),new BoardPosition(3,3),new BoardPosition(4,3),new BoardPosition(4,4),new BoardPosition(1,2),new BoardPosition(2,2)};
            var units=new[]{a}.Concat(Enumerable.Range(1,5).Select(i=>c.CreateUnit("d"+i,"dummy",i<4?"p2":"p1",UnitRank.One,0,UnitPlacement.Unplaced))).ToArray();
            var b=BattleStateFactory.Create("skill-"+id+"-"+rank,1,123,30,c,units.Select((u,i)=>new BattleUnitSetup(u,i==0||i>=4?1:2,positions[i])));
            var caster=b.Units.Single(u=>u.UnitInstanceId=="a");caster.SetVitals(caster.Stats.MaxHP*.8f,caster.Stats.MaxEnergy);
            var sim=new BattleSimulation(b,new OnlyCaster(Roster.CreateSkills()),statusCatalog:Roster.CreateStatuses());
            Assert.DoesNotThrow(()=>{for(int i=0;i<240&&b.Result==BattleResult.InProgress;i++)sim.Step();},id+"/"+rank);
            Assert.That(sim.GetRuntime("a").SkillCast,Is.Not.Null,id+": never started");
            Assert.That(sim.GetRuntime("a").SkillCast.EffectApplied,Is.True,id+": no effect executed");
        }
        private static BattleState HardenBattle(string species, UnitRank rank)
        {
            var catalog=GameContent.CreateCatalog();
            var setup=new[]{species,"ekans","pidgey"}.Select((id,i)=>new BattleUnitSetup(
                catalog.CreateUnit("u"+i,id,i==2?"p2":"p1",i==0?rank:UnitRank.One,0,UnitPlacement.Unplaced),
                i==2?2:1,new BoardPosition(2+i,3)));
            var battle=BattleStateFactory.Create("harden",1,123,30,catalog,setup);
            battle.StatusEffects.UseCatalog(Roster.CreateStatuses());
            battle.Synergies.Initialize();
            return battle;
        }

        [TestCase("metapod",1,0,6)]
        [TestCase("metapod",2,0,8)]
        [TestCase("metapod",3,0,10)]
        [TestCase("kakuna",1,0,6)]
        [TestCase("kakuna",2,100,12)]
        [TestCase("kakuna",3,200,15)]
        [TestCase("clefairy",1,25,7)]
        public void HardenReflectsBeforeMitigationAndOnlyDisruptorsWeaken(string species,int stars,int ap,int expected)
        {
            var rank=(UnitRank)stars;
            var b=HardenBattle(species,rank);
            if(species=="clefairy") Assert.That(Roster.FindSkill("skill-clefairy").VariantIds,Does.Contain("skill-metapod"));
            var skill=Roster.FindSkill("skill-"+(species=="clefairy"?"metapod":species)).ToCore(rank);
            if(ap>0) b.StatusEffects.Apply(new StatusEffectDefinition("ap",8,StatusTargetTeam.Ally,
                modifiers:new[]{new StatModifierDefinition(CombatStat.SpellPower,StatModifierType.Flat,ap)}),"u0","u0");
            b.StatusEffects.Apply(skill.Effects.Single().ResolveStatusId(rank),"u0","u0");
            var enemy=b.Units.Single(u=>u.UnitInstanceId=="u2");
            float attack=enemy.EffectiveStats.Attack;
            var hit=new DamageProcessor().Apply(b,new DamageRequest("u2","u0",100,DamageType.Physical,isBasicAttack:true));
            Assert.That(hit.AppliedDamage,Is.LessThan(100));
            var counter=b.DamageResultsThisTick.Single(r=>r.Request.Origin==DamageOrigin.Reflection);
            Assert.That(counter.AppliedDamage,Is.EqualTo(expected));
            Assert.That(counter.Request.Type,Is.EqualTo(DamageType.True));
            Assert.That(counter.Request.IsBasicAttack || counter.Request.CanCrit,Is.False);
            Assert.That(enemy.EffectiveStats.Attack,Is.EqualTo(attack*(species=="metapod"?.92f:1)).Within(.01f));
        }

        [Test] public void HardenDoesNotGrantExtraEnergyOrTriggerAnAttack()
        {
            var b=HardenBattle("kakuna",UnitRank.One);
            b.StatusEffects.Apply("status-kakuna-r1-s0","u0","u0");
            var enemy=b.Units.Single(u=>u.UnitInstanceId=="u2");
            enemy.SetVitals(enemy.Stats.MaxHP,0);
            var defender=b.Units.Single(u=>u.UnitInstanceId=="u0");
            defender.SetVitals(defender.Stats.MaxHP,0);
            var hit=new DamageProcessor().Apply(b,new DamageRequest("u2","u0",100,DamageType.Physical,isBasicAttack:true));
            Assert.That(enemy.CurrentEnergy,Is.EqualTo(10));
            Assert.That(defender.CurrentEnergy,Is.EqualTo(1+hit.PostMitigationDamage*.07f).Within(.001));
            Assert.That(b.Synergies.DuelistStacks(defender),Is.Zero);
        }

        [Test] public void HardenSnapshotsSpellPowerRefreshesAndExpires()
        {
            var b=HardenBattle("metapod",UnitRank.One);
            var s=b.StatusEffects;
            s.Apply("status-metapod-r1-s0","u0","u0");
            s.Apply(new StatusEffectDefinition("ap",8,StatusTargetTeam.Ally,
                modifiers:new[]{new StatModifierDefinition(CombatStat.SpellPower,StatModifierType.Flat,100)}),"u0","u0");
            var unit=b.Units.Single(u=>u.UnitInstanceId=="u0");
            Assert.That(s.HardenReflection(unit),Is.EqualTo(.06f).Within(.00001));
            b.CurrentTick=20;
            s.Apply("status-metapod-r1-s0","u0","u0");
            Assert.That(s.HardenReflection(unit),Is.EqualTo(.10f).Within(.00001));
            b.CurrentTick=140;
            Assert.That(s.HardenReflection(unit),Is.Zero);
        }

        [Test] public void HardenIgnoresIndirectDamageAndNeverReflectsReflection()
        {
            var b=HardenBattle("metapod",UnitRank.One);
            foreach(var id in new[]{"u0","u2"}) b.StatusEffects.Apply("status-metapod-r1-s0",id,id);
            var processor=new DamageProcessor();
            foreach(var origin in new[]{DamageOrigin.Item,DamageOrigin.Debuff,DamageOrigin.Periodic,DamageOrigin.Reflection,DamageOrigin.Synergy})
                processor.Apply(b,new DamageRequest("u2","u0",10,DamageType.Magic,origin:origin));
            Assert.That(b.DamageResultsThisTick.Count,Is.EqualTo(5));
            Assert.That(b.Synergies.EventsThisTick.Any(e=>e.Detail=="WEAKEN"),Is.False);
            processor.Apply(b,new DamageRequest("u2","u0",100,DamageType.Magic,
                skillPolicy:new SkillDamagePolicy(null,false,0,1000,7)));
            Assert.That(b.DamageResultsThisTick.Count,Is.EqualTo(7));
            Assert.That(b.DamageResultsThisTick.Last().AppliedDamage,Is.EqualTo(6));
            Assert.That(b.Synergies.EventsThisTick.Count(e=>e.Detail=="WEAKEN"),Is.EqualTo(1));
        }

        [Test] public void RegisteredContentValidatesWithoutAnExternalNumericSource()
        {
            Assert.DoesNotThrow(()=>Roster.Validate());
            Assert.That(Roster.Pokemon.Length,Is.EqualTo(109));
            foreach(var p in Roster.Pokemon)
            {
                Assert.That(p.LocalizedName,Is.Not.Empty,p.Id);Assert.That(p.Skill.DisplayName,Is.Not.Empty,p.Id);
                Assert.That(p.RankHP.Length,Is.EqualTo(3),p.Id);Assert.That(p.RankAttack.Length,Is.EqualTo(3),p.Id);
            }
            Assert.That(Roster.Pokemon.Any(p=>p.Id=="eevee"),Is.False);
            Assert.That(Roster.Pokemon.Single(p=>p.Id=="nidoran-f").Evolutions.Single().Target.Id,Is.EqualTo("nidorina"));
        }
        [TestCase(77, 100, 95)]
        [TestCase(100.1f, 100, 114.95f)]
        [TestCase(77, 150, 109.25f)]
        [TestCase(100.1f, 150, 129.2f)]
        public void WeedleMixedDamageUsesSameRankBaseline(float attack,float ap,float expected)
        {
            var effect = Roster.FindSkill("skill-weedle").ToCore(UnitRank.Three).Effects.First(e => e.IsDamage);
            Assert.That(effect.ResolveValue(UnitRank.Three,ap,attack,77), Is.EqualTo(expected).Within(.001f));
        }

        [Test] public void ExtremeThreeStarValuesAreAuthoredLiterally()
        {
            var snorlax=Roster.CreateStatuses().Get(Roster.FindSkill("skill-snorlax").ToCore(UnitRank.Three).Effects.Single(e => e.Type == SkillEffectType.ApplyStatus).ResolveStatusId(UnitRank.Three));
            Assert.That(snorlax.RecoveryFraction,Is.EqualTo(4));Assert.That(snorlax.RestReduction,Is.EqualTo(.99f));Assert.That(snorlax.ReflectionMultiplier,Is.EqualTo(9.99f));
            var lapras=Roster.FindSkill("skill-lapras").ToCore(UnitRank.Three);Assert.That(lapras.Effects[0].RankValues[2],Is.EqualTo(4000f).Within(.0001));
            Assert.That(Roster.CreateStatuses().Get(lapras.Effects[1].ResolveStatusId(UnitRank.Three)).Duration,Is.EqualTo(99));
        }
    }
}
#endif
