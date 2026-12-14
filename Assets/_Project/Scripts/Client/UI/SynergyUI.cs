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
        private UnityEngine.UI.Text synergyHelp;
        private string synergyHovered;
        private int synergyRockChoice;
        private RectTransform synergyStacks, venomStack, adversityStack, mysticStack, stormStack, stormBattleHud;
        private RectTransform comebackStack;
        private RectTransform torrentStack, torrentWater;
        private UnityEngine.UI.Text torrentTideLabel;
        private UnityEngine.UI.Text stormPreparationLabel;
        private RectTransform stormPreparationGauge;
        private UnityEngine.UI.Text venomStackTitle, venomStackResearch, adversityStackTitle, mysticStackTitle;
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
            BuildSynergyStackPanel();
            venomHud = new VenomHud(canvasRect, venomStack, itemFont);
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
            mysticVisuals = new MysticShopVisuals(mysticStack, mysticOriginVisuals,
                (RectTransform)rerollButton.transform, (RectTransform)shopCards[0].transform);
        }
        private void BuildSynergyStackPanel()
        {
            var scrollRoot=Rect("SynergyEffects",synergyRoot,new Vector2(134,140),new Vector2(0,-8));
            scrollRoot.anchorMin=scrollRoot.anchorMax=new Vector2(.5f,0);scrollRoot.pivot=new Vector2(.5f,1);
            var viewport=Rect("Viewport",scrollRoot,new Vector2(134,140),Vector2.zero);
            viewport.anchorMin=viewport.anchorMax=new Vector2(.5f,1);viewport.pivot=new Vector2(.5f,1);
            var hit=viewport.gameObject.AddComponent<UnityEngine.UI.Image>();hit.color=new Color(0,0,0,.01f);
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic=false;
            synergyStacks = Rect("SynergyStacks", viewport, new Vector2(134,140),Vector2.zero);
            synergyStacks.anchorMin = synergyStacks.anchorMax = new Vector2(.5f, 1);
            synergyStacks.pivot=new Vector2(.5f,1);
            var scroll=scrollRoot.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport=viewport;scroll.content=synergyStacks;scroll.horizontal=false;
            scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=24;
            venomStack = BuildSynergyStackRow("Venom", out venomStackTitle);
            venomStackResearch = ItemLabel("Research", venomStack, "", 11, new Vector2(83, 17), new Vector2(0, -9));
            adversityStack = BuildSynergyStackRow("Adversity", out adversityStackTitle);
            adversityStack.sizeDelta = new Vector2(134, 122);
            adversityStackTitle.rectTransform.sizeDelta = new Vector2(130, 118);
            adversityStackTitle.rectTransform.anchoredPosition = Vector2.zero;
            comebackStack = BuildSynergyStackRow("ComebackPending", out var comebackTitle);
            comebackStack.sizeDelta = new Vector2(134, 28);
            comebackTitle.rectTransform.anchoredPosition = Vector2.zero;
            comebackTitle.color = new Color32(255, 211, 145, 255);
            comebackTitle.text = "역경 · 다음 PvP 발동 대기";
            mysticStack = BuildSynergyStackRow("Mystic", out mysticStackTitle);
            stormStack = BuildSynergyStackRow("Storm", out var stormTitle);
            stormTitle.gameObject.SetActive(false);
            stormStack.sizeDelta = new Vector2(134, 58);
            stormBattleHud = Rect("BattleHud", stormStack, Vector2.zero, Vector2.zero);
            stormPreparationLabel = ItemLabel("Preparation", stormStack, "폭풍 · 충전 0/4", 12,
                new Vector2(130, 20), new Vector2(0, -15));
            stormPreparationGauge = Rect("PreparationGauge", stormStack, Vector2.zero, new Vector2(0, 10));
            Resources.Load<StormVisuals>("StormVisuals")?.CreateChargeSlots(stormPreparationGauge, Vector2.zero);
            torrentStack = BuildSynergyStackRow("Torrent", out var torrentTitle);
            torrentStack.sizeDelta = new Vector2(134, 54);
            torrentTitle.rectTransform.anchoredPosition = new Vector2(16, 12);
            torrentTitle.text = "격류";
            torrentTideLabel = ItemLabel("NextTide", torrentStack, "", 11, new Vector2(94, 18), new Vector2(16, -9));
            var gauge = Rect("TideGauge", torrentStack, new Vector2(28, 42), new Vector2(-46, 0));
            var mask = Rect("WaterClip", gauge, new Vector2(24, 38), Vector2.zero);
            mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var art = Resources.Load<TorrentVisuals>("TorrentVisuals");
            var water = HudImage("Water", mask, gauge.sizeDelta, Vector2.zero, Color.white);
            water.sprite = art?.gaugeWater;
            water.enabled = water.sprite != null;
            torrentWater = water.rectTransform;
            var gaugeFrame = HudImage("Frame", gauge, gauge.sizeDelta, Vector2.zero, Color.white);
            gaugeFrame.sprite = art?.gaugeFrame;
            gaugeFrame.enabled = gaugeFrame.sprite != null;
            synergyStacks.gameObject.SetActive(false);
        }

        private RectTransform BuildSynergyStackRow(string name, out UnityEngine.UI.Text title)
        {
            var row = HudImage(name, synergyStacks, new Vector2(134, 39), Vector2.zero,
                new Color(.06f, .11f, .22f, .98f)).rectTransform;
            row.anchorMin=row.anchorMax=new Vector2(.5f,1);
            title = ItemLabel("Title", row, "", 11, new Vector2(130, 17), new Vector2(0, 10));
            title.fontStyle = FontStyle.Bold;
            return row;
        }

        private void RenderSynergyStacks(bool venom, int samples, int research, bool adversity,
            int resolve, int losses, int power, int adversityTier, int mysticTier, int mysticBattles, bool freeReroll, bool storm = false, bool stormCombat = false, int torrentTier = 0, double torrentTick = 0, int torrentRate = 30)
        {
            bool mystic = mysticTier > 0 || freeReroll;
            bool comeback = (IsOnlineMatch
                ? onlineService.LocalMatchState?.perks?.comebackPending == true
                : Player.Perks.ComebackPending);
            synergyStacks.gameObject.SetActive(venom || adversity || comeback || mystic || storm || torrentTier > 0);
            float offset = 0;
            SetStackRow(venomStack, venom, ref offset);
            SetStackRow(adversityStack, adversity, ref offset);
            SetStackRow(comebackStack, comeback, ref offset);
            SetStackRow(mysticStack, mystic, ref offset);
            SetStackRow(stormStack, storm, ref offset);
            SetStackRow(torrentStack, torrentTier > 0, ref offset);
            // Rows keep their individual heights; content height controls vertical overflow.
            synergyStacks.sizeDelta=new Vector2(134,Mathf.Max(140,offset));
            if (torrentTier > 0)
            {
                long first = BattleSimulation.ToTicks(4, torrentRate);
                long interval = BattleSimulation.ToTicks(torrentTier == 10 ? 4 : 7, torrentRate);
                double cycle = Math.Max(0, torrentTick - first);
                bool flood = torrentTick < first || ((long)(cycle / interval) % 2 != 0);
                float progress = (float)(torrentTick < first ? Math.Max(0, torrentTick) / first : cycle % interval / interval);
                float fill = flood ? progress : 1 - progress;
                torrentWater.anchoredPosition = Vector2.up * Mathf.Lerp(-42f, 0f, fill);
                torrentTideLabel.text = flood ? "다음 · 밀물" : "다음 · 썰물";
            }
            stormBattleHud.gameObject.SetActive(stormCombat);
            stormPreparationLabel.gameObject.SetActive(!stormCombat);
            stormPreparationGauge.gameObject.SetActive(!stormCombat);

            if (venom)
            {
                venomStackTitle.text = $"{TraitName(SynergyTraits.Venom)} · 표본 {samples}";
                venomStackResearch.text = research > 0 ? $"연구 {research}" : "연구 없음";
            }
            if (adversity)
            {
                int target = AdversityRules.NextTarget(resolve);
                string next = target == 0 ? "최고 등급" : $"다음 투지 {target}\n{AdversityRules.Preview(target)}";
                string status = adversityTier == 0 ? "승리 시 투지 절반" : $"{losses}연패 · 다음 패배 +{AdversityRules.NextGain(adversityTier, losses)}";
                string powerLabel = power == 0 ? "" : $"\n6역경 {(adversityTier == 6 ? "강화" : "저장")} +{power}%";
                string kind = resolve >= AdversityRules.ChoiceThreshold ? "선택 · 장비형" : "현재 보상";
                adversityStackTitle.text = $"역경 · 투지 {resolve}\n{status}\n{kind} {AdversityRules.Grade(resolve)}단계\n{AdversityRules.Preview(resolve)}\n{next}{powerLabel}";
            }
            if (mystic)
            {
                int required = mysticTier == 2 ? 2 : 1;
                mysticStackTitle.text = freeReroll ? "신비 · 무료 리롤" : $"신비 · 리롤 {mysticBattles % required}/{required}";
            }
        }

        private static void SetStackRow(RectTransform row, bool visible, ref float offset)
        {
            row.gameObject.SetActive(visible);
            if (!visible) return;
            row.anchoredPosition = new Vector2(0, -offset - row.rect.height * .5f);
            offset += row.rect.height + 3;
        }

        private void BuildAdversityUI()
        {
            adversityHud = new AdversityHud(canvasRect, itemFont, resultTitle.rectTransform,
                economyGold.rectTransform, itemInventoryPanel, adversityStack, adversityChoices, MatchLayer(MatchUiLayer.Popup));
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
            venomHud.Show(Match, localViewedPlayerId, Match.RoundNumber, battle != null ? research : 0,
                Match.Phase == MatchPhase.Result && ViewedPlayer.Synergy.VenomMinimumRewardRound == Match.RoundNumber);
            bool ownView = localViewedPlayerId == Player.PlayerId;
            adversityHud.Show(Match, localViewedPlayerId, Match.RoundNumber, Match.Phase,
                ownView && Match.Phase != MatchPhase.Finished, ownView && !Player.IsEliminated,
                ownView ? progress.Offers : null,
                progress.LastAdversitySettlement, progress.LastAdversityChoice);
            localMysticTier = ownView ? counts.First(c => c.TraitId == SynergyTraits.Mystic).Tier : 0;
            bool showStacks = Match.Phase != MatchPhase.Finished;
            RenderSynergyStacks(showStacks && venomTier > 0, samples, research,
                showStacks && ownView && (progress.Resolve > 0 || counts.Any(c => c.TraitId == SynergyTraits.Adversity && c.Tier > 0)),
                progress.Resolve, progress.AdversityLosses, progress.AdversityPower, counts.First(c => c.TraitId == SynergyTraits.Adversity).Tier, showStacks ? localMysticTier : 0,
                progress.MysticBattles, showStacks && ownView && SynergyProgress.IsFreeRerollAvailable(progress.FreeRerollRound, Match.RoundNumber),
                showStacks && counts.Any(c => c.TraitId == SynergyTraits.Storm && c.Tier >= 6), battle != null,
                battle != null ? counts.First(c => c.TraitId == SynergyTraits.Torrent).Tier : 0,
                battle?.CurrentTick ?? 0, battle?.TickRate ?? 30);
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
                pub.phase == MatchPhase.Combat && frame?.round == pub.round ? member?.venomResearch ?? 0 : 0,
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
                    progress.mysticBattles, progress.freeRerollRound, progress.freeRerollConsumedRound,
                    progress.prophecyOrigin, progress.shop.FirstOrDefault(slot => slot.index == 0)?.prophecyOrigin);
            }
            bool ownView = progress != null && watching == progress.playerId;
            adversityHud.Show(pub.matchId, progress?.playerId, pub.round, pub.phase,
                ownView && pub.phase != MatchPhase.Finished, ownView && OnlineInputReady && !progress.eliminated,
                progress?.adversityOffers,
                progress?.adversitySettlement ?? default, progress?.adversityChoice ?? default);
            bool showStacks = ownView && pub.phase != MatchPhase.Finished;
            int venomTier = counts.First(c => c.TraitId == SynergyTraits.Venom).Tier;
            int samples = combat && member != null ? member.venomSamples : progress?.venomSamples ?? 0;
            int research = combat ? member?.venomResearch ?? 0 :
                venomTier >= 6 && samples >= 120 ? 120 : venomTier >= 4 && samples >= 40 ? 40 : venomTier >= 2 && samples >= 10 ? 10 : 0;
            RenderSynergyStacks(showStacks && venomTier > 0, samples, research,
                showStacks && (progress.resolve > 0 || counts.Any(c => c.TraitId == SynergyTraits.Adversity && c.Tier > 0)),
                progress?.resolve ?? 0, progress?.adversityLosses ?? 0, progress?.adversityPower ?? 0, counts.First(c => c.TraitId == SynergyTraits.Adversity).Tier,
                showStacks ? counts.First(c => c.TraitId == SynergyTraits.Mystic).Tier : 0,
                progress?.mysticBattles ?? 0, pub.phase != MatchPhase.Finished && ownView && SynergyProgress.IsFreeRerollAvailable(progress?.freeRerollRound ?? 0, pub.round),
                pub.phase != MatchPhase.Finished && counts.Any(c => c.TraitId == SynergyTraits.Storm && c.Tier >= 6), combat,
                combat ? counts.First(c => c.TraitId == SynergyTraits.Torrent).Tier : 0,
                combat ? onlineService.Combat.Tick : 0, combat ? frame.tickRate : 30);
            RenderSynergies(counts, pub.phase != MatchPhase.Finished);
        }
        private void RenderLocalMystic()
        {
            if (mysticVisuals == null || Match == null) return;
            var progress = Player.Synergy;
            mysticVisuals.Show(Match, Player.PlayerId, Match.RoundNumber, Match.Phase, localMysticTier, progress.MysticTier,
                progress.MysticBattles, progress.FreeRerollRound, progress.FreeRerollConsumedRound,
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


