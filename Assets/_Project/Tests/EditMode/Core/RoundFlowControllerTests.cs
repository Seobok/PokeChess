using System;
using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Tests
{
    public sealed class RoundFlowControllerTests
    {
        private PokemonCatalog catalog;
        private MatchState match;
        private LocalRoundCoordinator loop;
        private RoundFlowController flow;
        private PlayerState One => match.GetPlayer("p1");
        private PlayerState Two => match.GetPlayer("p2");

        [SetUp]
        public void Setup() => CreateFixture();

        private void CreateFixture(bool longBattle = false, bool initializeShops = true,int startingHP=60,bool wildRounds=false)
        {
            var stats = new PokemonStats(longBattle ? 100000 : 100, longBattle ? 1 : 20,
                0, 1, 0, 0, 1, 2, 0, 0, .25f);
            catalog = new PokemonCatalog(new[] { new PokemonDefinition("test", "Test", 1, stats, "role", "skill") });
            match = MatchStateFactory.CreateWithPool("clock", new[] { "p1", "p2" }, catalog, new[] { "test" }, rules:new MatchRules(startingHP:startingHP,enableWildRounds:wildRounds),matchSeed: 123);
            match.TransitionTo(MatchPhase.Starting);
            match.TransitionTo(MatchPhase.Preparation);
            if (initializeShops)
                foreach (var player in match.Players) new ShopSystem().RefreshForRound(match, player.PlayerId);
            loop = new LocalRoundCoordinator(match, catalog);
            flow = new RoundFlowController(loop, new RoundFlowRules(resultSeconds: 3));
        }

        private void Add(string id, string owner, UnitPlacement placement)
            => SharedPoolSystem.RegisterUnit(match, catalog.CreateUnit(id, "test", owner, UnitRank.One, 0, placement), "test");

        [Test]
        public void SharedDraftEightPlayersKeepFullTurnsAndCanPingAfterPicking()
        {
            var defs = LocalMatchSimulation.CreateFixtureDefinitions();
            var roster = new PokemonCatalog(defs);
            var game = MatchStateFactory.CreateWithPool("draft8",Enumerable.Range(1,8).Select(i=>"p"+i),
                roster,defs.Select(d=>d.Id),matchSeed:123);
            game.TransitionTo(MatchPhase.Starting);
            game.TransitionTo(MatchPhase.Preparation);
            foreach(var p in game.Players) new ShopSystem().RefreshForRound(game,p.PlayerId);
            var rounds = new LocalRoundCoordinator(game,roster);
            var clock = new RoundFlowController(rounds,new RoundFlowRules(resultSeconds:0));
            for(int i=0;i<5;i++) clock.AdvanceTime(clock.RemainingSeconds);
            Assert.That(game.Phase,Is.EqualTo(MatchPhase.SharedDraft));
            clock.AdvanceTime(9);
            var order=game.SharedDraft.order;
            Assert.That(order.Length,Is.EqualTo(8));
            for(int i=0;i<order.Length;i++)
            {
                string id=order[i];
                Assert.That(game.SharedDraft.currentPlayer,Is.EqualTo(id));
                Assert.That(game.SharedDraft.remainingSeconds,Is.EqualTo(7));
                Assert.That(rounds.PickSharedDraft(id,6,i),Is.True);
                Assert.That(rounds.PickSharedDraft(id,6,i+1),Is.False);
                Assert.That(rounds.PingSharedDraft(id,6,i),Is.False);
                Assert.That(rounds.PingSharedDraft(id,6,i+1),Is.True);
                if(i>0) Assert.That(rounds.PingSharedDraft(order[0],6,i+1),Is.True);
                Assert.That(game.SharedDraft.cards[i].pickedBy,Is.EqualTo(id));
                clock.AdvanceTime(6.75);
                Assert.That(game.SharedDraft.currentPlayer,Is.EqualTo(id));
                Assert.That(game.SharedDraft.remainingSeconds,Is.EqualTo(.25));
                clock.AdvanceTime(.25);
                Assert.That(game.GetPlayer(id).ItemInventory.Count,Is.EqualTo(1));
            }
            Assert.That(game.RoundNumber,Is.EqualTo(7));
            game.Pool.AssertConservation(game);
        }

        [Test]
        public void SharedDraftPingsRefreshAndExpireIndependently()
        {
            var host = new HostCommandProcessor(match, catalog, loop);
            var runtime = new OnlineCombatRuntime(loop, host, new RoundFlowRules(resultSeconds: 0));
            for (int round = 1; round <= 5; round++) runtime.Advance(runtime.Clock.RemainingSeconds);
            SharedDraftPing[] Pings() => host.PublicSnapshot().sharedDraft.cards.Single().pings;
            Assert.That(loop.PingSharedDraft("p1", 6, 0), Is.False);
            runtime.Advance(1);
            Assert.That(loop.PingSharedDraft("p1", 6, 0), Is.True);
            int sequence = Pings().Single().sequence;
            Assert.That(loop.PingSharedDraft("p2", 6, 0), Is.True);
            runtime.Advance(1);
            Assert.That(loop.PingSharedDraft("p1", 6, 0), Is.True);
            Assert.That(Pings().Length, Is.EqualTo(2));
            runtime.Advance(.5);
            var remaining = Pings().Single();
            Assert.That(remaining.playerId, Is.EqualTo("p1"));
            Assert.That(remaining.sequence, Is.GreaterThan(sequence));
            Assert.That(remaining.remainingSeconds, Is.EqualTo(1));
            runtime.Advance(1);
            Assert.That(Pings(), Is.Empty);
            Assert.That(match.SharedDraft.remainingSeconds, Is.EqualTo(5.5));
        }

        [Test]
        public void SharedDraftSkipsEconomyAndContinuesToNextBattle()
        {
            var host = new HostCommandProcessor(match, catalog, loop);
            var runtime = new OnlineCombatRuntime(loop, host, new RoundFlowRules(resultSeconds: 0));
            for (int round = 1; round <= 5; round++)
            {
                runtime.Advance(runtime.Clock.RemainingSeconds);
                Assert.That(match.RoundNumber, Is.EqualTo(round + 1));
            }
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.SharedDraft));
            Assert.That(One.EvolutionPoints, Is.EqualTo(2));
            var view = host.PublicSnapshot().sharedDraft;
            Assert.That(view.cards.Length, Is.EqualTo(1), "The fixture has only one eligible species.");
            Assert.That(view.currentPlayer, Is.Null);
            int gold = One.Gold;
            runtime.Advance(9);
            string first = host.PublicSnapshot().sharedDraft.currentPlayer;
            Assert.That(first, Is.Not.Null);
            Assert.That(host.PublicSnapshot().sharedDraft.remainingSeconds, Is.EqualTo(7));
            runtime.Advance(6);
            Assert.That(host.PublicSnapshot().sharedDraft.currentPlayer, Is.EqualTo(first));
            string second = match.Players.Single(player => player.PlayerId != first).PlayerId;
            MatchCommand MakePick(string playerId) => new MatchCommand
            {
                matchId = match.MatchId, round = 6, phase = MatchPhase.SharedDraft, playerId = playerId,
                commandId = "pick-" + playerId, sequence = 1, playerRevision = host.Snapshot(playerId).playerRevision,
                kind = MatchCommandKind.PickSharedDraft, slot = view.cards[0].id
            };
            Assert.That(host.Process(second, MakePick(second)).accepted, Is.False);
            var command = MakePick(first);
            Assert.That(host.Process(first, command).accepted, Is.True);
            Assert.That(host.Process(first, command).accepted, Is.True);
            Assert.That(match.GetPlayer(first).ItemInventory.Count, Is.EqualTo(1));
            match.Pool.AssertConservation(match);
            runtime.Advance(0);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.SharedDraft));
            Assert.That(host.PublicSnapshot().sharedDraft.cards[0].pickedBy, Is.EqualTo(first));
            runtime.Advance(1);
            Assert.That(match.RoundNumber, Is.EqualTo(7));
            Assert.That(One.Gold, Is.EqualTo(gold));
            Assert.That(One.LastEconomyRound, Is.EqualTo(5));
            Assert.That(One.LastAutomaticXPRound, Is.EqualTo(5));
            Assert.That(One.Shop.LastRefreshRound, Is.EqualTo(7));
            runtime.Advance(30);
            Assert.That(runtime.Clock.Fault, Is.Null);
            Assert.That(One.LastEconomyRound, Is.EqualTo(7));
            Assert.That(One.LastAutomaticXPRound, Is.EqualTo(7));
            match.Pool.AssertConservation(match);
        }

        [Test]
        public void DefaultClockWaitsFiveSecondsAfterCombatBeforeFullPreparation()
        {
            AddFighters();
            flow = new RoundFlowController(loop);
            Assert.That(flow.Rules.ResultSeconds, Is.EqualTo(5));
            flow.AdvanceTime(30);
            for (int i = 0; i < 10000 && match.Phase == MatchPhase.Combat; i++) flow.AdvanceTime(1d / 30);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(match.RoundNumber, Is.EqualTo(1));
            Assert.That(loop.Battles.All(battle => battle.IsComplete), Is.True);
            Assert.That(flow.RemainingSeconds, Is.EqualTo(5));
            flow.AdvanceTime(4.999);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            flow.AdvanceTime(.001);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            Assert.That(match.RoundNumber, Is.EqualTo(2));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(flow.ResultElapsedSeconds, Is.EqualTo(5));
            Assert.That(One.LastEconomyRound, Is.EqualTo(1));
            Assert.That(One.LastAutomaticXPRound, Is.EqualTo(1));
            Assert.That(One.Shop.LastRefreshRound, Is.EqualTo(2));
            Assert.That(flow.RequestAdvance(1, MatchPhase.Result), Is.False);
        }
        [Test]
        public void ResultCountdownStartsOnlyAfterTheLastPairFinishes()
        {
            match = MatchStateFactory.CreateWithPool("last-pair", new[] { "p1", "p2", "p3", "p4" },
                catalog, new[] { "test" }, matchSeed: 123);
            match.TransitionTo(MatchPhase.Starting);
            match.TransitionTo(MatchPhase.Preparation);
            foreach (var player in match.Players)
            {
                new ShopSystem().RefreshForRound(match, player.PlayerId);
                Add("unit-" + player.PlayerId, player.PlayerId, UnitPlacement.OnBoard(new BoardPosition(2, 0)));
            }
            loop = new LocalRoundCoordinator(match, catalog);
            flow = new RoundFlowController(loop);
            flow.AdvanceTime(30);
            var first = loop.Battles[0];
            foreach (var unit in first.Battle.Units.Where(unit => unit.TeamId == 1)) unit.SetVitals(0, 0);
            flow.AdvanceTime(1d / 30);
            Assert.That(first.IsComplete, Is.True);
            Assert.That(loop.Battles[1].IsComplete, Is.False);
            flow.AdvanceTime(1);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Combat));
            Assert.That(flow.ResultElapsedSeconds, Is.Zero);
            foreach (var pair in loop.Battles.Where(pair => !pair.IsComplete))
                foreach (var unit in pair.Battle.Units.Where(unit => unit.TeamId == 1)) unit.SetVitals(0, 0);
            flow.AdvanceTime(1d / 30);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(5));
            flow.AdvanceTime(4);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            flow.AdvanceTime(1);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            Assert.That(match.RoundNumber, Is.EqualTo(2));
        }

        [Test]
        public void IntermissionKeepsCombatEconomyAvailableWithoutChangingFinishedBattle()
        {
            AddFighters();
            flow = new RoundFlowController(loop);
            flow.AdvanceTime(30);
            FinishCombat();
            One.SetProgress(100, One.XP, One.Level);
            var commands = new MatchCommandExecutor(match, catalog, "p1");
            var battle = loop.Battle;
            int combatUnitCount = battle.Units.Count;
            Assert.That(commands.CanBuy, Is.True);
            Assert.That(commands.Buy(0, One.Shop.Revision).Accepted, Is.True);
            Assert.That(commands.Reroll(One.Shop.Revision).Accepted, Is.True);
            Assert.That(commands.BuyXP().Accepted, Is.True);
            Assert.That(commands.Lock(true, One.Shop.Revision).Accepted, Is.True);
            Assert.That(loop.Battle, Is.SameAs(battle));
            Assert.That(battle.Units.Count, Is.EqualTo(combatUnitCount));
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(match.RoundNumber, Is.EqualTo(1));
            flow.AdvanceTime(5);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            Assert.That(match.RoundNumber, Is.EqualTo(2));
            match.Pool.AssertConservation(match);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void IncomeAtEndOfIntermissionUsesGoldAfterSalesAndSpending(bool spend, bool wild)
        {
            if (wild) CreateFixture(wildRounds: true);
            AddFighters();
            Add("sell", "p1", UnitPlacement.OnBench(0));
            One.SetProgress(9, 0, 1);
            flow = new RoundFlowController(loop);
            flow.AdvanceTime(30);
            FinishCombat();
            Assert.That(One.Gold, Is.EqualTo(9));
            Assert.That(One.LastEconomyRound, Is.Zero);
            Assert.That(loop.LastResult.Income.Count, Is.Zero);
            var commands = new MatchCommandExecutor(match, catalog, "p1");
            Assert.That(commands.Sell("sell", One.PlacementRevision).Accepted, Is.True);
            Assert.That(One.Gold, Is.EqualTo(10));
            if (spend) Assert.That(commands.Reroll(One.Shop.Revision).Accepted, Is.True);
            int balance = One.Gold;
            flow.AdvanceTime(4.999);
            Assert.That(One.Gold, Is.EqualTo(balance));
            Assert.That(One.LastEconomyRound, Is.Zero);
            flow.AdvanceTime(.001);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            var income = loop.LastResult.Income["p1"];
            Assert.That(income.GoldBefore, Is.EqualTo(balance));
            Assert.That(income.Interest, Is.EqualTo(spend ? 0 : 1));
            Assert.That(One.Gold, Is.EqualTo(income.GoldAfter));
            Assert.That(One.LastEconomyRound, Is.EqualTo(1));
            flow.AdvanceTime(0);
            Assert.That(One.Gold, Is.EqualTo(income.GoldAfter));
        }

        private void AddFighters()
        {
            Add("A", "p1", UnitPlacement.OnBoard(new BoardPosition(2, 0)));
            Add("B", "p2", UnitPlacement.OnBoard(new BoardPosition(2, 0)));
        }

        private void FinishCombat(double frameSeconds = 1d / 30)
        {
            for (int frame = 0; frame < 10000 && match.Phase == MatchPhase.Combat; frame++)
                flow.AdvanceTime(frameSeconds);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(loop.ResultReady, Is.True);
        }

        [Test]
        public void DefaultAndConfiguredDurations()
        {
            Assert.That(flow.Rules.PreparationSeconds, Is.EqualTo(30));
            Assert.That(flow.Rules.ResultSeconds, Is.EqualTo(3));
            flow = new RoundFlowController(loop, new RoundFlowRules(1, 2, 15));
            flow.AdvanceTime(1);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(2));
            Assert.That(flow.Rules.MaxCombatTicksPerUpdate, Is.EqualTo(15));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void InvalidDurationsAreRejected(double seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RoundFlowRules(seconds, 3));
            if (seconds != 0) Assert.Throws<ArgumentOutOfRangeException>(() => new RoundFlowRules(30, seconds));
        }

        [Test]
        public void InvalidTickBudgetAndNullRuntimeAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RoundFlowRules(maxCombatTicksPerUpdate: 0));
            Assert.Throws<ArgumentNullException>(() => new RoundFlowController(null));
        }

        [TestCase(-1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void InvalidElapsedTimeCannotChangeState(double seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => flow.AdvanceTime(seconds));
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(One.Gold, Is.EqualTo(5));
        }

        [Test]
        public void PreparationStartsCombatAtThirtySecondsWithoutInput()
        {
            AddFighters();
            flow.AdvanceTime(29.999);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            flow.AdvanceTime(.001);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Combat));
            Assert.That(loop.Battle.CurrentTick, Is.Zero);
            Assert.That(loop.Battle.Units.Count, Is.EqualTo(2));
            Assert.That(flow.PendingCombatSeconds, Is.Zero);
        }

        [Test]
        public void InitialShopReadinessBlocksCountdownAndStart()
        {
            CreateFixture(initializeShops: false);
            flow.AdvanceTime(100);
            Assert.That(flow.IsTimerRunning, Is.False);
            Assert.That(loop.StartCombat(1), Is.False);
            Assert.That(flow.RequestAdvance(1, MatchPhase.Preparation), Is.False);
            new ShopSystem().RefreshForRound(match, "p1");
            flow.AdvanceTime(100);
            Assert.That(flow.IsTimerRunning, Is.False);
            new ShopSystem().RefreshForRound(match, "p2");
            flow.AdvanceTime(100); // Readiness observed now; old time cannot consume the new preparation.
            Assert.That(flow.IsTimerRunning, Is.True);
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
        }

        [TestCase(false, false, BattleResult.Draw)]
        [TestCase(true, false, BattleResult.TeamOneWin)]
        [TestCase(false, true, BattleResult.TeamTwoWin)]
        public void EmptyBoardAutomaticResultHasFullDisplayTime(bool one, bool two, BattleResult result)
        {
            if (one) Add("A", "p1", UnitPlacement.OnBoard(new BoardPosition(0, 0)));
            if (two) Add("B", "p2", UnitPlacement.OnBoard(new BoardPosition(0, 0)));
            flow.AdvanceTime(300);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(loop.LastResult.Result, Is.EqualTo(result));
            Assert.That(loop.LastResult.EndTick, Is.Zero);
            Assert.That(flow.RemainingSeconds, Is.EqualTo(3));
            Assert.That(loop.ResultReady, Is.True);
            Assert.That(One.LastEconomyRound, Is.Zero);
        }

        [Test]
        public void ResultAutomaticallyEntersFreshThirtySecondPreparation()
        {
            flow.AdvanceTime(30);
            int gold = One.Gold;
            flow.AdvanceTime(2.999);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            flow.AdvanceTime(.001);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            Assert.That(match.RoundNumber, Is.EqualTo(2));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(One.Shop.LastRefreshRound, Is.EqualTo(2));
            Assert.That(One.Gold, Is.EqualTo(gold + loop.LastResult.Income["p1"].TotalIncome));
            Assert.That(One.LastAutomaticXPRound, Is.EqualTo(1));
        }

        [Test]
        public void CombatDebtIsRetainedUnderTickBudgetAndClearedAtResult()
        {
            CreateFixture(longBattle: true);
            AddFighters();
            flow.AdvanceTime(30);
            flow.AdvanceTime(45);
            Assert.That(loop.Battle.CurrentTick, Is.EqualTo(60));
            Assert.That(flow.PendingCombatSeconds, Is.EqualTo(43).Within(1e-8));
            flow.AdvanceTime(0);
            Assert.That(loop.Battle.CurrentTick, Is.EqualTo(120));
            for (int i = 0; i < 30 && match.Phase == MatchPhase.Combat; i++) flow.AdvanceTime(0);
            Assert.That(loop.LastResult.EndTick, Is.EqualTo(1350));
            Assert.That(loop.LastResult.Reason, Is.EqualTo(BattleEndReason.TimeLimit));
            Assert.That(loop.Battle.IsOvertime, Is.True);
            Assert.That(flow.PendingCombatSeconds, Is.Zero);
            Assert.That(flow.RemainingSeconds, Is.EqualTo(3));
        }

        [Test]
        public void LargeResultFrameCannotConsumeNextPreparation()
        {
            flow.AdvanceTime(30);
            flow.AdvanceTime(1000);
            Assert.That(match.RoundNumber, Is.EqualTo(2));
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Preparation));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(One.LastEconomyRound, Is.EqualTo(1));
        }

        [Test]
        public void AutomaticAndManualRequestsCannotApplyRoundWorkTwice()
        {
            AddFighters();
            Assert.That(flow.RequestAdvance(1, MatchPhase.Preparation), Is.True);
            var battle = loop.Battle;
            Assert.That(flow.RequestAdvance(1, MatchPhase.Preparation), Is.False);
            Assert.That(loop.Battle, Is.SameAs(battle));
            FinishCombat();
            int gold = One.Gold, xp = One.XP;
            flow.AdvanceTime(3);
            long revision = One.Shop.Revision;
            Assert.That(flow.RequestAdvance(1, MatchPhase.Result), Is.False);
            Assert.That(flow.RequestAdvance(1, MatchPhase.Preparation), Is.False);
            Assert.That(One.Shop.Revision, Is.EqualTo(revision));
            Assert.That(One.Gold, Is.EqualTo(gold + loop.LastResult.Income["p1"].TotalIncome));
            Assert.That(One.XP, Is.EqualTo(xp));
            Assert.That(match.RoundNumber, Is.EqualTo(2));
        }

        [Test]
        public void FailedIncomeAtEndOfIntermissionPausesUntilExplicitRetry()
        {
            Two.SetProgress(int.MaxValue, 0, 1);
            flow.AdvanceTime(30);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(One.LastEconomyRound, Is.Zero);
            flow.AdvanceTime(3);
            Assert.That(flow.Fault, Is.TypeOf<OverflowException>());
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(flow.IsTimerRunning, Is.False);
            Assert.That(One.Gold, Is.EqualTo(5));
            Two.SetProgress(5, 0, 1);
            flow.AdvanceTime(1000);
            Assert.That(loop.IsSettled, Is.False); // No automatic retry loop.
            Assert.That(flow.RequestAdvance(1, MatchPhase.Preparation), Is.False);
            Assert.That(flow.RequestAdvance(1, MatchPhase.Result), Is.True);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(loop.ResultReady, Is.True);
            Assert.That(flow.RemainingSeconds, Is.Zero);
            Assert.That(One.Gold, Is.EqualTo(10));
            flow.AdvanceTime(0);
            Assert.That(match.RoundNumber, Is.EqualTo(2));
        }

        [Test]
        public void PartialShopRefreshPausesAndRetryPreservesCompletedPlayer()
        {
            flow.AdvanceTime(30);
            long revision = Two.Shop.Revision;
            typeof(ShopState).GetProperty("Revision").SetValue(Two.Shop, long.MaxValue);
            flow.AdvanceTime(3);
            Assert.That(flow.Fault, Is.TypeOf<OverflowException>());
            Assert.That(loop.NextPreparationPending, Is.True);
            Assert.That(flow.IsTimerRunning, Is.False);
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            var rng = One.Shop.RandomState;
            long completedRevision = One.Shop.Revision;
            typeof(ShopState).GetProperty("Revision").SetValue(Two.Shop, revision);
            flow.AdvanceTime(1000);
            Assert.That(loop.NextPreparationPending, Is.True);
            Assert.That(loop.StartCombat(2), Is.False);
            Assert.That(flow.RequestAdvance(1, MatchPhase.Result), Is.False);
            Assert.That(flow.RequestAdvance(2, MatchPhase.Preparation), Is.True);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(One.Shop.Revision, Is.EqualTo(completedRevision));
            Assert.That(One.Shop.RandomState, Is.EqualTo(rng));
            Assert.That(One.LastEconomyRound, Is.EqualTo(1));
            match.Pool.AssertConservation(match);
        }

        [Test]
        public void InsufficientSurvivorsWaitWithoutFaultAndCanResume()
        {
            One.SetHP(0);
            flow.AdvanceTime(30);
            var fault = flow.Fault;
            Assert.That(fault, Is.Null);
            Assert.That(flow.AwaitingMatchEnd, Is.True);
            Assert.That(flow.IsTimerRunning, Is.False);
            flow.AdvanceTime(100);
            Assert.That(flow.Fault, Is.Null);
            One.SetHP(60);
            Assert.That(flow.RequestAdvance(1, MatchPhase.Preparation), Is.True);
            Assert.That(flow.Fault, Is.Null);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
        }

        [Test]
        public void LockedShopRetainsPurchasedHoleAndRandomStateOnAutomaticNextRound()
        {
            new ShopSystem().SetLocked(match, "p1", true);
            new ShopTransactionSystem(catalog).Buy(match, "p1", 0, One.Shop.Revision);
            var offers = One.Shop.Slots.Select(s => s.DefinitionId).ToArray();
            var rng = One.Shop.RandomState;
            long revision = One.Shop.Revision;
            flow.AdvanceTime(30);
            flow.AdvanceTime(3);
            Assert.That(One.Shop.LastRefreshRound, Is.EqualTo(2));
            Assert.That(One.Shop.Slots[0].IsEmpty, Is.True);
            Assert.That(One.Shop.Revision, Is.EqualTo(revision));
            Assert.That(One.Shop.RandomState, Is.EqualTo(rng));
            Assert.That(One.Shop.Slots.Select(s => s.DefinitionId), Is.EqualTo(offers));
        }

        [Test]
        public void DeferredBoardMergeRunsBeforeNewPreparationCountdown()
        {
            AddFighters();
            Add("bench", "p1", UnitPlacement.OnBench(0));
            flow.AdvanceTime(30);
            var fighter = loop.Battle.Units.Single(u => u.UnitInstanceId == "A");
            // Limit checkout to one copy, otherwise the shop can merge multiple offers on the bench.
            One.SetProgress(1,0,1);
            var buy = new ShopTransactionSystem(catalog).BuyWithRankUp(match, "p1", 0, One.Shop.Revision);
            Assert.That(buy.MergeNextPreparation, Is.True);
            Assert.That(fighter.Rank, Is.EqualTo(UnitRank.One));
            FinishCombat();
            flow.AdvanceTime(3);
            Assert.That(One.GetUnit("A").Rank, Is.EqualTo(UnitRank.Two));
            Assert.That(loop.PreparationRankUps.Count, Is.EqualTo(1));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            flow.AdvanceTime(30);
            Assert.That(loop.Battle.Units.Single(u => u.UnitInstanceId == "A").Rank, Is.EqualTo(UnitRank.Two));
            match.Pool.AssertConservation(match);
        }

        [Test]
        public void TenRealBattlesAdvanceWithoutManualRequestsAndPreserveState()
        {
            CreateFixture(startingHP:1000);
            AddFighters();
            int priorBattle = 0;
            for (int battle = 0; battle < 10; battle++)
            {
                int round = match.RoundNumber;
                flow.AdvanceTime(flow.RemainingSeconds);
                FinishCombat();
                Assert.That(One.LastEconomyRound, Is.EqualTo(priorBattle));
                Assert.That(One.LastAutomaticXPRound, Is.EqualTo(round));
                flow.AdvanceTime(3);
                Assert.That(One.LastEconomyRound, Is.EqualTo(round));
                Assert.That(match.RoundNumber, Is.EqualTo(round + 1));
                if (match.Phase == MatchPhase.SharedDraft)
                {
                    // The single available card is picked automatically after reveal, inspection and one turn.
                    flow.AdvanceTime(1 + 8 + 7);
                    Assert.That(match.SharedDraft.cards.Single().pickedBy, Is.Not.Null);
                    flow.AdvanceTime(SharedDraftRules.FinalCaptureSeconds);
                }
                Assert.That(One.Shop.LastRefreshRound, Is.EqualTo(match.RoundNumber));
                Assert.That(flow.RemainingSeconds, Is.EqualTo(flow.Rules.PreparationDuration(match.RoundNumber)));
                Assert.That(One.GetUnit("A").Placement.Position.Value, Is.EqualTo(new BoardPosition(2, 0)));
                match.Pool.AssertConservation(match);
                priorBattle = round;
            }
        }

        [Test]
        public void FramePartitionsProduceSameBattleResultAndEndTick()
        {
            AddFighters();
            flow.AdvanceTime(30);
            FinishCombat(1d / 120);
            var result = loop.LastResult.Result;
            long endTick = loop.LastResult.EndTick;
            var gold = One.Gold;
            CreateFixture();
            AddFighters();
            flow.AdvanceTime(30);
            FinishCombat(.73);
            Assert.That(loop.LastResult.Result, Is.EqualTo(result));
            Assert.That(loop.LastResult.EndTick, Is.EqualTo(endTick));
            Assert.That(One.Gold, Is.EqualTo(gold));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(3));
        }

        [Test]
        public void ExternallyObservedResultDiscardsOldFrameTime()
        {
            loop.StartCombat(1);
            flow.AdvanceTime(1000);
            Assert.That(match.Phase, Is.EqualTo(MatchPhase.Result));
            Assert.That(flow.RemainingSeconds, Is.EqualTo(3));
            Assert.That(match.RoundNumber, Is.EqualTo(1));
        }

        [TestCase(MatchPhase.Waiting)]
        [TestCase(MatchPhase.Starting)]
        [TestCase(MatchPhase.Finished)]
        public void InactivePhasesDoNotRunTimersOrAcceptSkip(MatchPhase phase)
        {
            var inactive = MatchStateFactory.Create("idle", new[] { "p1", "p2" });
            if (phase != MatchPhase.Waiting) inactive.TransitionTo(MatchPhase.Starting);
            if (phase == MatchPhase.Finished) inactive.TransitionTo(MatchPhase.Finished);
            var idleFlow = new RoundFlowController(new LocalRoundCoordinator(inactive, catalog));
            idleFlow.AdvanceTime(1000);
            Assert.That(idleFlow.IsTimerRunning, Is.False);
            Assert.That(idleFlow.RequestAdvance(0, phase), Is.False);
            Assert.That(inactive.Phase, Is.EqualTo(phase));
        }

        [Test]
        public void ResetCreatesFreshClockAndFinishedMatchStopsCombat()
        {
            AddFighters();
            flow.AdvanceTime(30);
            flow.AdvanceTime(.5);
            match.TransitionTo(MatchPhase.Finished);
            flow.AdvanceTime(100);
            Assert.That(flow.PendingCombatSeconds, Is.Zero);
            Assert.That(flow.IsTimerRunning, Is.False);
            CreateFixture();
            Assert.That(flow.RemainingSeconds, Is.EqualTo(30));
            Assert.That(flow.Fault, Is.Null);
            Assert.That(One.LastEconomyRound, Is.Zero);
        }
    }
}


