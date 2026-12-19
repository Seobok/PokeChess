using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Tests
{
    public sealed class MoonstoneTests
    {
        [TestCase(true, true, false, 3)]
        [TestCase(false, true, false, 0)]
        [TestCase(true, false, false, 0)]
        [TestCase(true, true, true, 2)]
        public void RewardsKillsAndAssistsWithoutCap(bool pvp, bool equipped, bool summon, int expected)
        {
            var stats = new PokemonStats(1000,100,100,1,0,0,1,2,100,0,.25f);
            var catalog = new PokemonCatalog(new[]{new PokemonDefinition("test-unit","Unit",1,stats,"role","skill")});
            BattleUnitSetup Unit(string id, int team, int col) =>
                new BattleUnitSetup(catalog.CreateUnit(id,"test-unit","p"+team,UnitRank.One,0,UnitPlacement.Unplaced,
                    id=="holder" && equipped ? new[]{"item:moonstone:1:p1"} : null), team,new BoardPosition(col,0));
            // First three independent rolls succeed with seed 28.
            var battle = BattleStateFactory.Create("moon",1,28,30,catalog,new[]{
                Unit("holder",1,0), Unit("ally",1,1), Unit("a",2,2), Unit("b",2,3), Unit("c",2,4), Unit("d",2,5)});
            battle.IsPvP = pvp;
            battle.Units.Single(u=>u.UnitInstanceId=="c").IsSynergySummon = summon;
            int gold = 0;
            battle.Items.GoldAwarded += (unit, amount) => { Assert.AreEqual("holder",unit.UnitInstanceId); gold += amount; };
            var processor = new DamageProcessor();
            void Hit(string source,string target,float amount) =>
                processor.Apply(battle,new DamageRequest(source,target,amount,DamageType.Physical));
            Hit("holder","a",10);
            Hit("holder","a",10);
            Hit("ally","a",2000);
            Hit("holder","b",2000);
            Hit("holder","c",2000);
            Hit("ally","d",2000);
            Assert.AreEqual(expected,gold);
            Assert.AreEqual(expected,battle.Items.EventsThisTick.Count(e=>e.ItemId==ItemCatalog.Moonstone));
        }
    }
}
