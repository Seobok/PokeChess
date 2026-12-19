using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PokeChess.Core.Battle;
using PokeChess.Core.Match;
using PokeChess.Core.Pokemon;

namespace PokeChess.Client.UI
{
    public sealed partial class PlacementSandboxView
    {
        public LocalRoundCoordinator RoundLoop { get; private set; }
        private UnityEngine.UI.Button roundButton;
        private UnityEngine.UI.Button surrenderButton;
        public UnityEngine.UI.Button SurrenderButton => surrenderButton;
        private RectTransform combatRoot,resultRoot;
        private UnityEngine.UI.Text combatInfo,resultInfo;
        private readonly Dictionary<string,UnityEngine.UI.Text> combatTokens=new Dictionary<string,UnityEngine.UI.Text>();
        private readonly Dictionary<string,float> previousCombatHP=new Dictionary<string,float>();
        private readonly Dictionary<string,float> healFlashUntil=new Dictionary<string,float>();
        private readonly Dictionary<long,RectTransform> combatShots=new Dictionary<long,RectTransform>();
        private BattleState lastVisualBattle;

        private int displayedRound;
        private MatchPhase displayedPhase;
        [SerializeField] private bool randomizedPlaytest;
        private bool soloMatch;
        private bool UsesLocalBots => soloMatch || randomizedPlaytest;

        internal void ConfigureSoloMatch()
        {
            if (soloMatch || IsOnlineMatch) return;
            soloMatch = true;
            // A view reused after an online match already ran Awake.
            if (Match != null) ResetMatchUI();
        }
        private ulong playtestSeed;
        private LocalSimulationBot playtestBot;
        private int playtestBotRound;
        private double lastRoundClick=-1;
        public RoundFlowController RoundFlow { get; private set; }
        [SerializeField, Min(.01f)] private float preparationSeconds = 30;
        private bool automaticRoundFlow = true;
        public bool AutomaticRoundFlowEnabled => automaticRoundFlow;
        private UnityEngine.UI.Text roundTimer;
        private string roundFault => RoundFlow?.Fault?.Message;
        public string RoundTimerText => roundTimer.text;

        public UnityEngine.UI.Button RoundButton => roundButton;
        public string RoundResultText => resultInfo.text;
        private void BuildRoundUI()
        {
            roundTimer=Label("RoundTimer",canvasRect,"",16,new Vector2(730,24),new Vector2(0,337));
            roundTimer.gameObject.SetActive(false);BuildMatchHud();
            header.rectTransform.anchoredPosition=new Vector2(0,267);header.fontSize=14;header.rectTransform.sizeDelta=new Vector2(730,20);
            roundButton=ActionButton("DEV: Start battle",new Vector2(225,32),new Vector2(490,291),AdvanceRound);
            surrenderButton=ActionButton("Surrender",new Vector2(225,24),new Vector2(490,320),SurrenderLocalPlayer);
            combatRoot=Rect("CombatView",canvasRect,new Vector2(600,350),Vector2.zero);
            for(int row=0;row<8;row++)for(int col=0;col<7;col++)
            {
                var cell=Rect("CombatCell_"+col+"_"+row,combatRoot,new Vector2(44,50),CombatPoint(new BoardPosition(col,row)));
                CombatDepthAnchor.SetLayer(cell, CombatDepthLayer.Tile);
                var graphic=cell.gameObject.AddComponent<PlacementHexGraphic>();graphic.color=row<4 ? new Color(.09f,.19f,.25f) : new Color(.23f,.13f,.17f);graphic.raycastTarget=false;
            }
            combatInfo=Label("CombatTime",combatRoot,"",15,new Vector2(170,24),new Vector2(-230,280));
            CombatDepthAnchor.SetLayer(combatInfo.rectTransform, CombatDepthLayer.Overlay);
            resultRoot=Panel("RoundResult",new Vector2(600,280),new Vector2(0,105));
            resultRoot.SetParent(MatchLayer(MatchUiLayer.Popup), false);
            resultInfo=Label("Summary",resultRoot,"",17,new Vector2(565,260),Vector2.zero);
            combatRoot.gameObject.SetActive(false);resultRoot.gameObject.SetActive(false);
            BuildFinalResultUI();BuildResultPresentation();
            BuildSimulationUI();
        }
        private Vector2 CombatPoint(BoardPosition position) {
            bool reversed=IsOnlineMatch ? onlineService?.Combat.Current?.two==onlineService?.WatchingPlayerId && onlineService?.Combat.Current!=null : RoundLoop?.GetBattleFor(localViewedPlayerId)?.Pairing.PlayerTwoId==localViewedPlayerId;
            if(reversed)position=new BoardPosition(6-position.Column,7-position.Row);
            return TablePoint(position);
        }
        private void AttachRoundLoop()
        {
            Simulation?.Cancel();SaveSimulation();Simulation=null;localViewedPlayerId="p1";
            playtestBot = null;
            playtestBotRound = 0;
            RoundLoop=new LocalRoundCoordinator(Match,catalog,skillCatalog:PokeChess.Content.GameContent.CreateSkills(),statusCatalog:PokeChess.Content.GameContent.CreateStatuses());
            RoundLoop.WildItemDropped += (player, position, itemId, index) =>
            {
                if (!IsOnlineMatch && player == Player.PlayerId && player == localViewedPlayerId)
                    PlayItemReward(position, itemId.Split(':')[2], index);
            };
            RoundFlow=new RoundFlowController(RoundLoop,new RoundFlowRules(preparationSeconds));
            automaticRoundFlow=true;lastRoundClick=-1;
            foreach(var token in combatTokens.Values){token.transform.parent.gameObject.SetActive(false);Destroy(token.transform.parent.gameObject);}
            combatTokens.Clear();
            ClearFighterSprites();
            previousCombatHP.Clear();healFlashUntil.Clear();
            lastVisualBattle=null;
            foreach(var shot in combatShots.Values)Destroy(shot.gameObject);combatShots.Clear();
        }
        private void PrepareLocalOpponents()
        {
            if (playtestBot == null || !RoundLoop.PreparationReady || playtestBotRound == Match.RoundNumber)
                return;

            foreach (var opponent in Match.Players)
                if (opponent.PlayerId != Player.PlayerId && !opponent.IsEliminated)
                    playtestBot.Prepare(Match, opponent.PlayerId);
            playtestBotRound = Match.RoundNumber;
        }

        public void ResetOpponent()
        {
            if(Match.Phase!=MatchPhase.Preparation) { Feedback("Opponent setup is available during preparation only.");return; }
            var foe=Match.GetPlayer("p2");
            string definition=catalog.TryGet("slowpoke",out _) ? "slowpoke" : "bulbasaur";
            if(foe.Units.Count==0)SharedPoolSystem.RegisterUnit(Match,catalog.CreateUnit("sandbox-foe",definition,"p2",UnitRank.One,0,UnitPlacement.OnBoard(new BoardPosition(2,0))),definition);
            Feedback("Fixed opponent: one Rank One "+definition+". Round damage applies after all battles finish.");Render();
        }
        public void SurrenderLocalPlayer()
        {
            if(IsOnlineMatch){SendOnlineCommand(MatchCommandKind.Surrender);return;}
            if(Simulation?.Status==SimulationStatus.Running)return;
            CancelDrag("Surrender requested.");
            try
            {
                var result=RoundLoop.Surrender("p1",Match.RoundNumber,Match.Phase);
                Feedback(result.Message+(result.Elimination==null ? "" : " Placement #"+result.Elimination.Placement));
                RoundFlow.RefreshState();Render();
            }
            catch(Exception error) {Feedback("Surrender failed: "+error.Message);Render();}
        }
        public void AdvanceRound()
        {
            if(IsOnlineMatch)return;
            if(Simulation?.Status==SimulationStatus.Running)return;
            if (!automaticRoundFlow || Time.realtimeSinceStartupAsDouble-lastRoundClick < .25f) return;
            lastRoundClick = Time.realtimeSinceStartupAsDouble;
            var phase = Match.Phase; int round = Match.RoundNumber;
            bool pending = RoundLoop.NextPreparationPending; var fault = RoundFlow.Fault;
            int expectedRound = displayedRound; var expectedPhase = displayedPhase;
            CancelDrag("Round requested.");
            bool accepted = RoundFlow.RequestAdvance(expectedRound, expectedPhase);
            RefreshRoundProgress(phase, round, pending, fault);
            if (!accepted && RoundFlow.Fault == null) Feedback("Round request no longer available.");
            Render();
        }

        private void UpdateRoundLoop() => AdvanceRoundTime(Time.unscaledDeltaTime);

        // Same path used by Update and editor integration checks.
        public void AdvanceRoundTime(double elapsedSeconds)
        {
            if(IsOnlineMatch)return;
            if (RoundFlow == null) return;
            if(Simulation!=null)
            {
                Simulation.Advance(simulationFast ? elapsedSeconds*60 : elapsedSeconds,simulationFast ? 300 : 60);
                SaveSimulation();Render();RenderSimulationUI();return;
            }
            if (automaticRoundFlow)
            {
                var phase = Match.Phase; int round = Match.RoundNumber;
                long viewedPlacement = ViewedPlayer.PlacementRevision;
                bool pending = RoundLoop.NextPreparationPending; var fault = RoundFlow.Fault;
                RoundFlow.AdvanceTime(elapsedSeconds);
                RefreshRoundProgress(phase, round, pending, fault);
                if (phase == MatchPhase.Preparation && Match.Phase == phase && ViewedPlayer.PlacementRevision != viewedPlacement)
                    Render();
            }
            RenderRoundUI();
        }

        private void RefreshRoundProgress(MatchPhase phase, int round, bool pending, Exception fault)
        {
            bool changed = phase != Match.Phase || round != Match.RoundNumber
                || pending != RoundLoop.NextPreparationPending || fault != RoundFlow.Fault;
            if (!changed) return;
            if (IsDragging) CancelDrag("Round advanced; drag cancelled.");
            if (RoundFlow.Fault != null)
            {
                var error = RoundFlow.Fault;
                if (fault != error)
                    Debug.LogError($"Round failure: round={Match.RoundNumber} phase={Match.Phase} seed={Match.MatchSeed} {error.Data["BattleContext"]}\n{error}", this);
                Feedback("Round error: " + roundFault);
            }
            else if(Match.Phase==MatchPhase.Finished)Feedback("Match complete. Winner: "+Match.FinalResult.WinnerPlayerId);
            else if (Match.Phase == MatchPhase.Preparation && RoundLoop.PreparationReady)
            {
                PrepareLocalOpponents();
                RecordContextRankUps(RoundLoop.PreparationRankUps);
                foreach (var merge in RoundLoop.PreparationRankUps)
                    if (Player.Units.Any(u => u.InstanceId == merge.ResultUnitId))
                        highlights[merge.ResultUnitId] = Time.unscaledTime + 1.2f;
                Feedback("Next preparation: income / XP applied; deferred merges: " + RoundLoop.PreparationRankUps.Count + ".");
            }
            else if (Match.Phase == MatchPhase.Combat) Feedback("Battle started. Bench move / swap remains available.");
            else if (Match.Phase == MatchPhase.Result) Feedback("Round completed. Income and automatic XP applied.");
            Render();
        }
        private static string OpponentLabel(LocalPairBattle battle,string playerId)
            => battle.Pairing.OpponentOf(playerId)+(battle.IsShadow ? " (SHADOW)" : "");
        private void RenderRoundUI()
        {
            if(roundButton==null || RoundLoop==null)return;
            RoundFlow.RefreshState();
            if (Match.Phase != MatchPhase.Finished && ViewedPlayer.IsEliminated &&
                (localViewedPlayerId != "p1" || ReferenceEquals(resultPresentationMatch, Match) && eliminationDismissed))
            {
                var next = Match.Players.FirstOrDefault(player => !player.IsEliminated);
                if (next != null) SetLocalPlayerView(next.PlayerId);
            }
            displayedRound=Match.RoundNumber;displayedPhase=Match.Phase;RenderMatchHud();
            string clock;
            if(Match.Phase==MatchPhase.Finished) clock="MATCH COMPLETE";
            else if(!automaticRoundFlow) clock="DEBUG INPUT TEST / AUTO PAUSED";
            else if(roundFault!=null) clock="PAUSED / RETRY REQUIRED";
            else if(RoundFlow.AwaitingMatchEnd) clock="WAITING FOR MATCH END";
            else if(RoundLoop.NextPreparationPending) clock="WAITING FOR SHOP REFRESH";
            else if(Match.Phase==MatchPhase.Result && !RoundLoop.ResultReady) clock="WAITING FOR SETTLEMENT";
            else if(Match.Phase==MatchPhase.Preparation && !RoundLoop.PreparationReady) clock="WAITING FOR PREPARATION";
            else if(RoundFlow.IsTimerRunning) clock=Math.Ceiling(RoundFlow.RemainingSeconds).ToString("0")+"s";
            else clock=Match.Phase==MatchPhase.Combat && RoundLoop.GetBattleFor(localViewedPlayerId)?.Battle!=null ? RoundLoop.GetBattleFor(localViewedPlayerId).Battle.ElapsedSeconds.ToString("0.0")+"s" : Match.Phase==MatchPhase.Combat ? "WAITING" : "";
            roundTimer.text="ROUND "+Match.RoundNumber+" / "+Match.Phase.ToString().ToUpperInvariant()+" / "+clock;
            roundTimer.color=roundFault!=null ? new Color(1,.45f,.4f) : RoundFlow.IsTimerRunning && RoundFlow.RemainingSeconds<=5 ? new Color(1,.78f,.36f) : Color.white;
            roundButton.interactable=automaticRoundFlow && !RoundFlow.AwaitingMatchEnd && Player.HP>0 && !Player.IsEliminated &&
                (Match.Phase==MatchPhase.Preparation && (RoundLoop.PreparationReady || RoundLoop.NextPreparationPending) || Match.Phase==MatchPhase.Result);
            ButtonText(roundButton,Match.Phase==MatchPhase.Finished ? "Match complete" : Match.Phase==MatchPhase.Preparation ? (RoundLoop.NextPreparationPending ? "Retry shop refresh" : (roundFault==null ? "DEV: Start battle" : "Retry battle start")) : Match.Phase==MatchPhase.Result ? (RoundLoop.IsSettled ? "DEV: Next round" : "Retry settlement") : "Battle running");
            var ownPair=RoundLoop.GetBattleFor(localViewedPlayerId);
            bool combat=Match.Phase.IsBattlePhase() && ownPair?.Battle!=null;
            header.gameObject.SetActive(!Match.Phase.IsBattlePhase()&&Match.Phase!=MatchPhase.Finished);
            if(Match.Phase==MatchPhase.Combat && ownPair!=null)
                roundTimer.text+=" / VS "+OpponentLabel(ownPair,localViewedPlayerId)+(ownPair.IsComplete ? " / "+ownPair.OutcomeOf(localViewedPlayerId)+" / WAITING FOR OTHER PAIRS" : "");
            combatRoot.gameObject.SetActive(combat);resultRoot.gameObject.SetActive(false);
            foreach(var slot in slots)if(slot.Placement.Kind==PlacementKind.Board)slot.Rect.gameObject.SetActive(!combat);
            foreach(var unit in ViewedPlayer.Units)if(unit.Placement.Kind==PlacementKind.Board && tokens.TryGetValue(unit.InstanceId,out var boardToken))boardToken.gameObject.SetActive(!combat);
            if(combat)
            {
                foreach(var token in combatTokens.Values)token.transform.parent.gameObject.SetActive(false);
                var battle=ownPair.Battle;combatInfo.text=string.Empty;
                var visuals=SkillVisualBattleView.Get(combatRoot,SkillVisuals);
                visuals.SetVenomHud(localViewedPlayerId == Player.PlayerId ? venomHud : null, ownPair.Pairing.PlayerOneId == localViewedPlayerId ? 1 : 2);
                double animationTick = LocalAnimationTick(ownPair);
                visuals.RenderLocal(ownPair,animationTick,(column,row)=>CombatPoint(new BoardPosition(column,row)));
                if(lastVisualBattle!=battle)
                {
                    lastVisualBattle=battle;previousCombatHP.Clear();healFlashUntil.Clear();
                    ClearFighterSprites();
                    foreach(var oldShot in combatShots.Values)Destroy(oldShot.gameObject);combatShots.Clear();
                }
                foreach(var shot in combatShots.Values)shot.gameObject.SetActive(false);
                foreach(var projectile in battle.Projectiles.Active)
                {
                    if(!projectile.SkillDamage.HasValue)continue;
                    if(!combatShots.TryGetValue(projectile.Id,out var shot))
                    {
                        shot=Rect("Projectile_"+projectile.Id,combatRoot,new Vector2(7,7),Vector2.zero);
                        var shotImage=shot.gameObject.AddComponent<UnityEngine.UI.Image>();shotImage.raycastTarget=false;
                        shotImage.color=new Color(1,.8f,.15f);combatShots[projectile.Id]=shot;
                    }
                    shot.gameObject.SetActive(animationTick < projectile.ArrivalTick && !SkillVisualBattleView.UsesProjectileVisual(SkillVisuals,projectile.SkillId,projectile.StepIndex,projectile.Iteration));
                    float progress=(float)(animationTick-projectile.SpawnTick)/Math.Max(1,projectile.ArrivalTick-projectile.SpawnTick);
                    shot.anchoredPosition=Vector2.Lerp(CombatPoint(projectile.LaunchPosition),CombatPoint(projectile.TargetPositionAtLaunch),progress);
                }
                foreach(var unit in battle.Units)
                {
                    if(!combatTokens.TryGetValue(unit.UnitInstanceId,out var label))
                    {
                        var rect=Rect("Fighter_"+unit.UnitInstanceId,combatRoot,new Vector2(43,35),Vector2.zero);
                        var image=rect.gameObject.AddComponent<UnityEngine.UI.Image>();image.color=Color.clear;image.raycastTarget=false;
                        { image.raycastTarget=true; var button=rect.gameObject.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=image;string id=unit.UnitInstanceId;button.onClick.AddListener(()=>SelectUnit(id));var hover=rect.gameObject.AddComponent<UnitHoverTarget>();hover.View=this;hover.UnitId=id; }
                        label=Label("HP",rect,"",10,new Vector2(43,35),Vector2.zero);combatTokens[unit.UnitInstanceId]=label;
                    }
                    label.transform.parent.gameObject.SetActive(unit.IsAlive && unit.IsOnBoard);
                    ((RectTransform)label.transform.parent).anchoredPosition=CombatPoint(unit.Position);
                    if(previousCombatHP.TryGetValue(unit.UnitInstanceId,out var previous)&&unit.CurrentHP>previous)
                        healFlashUntil[unit.UnitInstanceId]=Time.unscaledTime+.4f;
                    previousCombatHP[unit.UnitInstanceId]=unit.CurrentHP;
                    bool healing=healFlashUntil.TryGetValue(unit.UnitInstanceId,out var until)&&Time.unscaledTime<until;
                    bool buffed=battle.StatusEffects.Active.Any(s=>s.TargetId==unit.UnitInstanceId&&s.Definition.CrowdControl==CrowdControlKind.None);
                    var tokenImage=label.transform.parent.GetComponent<UnityEngine.UI.Image>();
                    var selection=tokenImage.GetComponent<UnityEngine.UI.Outline>();
                    if(selection==null){selection=tokenImage.gameObject.AddComponent<UnityEngine.UI.Outline>();selection.effectColor=new Color(.4f,1,1);selection.effectDistance=new Vector2(2,-2);}
                    selection.enabled=unit.UnitInstanceId==selectedUnitId;
                    tokenImage.color=Color.clear;
                    label.text = string.Empty;
                    label.transform.parent.gameObject.SetActive(unit.IsOnBoard&&RenderFighterSprite(ownPair,unit,label));
                }
                visuals.SortCombatDepth(combatTokens.Values.Select(label=>(RectTransform)label.transform.parent)
                    .Concat(BoardObjectDepth(combatRoot)));
            }
            RenderResultPresentation();
            RenderUnitContext();
            RenderLocalSynergies();
            RenderFinalResultUI();
            RenderSimulationUI();
            RenderItemWildUI();
            RenderUnitCryAudio();
            RenderCombatAudio();UpdateTablePresentation();
        }
    }
}
















