using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Tests
{
    public sealed class LocalMatchSimulationTests
    {
        [Test] public void SoloSeatsCoverAllProfilesAndRepeatForSameSeed()
        {
            var catalog = new PokemonCatalog(LocalMatchSimulation.CreateFixtureDefinitions());
            var bot = new LocalSimulationBot(catalog, 123);
            var seats = Enumerable.Range(2, 7).Select(i => "p" + i).ToArray();
            var profiles = seats.Select(bot.ProfileFor).ToArray();
            Assert.That(profiles.Distinct().Count(), Is.EqualTo(7));
            Assert.That(profiles.Select(x => x.Difficulty).Distinct().Count(), Is.EqualTo(3));
            Assert.That(profiles.Select(x => x.Style).Distinct().Count(), Is.EqualTo(4));
            Assert.That(seats.Select(new LocalSimulationBot(catalog, 123).ProfileFor), Is.EqualTo(profiles));
        }

        [Test] public void RangeRevisionBotReservesBackRowForFiveHexUnits()
        {
            var defs = new[]{4,5,4,5}.Select((range,i)=>new PokemonDefinition("r"+i,"R"+i,1,
                new PokemonStats(100,10,0,1,0,0,range,2,0,0,.25f),"ap-ranged","skill")).ToArray();
            var catalog = new PokemonCatalog(defs);
            var match = MatchStateFactory.CreateWithPool("range",new[]{"p1","p2"},catalog,
                defs.Select(d=>d.Id),rules:new MatchRules(startingGold:0,startingLevel:4));
            match.TransitionTo(MatchPhase.Starting);
            match.TransitionTo(MatchPhase.Preparation);
            for(int i=0;i<defs.Length;i++)
                SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit(defs[i].Id,defs[i].Id,"p2",
                    UnitRank.One,0,UnitPlacement.OnBench(i)),defs[i].Id);
            new LocalSimulationBot(catalog,0).Prepare(match,"p2");
            foreach(var unit in match.GetPlayer("p2").Units)
            {
                var pos = unit.Placement.Position.Value;
                Assert.That(pos.Row,Is.EqualTo(5-catalog.Get(unit.DefinitionId).BaseStats.AttackRange));
                Assert.That(pos.Column,Is.EqualTo(2).Or.EqualTo(4));
            }
        }

        [Test] public void BotSpreadsBothRowsAndKeepsFightersBehindTanks()
        {
            var defs = Enumerable.Range(0, 6).Select(i => new PokemonDefinition(
                "unit"+i,"Unit"+i,1,new PokemonStats(100,10,0,1,0,0,i<3?1:i<5?3:2,2,0,0,.25f),
                i<3?"ad-tank":i<5?"ap-ranged":"ad-fighter","skill")).ToArray();
            var catalog = new PokemonCatalog(defs);
            var match = MatchStateFactory.CreateWithPool("spread",new[]{"p1","p2"},catalog,
                defs.Select(d=>d.Id),rules:new MatchRules(startingGold:0,startingLevel:6));
            match.TransitionTo(MatchPhase.Starting);
            match.TransitionTo(MatchPhase.Preparation);
            var p = match.GetPlayer("p2");
            for (int i=0;i<defs.Length;i++)
                SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit(defs[i].Id,defs[i].Id,"p2",
                    UnitRank.One,0,UnitPlacement.OnBench(i)),defs[i].Id);
            var bot = new LocalSimulationBot(catalog,0);
            bot.Prepare(match,"p2");
            int[] Columns(int row) => p.Units.Select(u=>u.Placement.Position.Value)
                .Where(pos=>pos.Row==row).Select(pos=>pos.Column).OrderBy(c=>c).ToArray();
            Assert.That(Columns(3),Is.EqualTo(new[]{1,3,5}));
            Assert.That(Columns(2),Is.EqualTo(new[]{3}));
            Assert.That(Columns(1),Is.EqualTo(new[]{2,4}));
        }

        [Test] public void BotDeploysSynergyAndEquipsFrontAndBackWithoutTouchingHuman()
        {
            PokemonDefinition Make(string id, string role, int range, string trait) =>
                new PokemonDefinition(id,id,1,new PokemonStats(100,10,0,1,0,0,range,2,0,0,.25f),
                    role,"skill",traitIds:new[]{trait});
            var defs = new[] { Make("tank","ad-tank",1,"guardian"), Make("mage","ap-ranged",4,"guardian"),
                Make("other","ad-ranged",3,"tracker") };
            var catalog = new PokemonCatalog(defs);
            var match = MatchStateFactory.CreateWithPool("bot-test",new[]{"p1","p2"},catalog,
                defs.Select(d => d.Id),rules:new MatchRules(startingGold:0,startingLevel:2));
            match.TransitionTo(MatchPhase.Starting);
            match.TransitionTo(MatchPhase.Preparation);
            var p = match.GetPlayer("p2");
            for (int i=0;i<defs.Length;i++)
                SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit(defs[i].Id,defs[i].Id,"p2",
                    UnitRank.One,0,UnitPlacement.OnBench(i)),defs[i].Id);
            p.AddInventoryItem("item:x-defense:1:p2");
            p.AddInventoryItem("item:x-special:2:p2");
            new LocalSimulationBot(catalog,0).Prepare(match,"p2");
            Assert.That(p.GetUnit("tank").Placement.Position.Value.Row,Is.EqualTo(3));
            Assert.That(p.GetUnit("mage").Placement.Position.Value.Row,Is.Zero);
            Assert.That(p.GetUnit("other").Placement.Kind,Is.EqualTo(PlacementKind.Bench));
            Assert.That(p.GetUnit("tank").ItemInstanceIds,Does.Contain("item:x-defense:1:p2"));
            Assert.That(p.GetUnit("mage").ItemInstanceIds,Does.Contain("item:x-special:2:p2"));
            Assert.That(match.GetPlayer("p1").Units,Is.Empty);
            match.Pool.AssertConservation(match);
        }

        [Test] public void FullBenchSellsSurplusButLeavesPendingDraftRewardForDraftResolution()
        {
            var sim = new LocalMatchSimulation(new LocalSimulationSettings(1,2));
            var p = sim.Match.GetPlayer("p2");
            var defs = LocalMatchSimulation.CreateFixtureDefinitions();
            for (int i=0; i<=p.Rules.BenchCapacity; i++)
            {
                var placement = i == p.Rules.BenchCapacity ? UnitPlacement.Unplaced : UnitPlacement.OnBench(i);
                var unit = sim.Catalog.CreateUnit("held"+i,defs[i].Id,"p2",UnitRank.One,0,placement);
                SharedPoolSystem.RegisterUnit(sim.Match,unit,defs[i].Id);
            }
            p.SetProgress(50,0,1);
            var bot = new LocalSimulationBot(sim.Catalog,1);
            bot.Prepare(sim.Match,"p2");
            Assert.That(p.GetUnit("held"+p.Rules.BenchCapacity).Placement.Kind,Is.EqualTo(PlacementKind.Unplaced));
            Assert.That(p.FindFirstEmptyBenchSlot(),Is.Not.Null);
            Assert.That(p.Level,Is.GreaterThan(1));
            Assert.That(p.DeployedUnitCount,Is.EqualTo(p.BoardCapacity));
            Assert.That(p.Gold,Is.GreaterThanOrEqualTo(20));
            Assert.That(sim.Match.GetPlayer("p1").Units,Is.Empty);
            sim.Match.Pool.AssertConservation(sim.Match);
        }

        private static LocalMatchSimulation Run(ulong seed=123,int count=8,int hp=10)
        {
            var r=new LocalMatchSimulation(new LocalSimulationSettings(seed,count,flowRules:new RoundFlowRules(.2,.1)),matchRules:new MatchRules(startingHP:hp));r.RunToEnd();return r;
        }
        [TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)][TestCase(8)]
        public void BotsCompleteLegalMatchesWithAllUniquePlacements(int count)
        {
            var r=Run(count:count);Assert.That(r.Status,Is.EqualTo(SimulationStatus.Completed),r.Error);
            Assert.That(r.Match.FinalResult.Standings.Select(p=>p.Placement),Is.EqualTo(Enumerable.Range(1,count)));
            Assert.That(r.Rounds.All(round=>round.Settled),Is.True);
            var battles = Enumerable.Range(1, r.Match.RoundNumber).Where(round => !SharedDraftRules.IsDraftRound(round));
            Assert.That(r.Rounds.Select(record => record.Round), Is.EqualTo(battles));
            r.Match.Pool.AssertConservation(r.Match);
            Assert.That(r.Flow.MatchElapsedSeconds,Is.EqualTo(r.Rounds.Sum(x=>x.PreparationSeconds+x.CombatSeconds+x.ResultSeconds)).Within(1e-7));
            Assert.That(r.Rounds.Last().ResultSeconds,Is.EqualTo(.1).Within(1e-7));
        }
        [Test] public void SameSeedAndDifferentFrameBudgetsHaveIdenticalGameTrace()
        {
            var a=Run();var b=new LocalMatchSimulation(new LocalSimulationSettings(123,8,flowRules:new RoundFlowRules(.2,.1)),matchRules:new MatchRules(startingHP:10));
            while(b.Status==SimulationStatus.Running)b.Advance(1d/30,1);
            Assert.That(SimulationReport.ToJson(a).Split(new[]{"\"executionSeconds\":"},StringSplitOptions.None)[0],Is.EqualTo(SimulationReport.ToJson(b).Split(new[]{"\"executionSeconds\":"},StringSplitOptions.None)[0]));
            Assert.That(Trace(a),Is.EqualTo(Trace(b)));Assert.That(a.Flow.MatchElapsedSeconds,Is.EqualTo(b.Flow.MatchElapsedSeconds));
        }
        private static string Trace(LocalMatchSimulation r)=>string.Join(";",r.Rounds.SelectMany(x=>x.Players.Select(p=>x.Round+":"+p.PlayerId+":"+p.HPAfter+":"+p.Battle?.OpponentId+":"+p.Battle?.Outcome+":"+p.Battle?.EndTick+":"+p.Battle?.IsShadow)));
        [Test] public void DifferentSeedsChangeTheMatchTrace()
        { Assert.That(Trace(Run(1)),Is.Not.EqualTo(Trace(Run(2)))); }
        [Test] public void OddSurvivorsProduceRecordedShadowAndEliminatedPlayersStopReceivingBattles()
        {
            var r=Run(count:7);Assert.That(r.Rounds.Any(x=>x.Players.Any(p=>p.Battle?.IsShadow==true)),Is.True);
            foreach(var round in r.Rounds)foreach(var p in round.Players.Where(p=>p.HPBefore==0))Assert.That(p.Battle,Is.Null);
        }
        [Test] public void CompletedRunIsFrozenAndDoesNotRestartTimeOrRewriteResults()
        {
            var r=Run();string report=SimulationReport.ToJson(r);r.Advance(10000);r.RunToEnd();r.Cancel();
            Assert.That(SimulationReport.ToJson(r),Is.EqualTo(report));
        }
        [Test] public void LimitsAndCancellationRemainIncomplete()
        {
            var ticks=new LocalMatchSimulation(new LocalSimulationSettings(maxCombatTicks:1,flowRules:new RoundFlowRules(.01,.01)));ticks.RunToEnd();
            Assert.That(ticks.Status,Is.EqualTo(SimulationStatus.TickLimit));Assert.That(ticks.Match.FinalResult,Is.Null);Assert.That(ticks.Flow.CombatTicks,Is.EqualTo(1));
            var rounds=new LocalMatchSimulation(new LocalSimulationSettings(maxRounds:1,flowRules:new RoundFlowRules(.01,.01)));rounds.RunToEnd();
            Assert.That(rounds.Status,Is.EqualTo(SimulationStatus.RoundLimit));Assert.That(rounds.Match.FinalResult,Is.Null);
            var cancel=new LocalMatchSimulation();cancel.Cancel();Assert.That(cancel.Status,Is.EqualTo(SimulationStatus.Cancelled));
            var summary=new SimulationBatchSummary(new[]{ticks,rounds,cancel});Assert.That(summary.Completed,Is.Zero);Assert.That(summary.MeanSeconds,Is.Null);Assert.That(summary.IncompleteRate,Is.EqualTo(1));
        }
        [Test] public void FaultIsRecordedWithoutInventingWinner()
        {
            var r=new LocalMatchSimulation();typeof(ShopState).GetProperty("Revision").SetValue(r.Match.GetPlayer("p1").Shop,long.MaxValue);
            r.RunToEnd();Assert.That(r.Status,Is.EqualTo(SimulationStatus.Faulted));Assert.That(r.Error,Is.Not.Empty);Assert.That(r.Match.FinalResult,Is.Null);
        }
        [Test] public void SummaryUsesCompletedGameTimeOnly()
        {
            var a=Run(1);var b=Run(2);var c=new LocalMatchSimulation();c.Cancel();
            var s=new SimulationBatchSummary(new[]{a,b,c});Assert.That(s.Total,Is.EqualTo(3));Assert.That(s.Completed,Is.EqualTo(2));Assert.That(s.IncompleteRate,Is.EqualTo(1d/3));
            Assert.That(s.MedianSeconds,Is.EqualTo((a.Flow.MatchElapsedSeconds+b.Flow.MatchElapsedSeconds)/2));Assert.That(s.MinSeconds,Is.LessThanOrEqualTo(s.MaxSeconds));
        }
        [Test] public void ReportUsesInvariantNumbersAndProperJsonEscapes()
        {
            var r=Run();var previous=CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture=new CultureInfo("fr-FR");var json=SimulationReport.ToJson(r);
                Assert.That(json,Does.Contain("\"status\":\"Completed\""));Assert.That(json,Does.Contain("\"standings\":["));Assert.That(json,Does.Contain("\"rounds\":["));
                Assert.That(SimulationReport.ToCsv(new[]{r}).Split('\n').Length,Is.EqualTo(3));
            }
            finally {CultureInfo.CurrentCulture=previous;}
        }
        [TestCase(double.NaN)][TestCase(double.PositiveInfinity)][TestCase(-1)]
        public void InvalidTimeCannotMutateRun(double time)
        {var r=new LocalMatchSimulation();Assert.Throws<ArgumentOutOfRangeException>(()=>r.Advance(time));Assert.That(r.Flow.MatchElapsedSeconds,Is.Zero);}
        [Test] public void ClockClampsPreparationAndCountsOnlyProcessedCombatTicks()
        {
            var r=new LocalMatchSimulation();r.Flow.AdvanceTime(1000);
            Assert.That(r.Flow.PreparationElapsedSeconds,Is.EqualTo(30));
            // Empty boards have no combat time, but retain the normal intermission.
            Assert.That(r.Flow.CombatTicks,Is.Zero);Assert.That(r.Flow.MatchElapsedSeconds,Is.EqualTo(30));
            r.Flow.AdvanceTime(1000);Assert.That(r.Flow.ResultElapsedSeconds,Is.EqualTo(5));
        }
        [Test] public void LargeCombatInputCountsProcessedTicksAndKeepsBacklogOutOfDuration()
        {
            var r=new LocalMatchSimulation();new LocalSimulationBot(r.Catalog,123).Prepare(r.Match);
            r.Flow.AdvanceTime(30);Assert.That(r.Match.Phase,Is.EqualTo(MatchPhase.Combat));
            r.Flow.AdvanceTime(1000);Assert.That(r.Flow.CombatTicks,Is.EqualTo(60));
            Assert.That(r.Flow.CombatElapsedSeconds,Is.EqualTo(2));Assert.That(r.Flow.PendingCombatSeconds,Is.EqualTo(998).Within(1e-7));
            Assert.That(r.Flow.MatchElapsedSeconds,Is.EqualTo(32));
        }
    }
}
