using System;
using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
namespace PokeChess.Core.Tests
{
    public sealed class SpectatorBenchTests
    {
        private static HostCommandProcessor Create(out MatchState match, out PokemonCatalog catalog)
        {
            PokemonDefinition Def(string id)=>new PokemonDefinition(id,id,1,new PokemonStats(1000,100,100,.5f,0,0,1,2,100,0,.2f),"test","test",traitIds:Array.Empty<string>());
            catalog=new PokemonCatalog(new[]{Def("own"),Def("observed"),Def("board")});
            match=MatchStateFactory.CreateWithPool("spectator-bench",new[]{"p1","p2"},catalog,new[]{"own","observed","board"});
            match.TransitionTo(MatchPhase.Starting);match.TransitionTo(MatchPhase.Preparation);
            SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit("my-bench","own","p1",UnitRank.One,0,UnitPlacement.OnBench(0)),"own");
            SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit("their-bench","observed","p2",UnitRank.Two,0,UnitPlacement.OnBench(3)),"observed");
            SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit("their-board","board","p2",UnitRank.One,0,UnitPlacement.OnBoard(new BoardPosition(2,1))),"board");
            return new HostCommandProcessor(match,catalog,new LocalRoundCoordinator(match,catalog));
        }
        [TestCase(MatchPhase.Preparation)][TestCase(MatchPhase.Combat)][TestCase(MatchPhase.Result)]
        public void PublicSnapshotProvidesEachPlayersOwnBenchInAllPlayablePhases(MatchPhase phase)
        {
            var host=Create(out var match,out _);
            if(phase!=MatchPhase.Preparation)match.TransitionTo(MatchPhase.Combat);
            if(phase==MatchPhase.Result)match.TransitionTo(MatchPhase.Result);
            var snapshot=host.PublicSnapshot();var mine=snapshot.players.Single(p=>p.id=="p1");var observed=snapshot.players.Single(p=>p.id=="p2");
            Assert.That(mine.bench.Single().id,Is.EqualTo("my-bench"));
            var bench=observed.bench.Single();Assert.That(bench.id,Is.EqualTo("their-bench"));Assert.That(bench.definitionId,Is.EqualTo("observed"));
            Assert.That(bench.bench,Is.EqualTo(3));Assert.That(bench.rank,Is.EqualTo(2));Assert.That(bench.items,Is.Empty);
            Assert.That(observed.board.Select(u=>u.id),Is.EquivalentTo(new[]{"their-board"}));
            Assert.That(host.Snapshot("p1").units.Any(u=>u.id=="their-bench"),Is.False);
        }
        [Test] public void PublicBenchReflectsMovesAndRemovalWithoutLeakingPrivateFields()
        {
            var host=Create(out var match,out _);var player=match.GetPlayer("p2");
            player.GetUnit("their-bench").ApplyPlacementUnchecked(UnitPlacement.OnBench(5));
            Assert.That(host.PublicSnapshot().players.Single(p=>p.id=="p2").bench.Single().bench,Is.EqualTo(5));
            player.GetUnit("their-bench").ApplyPlacementUnchecked(UnitPlacement.OnBoard(new BoardPosition(3,1)));
            Assert.That(host.PublicSnapshot().players.Single(p=>p.id=="p2").bench,Is.Empty);
            Assert.That(typeof(PublicBenchUnit).GetFields().Select(f=>f.Name),Is.EquivalentTo(new[]{"id","definitionId","rank","bench","evolutionStage","items"}));
        }
        [TestCase(2,1)][TestCase(4,2)] public void PublicSnapshotIncludesObservedPreparedRocksAndTracksChanges(int count,int expected)
        {
            var definitions=Enumerable.Range(0,count).Select(i=>new PokemonDefinition("earth"+i,"earth"+i,1,
                new PokemonStats(1000,100,100,.5f,0,0,1,2,100,0,.2f),"test","test",traitIds:new[]{PokeChess.Core.Battle.SynergyTraits.Earth})).ToArray();
            var catalog=new PokemonCatalog(definitions);
            var match=MatchStateFactory.CreateWithPool("spectator-rocks",new[]{"p1","p2"},catalog,definitions.Select(d=>d.Id));
            match.TransitionTo(MatchPhase.Starting);match.TransitionTo(MatchPhase.Preparation);match.GetPlayer("p2").SetProgress(0,0,6);
            for(int i=0;i<count;i++)SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit("earth"+i,"earth"+i,"p2",UnitRank.One,0,UnitPlacement.OnBoard(new BoardPosition(i,0))),"earth"+i);
            var player=match.GetPlayer("p2");player.Synergy.RockTiles=new[]{new BoardPosition(5,3),new BoardPosition(6,3)};
            var host=new HostCommandProcessor(match,catalog,new LocalRoundCoordinator(match,catalog));
            var snapshot=host.PublicSnapshot();Assert.That(snapshot.players.Single(p=>p.id=="p1").rockTiles,Is.Empty);
            var rocks=snapshot.players.Single(p=>p.id=="p2").rockTiles;Assert.That(rocks.Length,Is.EqualTo(expected));Assert.That(rocks[0].column,Is.EqualTo(5));Assert.That(rocks[0].row,Is.EqualTo(3));
            player.Synergy.RockTiles=new[]{new BoardPosition(0,2)};
            rocks=host.PublicSnapshot().players.Single(p=>p.id=="p2").rockTiles;Assert.That(rocks[0].column,Is.Zero);Assert.That(rocks[0].row,Is.EqualTo(2));
            player.GetUnit("earth0").ApplyPlacementUnchecked(UnitPlacement.OnBoard(new BoardPosition(0,2)));
            Assert.That(host.PublicSnapshot().players.Single(p=>p.id=="p2").rockTiles.Any(tile=>tile.column==0&&tile.row==2),Is.False);
            match.TransitionTo(MatchPhase.Combat);Assert.That(host.PublicSnapshot().players.Single(p=>p.id=="p2").rockTiles,Is.Empty);
        }
        [TestCase(-1)][TestCase(9)] public void SnapshotStoreRejectsInvalidPublicBenchSlots(int slot)
        {
            var host=Create(out var match,out _);var snapshot=host.FullSnapshot("p1");
            snapshot.publicState.players.Single(p=>p.id=="p2").bench[0].bench=slot;
            Assert.That(new MatchSnapshotStore().Apply(snapshot,match.MatchId,"p1"),Is.False);
        }
        [Test] public void SnapshotStoreAcceptsBenchDataAndRejectsDuplicateSlots()
        {
            var host=Create(out var match,out _);var snapshot=host.FullSnapshot("p1");
            Assert.That(new MatchSnapshotStore().Apply(snapshot,match.MatchId,"p1"),Is.True);
            var player=snapshot.publicState.players.Single(p=>p.id=="p2");player.bench=new[]{player.bench[0],player.bench[0]};
            Assert.That(new MatchSnapshotStore().Apply(snapshot,match.MatchId,"p1"),Is.False);
        }
    }
}
