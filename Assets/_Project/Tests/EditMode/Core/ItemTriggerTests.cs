using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Tests
{
    public sealed class ItemTriggerTests
    {
        private BattleState battle;
        private UnitCombatState user, enemy;
        private readonly DamageProcessor processor = new DamageProcessor();

        private void Equip(params string[] items)
        {
            var catalog = new PokemonCatalog(new[] { new PokemonDefinition("bulbasaur","Test",1,
                new PokemonStats(1000,100,0,1,0,0,1,2,100,0,.25f),"role","skill") });
            var gear = items.Select((item,i)=>$"item:crafted-{item}:{i}:p1").ToArray();
            battle = BattleStateFactory.Create("gear",1,123,30,catalog,new[] {
                new BattleUnitSetup(catalog.CreateUnit("a","bulbasaur","p1",UnitRank.One,0,UnitPlacement.Unplaced,gear),1,new BoardPosition(0,0)),
                new BattleUnitSetup(catalog.CreateUnit("b","bulbasaur","p2",UnitRank.One,0,UnitPlacement.Unplaced),2,new BoardPosition(1,0))
            });
            user = battle.Units.Single(u=>u.TeamId==1);
            enemy = battle.Units.Single(u=>u.TeamId==2);
        }

        [Test] public void WiseGlassesTrackLiveArmorAndRestoreAfterRemoval()
        {
            Equip("wise-glasses");
            Assert.AreEqual(19.5f, user.EffectiveStats.SpellPower, .001f);
            var buff = battle.StatusEffects.Apply(new StatusEffectDefinition("armor-up", 3, StatusTargetTeam.Ally,
                modifiers:new[]{new StatModifierDefinition(CombatStat.Armor,StatModifierType.Flat,20)}),"a","a");
            Assert.AreEqual(25.5f, user.EffectiveStats.SpellPower, .001f);
            battle.StatusEffects.Remove(buff.InstanceId);
            Assert.AreEqual(19.5f, user.EffectiveStats.SpellPower, .001f);
            battle.StatusEffects.Apply(new StatusEffectDefinition("armor-down", 3,
                modifiers:new[]{new StatModifierDefinition(CombatStat.Armor,StatModifierType.Flat,-50)}),"b","a");
            Assert.AreEqual(15f, user.EffectiveStats.SpellPower, .001f);
        }

        [Test] public void WiseGlassesCapEachCopyAtThirty()
        {
            Equip("wise-glasses","wise-glasses");
            Assert.AreEqual(48f, user.EffectiveStats.SpellPower, .001f);
            battle.StatusEffects.Apply(new StatusEffectDefinition("armor-up", 3, StatusTargetTeam.Ally,
                modifiers:new[]{new StatModifierDefinition(CombatStat.Armor,StatModifierType.Flat,200)}),"a","a");
            Assert.AreEqual(90f, user.EffectiveStats.SpellPower, .001f);
        }

        private DamageResult Attack() => processor.Apply(battle,
            new DamageRequest("a","b",1,DamageType.Physical,isBasicAttack:true));
        private void Receive(int count,DamageOrigin origin=DamageOrigin.Direct)
        {
            for(int i=0;i<count;i++)
                processor.Apply(battle,new DamageRequest("b","a",1,DamageType.Magic,origin:origin));
        }

        [Test] public void GlovesStackIndependentlyAndRefreshWithoutReamplifying()
        {
            Equip("punching-glove","punching-glove","light-clay");
            for(int i=0;i<6;i++) Attack();
            Assert.AreEqual(user.Stats.MaxHP*.25f,user.CurrentShield,.01f);
            battle.CurrentTick=119;
            for(int i=0;i<12;i++) Attack();
            Assert.AreEqual(user.Stats.MaxHP*.5f,user.CurrentShield,.01f);
            battle.CurrentTick=239;
            Assert.Zero(user.CurrentShield);
        }

        [Test] public void FocusBandCountsShieldHitsAndStoresThreeCrits()
        {
            Equip("focus-band");
            Receive(4,DamageOrigin.Periodic);
            Assert.Zero(user.CurrentShield);
            Receive(4);
            Assert.AreEqual(40,user.CurrentShield,.01f);
            Receive(4);
            Assert.AreEqual(76,user.CurrentShield,.01f);
            Receive(20);
            Assert.AreEqual(200,user.CurrentShield,.01f);
            for(int i=0;i<3;i++) Assert.IsTrue(Attack().IsCritical);
            Assert.IsFalse(battle.Items.HasGuaranteedBasicCritical(user));
        }

        [Test] public void MagicHitsStackBandAndOrbAndRefreshBothTimers()
        {
            Equip("muscle-band","adrenaline-orb");
            Receive(8);
            Assert.AreEqual(1.4f,battle.Items.AttackSpeedMultiplier(user),.001f);
            battle.CurrentTick=119;
            Receive(1);
            Attack();
            float Extra() => battle.DamageResultsThisTick.Last(r=>r.Request.Origin==DamageOrigin.Item).Request.RawDamage;
            Assert.AreEqual(user.EffectiveStats.Attack*.32f,Extra(),.001f);
            battle.CurrentTick=239;
            Attack();
            Assert.AreEqual(user.EffectiveStats.Attack*.12f,Extra(),.001f);
            Assert.AreEqual(1.4f,battle.Items.AttackSpeedMultiplier(user),.001f);
            battle.CurrentTick=269;
            Assert.AreEqual(1,battle.Items.AttackSpeedMultiplier(user));
        }

        [Test] public void ClearAmuletCritChargesFeedBeltExposure()
        {
            Equip("clear-amulet","expert-belt");
            for(int i=0;i<5;i++) battle.Items.OnSkillEffect(user);
            battle.CurrentTick=300;
            for(int i=1;i<=3;i++)
            {
                Assert.IsTrue(Attack().IsCritical);
                Assert.AreEqual(1+.04f*i,battle.Items.ExposureMultiplier(enemy),.001f);
            }
            Assert.IsFalse(battle.Items.HasGuaranteedBasicCritical(user));
            battle.CurrentTick=419;
            for(int i=0;i<3;i++) { battle.Items.OnSkillEffect(user); Attack(); }
            Assert.AreEqual(1.2f,battle.Items.ExposureMultiplier(enemy),.001f);
            battle.CurrentTick=539;
            Assert.AreEqual(1,battle.Items.ExposureMultiplier(enemy));
        }

        [Test] public void CloakStartsWithOneAndOnlyCastsRechargeIt()
        {
            Equip("covert-cloak");
            var stun=new StatusEffectDefinition("test-stun",1,crowdControl:CrowdControlKind.Stun);
            bool Block() => battle.Items.PreventEnemyStatus(enemy,user,stun);
            Assert.IsTrue(Block());
            battle.CurrentTick=600;
            Assert.IsFalse(Block());
            for(int i=0;i<3;i++) battle.Items.OnSkillEffect(user);
            Assert.IsTrue(Block());
            Assert.IsTrue(Block());
            Assert.IsFalse(Block());
            Assert.IsFalse(battle.Items.HasStatusBlockCharge(user));
        }

        [Test] public void RootHealsThreePercentPerCastAndScarfPaysEveryHit()
        {
            Equip("big-root","choice-scarf");
            user.SetVitals(500,0);
            for(int i=0;i<3;i++) battle.Items.OnSkillEffect(user);
            Assert.AreEqual(500+user.Stats.MaxHP*.09f,user.CurrentHP,.01f);
            for(int i=0;i<4;i++) Attack();
            Assert.AreEqual(48,user.CurrentEnergy);
        }

        [Test] public void UpdatedEffectsAppearInDetailPanelWithoutCooldownSection()
        {
            foreach(var id in new[]{"punching-glove","muscle-band","expert-belt","focus-band","covert-cloak",
                "adrenaline-orb","clear-amulet","big-root","choice-scarf"})
            {
                var item=ItemCatalog.Get("crafted-"+id);
                Assert.AreEqual("없음",item.CooldownAbility,id);
                Assert.AreNotEqual("없음",item.AdditionalEffect,id);
                StringAssert.DoesNotContain("재발동",item.Description);
                StringAssert.DoesNotContain("초당 최대",item.Description);
            }
        }
    }
}
