using System;
using System.Linq;
using NUnit.Framework;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;
namespace PokeChess.Core.Tests
{
    public sealed class SynergyProgressTests
    {
        private static PokemonDefinition D(string id,params string[] traits)=>new PokemonDefinition(id,id,1,new PokemonStats(1000,100,100,.5f,0,0,1,2,100,0,.2f),"test","test",traitIds:traits);
        private static MatchState Match(out PokemonCatalog catalog,params PokemonDefinition[] defs)
        {catalog=new PokemonCatalog(defs.Length>0?defs:new[]{D("caterpie",SynergyTraits.Mystic),D("squirtle",SynergyTraits.Torrent)});var m=MatchStateFactory.CreateWithPool("synergy-progress",new[]{"p1","p2"},catalog,(defs.Length>0?defs.Select(d=>d.Id):new[]{"caterpie","squirtle"}));m.TransitionTo(MatchPhase.Starting);m.TransitionTo(MatchPhase.Preparation);return m;}
        private static LocalPairBattle Pair(string trait,int count,bool wild=false)
        {var pair=new LocalPairBattle(new RoundPairing("p1","p2",isWild:wild),null,BattleResult.TeamOneWin);pair.OneSynergies=Array.AsReadOnly(SynergyTraits.All.Select(t=>new SynergyCount(t,t==trait?count:0)).ToArray());return pair;}
        [Test] public void MysticUsesStartingSnapshotAndSettlesEachRoundOnlyOnce(){var m=Match(out _);var p=m.GetPlayer("p1");var pair=Pair(SynergyTraits.Mystic,2);SynergyPreparation.Settle(p,pair,1,RoundOutcome.Loss);Assert.That(p.Synergy.FreeRerollRound,Is.Zero);SynergyPreparation.Settle(p,pair,1,RoundOutcome.Loss);Assert.That(p.Synergy.MysticBattles,Is.EqualTo(1));SynergyPreparation.Settle(p,pair,2,RoundOutcome.Loss);Assert.That(p.Synergy.FreeRerollRound,Is.EqualTo(3));}
        [Test] public void MysticFourGrantsNextPreparationFreeRollAfterEmptyOpponentBattle(){var m=Match(out _);var p=m.GetPlayer("p1");SynergyPreparation.Settle(p,Pair(SynergyTraits.Mystic,4),1,RoundOutcome.Win);Assert.That(p.Synergy.FreeRerollRound,Is.EqualTo(2));}
        [Test] public void FreeRerollWorksAtZeroGoldAndCannotBeReused(){var m=Match(out _);var p=m.GetPlayer("p1");p.SetProgress(0,0,1);var shop=new ShopSystem();shop.RefreshForRound(m,"p1");p.Synergy.FreeRerollRound=1;Assert.DoesNotThrow(()=>shop.Reroll(m,"p1"));Assert.That(p.Gold,Is.Zero);Assert.That(p.Synergy.FreeRerollRound,Is.Zero);Assert.Throws<InvalidOperationException>(()=>shop.Reroll(m,"p1"));}
        [Test] public void PendingFreeRerollCannotBeUsedBeforeItsAwardRound(){var m=Match(out _);var p=m.GetPlayer("p1");p.SetProgress(0,0,1);new ShopSystem().RefreshForRound(m,"p1");p.Synergy.FreeRerollRound=2;Assert.Throws<InvalidOperationException>(()=>new ShopSystem().Reroll(m,"p1"));}

        [Test]
        public void MysticRerollCarriesOverAndChargingRestartsOnlyAfterUse()
        {
            var match = Match(out _);
            var player = match.GetPlayer("p1");
            var shop = new ShopSystem();
            player.SetProgress(0, 0, 1);
            shop.RefreshForRound(match, "p1");
            var two = Pair(SynergyTraits.Mystic, 2);
            SynergyPreparation.Settle(player, Pair(SynergyTraits.Mystic, 6), 1, RoundOutcome.Win);
            for (int round = 2; round <= 4; round++)
            {
                match.TransitionTo(MatchPhase.Combat);
                match.TransitionTo(MatchPhase.Result);
                match.TransitionTo(MatchPhase.Preparation);
                shop.RefreshForRound(match, "p1");
                if (round < 4)
                    SynergyPreparation.Settle(player, round == 2 ? two : Pair(SynergyTraits.Mystic, 0), round, RoundOutcome.Win);
            }

            Assert.That(player.Synergy.FreeRerollRound, Is.EqualTo(2));
            Assert.That(player.Synergy.MysticBattles, Is.EqualTo(1));
            Assert.That(player.Synergy.MysticTier, Is.EqualTo(6));
            player.Synergy.ProphecyOrigin = SynergyTraits.Torrent;
            Assert.That(shop.Reroll(match, "p1")[0].ProphecyOrigin, Is.EqualTo(SynergyTraits.Torrent));
            Assert.That(player.Synergy.MysticBattles, Is.Zero);
            Assert.Throws<InvalidOperationException>(() => shop.Reroll(match, "p1"));

            SynergyPreparation.Settle(player, two, 4, RoundOutcome.Win);
            Assert.That(player.Synergy.FreeRerollRound, Is.Zero);
            SynergyPreparation.Settle(player, two, 5, RoundOutcome.Win);
            Assert.That(player.Synergy.FreeRerollRound, Is.EqualTo(6));
        }
        [Test] public void ProphecyKeepsSelectedCostAndSharedPoolStock()
        {
            var m = Match(out var catalog);
            var p = m.GetPlayer("p1");
            var shop = new ShopSystem();
            p.Synergy.FreeRerollRound = 1;
            p.Synergy.MysticTier = 6;
            p.Synergy.ProphecyOrigin = SynergyTraits.Torrent;
            shop.RefreshForRound(m, "p1");
            Assert.That(p.Shop.Slots.All(slot => slot.ProphecyOrigin == null), Is.True);
            Assert.That(p.Synergy.FreeRerollRound, Is.EqualTo(1));

            int before = m.Pool.TotalAvailable(1);
            var slots = shop.Reroll(m, "p1");
            Assert.That(slots[0].DefinitionId, Is.EqualTo("squirtle"));
            Assert.That(slots[0].Cost, Is.EqualTo(1));
            Assert.That(slots[0].ProphecyOrigin, Is.EqualTo(SynergyTraits.Torrent));
            Assert.That(slots.Skip(1).All(slot => slot.ProphecyOrigin == null), Is.True);
            Assert.That(m.Pool.TotalAvailable(1), Is.EqualTo(before));
            var owner = new HostCommandProcessor(m, catalog, new LocalRoundCoordinator(m, catalog)).Snapshot("p1");
            Assert.That(owner.shop[0].prophecyOrigin, Is.EqualTo(SynergyTraits.Torrent));
            Assert.That(owner.freeRerollConsumedRound, Is.EqualTo(1));
            Assert.That(shop.Reroll(m, "p1").All(slot => slot.ProphecyOrigin == null), Is.True);
        }

        [Test] public void MysticFallbackConsumesFreeOpportunityWithoutFavoringCard()
        {
            var m = Match(out _);
            var p = m.GetPlayer("p1");
            var shop = new ShopSystem();
            p.Synergy.FreeRerollRound = 1;
            p.Synergy.MysticTier = 6;
            p.Synergy.ProphecyOrigin = SynergyTraits.Storm;
            shop.RefreshForRound(m, "p1");
            int gold = p.Gold;
            Assert.That(shop.Reroll(m, "p1").All(slot => slot.ProphecyOrigin == null), Is.True);
            Assert.That(p.Synergy.FreeRerollConsumedRound, Is.EqualTo(1));
            Assert.That(p.Gold, Is.EqualTo(gold));
        }
        [Test] public void WildBattlesNeverAdvanceEconomyOrGrowth(){var m=Match(out _);var p=m.GetPlayer("p1");SynergyPreparation.Settle(p,Pair(SynergyTraits.Mystic,6,true),1,RoundOutcome.Win);Assert.That(p.Synergy.MysticBattles,Is.Zero);Assert.That(p.Synergy.FreeRerollRound,Is.Zero);Assert.That(p.Synergy.VenomSamples,Is.Zero);}
        [Test]
        public void AdversityTracksOnlyActiveLossesAndSkipsWild()
        {
            var p = Match(out _).GetPlayer("p1");
            var four = Pair(SynergyTraits.Adversity, 4);
            var off = Pair(SynergyTraits.Adversity, 0);
            SynergyPreparation.Settle(p, four, 1, RoundOutcome.Loss);
            SynergyPreparation.Settle(p, four, 2, RoundOutcome.Loss);
            SynergyPreparation.Settle(p, Pair(SynergyTraits.Adversity, 4, true), 3, RoundOutcome.Win);
            SynergyPreparation.Settle(p, four, 4, RoundOutcome.Loss);
            Assert.That(p.Synergy.Resolve, Is.EqualTo(7));
            SynergyPreparation.Settle(p, four, 5, RoundOutcome.Draw);
            Assert.That(p.Synergy.AdversityLosses, Is.Zero);
            SynergyPreparation.Settle(p, four, 6, RoundOutcome.Loss);
            SynergyPreparation.Settle(p, off, 7, RoundOutcome.Loss);
            Assert.That(p.Synergy.Resolve, Is.EqualTo(9));
            Assert.That(p.Synergy.AdversityLosses, Is.Zero);
            SynergyPreparation.Settle(p, off, 8, RoundOutcome.Win);
            Assert.That(p.Synergy.Resolve, Is.EqualTo(4));
            Assert.That(p.Synergy.LastAdversitySettlement.gold, Is.Zero);
        }

        [TestCase(1,1,0)] [TestCase(3,3,0)] [TestCase(4,5,0)]
        [TestCase(6,8,0)] [TestCase(9,8,0)] [TestCase(10,12,1)] [TestCase(14,16,2)]
        public void AdversityPaysOnceWithoutLegacyItems(int points, int gold, int materials)
        {
            var p = Match(out _).GetPlayer("p1");
            int before = p.Gold;
            p.Synergy.Resolve = points;
            var pair = Pair(SynergyTraits.Adversity, 2);
            SynergyPreparation.Settle(p, pair, 1, RoundOutcome.Win);
            SynergyPreparation.Settle(p, pair, 1, RoundOutcome.Win);
            Assert.That(p.Gold, Is.EqualTo(before + gold));
            Assert.That(p.ItemInventory.Count, Is.EqualTo(materials));
            Assert.That(p.ItemInventory.All(ItemCatalog.IsComponent), Is.True);
            Assert.That(p.Synergy.Resolve, Is.Zero);
        }

        [TestCase(18,22,1,10)] [TestCase(24,28,2,10)] [TestCase(30,35,2,15)]
        [TestCase(36,45,3,15)] [TestCase(45,60,4,20)]
        public void AdversityOffersMatchGrantedItems(int points, int gold, int items, int power)
        {
            var match = Match(out var catalog);
            var p = match.GetPlayer("p1");
            int before = p.Gold;
            p.Synergy.Resolve = points;
            SynergyPreparation.Settle(p, Pair(SynergyTraits.Adversity, 6), 1, RoundOutcome.Win);
            var offers = p.Synergy.Offers;
            Assert.That(offers.Length, Is.EqualTo(3));
            Assert.That(p.Synergy.AdversityPower, Is.EqualTo(power));
            Assert.That(offers[1].gold, Is.EqualTo(gold));
            Assert.That(offers[1].items.Length, Is.EqualTo(items));
            Assert.That(offers[2].items.Any(id => id.StartsWith("emblem-")), Is.True);
            Assert.That(offers.SelectMany(o => o.items), Does.Not.Contain(ItemCatalog.SitrusBerry));
            Assert.That(p.Gold, Is.EqualTo(before));
            SynergyPreparation.Configure(match, catalog, "p1", 3, null, null, 1);
            Assert.That(p.Gold, Is.EqualTo(before + gold));
            Assert.That(p.ItemInventory.Select(ItemCatalog.DefinitionId), Is.EqualTo(offers[1].items));
            Assert.Throws<InvalidOperationException>(() => SynergyPreparation.Configure(match, catalog, "p1", 3, null, null, 0));
        }

        [TestCase(2,30)] [TestCase(4,40)] [TestCase(6,50)]
        public void AdversityTenLossesAndQueuedBoxes(int tier, int expected)
        {
            var match = Match(out var catalog);
            var p = match.GetPlayer("p1");
            var pair = Pair(SynergyTraits.Adversity, tier);
            for (int i = 1; i <= 10; i++) SynergyPreparation.Settle(p, pair, i, RoundOutcome.Loss);
            Assert.That(p.Synergy.Resolve, Is.EqualTo(expected));
            SynergyPreparation.Settle(p, pair, 11, RoundOutcome.Win);
            var first = p.Synergy.Offers[0];
            p.Synergy.Resolve = 18;
            SynergyPreparation.Settle(p, pair, 12, RoundOutcome.Win);
            Assert.That(p.Synergy.AdversityPower, Is.EqualTo(tier == 6 ? 20 : 0));
            int before = p.Gold;
            SynergyPreparation.Configure(match, catalog, "p1", 3, null, null, 0);
            Assert.That(p.Gold, Is.EqualTo(before + first.gold));
            SynergyPreparation.Configure(match, catalog, "p1", 3, null, null, 2);
            Assert.That(p.ItemInventory.Any(id => ItemCatalog.DefinitionId(id).StartsWith("emblem-")), Is.True);
            Assert.That(p.Synergy.Offers, Is.Empty);
        }

        [TestCase(4, 15, 100)] [TestCase(6, 0, 100)] [TestCase(6, 15, 115)]
        public void AdversityPowerRequiresSixAndOnlyAffectsMembers(int count, int power, int expected)
        {
            var defs = Enumerable.Range(0, 6).Select(i => D("member" + i, SynergyTraits.Adversity))
                .Concat(new[] { D("ally"), D("enemy") }).ToArray();
            var match = Match(out var catalog, defs);
            var player = match.GetPlayer("p1");
            player.Synergy.AdversityPower = power;
            var entries = defs.Take(count).Concat(defs.Skip(6)).Select((d, i) =>
            {
                bool enemy = d.Id == "enemy";
                var u = catalog.CreateUnit("u" + i, d.Id, enemy ? "p2" : "p1", UnitRank.One, 0, UnitPlacement.Unplaced);
                return new BattleUnitSetup(u, enemy ? 2 : 1, new BoardPosition(i % 7, enemy ? 7 : 0));
            });
            var battle = BattleStateFactory.Create("power", 4, 20, 30, catalog, entries);
            battle.Tactics.Configure(1, TacticalPerkBattleConfig.Capture(player));
            battle.Synergies.Initialize();
            foreach (var unit in battle.Units)
            {
                int value = unit.DefinitionId.StartsWith("member") ? expected : 100;
                Assert.That(unit.Stats.MaxHP, Is.EqualTo(value * 10).Within(.01));
                Assert.That(unit.EffectiveStats.Attack, Is.EqualTo(value).Within(.01));
                Assert.That(unit.EffectiveStats.SpellPower, Is.EqualTo(value).Within(.01));
            }
        }

        private static MatchState TextureMatch(out PokemonCatalog catalog,string left=SynergyTraits.Torrent,string right=SynergyTraits.Torrent)
        {
            var match=Match(out catalog,D("porygon",SynergyTraits.Mystic,SynergyTraits.Invoker),D("left",left,SynergyTraits.Guardian),D("right",right,SynergyTraits.Guardian));
            match.GetPlayer("p1").SetProgress(0,0,3);
            foreach(var id in new[]{"left","porygon","right"})SharedPoolSystem.RegisterUnit(match,catalog.CreateUnit(id,id,"p1",UnitRank.One,0,
                UnitPlacement.OnBoard(new BoardPosition(id=="left"?2:id=="porygon"?3:4,1))),id);
            return match;
        }
        [Test] public void TextureAndEmblemsOnlyAddOriginsAndCountFamiliesOnce()
        {
            var m=TextureMatch(out var catalog);var p=m.GetPlayer("p1");
            var traits=SynergyPreparation.Traits(p.GetUnit("porygon"),catalog,p);
            Assert.That(traits,Does.Contain(SynergyTraits.Torrent));Assert.That(traits,Does.Not.Contain(SynergyTraits.Guardian));
            Assert.That(SynergyPreparation.Count(p,catalog).Single(c=>c.TraitId==SynergyTraits.Torrent).Count,Is.EqualTo(3));
            p.GetUnit("porygon").AddItem("item:emblem-torrent:1:p1");
            Assert.That(SynergyPreparation.Count(p,catalog).Single(c=>c.TraitId==SynergyTraits.Torrent).Count,Is.EqualTo(3));
            Assert.That(SynergyPreparation.CountUnits(p.Units,catalog).Single(c=>c.TraitId==SynergyTraits.Torrent).Count,Is.EqualTo(3));
        }
        [TestCase("left-missing")][TestCase("right-missing")][TestCase("diagonal")][TestCase("mismatch")][TestCase("edge")]
        public void TextureNeedsBothHorizontalNeighborsWithMatchingNativeOrigins(string scenario)
        {
            var m=TextureMatch(out var catalog,right:scenario=="mismatch"?SynergyTraits.Flame:SynergyTraits.Torrent);var p=m.GetPlayer("p1");
            if(scenario=="left-missing")p.GetUnit("left").ApplyPlacementUnchecked(UnitPlacement.OnBench(0));
            if(scenario=="right-missing")p.GetUnit("right").ApplyPlacementUnchecked(UnitPlacement.OnBench(0));
            if(scenario=="diagonal")p.GetUnit("right").ApplyPlacementUnchecked(UnitPlacement.OnBoard(new BoardPosition(4,2)));
            if(scenario=="edge")p.GetUnit("porygon").ApplyPlacementUnchecked(UnitPlacement.OnBoard(new BoardPosition(0,1)));
            p.GetUnit("porygon").SynergyTargetId="left";
            Assert.That(SynergyPreparation.Traits(p.GetUnit("porygon"),catalog,p),Does.Not.Contain(SynergyTraits.Torrent));
        }
        [Test] public void TextureMysticIsNotCountedTwiceAndEmblemsAreNotCopied()
        {
            var m=TextureMatch(out var catalog,SynergyTraits.Mystic,SynergyTraits.Mystic);var p=m.GetPlayer("p1");
            p.GetUnit("left").AddItem("item:emblem-torrent:1:p1");p.GetUnit("right").AddItem("item:emblem-torrent:2:p1");
            var traits=SynergyPreparation.Traits(p.GetUnit("porygon"),catalog,p);
            Assert.That(traits.Count(t=>t==SynergyTraits.Mystic),Is.EqualTo(1));Assert.That(traits,Does.Not.Contain(SynergyTraits.Torrent));
            Assert.That(SynergyPreparation.Count(p,catalog).Single(c=>c.TraitId==SynergyTraits.Mystic).Count,Is.EqualTo(3));
            Assert.Throws<ArgumentException>(()=>SynergyPreparation.Configure(m,catalog,"p1",0,"porygon","left"));
        }
        [TestCase(1)][TestCase(2)] public void TextureCombatUsesSetupPositionsAndRetainsStartingOriginAfterMovement(int team)
        {
            var m=TextureMatch(out var catalog);var player=m.GetPlayer("p1");
            var own=player.Units.Select(unit=>{
                var cell=unit.Placement.Position.Value;
                if(team==2)cell=PokeChess.Core.Board.HexCoordinates.MirrorCombat(cell);
                return new BattleUnitSetup(catalog.CreateUnit(unit.InstanceId,unit.DefinitionId,"p1",UnitRank.One,0,UnitPlacement.Unplaced),team,cell);
            });
            var enemy=new BattleUnitSetup(catalog.CreateUnit("enemy","left","p2",UnitRank.One,0,UnitPlacement.Unplaced),3-team,new BoardPosition(6,team==1?7:0));
            var battle=BattleStateFactory.Create("texture",1,1,30,catalog,own.Concat(new[]{enemy}));
            var porygon=battle.Units.Single(unit=>unit.DefinitionId=="porygon");
            Assert.That(porygon.TraitIds,Does.Contain(SynergyTraits.Torrent));Assert.That(porygon.TraitIds,Does.Not.Contain(SynergyTraits.Guardian));
            Assert.That(battle.Synergies.TeamCounts(team).Single(c=>c.TraitId==SynergyTraits.Torrent).Count,Is.EqualTo(3));
            battle.TryMoveUnit("right",new BoardPosition(0,3));Assert.That(porygon.TraitIds,Does.Contain(SynergyTraits.Torrent));
        }
        [Test] public void ConfigurationRejectsCombatPhase(){var m=Match(out var catalog);m.TransitionTo(MatchPhase.Combat);Assert.Throws<InvalidOperationException>(()=>SynergyPreparation.Configure(m,catalog,"p1",2,null,SynergyTraits.Flame));}
        [Test] public void RockAndUnitCanSwapInBothDirections(){var m=Match(out var catalog,D("a",SynergyTraits.Earth),D("b",SynergyTraits.Earth));m.GetPlayer("p1").SetProgress(0,0,2);foreach(var id in new[]{"a","b"})SharedPoolSystem.RegisterUnit(m,catalog.CreateUnit(id,id,"p1",UnitRank.One,0,UnitPlacement.OnBoard(new BoardPosition(id=="a"?0:1,0))),id);var player=m.GetPlayer("p1");var origin=SynergyPreparation.PreparationRocks(player,catalog).Single();
            SynergyPreparation.Configure(m,catalog,"p1",1,null,null,0,0,0);
            Assert.That(player.GetUnit("a").Placement.Position,Is.EqualTo(origin));
            Assert.That(player.Synergy.RockTiles.Single(),Is.EqualTo(new BoardPosition(0,0)));
            var result=new PlayerPlacementSystem(catalog).Move(m,"p1","a",UnitPlacement.OnBoard(new BoardPosition(0,0)),player.PlacementRevision);
            Assert.That(result.Outcome,Is.EqualTo(PlacementOutcome.Swapped));
            Assert.That(player.Synergy.RockTiles.Single(),Is.EqualTo(origin));}
        [Test] public void ActiveEarthAutomaticallyPreviewsRocksAndDragChoicePersists()
        {
            var m=Match(out var catalog,D("a",SynergyTraits.Earth),D("b",SynergyTraits.Earth),D("c",SynergyTraits.Earth),D("d",SynergyTraits.Earth));
            var p=m.GetPlayer("p1");p.SetProgress(0,0,4);
            for(int i=0;i<4;i++) {string id=((char)('a'+i)).ToString();SharedPoolSystem.RegisterUnit(m,catalog.CreateUnit(id,id,"p1",UnitRank.One,0,UnitPlacement.OnBoard(new BoardPosition(i,0))),id);}
            var rocks=SynergyPreparation.PreparationRocks(p,catalog);
            Assert.That(rocks.Length,Is.EqualTo(2));Assert.That(rocks.Distinct().Count(),Is.EqualTo(2));
            Assert.That(rocks.Any(t=>p.Units.Any(u=>u.Placement.Position.Value.Equals(t))),Is.False);
            SynergyPreparation.Configure(m,catalog,"p1",1,null,null,0,6,3);
            Assert.That(SynergyPreparation.PreparationRocks(p,catalog)[0],Is.EqualTo(new BoardPosition(6,3)));
            var secondRock = SynergyPreparation.PreparationRocks(p,catalog)[1];
            SynergyPreparation.Configure(m,catalog,"p1",1,null,null,1,6,3);
            Assert.That(SynergyPreparation.PreparationRocks(p,catalog), Is.EqualTo(new[]{secondRock,new BoardPosition(6,3)}));
            var snapshot=new HostCommandProcessor(m,catalog,new LocalRoundCoordinator(m,catalog)).Snapshot("p1");
            Assert.That(snapshot.rockTiles.Select(t=>new BoardPosition(t.column,t.row)),Is.EqualTo(SynergyPreparation.PreparationRocks(p,catalog)));
        }
        [Test] public void InactiveEarthHasNoPreparationRockDespiteStoredSelection()
        {
            var m=Match(out var catalog);var p=m.GetPlayer("p1");p.Synergy.RockTiles=new[]{new BoardPosition(2,2)};
            Assert.That(SynergyPreparation.PreparationRocks(p,catalog),Is.Empty);
        }
        [Test]
        public void GuardianPreparationPlacementIsPrivateAndMirrorsIntoBattle()
        {
            var m = Match(out var catalog, D("a", SynergyTraits.Nature, SynergyTraits.Earth),
                D("b", SynergyTraits.Nature, SynergyTraits.Earth));
            foreach (var player in m.Players)
            {
                player.SetProgress(0, 0, 2);
                new ShopSystem().RefreshForRound(m, player.PlayerId);
                int column = 0;
                foreach (var id in new[] { "a", "b" })
                    SharedPoolSystem.RegisterUnit(m, catalog.CreateUnit(player.PlayerId + id, id, player.PlayerId,
                        UnitRank.One, 0, UnitPlacement.OnBoard(new BoardPosition(column++, 0))), id);
            }
            var p1 = m.GetPlayer("p1");
            var preview = SynergyPreparation.PreparationGuardian(p1, catalog);
            Assert.That(preview.HasValue, Is.True);
            var rock = SynergyPreparation.PreparationRocks(p1, catalog).Single();
            Assert.That(preview.Value, Is.Not.EqualTo(rock));
            const int mode = SynergyPreparation.GuardianPlacementMode;
            SynergyPreparation.Configure(m,catalog,"p1",mode,null,null,0,rock.Column,rock.Row);
            Assert.That(SynergyPreparation.PreparationGuardian(p1,catalog), Is.EqualTo(rock));
            Assert.That(SynergyPreparation.PreparationRocks(p1,catalog).Single(), Is.EqualTo(preview.Value));
            SynergyPreparation.Configure(m,catalog,"p1",mode,null,null,0,0,0);
            Assert.That(p1.GetUnit("p1a").Placement.Position, Is.EqualTo(rock));

            var expected = new BoardPosition(6, 3);
            SynergyPreparation.Configure(m,catalog,"p1",mode,null,null,0,expected.Column,expected.Row);
            SynergyPreparation.Configure(m,catalog,"p2",mode,null,null,0,expected.Column,expected.Row);
            var coordinator = new LocalRoundCoordinator(m, catalog);
            var owner = new HostCommandProcessor(m, catalog, coordinator).Snapshot("p1");
            Assert.That(new BoardPosition(owner.guardianTile.column, owner.guardianTile.row), Is.EqualTo(expected));
            Assert.That(p1.Units.Count, Is.EqualTo(2));
            Assert.That(coordinator.StartCombat(1), Is.True);
            foreach (var unit in coordinator.Battle.Units.Where(unit => unit.IsSynergySummon))
                Assert.That(unit.Position, Is.EqualTo(unit.TeamId == 1 ? expected : PokeChess.Core.Board.HexCoordinates.MirrorCombat(expected)));
            Assert.That(coordinator.Battle.Units.Count(unit => unit.IsSynergySummon), Is.EqualTo(2));
        }
    }
}
