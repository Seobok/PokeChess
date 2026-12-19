using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Tests
{
    public sealed class EmblemCombatTests
    {
        BattleState b;
        UnitCombatState user, enemy;
        readonly DamageProcessor damage = new DamageProcessor();

        void Equip(params string[] origins)
        {
            var stats = new PokemonStats(1000,100,100,1,0,0,1,2,100,0,.25f);
            var catalog = new PokemonCatalog(new[]{
                new PokemonDefinition("test-user","User",1,stats,"role","skill"),
                new PokemonDefinition("test-fire","Fire",1,stats,"role","skill",traitIds:new[]{SynergyTraits.Flame}),
                new PokemonDefinition("test-ally","Ally",1,stats,"role","skill",traitIds:new[]{SynergyTraits.Flame,SynergyTraits.Mystic}),
                new PokemonDefinition("test-enemy","Enemy",1,stats,"role","skill")
            });
            var gear=origins.Select((o,i)=>$"item:emblem-{o}:{i}:p1").ToArray();
            BattleUnitSetup Unit(string id,string def,int team,int col,string[] items=null) =>
                new BattleUnitSetup(catalog.CreateUnit(id,"test-"+def,"p"+team,UnitRank.One,0,UnitPlacement.Unplaced,items),
                    team,new BoardPosition(col,0));
            b=BattleStateFactory.Create("stones",1,42,30,catalog,new[]{
                Unit("user","user",1,1,gear), Unit("ally","ally",1,0),
                Unit("enemy","enemy",2,2), Unit("far","enemy",2,5), Unit("fire","fire",1,6)
            });
            user=b.Units.Single(u=>u.UnitInstanceId=="user");
            enemy=b.Units.Single(u=>u.UnitInstanceId=="enemy");
            b.Synergies.Initialize();
        }

        DamageResult Attack(float amount=1,bool basic=true) =>
            damage.Apply(b,new DamageRequest("user","enemy",amount,DamageType.Physical,isBasicAttack:basic));

        [Test] public void AllRecipesInheritComponentStatsAndDescribePassives()
        {
            foreach(var origin in SynergyTraits.Origins)
            {
                var item=ItemCatalog.Get("emblem-"+origin);
                Assert.AreEqual(ItemCatalog.Get(item.SecondComponent).BasicEffect,item.BasicEffect);
                Assert.AreEqual(item,ItemCatalog.Recipe(ItemCatalog.Everstone,item.SecondComponent));
                StringAssert.Contains(SynergyTraits.Name(origin),item.AdditionalEffect);
                StringAssert.Contains("·",item.AdditionalEffect);
            }
        }

        [Test] public void BurnRefreshPreservesPulseAndOnlyRepeatHitsDealBonus()
        {
            Equip("flame");
            Attack();
            Assert.AreEqual(999,enemy.CurrentHP);
            b.CurrentTick=15;
            Attack();
            var burn=b.StatusEffects.Active.Single(e=>e.Definition.Behavior==StatusBehavior.Burn);
            Assert.AreEqual(1,burn.StackCount);
            Assert.AreEqual(105,burn.ExpireTick);
            Assert.AreEqual(30,burn.NextTick);
            Assert.AreEqual(976,enemy.CurrentHP);
            Assert.AreEqual(.75f,b.StatusEffects.HealingMultiplier(enemy));
            b.CurrentTick=30;b.StatusEffects.Advance();
            Assert.AreEqual(951,enemy.CurrentHP);
            Assert.AreEqual(DamageType.True,b.DamageResultsThisTick.Last().Request.Type);
        }

        [Test] public void ExistingSkillBurnEnablesFirstHitBonus()
        {
            Equip("flame");
            b.StatusEffects.Apply(new StatusEffectDefinition("skill-burn",5,behavior:StatusBehavior.Burn),"ally","enemy");
            Attack();
            Assert.AreEqual(977,enemy.CurrentHP);
            var burn=b.StatusEffects.Active.Single(e=>e.Definition.Behavior==StatusBehavior.Burn);
            Assert.AreEqual(150,burn.ExpireTick);
            Assert.AreEqual("ally",burn.SourceId);
            Assert.AreEqual("skill-burn",burn.Definition.Id);
        }

        [Test] public void FlameThreeSpreadsWhenBonusDamageFinishesBurningEnemy()
        {
            Equip("flame");
            Assert.AreEqual(3,b.Synergies.TeamTier(1,SynergyTraits.Flame));
            damage.Apply(b,new DamageRequest("user","enemy",1,DamageType.Magic,
                skillPolicy:new SkillDamagePolicy(null,false,0,1000,1)));
            Assert.AreEqual(1,b.Synergies.FireTiles.Count);
            Attack();
            enemy.SetVitals(15,0);
            Attack();
            Assert.Zero(enemy.CurrentHP);
            Assert.AreEqual(2,b.Synergies.FireTiles.Count);
        }

        [Test] public void TorrentScalesWithRemainingShieldWithoutConsumingIt()
        {
            Equip("torrent");
            user.SetShield(200);
            Assert.AreEqual(1.25f,user.EffectiveStats.AttackSpeed);
            Attack();
            Assert.AreEqual(979,enemy.CurrentHP);
            Assert.AreEqual(200,user.CurrentShield);
            user.SetShield(0);
            Assert.AreEqual(1,user.EffectiveStats.AttackSpeed);
        }

        [Test] public void StormOnlyRefundsCompletedCastAndStrikesNearestOnce()
        {
            Equip("storm");
            b.Items.OnCastStarted(user,1);
            b.Items.OnSkillEffect(user);
            Assert.Zero(user.CurrentEnergy);
            b.Items.OnSkillCompleted(user);
            b.Items.OnSkillCompleted(user);
            Assert.AreEqual(15,user.CurrentEnergy,.001f);
            Assert.AreEqual(923,enemy.CurrentHP);
            Assert.AreEqual(1000,b.Units.Single(u=>u.UnitInstanceId=="far").CurrentHP);
        }

        [Test] public void GrowthExcludesOverhealAndDoesNotCountItsOwnHealth()
        {
            Equip("nature");
            Assert.Zero(b.Healing.Apply(user,1000));
            user.SetVitals(500,0);
            Assert.AreEqual(230,b.Healing.Apply(user,230));
            Assert.AreEqual(1219,user.Stats.MaxHP,.01f);
            Assert.AreEqual(799,user.CurrentHP,.01f);
            b.Healing.Apply(user,50);
            Assert.AreEqual(1219,user.Stats.MaxHP,.01f);
            user.SetVitals(1,0);
            b.Healing.Apply(user,5000);
            Assert.AreEqual(1495,user.Stats.MaxHP,.01f);
            Assert.AreEqual(user.Stats.MaxHP,user.CurrentHP);
        }

        [Test] public void EarthIgnoresReflectionsAndHitsOnlyNeighbors()
        {
            Equip("earth");
            void Hit(DamageOrigin origin) => damage.Apply(b,new DamageRequest("enemy","user",1,DamageType.Physical,origin:origin));
            Hit(DamageOrigin.Reflection);
            for(int i=0;i<4;i++)Hit(DamageOrigin.Direct);
            Assert.AreEqual(1000,enemy.CurrentHP);
            Hit(DamageOrigin.Direct);
            Assert.AreEqual(984,enemy.CurrentHP);
            Assert.AreEqual(1000,b.Units.Single(u=>u.UnitInstanceId=="far").CurrentHP);
        }

        [Test] public void ToxicityCapsAndTicksSeparatelyFromBurn()
        {
            Equip("venom","flame");
            for(int i=0;i<6;i++)Attack(basic:i==0);
            var toxic=b.StatusEffects.Active.Single(e=>e.Definition.Behavior==StatusBehavior.Toxicity);
            Assert.AreEqual(5,toxic.StackCount);
            Assert.AreEqual(.525f,b.StatusEffects.HealingMultiplier(enemy),.001f);
            b.CurrentTick=30;b.StatusEffects.Advance();
            Assert.AreEqual(939,enemy.CurrentHP);
            b.CurrentTick=150;b.StatusEffects.Advance();
            Assert.AreEqual(1,b.StatusEffects.HealingMultiplier(enemy));
            Assert.AreEqual(769,enemy.CurrentHP);
        }

        [Test] public void MysticCountsActiveOriginsOnce()
        {
            Equip("mystic");
            Assert.AreEqual(110,user.EffectiveStats.Attack,.001f);
            Assert.AreEqual(110,user.EffectiveStats.SpellPower,.001f);
            Assert.AreEqual(1.166f,user.EffectiveStats.AttackSpeed,.001f);
        }

        [Test] public void AdversityUsesHealthBeforeEachHitAndFallsWithRecovery()
        {
            Equip("adversity");
            user.SetVitals(100,0);
            Assert.AreEqual(132,Attack(100).AppliedDamage);
            Assert.AreEqual(121.12f,user.CurrentHP,.01f);
            user.SetVitals(1000,0);
            Assert.AreEqual(100,Attack(100).AppliedDamage);
        }
    }
}
