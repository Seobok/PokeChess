using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        private RectTransform synergyRoot, synergyTooltip;
        private UnityEngine.UI.Button synergyDemoButton;
        private string synergyHovered;
        private int synergyRockChoice;
        private VenomHud venomHud;
        private MysticShopVisuals mysticVisuals;
        private AdversityHud adversityHud;

        private UnityEngine.UI.Button[] adversityChoices;
        private int localMysticTier;
        private RectTransform synergySettings;
        private static string TraitName(string trait) => SynergyTraits.Name(trait);
        private static string TraitList(PokemonDefinition definition) => string.Join(" / ", definition.TraitIds.Select(TraitName));
        private static string SynergyDescription(string trait) => SynergyTraits.Description(trait);
        private void BuildSynergyUI()
        {
            synergyDemoButton = ActionButton("Synergy demo", new Vector2(180,25), new Vector2(-510,337), ResetSynergyDemo);
            header.rectTransform.anchoredPosition = new Vector2(235, 337);
            header.rectTransform.sizeDelta = new Vector2(280, 30); header.fontSize = 10;
            combatRoot.anchoredPosition = new Vector2(0,-28);
            combatInfo.rectTransform.anchoredPosition = new Vector2(235,365);
            combatInfo.rectTransform.sizeDelta = new Vector2(280,24); combatInfo.fontSize = 12;
            BindSynergyHud();
            BuildSynergyObjects();
            venomHud = new VenomHud(canvasRect, flask.Root, itemFont);
            synergySettings = UiPrefab.Instantiate("SynergySettings", MatchLayer(MatchUiLayer.Popup));
            UiPrefab.Bind(synergySettings, "바위 1 위치 변경", () => ConfigureSynergyChoice(1, 0));
            UiPrefab.Bind(synergySettings, "바위 2 위치 변경", () => ConfigureSynergyChoice(1, 1));
            adversityChoices = new[]
            {
                UiPrefab.Bind(synergySettings, "골드", () => ConfigureSynergyChoice(3, 0)),
                UiPrefab.Bind(synergySettings, "장비 조각", () => ConfigureSynergyChoice(3, 1)),
                UiPrefab.Bind(synergySettings, "상징 조각", () => ConfigureSynergyChoice(3, 2))
            };
            UiPrefab.Bind(synergySettings, "닫기", () => synergySettings.gameObject.SetActive(false));
            mysticVisuals = new MysticShopVisuals(mysticOriginVisuals,
                (RectTransform)rerollButton.transform, (RectTransform)shopCards[0].transform);
        }
        private void BuildAdversityUI()
        {
            adversityHud = new AdversityHud(canvasRect, itemFont, resultTitle.rectTransform,
                economyGold.rectTransform, itemInventoryPanel, chest.Root, adversityChoices, MatchLayer(MatchUiLayer.Popup));
        }

        private void ConfigureSynergyChoice(int mode,int slot=0)
        {
            if((IsOnlineMatch?onlineService.LocalMatchState?.phase:Match.Phase)!=MatchPhase.Preparation){Feedback("준비 단계에서 설정하세요.");return;}
            int col=0,row=0;
            if(mode==1){var cells=PokeChess.Core.Board.HexBoardBounds.Preparation.Cells().Where(p=>IsOnlineMatch?!onlineService.LocalMatchState.units.Any(u=>u.placement==PlacementKind.Board&&u.column==p.Column&&u.row==p.Row):!Player.Units.Any(u=>u.Placement.Kind==PlacementKind.Board&&u.Placement.Position.Value.Equals(p))).ToArray();if(cells.Length==0)return;var tile=cells[synergyRockChoice++%cells.Length];col=tile.Column;row=tile.Row;}
            if(IsOnlineMatch)SendOnlineCommand(MatchCommandKind.ConfigureSynergy,c=>{c.bench=mode;c.unitId=selectedUnitId;c.slot=slot;c.column=col;c.row=row;});
            else {var result=commands.ConfigureSynergy(mode,selectedUnitId,null,slot,col,row);Feedback(result.Accepted&&mode==1?"바위 "+(slot+1)+": "+col+", "+row:result.Message);Render();}
        }
        private void RenderLocalSynergies()
        {
            synergyDemoButton.gameObject.SetActive(true);
            var progress = ViewedPlayer.Synergy;
            var battle = Match.Phase == MatchPhase.Combat ? RoundLoop.GetBattleFor(localViewedPlayerId)?.Battle : null;
            var own = battle?.Units.FirstOrDefault(u => u.OwnerPlayerId == localViewedPlayerId);
            var counts = own == null ? SynergyPreparation.Count(ViewedPlayer,catalog) : battle.Synergies.TeamCounts(own.TeamId);
            int earthTier=counts.First(c=>c.TraitId==SynergyTraits.Earth).Tier;
            var preview=Match.Phase==MatchPhase.Preparation&&earthTier>0?SynergyPreparation.PreparationRocks(ViewedPlayer,catalog):Enumerable.Empty<BoardPosition>();
            preview = preview.ToArray();
            RenderEarthPreparation(preview, earthTier);
            RenderNatureGuardian(Match.Phase == MatchPhase.Preparation ? SynergyPreparation.PreparationGuardian(ViewedPlayer, catalog) : null,
                counts.First(count => count.TraitId == SynergyTraits.Nature).Tier);
            RenderPreparationSummonEffects(Match.Phase == MatchPhase.Preparation, Match.MatchId + ":" + localViewedPlayerId, preview, natureGuardianTile, natureGuardianTier);
            int venomTier=counts.First(c=>c.TraitId==SynergyTraits.Venom).Tier;
            int samples=own!=null?battle.Synergies.VenomSampleCount(own.TeamId):ViewedPlayer.Synergy.VenomSamples;
            int research=own!=null?battle.Synergies.VenomResearch(own.TeamId):venomTier>=6&&samples>=120?120:venomTier>=4&&samples>=40?40:venomTier>=2&&samples>=10?10:0;
            venomHud.Show(Match, localViewedPlayerId, Match.RoundNumber,
                localViewedPlayerId == Player.PlayerId && Match.Phase == MatchPhase.Result && ViewedPlayer.Synergy.VenomMinimumRewardRound == Match.RoundNumber);
            bool ownView = localViewedPlayerId == Player.PlayerId;
            CheckTierAudio(Match,counts,ownView && Match.Phase==MatchPhase.Preparation);
            adversityHud.Show(Match, localViewedPlayerId, Match.RoundNumber, Match.Phase,
                ownView && Match.Phase != MatchPhase.Finished, ownView && !Player.IsEliminated,
                ownView ? progress.Offers : null,
                progress.LastAdversitySettlement, progress.LastAdversityChoice);
            localMysticTier = ownView ? counts.First(c => c.TraitId == SynergyTraits.Mystic).Tier : 0;
            RenderSynergyObjects(Match, Match.RoundNumber, ownView && !Player.IsEliminated,
                counts.First(c => c.TraitId == SynergyTraits.Adversity).Tier, progress.Resolve, progress.AdversityLosses,
                progress.AdversityPower, progress.LastAdversitySettlement, venomTier, samples, research);
            RenderLocalMystic();
            RenderSynergies(counts, Match.Phase != MatchPhase.Finished);
        }
        internal static BoardPosition[] OnlinePreparationRockTiles(PublicMatchState state, string watching, int tier)
        {
            if (state.phase != MatchPhase.Preparation || tier == 0) return Array.Empty<BoardPosition>();
            var player = state.players.FirstOrDefault(p => p.id == watching);
            if (player == null || player.eliminated) return Array.Empty<BoardPosition>();
            return (player.rockTiles ?? Array.Empty<CombatCellView>())
                .Where(tile => tile != null && tile.column >= 0 && tile.column < 7 && tile.row >= 0 && tile.row < 4 &&
                    !(player.board ?? Array.Empty<PublicBoardUnit>()).Any(unit => unit.column == tile.column && unit.row == tile.row))
                .Select(tile => new BoardPosition(tile.column, tile.row)).Distinct().Take(tier >= 4 ? 2 : 1).ToArray();
        }

        private void RenderOnlineSynergies(PublicMatchState pub)
        {
            synergyDemoButton.gameObject.SetActive(false);
            var progress = onlineService.LocalMatchState;
            var frame = onlineService.Combat.Current;
            var member=frame?.units.FirstOrDefault(u=>u.owner==onlineService.WatchingPlayerId);
            string watching = onlineService.WatchingPlayerId;
            venomHud.Show(pub.matchId, watching, pub.round,
                pub.phase == MatchPhase.Result && progress?.playerId == watching && progress.venomMinimumRewardRound == pub.round);
            bool combat=pub.phase==MatchPhase.Combat&&frame!=null&&frame.round==pub.round;
            IReadOnlyList<SynergyCount> counts;
            if (pub.phase == MatchPhase.Combat && frame != null && frame.round == pub.round)
                counts = SynergySystem.CountAssignments(frame.units.Where(u => u.owner == onlineService.WatchingPlayerId && !u.isSynergySummon).Select(u => new KeyValuePair<string,IReadOnlyList<string>>(u.definitionId,u.synergyIds??SynergyTraits.ForPokemon(u.definitionId))));
            else
            {
                var player = pub.players.FirstOrDefault(p => p.id == onlineService.WatchingPlayerId);
                counts = SynergySystem.CountAssignments((player?.board ?? Array.Empty<PublicBoardUnit>()).Select(u => new KeyValuePair<string,IReadOnlyList<string>>(u.definitionId,u.synergyIds??SynergyTraits.ForPokemon(u.definitionId))));
            }
            int earthTier=counts.First(c=>c.TraitId==SynergyTraits.Earth).Tier;
            var preview = OnlinePreparationRockTiles(pub, onlineService.WatchingPlayerId, earthTier);
            RenderEarthPreparation(preview, earthTier);
            var guardian = pub.phase == MatchPhase.Preparation && progress != null &&
                onlineService.WatchingPlayerId == progress.playerId ? progress.guardianTile : null;
            RenderNatureGuardian(guardian != null ? new BoardPosition(guardian.column, guardian.row) : (BoardPosition?)null,
                counts.First(count => count.TraitId == SynergyTraits.Nature).Tier);
            RenderPreparationSummonEffects(pub.phase == MatchPhase.Preparation, pub.matchId + ":" + onlineService.WatchingPlayerId, preview, natureGuardianTile, natureGuardianTier);
            if (progress != null)
            {
                int tier = watching == progress.playerId ? counts.First(c => c.TraitId == SynergyTraits.Mystic).Tier : 0;
                mysticVisuals.Show(pub.matchId, progress.playerId, pub.round, pub.phase, tier, progress.mysticTier,
                    progress.freeRerollRound, progress.freeRerollConsumedRound,
                    progress.prophecyOrigin, progress.shop.FirstOrDefault(slot => slot.index == 0)?.prophecyOrigin);
            }
            bool ownView = progress != null && watching == progress.playerId;
            CheckTierAudio(pub.matchId,counts,ownView && pub.phase==MatchPhase.Preparation);
            adversityHud.Show(pub.matchId, progress?.playerId, pub.round, pub.phase,
                ownView && pub.phase != MatchPhase.Finished, ownView && OnlineInputReady && !progress.eliminated,
                progress?.adversityOffers,
                progress?.adversitySettlement ?? default, progress?.adversityChoice ?? default);
            int venomTier = counts.First(c => c.TraitId == SynergyTraits.Venom).Tier;
            int samples = combat && member != null ? member.venomSamples : progress?.venomSamples ?? 0;
            int research = combat ? member?.venomResearch ?? 0 :
                venomTier >= 6 && samples >= 120 ? 120 : venomTier >= 4 && samples >= 40 ? 40 : venomTier >= 2 && samples >= 10 ? 10 : 0;
            RenderSynergyObjects(pub.matchId, pub.round, ownView && !progress.eliminated,
                counts.First(c => c.TraitId == SynergyTraits.Adversity).Tier, progress?.resolve ?? 0,
                progress?.adversityLosses ?? 0, progress?.adversityPower ?? 0,
                progress?.adversitySettlement ?? default, venomTier, samples, research);
            RenderSynergies(counts, pub.phase != MatchPhase.Finished);
        }
        private void RenderLocalMystic()
        {
            if (mysticVisuals == null || Match == null) return;
            var progress = Player.Synergy;
            mysticVisuals.Show(Match, Player.PlayerId, Match.RoundNumber, Match.Phase, localMysticTier, progress.MysticTier,
                progress.FreeRerollRound, progress.FreeRerollConsumedRound,
                progress.ProphecyOrigin, Player.Shop.Slots[0].ProphecyOrigin);
        }

        public void ResetSynergyDemo()
        {
            if (IsOnlineMatch) return;
            CancelDrag("Synergy demo."); catalog = PokeChess.Content.GameContent.CreateCatalog();
            Match = MatchStateFactory.CreateWithPool("synergy-demo", new[] { "p1", "p2" }, catalog, PokeChess.Content.GameContent.CreateDefinitions().Select(d => d.Id), matchSeed: 123);
            string[] species = { "slowpoke", "geodude", "squirtle", "shellder", "chansey", "bulbasaur" };
            var positions = new[] { new BoardPosition(1,3), new BoardPosition(3,3), new BoardPosition(1,0), new BoardPosition(3,1), new BoardPosition(4,3), new BoardPosition(5,3) };
            foreach (var player in Match.Players)
            {
                player.SetProgress(20,0,6);
                for (int i=0;i<species.Length;i++) SharedPoolSystem.RegisterUnit(Match,catalog.CreateUnit(player.PlayerId+"-synergy-"+i,species[i],player.PlayerId,UnitRank.One,0,UnitPlacement.OnBoard(positions[i])),species[i]);
            }
            Match.TransitionTo(MatchPhase.Starting); Match.TransitionTo(MatchPhase.Preparation);
            AttachMinimumMatch(); LastResult=null; Feedback("시너지 데모: 격류 / 수호자. 시너지에 마우스를 올려 효과를 확인하세요."); Render();
        }
    }
}


