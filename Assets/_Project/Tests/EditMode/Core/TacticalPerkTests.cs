using System;
using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Battle;
using PokeChess.Core.Board;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Tests
{
    public sealed class TacticalPerkTests
    {
        private static PokemonDefinition Def(string id, string trait = null, string next = null) =>
            new PokemonDefinition(id,id,1,new PokemonStats(1000,100,100,1,0,0,1,2,100,0,.2f,critChance:0),
                "test","test",traitIds:trait==null?null:new[]{trait},
                evolutions:next==null?null:new[]{new EvolutionOption(next,1)});
        private static PokemonCatalog Catalog() => new PokemonCatalog(new[]{
            Def("bulbasaur",SynergyTraits.Earth,"ivysaur"),Def("ivysaur",SynergyTraits.Earth,"venusaur"),
            Def("venusaur",SynergyTraits.Earth), Def("a",SynergyTraits.Earth), Def("b",SynergyTraits.Venom),
            Def("c",SynergyTraits.Venom),Def("d",SynergyTraits.Adversity),Def("e",SynergyTraits.Adversity),Def("lapras"),Def("enemy"),Def("plain0"),Def("plain1"),Def("plain2"),Def("plain3") });
        private static (MatchState match,PokemonCatalog catalog) Match(int round = 4)
        {
            var c=Catalog();var m=MatchStateFactory.CreateWithPool("perks",new[]{"p1","p2"},c,
                new[]{"bulbasaur","a","b","c","d","e","enemy"},matchSeed:123);
            m.TransitionTo(MatchPhase.Starting);m.TransitionTo(MatchPhase.Preparation);
            while(true)
            {
                foreach(var p in m.Players)new ShopSystem().RefreshForRound(m,p.PlayerId);
                if(m.RoundNumber>=round)break;
                m.TransitionTo(MatchPhase.Combat);m.TransitionTo(MatchPhase.Result);m.TransitionTo(MatchPhase.Preparation);
            }
            return(m,c);
        }
        private static void Choose(MatchState match,string id)
        {var p=match.GetPlayer("p1");p.Perks.SetOffers(match.RoundNumber,new[]{id});TacticalPerks.Choose(match,"p1",id,p.Perks.Revision);}
        private static BattleState Battle(string[] perks, BoardPosition[] positions, string[] definitions = null,
            int team = 1, string[] evolved = null, bool comeback = false)
        {
            var c=Catalog();definitions??=positions.Select((_,i)=>"plain"+i).ToArray();
            var entries=positions.Select((pos,i)=>new BattleUnitSetup(c.CreateUnit("u"+i,definitions[i],"p1",UnitRank.One,0,UnitPlacement.Unplaced),team,pos))
                .Concat(new[]{new BattleUnitSetup(c.CreateUnit("foe","enemy","p2",UnitRank.One,0,UnitPlacement.Unplaced),team==1?2:1,new BoardPosition(6,team==1?7:0))});
            var b=BattleStateFactory.Create("perks",4,44,30,c,entries);
            b.Tactics.Configure(team,new TacticalPerkBattleConfig(perks,evolved??Array.Empty<string>(),comeback));
            b.Synergies.Initialize();b.Tactics.Initialize();return b;
        }
        private static UnitCombatState U(BattleState battle,string id="u0") => battle.Units.First(u=>u.UnitInstanceId==id);

        [TestCase(4,false)] [TestCase(10,false)] [TestCase(16,false)]
        [TestCase(4,true)] [TestCase(10,true)] [TestCase(16,true)]
        public void SelectionPreparationLastsFortyFiveSecondsEvenAfterChoosing(int round,bool online)
        {
            var f=Match(round);
            foreach(var player in f.match.Players)
                SharedPoolSystem.RegisterUnit(f.match,f.catalog.CreateUnit("fighter-"+player.PlayerId,"bulbasaur",player.PlayerId,
                    UnitRank.One,0,UnitPlacement.OnBoard(new BoardPosition(2,0))),"bulbasaur");
            var rounds=new LocalRoundCoordinator(f.match,f.catalog);
            var clock=online ? new OnlineCombatRuntime(rounds,new HostCommandProcessor(f.match,f.catalog,rounds)).Clock
                : new RoundFlowController(rounds);
            Assert.That(clock.RemainingSeconds,Is.EqualTo(45));
            clock.AdvanceTime(10);
            foreach(var player in f.match.Players)
                TacticalPerks.Choose(f.match,player.PlayerId,player.Perks.Offers[0],player.Perks.Revision);
            clock.RefreshState();
            Assert.That(clock.RemainingSeconds,Is.EqualTo(35));
            clock.AdvanceTime(20);
            Assert.That(f.match.Phase,Is.EqualTo(MatchPhase.Preparation));
            Assert.That(clock.RemainingSeconds,Is.EqualTo(15));
            clock.AdvanceTime(14.999);
            Assert.That(f.match.Phase,Is.EqualTo(MatchPhase.Preparation));
            clock.AdvanceTime(.001);
            Assert.That(clock.Fault,Is.Null);
            Assert.That(f.match.Phase,Is.EqualTo(MatchPhase.Combat));
        }

        [Test] public void ExtraSelectionTimeIsConfigurableAndOtherRoundsKeepTheirDuration()
        {
            var rules=new RoundFlowRules();
            Assert.That(rules.PreparationDuration(5),Is.EqualTo(30));
            Assert.That(new RoundFlowRules(10,tacticalPerkExtraSeconds:5).PreparationDuration(4),Is.EqualTo(15));
            Assert.That(new RoundFlowRules(10,tacticalPerkExtraSeconds:0).PreparationDuration(4),Is.EqualTo(10));
        }

        [TestCase(-1)] [TestCase(double.NaN)] [TestCase(double.PositiveInfinity)] [TestCase(double.NegativeInfinity)]
        public void InvalidExtraSelectionTimeIsRejected(double value) =>
            Assert.Throws<ArgumentOutOfRangeException>(()=>new RoundFlowRules(tacticalPerkExtraSeconds:value));

        [Test] public void TierScheduleAndReplacementAreSharedAndConstrained()
        {
            var schedules = Enumerable.Range(1, 128).Select(seed =>
                new[] { 4, 10, 16 }.Select(round => TacticalPerks.TierForRound((ulong)seed, round)).ToArray()).ToArray();
            Assert.That(schedules.All(s => s.Distinct().Count() == 3), Is.True);
            Assert.That(schedules.Select(s => string.Join(",", s)).Distinct().Count(), Is.EqualTo(6));
            foreach (var group in TacticalPerks.All.GroupBy(p => p.Tier))
            {
                Assert.That(group.Count(), Is.EqualTo(10));
                Assert.That(group.Count(p => p.RequiredTrait != null), Is.EqualTo(2));
            }
            var fixture = Match();
            foreach (var player in fixture.match.Players) TacticalPerks.Prepare(fixture.match, player, fixture.catalog);
            var state = fixture.match.GetPlayer("p1").Perks;
            var old = state.Offers[0];
            var tier = TacticalPerks.Get(old).Tier;
            Assert.That(state.Offers.All(id => TacticalPerks.Get(id).RequiredTrait == null), Is.True);
            Assert.That(state.ReplacementPool.Count(id => TacticalPerks.Get(id).RequiredTrait != null), Is.EqualTo(2));
            TacticalPerks.ReplaceOffer(fixture.match, "p1", old, state.Revision);
            Assert.That(state.Offers, Does.Not.Contain(old));
            Assert.That(state.Offers.All(id => TacticalPerks.Get(id).Tier == tier), Is.True);
            Assert.That(fixture.match.GetPlayer("p2").Perks.Offers.All(id => TacticalPerks.Get(id).Tier == tier), Is.True);
            Assert.Throws<InvalidOperationException>(() =>
                TacticalPerks.ReplaceOffer(fixture.match, "p1", state.Offers[0], state.Revision));
        }

        [Test] public void OffersAreDeterministicUniqueFilteredAndRetrySafe()
        {
            var f=Match();var other=Match();var p=f.match.GetPlayer("p1");
            TacticalPerks.Prepare(f.match,p,f.catalog);TacticalPerks.Prepare(other.match,other.match.GetPlayer("p1"),other.catalog);
            Assert.That(p.Perks.Offers,Is.EqualTo(other.match.GetPlayer("p1").Perks.Offers));
            Assert.That(p.Perks.Offers.Distinct().Count(),Is.EqualTo(3));
            Assert.That(p.Perks.Offers.All(id=>TacticalPerks.Get(id).RequiredTrait==null),Is.True);
            long revision=p.Perks.Revision;TacticalPerks.Prepare(f.match,p,f.catalog);Assert.That(p.Perks.Revision,Is.EqualTo(revision));
            string id=p.Perks.Offers[0];TacticalPerks.Choose(f.match,"p1",id,revision);
            Assert.Throws<InvalidOperationException>(()=>TacticalPerks.Choose(f.match,"p1",id,revision));
        }
        [TestCase(4,true)] [TestCase(10,true)] [TestCase(16,true)] [TestCase(5,false)] [TestCase(6,false)] [TestCase(22,false)]
        public void SelectionSchedule(int round,bool expected) => Assert.That(TacticalPerks.IsSelectionRound(round),Is.EqualTo(expected));
        [Test] public void PartnersBuffOnlyIsolatedPairsAndExilesOnlyLonelyUnits()
        {
            var b=Battle(new[]{TacticalPerks.Partners,TacticalPerks.Exiles},new[]{new BoardPosition(0,0),new BoardPosition(1,0),new BoardPosition(5,2)});
            Assert.That(U(b).EffectiveStats.AttackSpeed,Is.EqualTo(1.08).Within(.001));
            Assert.That(U(b).EffectiveStats.Armor,Is.EqualTo(8));Assert.That(U(b).CurrentShield,Is.Zero);
            Assert.That(U(b,"u2").CurrentShield,Is.EqualTo(120));
            var crowded=Battle(new[]{TacticalPerks.Partners},new[]{new BoardPosition(0,0),new BoardPosition(1,0),new BoardPosition(2,0)});
            Assert.That(U(crowded).EffectiveStats.Armor,Is.Zero);
        }
        [TestCase(1)] [TestCase(2)] public void BackupUsesOwnBackRowsForBothTeams(int team)
        {
            int row=team==1?0:7;
            var b=Battle(new[]{TacticalPerks.Backup},Enumerable.Range(0,4).Select(i=>new BoardPosition(i,row)).ToArray(),team:team);
            Assert.That(U(b).EffectiveStats.AttackSpeed,Is.EqualTo(1.08).Within(.001));
        }
        [Test] public void RegularAndCelebrationRerollsDoNotConsumeMysticOrGold()
        {
            var f=Match();Choose(f.match,TacticalPerks.Regular);Choose(f.match,TacticalPerks.Celebration);var p=f.match.GetPlayer("p1");
            p.Synergy.FreeRerollRound=4;int gold=p.Gold;new ShopSystem().Reroll(f.match,"p1");
            Assert.That(p.Gold,Is.EqualTo(gold));Assert.That(p.Synergy.FreeRerollRound,Is.EqualTo(4));
            new LevelSystem().GrantXP(p,500);Assert.That(p.Perks.CelebrationGranted,Is.EqualTo(3));Assert.That(p.Perks.StoredRerolls,Is.EqualTo(4));
            new ShopSystem().Reroll(f.match,"p1");Assert.That(p.Perks.StoredRerolls,Is.EqualTo(3));Assert.That(p.Synergy.FreeRerollRound,Is.EqualTo(4));
        }
        [Test] public void RefitChangesOnlyEligibleInventoryOncePerPreparationAndChecksRevision()
        {
            var f=Match();Choose(f.match,TacticalPerks.Refit);var p=f.match.GetPlayer("p1");string item=p.ItemInventory.Single();
            p.AddInventoryItem("item:Everstone:keep:p1");
            Assert.Throws<InvalidOperationException>(()=>TacticalPerks.RefitItem(f.match,"p1",item,p.ItemRevision+1));
            TacticalPerks.RefitItem(f.match,"p1",item,p.ItemRevision);
            Assert.That(p.ItemInventory,Does.Contain("item:Everstone:keep:p1"));Assert.That(p.ItemInventory,Does.Not.Contain(item));
            Assert.That(ItemCatalog.DefinitionId(p.ItemInventory.First(x=>x!="item:Everstone:keep:p1")),Is.Not.EqualTo(ItemCatalog.DefinitionId(item)));
            Assert.Throws<InvalidOperationException>(()=>TacticalPerks.RefitItem(f.match,"p1",p.ItemInventory[0],p.ItemRevision));
        }
        [Test] public void EvolutionMomentAddsManaAndTimedShieldOnlyToMarkedIndividuals()
        {
            var b=Battle(new[]{TacticalPerks.Evolution},new[]{new BoardPosition(0,0),new BoardPosition(3,0)},evolved:new[]{"u0"});
            Assert.That(U(b).CurrentEnergy,Is.EqualTo(15));Assert.That(U(b).CurrentShield,Is.EqualTo(120));Assert.That(U(b,"u1").CurrentShield,Is.Zero);
            b.CurrentTick=240;Assert.That(U(b).CurrentShield,Is.Zero);
        }
        [Test] public void PatienceBuffEndsOnEvolutionWithoutCompoundingOnSecondEvolution()
        {
            var b=Battle(new[]{TacticalPerks.Patience},new[]{new BoardPosition(0,0)},new[]{"bulbasaur"});var u=U(b);
            Assert.That(u.Stats.MaxHP,Is.EqualTo(1180).Within(.01));Assert.That(u.EffectiveStats.Attack,Is.EqualTo(112).Within(.01));
            b.Tactics.OnEvolution(u);u.PersistentUnit.ApplyEvolution("ivysaur",1);u.ApplyEvolution(b.Catalog.Get("ivysaur"));
            Assert.That(u.Stats.MaxHP,Is.EqualTo(1000).Within(.01));Assert.That(u.EffectiveStats.Attack,Is.EqualTo(100));
            b.Tactics.OnEvolution(u);Assert.That(u.Stats.MaxHP,Is.EqualTo(1000).Within(.01));
        }
        [Test] public void EarthShelterTriggersOnceAndSurvivesMovingAway()
        {
            var b=Battle(new[]{TacticalPerks.Shelter},new[]{new BoardPosition(0,0),new BoardPosition(2,0)},new[]{"bulbasaur","a"});
            var u=b.Units.First(x=>x.TeamId==1&&b.Synergies.RockTiles(1).Any(p=>HexCoordinates.Distance(p,x.Position)==1));
            b.CurrentTick=181;b.Shields.BeginTick();u.SetVitals(350,0);b.Tactics.Advance();
            Assert.That(u.CurrentShield,Is.EqualTo(100));b.CurrentTick+=121;b.Shields.BeginTick();b.Tactics.Advance();Assert.That(u.CurrentShield,Is.Zero);
        }
        [Test] public void ResearchCountsUniqueOriginalEnemiesNotRepeatedApplicationsOrSummons()
        {
            var b=Battle(new[]{TacticalPerks.Research},new[]{new BoardPosition(0,0)});var foe=U(b,"foe");
            b.Tactics.Contaminate(U(b),foe);b.Tactics.Contaminate(U(b),foe);Assert.That(b.Tactics.ContaminatedCount(1),Is.EqualTo(1));
            foe.IsSynergySummon=true;b.Tactics.Contaminate(U(b),foe);Assert.That(b.Tactics.ContaminatedCount(1),Is.EqualTo(1));
        }
        [Test] public void ComebackFollowsCashoutEvenAfterChangingTeam()
        {
            var pos=new[]{new BoardPosition(0,0),new BoardPosition(3,0)};
            var b=Battle(new[]{TacticalPerks.Comeback},pos,new[]{"d","e"},comeback:true);
            Assert.That(U(b).CurrentShield,Is.EqualTo(200));
            Assert.That(U(b).CurrentEnergy,Is.EqualTo(15));
            var inactive=Battle(new[]{TacticalPerks.Comeback},pos,comeback:true);Assert.That(U(inactive).CurrentShield,Is.EqualTo(200));
        }
        [Test] public void HostChoiceIsIdempotentAndOwnerOffersArePrivate()
        {
            var f=Match();var rounds=new LocalRoundCoordinator(f.match,f.catalog);var host=new HostCommandProcessor(f.match,f.catalog,rounds);
            var state=host.Snapshot("p1");string id=state.perks.offers[0];
            var command=new MatchCommand {matchId=f.match.MatchId,playerId="p1",commandId="choose",round=4,phase=MatchPhase.Preparation,
                kind=MatchCommandKind.ChooseTacticalPerk,sequence=1,playerRevision=state.playerRevision,itemId=id,itemRevision=state.perks.revision};
            Assert.That(host.Process("p1",command).accepted,Is.True);Assert.That(host.Process("p1",command).accepted,Is.True);
            Assert.That(f.match.GetPlayer("p1").Perks.Selected.Count,Is.EqualTo(1));
            Assert.That(host.Snapshot("p2").perks.selected,Is.Empty);
        }
        [Test] public void SupplyAndResearchSettleOnceAndComebackArmsForNextBattle()
        {
            var f=Match();var p=f.match.GetPlayer("p1");
            p.Perks.Select(TacticalPerks.Supply);p.Perks.Select(TacticalPerks.Research);p.Perks.Select(TacticalPerks.Comeback);
            p.Perks.EmptyInventoryRound=4;
            p.Synergy.LastAdversitySettlement=new AdversitySettlement{round=4,resolveDelta=-3,gold=3};
            var entries=new[]{new BattleUnitSetup(f.catalog.CreateUnit("source","b","p1",UnitRank.One,0,UnitPlacement.Unplaced),1,new BoardPosition(0,0))}
                .Concat(new[] {
                    new BattleUnitSetup(f.catalog.CreateUnit("adversity1","d","p1",UnitRank.One,0,UnitPlacement.Unplaced),1,new BoardPosition(1,0)),
                    new BattleUnitSetup(f.catalog.CreateUnit("adversity2","e","p1",UnitRank.One,0,UnitPlacement.Unplaced),1,new BoardPosition(2,0))
                })
                .Concat(Enumerable.Range(0,4).Select(i=>new BattleUnitSetup(f.catalog.CreateUnit("target"+i,"enemy","p2",UnitRank.One,0,UnitPlacement.Unplaced),2,new BoardPosition(i,7))));
            var b=BattleStateFactory.Create("settle-perks",4,12,30,f.catalog,entries);
            var pair=new LocalPairBattle(new RoundPairing("p1","p2"),b,BattleResult.Draw);
            b.Synergies.Initialize();
            pair.Surrender("p1");
            foreach(var enemy in b.Units.Where(u=>u.TeamId==2))b.Tactics.Contaminate(U(b,"source"),enemy);
            var progress=new LevelSystem().PreviewXP(p,2);
            TacticalPerks.Settle(p,pair,4);TacticalPerks.Settle(p,pair,4);
            Assert.That(p.Level,Is.EqualTo(progress.LevelAfter));Assert.That(p.XP,Is.EqualTo(progress.XPAfter));
            Assert.That(p.Synergy.VenomSamples,Is.EqualTo(2));Assert.That(p.Perks.ComebackBattles,Is.EqualTo(2));
            TacticalPerks.Settle(p,pair,5);
            Assert.That(p.Perks.ComebackBattles,Is.EqualTo(1));
            TacticalPerks.Settle(p,pair,6);
            Assert.That(p.Perks.ComebackPending,Is.False);
        }
        [Test] public void SupplyDoesNotGrantXpWhenInventoryWasNotEmptyOrInWildBattle()
        {
            var f=Match();var p=f.match.GetPlayer("p1");p.Perks.Select(TacticalPerks.Supply);
            var pair=new LocalPairBattle(new RoundPairing("p1","p2"),null,BattleResult.Draw);
            TacticalPerks.Settle(p,pair,4);Assert.That(p.XP,Is.Zero);Assert.That(p.Level,Is.EqualTo(1));
            p.Perks.EmptyInventoryRound=5;
            var wild=new LocalPairBattle(new RoundPairing("p1","wild",isWild:true),null,BattleResult.Draw);
            TacticalPerks.Settle(p,wild,5);Assert.That(p.Level,Is.EqualTo(1));
        }
        [Test] public void EvolutionMarksAllCopiesAndShadowConfigurationIsDetached()
        {
            var f=Match(5);var p=f.match.GetPlayer("p1");p.Perks.Select(TacticalPerks.Evolution);
            foreach(int slot in new[]{0,1})SharedPoolSystem.RegisterUnit(f.match,f.catalog.CreateUnit("copy"+slot,"bulbasaur","p1",UnitRank.One,0,UnitPlacement.OnBench(slot)),"bulbasaur");
            EvolutionPointRules.GrantForPreparation(f.match,"p1");
            new EvolutionSystem(f.catalog).Evolve(f.match,"p1","copy0",p.EvolutionRevision,p.PlacementRevision);
            Assert.That(p.Perks.Evolved.Count,Is.EqualTo(2));
            var copy=TacticalPerkBattleConfig.Capture(p);p.Perks.Evolved.Clear();p.Perks.Select(TacticalPerks.Exiles);
            Assert.That(copy.Evolved.Length,Is.EqualTo(2));Assert.That(copy.Selected,Does.Not.Contain(TacticalPerks.Exiles));
        }
        [Test] public void ExpiringRerollRefreshesWithoutErasingStoredOrMysticRerolls()
        {
            var f=Match();Choose(f.match,TacticalPerks.Regular);var p=f.match.GetPlayer("p1");
            p.Perks.StoredRerolls=3;p.Synergy.FreeRerollRound=4;
            f.match.TransitionTo(MatchPhase.Combat);f.match.TransitionTo(MatchPhase.Result);f.match.TransitionTo(MatchPhase.Preparation);
            TacticalPerks.Prepare(f.match,p,f.catalog);Assert.That(p.Perks.RoundRerolls,Is.EqualTo(1));
            Assert.That(p.Perks.StoredRerolls,Is.EqualTo(3));Assert.That(p.Synergy.FreeRerollRound,Is.EqualTo(4));
        }
        [Test] public void PartnerBuffIsAppliedBeforeLaprasEmbarksItsPassenger()
        {
            var b=Battle(new[]{TacticalPerks.Partners},new[]{new BoardPosition(0,0),new BoardPosition(1,0)},new[]{"lapras","plain0"});
            Assert.That(U(b,"u1").IsEmbarked,Is.True);
            Assert.That(U(b).EffectiveStats.Armor,Is.EqualTo(8));
        }
        [Test] public void ThreePlayerMatchAutoSelectsAllThreePerksAndPreservesSharedPool()
        {
            var simulation=new LocalMatchSimulation(new LocalSimulationSettings(765,3,maxRounds:17,
                flowRules:new RoundFlowRules(.01,.01)),matchRules:new MatchRules(startingHP:1000));
            simulation.RunToEnd();
            Assert.That(simulation.Status,Is.EqualTo(SimulationStatus.RoundLimit),simulation.Error);
            foreach(var p in simulation.Match.Players)
            {
                Assert.That(p.Perks.Selected.Count,Is.EqualTo(3));
                Assert.That(p.Perks.Selected.Distinct().Count(),Is.EqualTo(3));
                Assert.That(p.Perks.Offers,Is.Empty);
            }
            simulation.Match.Pool.AssertConservation(simulation.Match);
        }
    }
}
