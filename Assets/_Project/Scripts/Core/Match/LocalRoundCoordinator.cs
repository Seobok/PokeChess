using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Board;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Match
{
    public sealed class PlayerRoundResult
    {
        public string PlayerId { get; }
        public string OpponentId { get; }
        public RoundOutcome Outcome { get; }
        public bool IsShadow { get; }
        public int OpponentSurvivors { get; }
        public BattleEndReason Reason { get; }
        public long EndTick { get; }
        internal PlayerRoundResult(string id,string opponent,RoundOutcome outcome,BattleEndReason reason,long tick,bool isShadow=false,int opponentSurvivors=0)
        { PlayerId=id;OpponentId=opponent;Outcome=outcome;Reason=reason;EndTick=tick;IsShadow=isShadow;OpponentSurvivors=opponentSurvivors; }
    }

    public sealed class LocalPairBattle
    {
        private readonly BattleSimulation simulation;
        internal IReadOnlyList<SynergyCount> OneSynergies { get; set; }
        internal IReadOnlyList<SynergyCount> TwoSynergies { get; set; }
        public RoundPairing Pairing { get; }
        public bool IsShadow => Pairing.IsShadow;
        public bool IsWild => Pairing.IsWild;
        public ShadowBoardSnapshot ShadowSnapshot { get; }
        public BattleState Battle { get; }
        public UnitActionRuntime GetActionRuntime(string unitId) => simulation.GetRuntime(unitId);
        public event Action<BattleState> Stepped;
        internal readonly List<(string monster, BoardPosition position, string itemId, int index)> WildDropsThisStep =
            new List<(string, BoardPosition, string, int)>();
        private BattleResult? surrenderResult;
        public BattleResult Result => surrenderResult ?? Battle?.Result ?? emptyResult;
        public BattleEndReason Reason => surrenderResult.HasValue ? BattleEndReason.Surrender : Battle?.EndReason ?? BattleEndReason.Elimination;
        public long EndTick => Battle?.EndTick ?? 0;
        public bool IsComplete => Result!=BattleResult.InProgress;
        private readonly BattleResult emptyResult;
        private int oneSurvivors,twoSurvivors;
        private bool survivorCountsFrozen;
        internal LocalPairBattle(RoundPairing pair,BattleState battle,BattleResult result,ShadowBoardSnapshot shadowSnapshot=null,int oneCount=0,int twoCount=0,
            SkillCatalog skills=null,StatusCatalog statuses=null)
        { Pairing=pair;Battle=battle;emptyResult=result;ShadowSnapshot=shadowSnapshot;oneSurvivors=oneCount;twoSurvivors=twoCount;if(battle!=null){battle.IsPvP=!pair.IsWild;battle.Items.ShadowOpponent=pair.IsShadow;simulation=new BattleSimulation(battle,skillCatalog:skills,statusCatalog:statuses);}FreezeSurvivors(); }
        internal long VisualTicksRemaining { get; private set; }
        internal void Step()
        {
            WildDropsThisStep.Clear();
            if (!IsComplete)
            {
                simulation.Step();
                Stepped?.Invoke(Battle);
                if (IsComplete && Reason == BattleEndReason.Elimination)
                    VisualTicksRemaining = Math.Max(0, Battle.Synergies.OriginVisualEndTick - Battle.CurrentTick);
            }
            else if (VisualTicksRemaining > 0) VisualTicksRemaining--;
            FreezeSurvivors();
        }
        internal void Surrender(string playerId)
        {
            int team=Pairing.PlayerOneId==playerId ? 1 : 2;
            if(Battle!=null)
            {
                foreach(var unit in Battle.Units.Where(u=>u.TeamId==team && u.IsAlive))
                {
                    unit.SetVitals(0,unit.CurrentEnergy);unit.DeathCause=DeathReason.Surrender;
                    if(Battle.Result!=BattleResult.InProgress)Battle.TryRemoveUnit(unit.UnitInstanceId);
                }
                if(Battle.Result==BattleResult.InProgress)simulation.Step();
            }
            bool opponentAlive=Battle!=null ? Battle.Units.Any(u=>u.TeamId!=team && u.IsAlive && u.IsOnBoard) : (team==1 ? twoSurvivors : oneSurvivors)>0;
            surrenderResult=opponentAlive ? (team==1 ? BattleResult.TeamTwoWin : BattleResult.TeamOneWin) : BattleResult.Draw;
            survivorCountsFrozen=false;FreezeSurvivors();
        }
        private void FreezeSurvivors()
        {
            if(!IsComplete || survivorCountsFrozen)return;
            if(Battle!=null)
            {
                oneSurvivors=Battle.Units.Count(u=>u.TeamId==1 && u.IsAlive && (u.IsOnBoard || u.IsEmbarked) && !u.IsSynergySummon);
                twoSurvivors=Battle.Units.Count(u=>u.TeamId==2 && u.IsAlive && (u.IsOnBoard || u.IsEmbarked) && !u.IsSynergySummon);
            }
            survivorCountsFrozen=true;
        }
        public int OpponentSurvivorsOf(string playerId)
        {
            if(!Pairing.Contains(playerId))throw new ArgumentException("Player is not in this battle.",nameof(playerId));
            if(!IsComplete)throw new InvalidOperationException("Battle is still running.");
            FreezeSurvivors();return Pairing.PlayerOneId==playerId ? twoSurvivors : oneSurvivors;
        }
        public RoundOutcome OutcomeOf(string playerId)
        {
            if(!Pairing.Contains(playerId))throw new ArgumentException("Player is not in this battle.",nameof(playerId));
            if(!IsComplete)throw new InvalidOperationException("Battle is still running.");
            if(Result==BattleResult.Draw)return RoundOutcome.Draw;
            return (Result==BattleResult.TeamOneWin)==(Pairing.PlayerOneId==playerId) ? RoundOutcome.Win : RoundOutcome.Loss;
        }
    }

    public sealed class LocalRoundResult
    {
        public int Round { get; }
        // Compatibility for the original two-player sandbox: these refer to its first pair.
        public BattleResult Result { get; }
        public BattleEndReason Reason { get; }
        public long EndTick { get; }
        public IReadOnlyDictionary<string,PlayerRoundResult> PlayerResults { get; }
        private readonly Dictionary<string,RoundIncome> income=new Dictionary<string,RoundIncome>();
        private readonly Dictionary<string,PlayerDamageResult> damage=new Dictionary<string,PlayerDamageResult>();
        public IReadOnlyDictionary<string,PlayerDamageResult> Damage => new ReadOnlyDictionary<string,PlayerDamageResult>(damage);
        private readonly Dictionary<string,LevelProgress> xp=new Dictionary<string,LevelProgress>();
        public IReadOnlyDictionary<string,RoundIncome> Income => new ReadOnlyDictionary<string,RoundIncome>(income);
        public IReadOnlyDictionary<string,LevelProgress> XP => new ReadOnlyDictionary<string,LevelProgress>(xp);
        internal LocalRoundResult(int round,IReadOnlyList<LocalPairBattle> battles)
        {
            Round=round;Result=battles[0].Result;Reason=battles[0].Reason;EndTick=battles[0].EndTick;
            var results=new Dictionary<string,PlayerRoundResult>(StringComparer.Ordinal);
            foreach(var battle in battles)
                foreach(var id in battle.Pairing.ParticipantIds)
                    results.Add(id,new PlayerRoundResult(id,battle.Pairing.OpponentOf(id),battle.OutcomeOf(id),battle.Reason,battle.EndTick,battle.IsShadow,battle.OpponentSurvivorsOf(id)));
            PlayerResults=new ReadOnlyDictionary<string,PlayerRoundResult>(results);
        }
        internal void Record(RoundIncome value) => income[value.PlayerId]=value;
        internal void Record(PlayerDamageResult value) => damage[value.PlayerId]=value;
        internal void Record(LevelProgress value) => xp[value.PlayerId]=value;
    }

    public sealed partial class LocalRoundCoordinator : IRoundFlowRuntime
    {
        private readonly PokemonCatalog catalog;
        internal string[] BoardTraits(UnitInstance unit,PlayerState player)=>SynergyPreparation.Traits(unit,catalog,player);
        internal BoardPosition[] BoardRocks(PlayerState player) => SynergyPreparation.PreparationRocks(player, catalog);
        private readonly SkillCatalog skills;
        private readonly StatusCatalog statuses;
        private readonly EconomySystem economy=new EconomySystem();
        private readonly LevelSystem levels=new LevelSystem();
        private readonly PlayerDamageSystem playerDamage;
        private readonly ShopSystem shops=new ShopSystem();
        private readonly PairingSystem pairing=new PairingSystem();
        private readonly EliminationSystem elimination=new EliminationSystem();
        private IReadOnlyList<LocalPairBattle> battles=Array.Empty<LocalPairBattle>();
        private bool refreshing;
        private readonly HashSet<string> rewardBound=new HashSet<string>();
        private readonly List<UnitRankedUp> preparationRankUps=new List<UnitRankedUp>();
        public IReadOnlyList<UnitRankedUp> PreparationRankUps => preparationRankUps.AsReadOnly();
        public event Action<string, BoardPosition, string, int> WildItemDropped;
        public MatchState Match { get; }
        public bool IsWildRound => WildRoundSystem.IsWild(Match);
        public IReadOnlyList<LocalPairBattle> Battles => battles;
        public BattleState Battle => battles.FirstOrDefault()?.Battle;
        public LocalRoundResult LastResult { get; private set; }
        public bool NextPreparationPending => refreshing;
        public int TickRate => 30;
        private IEnumerable<PlayerState> Survivors => Match.Players.Where(p=>p.HP>0 && !p.IsEliminated);
        public bool PreparationReady => Match.Phase==MatchPhase.Preparation && !refreshing &&
            Survivors.All(p=>p.Shop.IsInitialized && p.Shop.LastRefreshRound==Match.RoundNumber);
        public bool ResultReady => LastResult!=null && LastResult.Round==Match.RoundNumber &&
            LastResult.PlayerResults.Keys.Select(Match.GetPlayer).All(p=>p.Elimination?.Reason==EliminationReason.Surrender || p.Elimination?.Reason==EliminationReason.DisconnectTimeout || p.LastAutomaticXPRound==Match.RoundNumber && p.LastDamageRound==Match.RoundNumber) &&
            Match.Players.All(p=>p.HP>0 || p.IsEliminated);
        public bool IsSettled => ResultReady && LastResult.PlayerResults.Keys.Select(Match.GetPlayer).All(p=>
            p.Elimination?.Reason==EliminationReason.Surrender || p.Elimination?.Reason==EliminationReason.DisconnectTimeout || p.LastEconomyRound==Match.RoundNumber);
        public LocalRoundCoordinator(MatchState match,PokemonCatalog catalog,PlayerDamageRules damageRules=null,
            SkillCatalog skillCatalog=null,StatusCatalog statusCatalog=null)
        {
            Match=match??throw new ArgumentNullException(nameof(match));this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));playerDamage=new PlayerDamageSystem(damageRules);
            skills=skillCatalog;statuses=statusCatalog;
            if(match.Rules.BoardWidth!=7 || match.Rules.BoardHeight!=4)
                throw new ArgumentException("Local round loop requires 7x4 preparation boards.");
            if(match.Phase==MatchPhase.Preparation) {
                foreach(var player in Survivors) { EvolutionPointRules.GrantForPreparation(Match,player.PlayerId); TacticalPerks.Prepare(Match,player,catalog); }
                PreparePairings(match.RoundNumber);TryFinishMatch(match.RoundNumber);
            }
        }
        public RoundPairingPlan PreparePairings(int expectedRound)
        {
            if(!IsWildRound)return pairing.PrepareRound(Match,expectedRound);
            if(Match.Phase!=MatchPhase.Preparation||Match.RoundNumber!=expectedRound)throw new InvalidOperationException("Wild pairing requires current preparation.");
            var ids=Survivors.Select(p=>p.PlayerId).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
            var pairs=ids.Length<2?Array.Empty<RoundPairing>():ids.Select(id=>new RoundPairing(id,"wild-"+WildRoundSystem.Pattern(expectedRound),isWild:true)).ToArray();
            var plan=new RoundPairingPlan(expectedRound,ids,pairs,null,0,0);Match.CommitPairings(plan);return plan;
        }
        public LocalPairBattle GetBattleFor(string playerId) => battles.FirstOrDefault(b=>b.Pairing.Contains(playerId));
        public bool PickSharedDraft(string playerId, int expectedRound, int cardId) =>
            Match.RoundNumber == expectedRound && Match.Phase == MatchPhase.SharedDraft &&
            Match.Draft.Pick(playerId, cardId);
        public bool PingSharedDraft(string playerId, int expectedRound, int cardId) =>
            Match.RoundNumber == expectedRound && Match.Phase == MatchPhase.SharedDraft &&
            !Match.GetPlayer(playerId).IsEliminated && Match.Draft.Ping(playerId, cardId);
        public bool StartCombat(int expectedRound)
        {
            if(Match.Phase!=MatchPhase.Preparation || Match.RoundNumber!=expectedRound || !PreparationReady)return false;
            if(TryFinishMatch(expectedRound))return false;
            foreach (var player in Survivors)
                if (player.Perks.Offers.Count > 0)
                    TacticalPerks.Choose(Match, player.PlayerId, player.Perks.Offers.First(id => TacticalPerks.Get(id).RequiredTrait == null), player.Perks.Revision);
            Match.Draft?.ResolvePending(sell: true);
            if(IsWildRound)return StartWildCombat(expectedRound);
            var plan=PreparePairings(expectedRound);
            if(plan.NoBattleRequired)return false;
            if(plan.RequiresShadow && plan.ShadowPair==null)throw new InvalidOperationException("Missing Shadow source.");
            var players=plan.SurvivorIds.Select(Match.GetPlayer).ToArray();
            // Validate every deployment and construct every snapshot before committing any placement.
            var deployments=players.ToDictionary(p=>p.PlayerId,PlanAutomaticDeployment,StringComparer.Ordinal);
            var nextBattles=new List<LocalPairBattle>();
            foreach(var pair in plan.Pairs.Concat(plan.ShadowPair==null ? Array.Empty<RoundPairing>() : new[]{plan.ShadowPair}))
            {
                var one=DeployedUnits(Match.GetPlayer(pair.PlayerOneId),deployments[pair.PlayerOneId]);
                var two=pair.IsShadow ? Array.Empty<UnitInstance>() : DeployedUnits(Match.GetPlayer(pair.PlayerTwoId),deployments[pair.PlayerTwoId]);
                BattleState battle=null;
                var shadowSnapshot=pair.IsShadow ? plan.FrozenShadow ?? ShadowBoardSnapshot.Capture(Match.GetPlayer(pair.PlayerTwoId),expectedRound,catalog,deployments[pair.PlayerTwoId]) : null;
                int twoCount=shadowSnapshot?.Units.Count ?? two.Length;
                if(one.Length>0 && twoCount>0)
                {
                    var setup=one.Select(u=>new BattleUnitSetup(u,1,DeploymentPosition(u,deployments[pair.PlayerOneId])))
                        .Concat(two.Select(u=>new BattleUnitSetup(u,2,HexCoordinates.MirrorCombat(DeploymentPosition(u,deployments[pair.PlayerTwoId])))));
                    // Canonical pair order is stable; a distinct seed isolates each battle's RNG.
                    ulong seed=BattleSeed(expectedRound,pair);
                    string battleId=Match.MatchId+"-round-"+expectedRound+"-pair-"+nextBattles.Count;
                    var guardianOne = SynergyPreparation.PreparationGuardian(Match.GetPlayer(pair.PlayerOneId), catalog);
                    if (pair.IsShadow)
                        battle = shadowSnapshot.CreateBattle(battleId, seed, TickRate, catalog, setup.Where(s => s.TeamId == 1), guardianOne);
                    else
                    {
                        var guardianTwo = SynergyPreparation.PreparationGuardian(Match.GetPlayer(pair.PlayerTwoId), catalog);
                        battle = BattleStateFactory.Create(battleId, expectedRound, seed, TickRate, catalog, setup,
                            guardianOne: guardianOne, guardianTwo: guardianTwo.HasValue ? HexCoordinates.MirrorCombat(guardianTwo.Value) : (BoardPosition?)null);
                    }
                }
                var emptyResult=one.Length==0 && twoCount==0 ? BattleResult.Draw : one.Length==0 ? BattleResult.TeamTwoWin : BattleResult.TeamOneWin;
                if(battle!=null)foreach(var playerId in pair.ParticipantIds) {
                    var player=Match.GetPlayer(playerId);int team=pair.PlayerOneId==playerId?1:2;
                    battle.VenomSamples[team]=player.Synergy.VenomSamples;
                    battle.Tactics.Configure(team, TacticalPerkBattleConfig.Capture(player));
                    battle.PreparedRocks[team]=SynergyPreparation.PreparationRocks(player,catalog).Select(p=>team==1?p:HexCoordinates.MirrorCombat(p)).ToArray();
                }
                foreach (var id in pair.ParticipantIds)
                {
                    var player = Match.GetPlayer(id);
                    player.Perks.EmptyInventoryRound = !player.ItemInventory.Any(item => ItemCatalog.DefinitionId(item) != null) ? expectedRound : 0;
                    player.Perks.EquippedRound = (battle?.Units.Any(u => u.OwnerPlayerId == id && u.IsOriginalCombatUnit &&
                        u.ItemInstanceIds.Any(TacticalPerks.IsCompletedEquipment)) ?? false) ? expectedRound : 0;
                }
                var pairBattle=new LocalPairBattle(pair,battle,emptyResult,shadowSnapshot,one.Length,twoCount,skills,statuses);
                pairBattle.OneSynergies=battle?.Synergies.TeamCounts(1)??SynergyPreparation.CountUnits(one,catalog);
                pairBattle.TwoSynergies=battle?.Synergies.TeamCounts(2)??SynergyPreparation.CountUnits(two,catalog);
                nextBattles.Add(pairBattle);
            }
            foreach (var player in players)
            {
                player.Perks.StartedBasic.Clear();
                if (player.Perks.Has(TacticalPerks.Patience))
                    foreach (var u in DeployedUnits(player, deployments[player.PlayerId]))
                        if (u.EvolutionStage == 0 && catalog.Get(u.DefinitionId).Evolutions.Count > 0)
                            player.Perks.StartedBasic.Add(u.InstanceId);
                if(deployments[player.PlayerId].Count>0)player.ApplyPlacements(deployments[player.PlayerId]);
            }
            Match.TransitionTo(MatchPhase.Combat);Match.CombatPairs=battles=nextBattles.AsReadOnly();LastResult=null;
            SettleCompletedBattles();
            return true;
        }
        private bool StartWildCombat(int round)
        {
            var players=Survivors.ToArray();
            var deployments=players.ToDictionary(p=>p.PlayerId,PlanAutomaticDeployment,StringComparer.Ordinal);
            var next=new List<LocalPairBattle>();
            foreach(var p in players){
                var one=DeployedUnits(p,deployments[p.PlayerId]);
                var pair=new RoundPairing(p.PlayerId,"wild-"+WildRoundSystem.Pattern(round),isWild:true);
                var setup=one.Select(u=>new BattleUnitSetup(u,1,DeploymentPosition(u,deployments[p.PlayerId])));
                var battle=one.Length==0?null:WildRoundSystem.CreateBattle(Match,catalog,p,setup,TickRate);
                if(battle!=null){battle.IsPvP=false;battle.Tactics.Configure(1,TacticalPerkBattleConfig.Capture(p));battle.VenomSamples[1]=p.Synergy.VenomSamples;battle.PreparedRocks[1]=SynergyPreparation.PreparationRocks(p,catalog);}
                var encounter = new LocalPairBattle(pair,battle,BattleResult.TeamTwoWin,oneCount:one.Length,twoCount:WildRoundSystem.EnemyCount(round),skills:skills,statuses:statuses);
                if (battle != null)
                {
                    var drops = ItemSystem.PlanWildDrops(Match, p, battle);
                    encounter.Stepped += state =>
                    {
                        foreach (var death in state.LifecycleEventsThisTick)
                        {
                            if (death.Kind != BattleLifecycleEventKind.UnitDied || death.DeathReason == DeathReason.Surrender ||
                                !drops.TryGetValue(death.UnitId, out var items)) continue;
                            if (round >= 9 && p.Perks.Has(TacticalPerks.Explorer) && p.Perks.Explorations < 2)
                            {
                                var roll = TacticalPerks.Random(Match, p, 7350);
                                var component = ItemCatalog.Components[roll.NextInt(ItemCatalog.Components.Count)];
                                items.Add($"item:{component.Id}:{round}-{items.Count}:{p.PlayerId}");
                                p.Perks.Explorations++;
                            }
                            p.GrantItemReward(round, items);
                            drops.Remove(death.UnitId);
                            var position = state.Units.First(unit => unit.UnitInstanceId == death.UnitId).Position;
                            for (int i = 0; i < items.Count; i++)
                            {
                                encounter.WildDropsThisStep.Add((death.UnitId, position, items[i], i));
                                WildItemDropped?.Invoke(p.PlayerId, position, items[i], i);
                            }
                        }
                    };
                }
                next.Add(encounter);
            }
            foreach(var p in players)if(deployments[p.PlayerId].Count>0)p.ApplyPlacements(deployments[p.PlayerId]);
            Match.TransitionTo(MatchPhase.Combat);Match.CombatPairs=battles=next.AsReadOnly();LastResult=null;
            SettleCompletedBattles();return true;
        }
        private ulong BattleSeed(int round,RoundPairing pair)
        {
            ulong hash=14695981039346656037UL;
            foreach(char c in pair.PlayerOneId)hash=unchecked((hash^c)*1099511628211UL);
            hash=unchecked((hash^0xFFFFUL)*1099511628211UL);
            foreach(char c in pair.PlayerTwoId)hash=unchecked((hash^c)*1099511628211UL);
            return unchecked(Match.MatchSeed ^ hash ^ (pair.IsShadow ? 0x5348424154544C45UL : 0x424154544C450001UL) ^ (ulong)round*0x9E3779B97F4A7C15UL);
        }
        private static UnitInstance[] DeployedUnits(PlayerState player,IReadOnlyDictionary<string,UnitPlacement> plan) =>
            player.Units.Where(u=>u.Placement.Kind==PlacementKind.Board || plan.ContainsKey(u.InstanceId)).ToArray();
        private static IReadOnlyDictionary<string,UnitPlacement> PlanAutomaticDeployment(PlayerState player)
        {
            var plan=new Dictionary<string,UnitPlacement>(StringComparer.Ordinal);
            int available=player.RemainingDeploymentCapacity;
            if(available<=0)return plan;
            var bench=player.Units.Where(u=>u.Placement.Kind==PlacementKind.Bench).OrderBy(u=>u.Placement.BenchSlot.Value).Take(available).ToArray();
            var cells=player.BoardCells.Where(c=>c.IsEmpty).Take(bench.Length).ToArray();
            for(int i=0;i<cells.Length;i++)plan.Add(bench[i].InstanceId,UnitPlacement.OnBoard(cells[i].Position));
            if(plan.Count>0)player.ValidatePlacementChanges(1);
            return plan;
        }
        private static BoardPosition DeploymentPosition(UnitInstance unit,IReadOnlyDictionary<string,UnitPlacement> plan)
            => plan.TryGetValue(unit.InstanceId,out var placement) ? placement.Position.Value : unit.Placement.Position.Value;
        public void Step()
        {
            if(Match.Phase==MatchPhase.Result) { SettleResultCore(false);return; }
            if(Match.Phase!=MatchPhase.Combat)return;
            foreach(var battle in battles) {
                if(battle.Battle!=null&&!rewardBound.Contains(battle.Battle.BattleId)) {
                    rewardBound.Add(battle.Battle.BattleId);
                    void AwardGold(UnitCombatState unit, int gold) {
                        if(battle.IsShadow&&unit.TeamId==2)return;
                        var player=Match.Players.FirstOrDefault(p=>p.PlayerId==unit.OwnerPlayerId);
                        if(player!=null)player.SetProgress(checked(player.Gold+gold),player.XP,player.Level);
                    }
                    battle.Battle.SkillProcs.GoldAwarded += AwardGold;
                    battle.Battle.Items.GoldAwarded += AwardGold;
                }
                battle.Step();
            }
            SettleCompletedBattles();
        }
        private void SettleCompletedBattles()
        {
            int round = Match.RoundNumber;
            // Keep the final batch on the retryable Result path for elimination and XP checks.
            if (battles.All(b => b.IsComplete))
            {
                if (battles.Any(b => b.VisualTicksRemaining > 0)) return;
                Finish();
                return;
            }
            List<(PlayerState Player, PlayerDamageResult Damage)> pending = null;
            foreach (var battle in battles)
            {
                if (!battle.IsComplete) continue;
                foreach (var id in battle.Pairing.ParticipantIds)
                {
                    var player = Match.GetPlayer(id);
                    if (player.IsEliminated || player.LastDamageRound == round) continue;
                    var damage = playerDamage.Preview(player, round, battle.OutcomeOf(id), battle.OpponentSurvivorsOf(id));
                    if (damage.HPAfter == 0) EliminationSystem.ValidateRelease(Match, player);
                    pending ??= new List<(PlayerState, PlayerDamageResult)>();
                    pending.Add((player, damage));
                }
            }
            if (pending == null) return;
            foreach (var (player, damage) in pending)
            {
                PayVictory(player, damage.Outcome);
                playerDamage.Apply(player, damage);
            }
        }

        private void PayVictory(PlayerState player, RoundOutcome outcome)
        {
            if (IsWildRound || outcome != RoundOutcome.Win || player.VictoryPaidRound == Match.RoundNumber) return;
            // Leave overflow to the retryable economy preflight.
            if (player.Gold > int.MaxValue - economy.Rules.VictoryBonus) return;
            player.SetProgress(player.Gold + economy.Rules.VictoryBonus, player.XP, player.Level);
            player.VictoryPaidRound = Match.RoundNumber;
        }
        private void Finish()
        {
            LastResult=new LocalRoundResult(Match.RoundNumber,battles);
            Match.TransitionTo(MatchPhase.Result);Match.CombatPairs=Array.Empty<LocalPairBattle>();SettleResultCore(false);
        }
        public void SettleResult() => SettleResultCore(true);
        private void SettleResultCore(bool includeEconomy)
        {
            if(Match.Phase==MatchPhase.Finished && Match.FinalResult!=null)return;
            if(Match.Phase!=MatchPhase.Result || LastResult==null || LastResult.Round!=Match.RoundNumber)
                throw new InvalidOperationException("No current completed round.");
            var recipients=LastResult.PlayerResults.Keys.Select(Match.GetPlayer).Where(p=>p.Elimination?.Reason!=EliminationReason.Surrender&&p.Elimination?.Reason!=EliminationReason.DisconnectTimeout).ToArray();
            if(IsWildRound){SettleWildResult(recipients, includeEconomy);return;}
            var damagePlans=recipients.ToDictionary(p=>p.PlayerId,p=>playerDamage.Preview(p,Match.RoundNumber,LastResult.PlayerResults[p.PlayerId].Outcome,LastResult.PlayerResults[p.PlayerId].OpponentSurvivors));
            foreach(var p in recipients)
            {
                if(damagePlans[p.PlayerId].HPAfter==0 && !p.IsEliminated)EliminationSystem.ValidateRelease(Match,p);
                if(includeEconomy && p.LastEconomyRound!=Match.RoundNumber)economy.Preview(p,Match.RoundNumber,LastResult.PlayerResults[p.PlayerId].Outcome);
                if(p.LastAutomaticXPRound!=Match.RoundNumber)
                {
                    if(!SharedDraftRules.IsNextBattleRound(p.LastAutomaticXPRound,Match.RoundNumber))throw new InvalidOperationException("Automatic XP round gap.");
                    levels.PreviewXP(p,levels.Rules.AutomaticXPFor(p, Match.RoundNumber));
                }
            }
            foreach(var p in recipients)
            {
                if (!includeEconomy) PayVictory(p, LastResult.PlayerResults[p.PlayerId].Outcome);
                if(includeEconomy && p.LastEconomyRound!=Match.RoundNumber)LastResult.Record(economy.Settle(p,Match.RoundNumber,LastResult.PlayerResults[p.PlayerId].Outcome));
                if(p.LastAutomaticXPRound!=Match.RoundNumber)LastResult.Record(levels.AwardAutomaticXP(p,Match.RoundNumber));
                SynergyPreparation.Settle(p,battles.First(b=>b.Pairing.Contains(p.PlayerId)),Match.RoundNumber,LastResult.PlayerResults[p.PlayerId].Outcome);
                TacticalPerks.Settle(p,battles.First(b=>b.Pairing.Contains(p.PlayerId)),Match.RoundNumber,LastResult.PlayerResults[p.PlayerId].Outcome);
                playerDamage.Apply(p,damagePlans[p.PlayerId]);LastResult.Record(damagePlans[p.PlayerId]);
            }
            elimination.SettleDamage(Match);
            if (includeEconomy) TryFinishMatch(Match.RoundNumber);
        }
        private void SettleWildResult(PlayerState[] recipients, bool includeEconomy)
        {
            var damagePlans=recipients.ToDictionary(p=>p.PlayerId,p=>playerDamage.Preview(p,Match.RoundNumber,LastResult.PlayerResults[p.PlayerId].Outcome,LastResult.PlayerResults[p.PlayerId].OpponentSurvivors));
            foreach(var p in recipients){
                if(damagePlans[p.PlayerId].HPAfter==0&&!p.IsEliminated)EliminationSystem.ValidateRelease(Match,p);
                var outcome=LastResult.PlayerResults[p.PlayerId].Outcome;
                if(includeEconomy && p.LastEconomyRound!=Match.RoundNumber){
                    var income=economy.Preview(p,Match.RoundNumber,outcome);
                    LastResult.Record(income);
                }
                if(p.LastAutomaticXPRound!=Match.RoundNumber)levels.PreviewXP(p,levels.Rules.AutomaticXPFor(p, Match.RoundNumber));
            }
            foreach(var p in recipients){
                if(includeEconomy && p.LastEconomyRound!=Match.RoundNumber)p.ApplyRoundIncome(LastResult.Income[p.PlayerId]);
                if(p.LastAutomaticXPRound!=Match.RoundNumber)LastResult.Record(levels.AwardAutomaticXP(p,Match.RoundNumber));
                var pair = battles.First(b => b.Pairing.Contains(p.PlayerId));
                var outcome = LastResult.PlayerResults[p.PlayerId].Outcome;
                SynergyPreparation.Settle(p, pair, Match.RoundNumber, outcome);
                playerDamage.Apply(p,damagePlans[p.PlayerId]);LastResult.Record(damagePlans[p.PlayerId]);
            }
            elimination.SettleDamage(Match);
            if (includeEconomy) TryFinishMatch(Match.RoundNumber);
        }
        public bool NextRound(int completedRound)
        {
            if(!refreshing)
            {
                if(completedRound!=Match.RoundNumber)return false;
                if (Match.Phase == MatchPhase.SharedDraft)
                {
                    if (!Match.Draft.Complete) return false;
                    Match.Draft.ReleaseUnclaimed();
                }
                else
                {
                    if (Match.Phase != MatchPhase.Result || !ResultReady) return false;
                    if (!IsSettled) SettleResult();
                    if (Match.Phase == MatchPhase.Finished) return true;
                    if (SharedDraftRules.IsDraftRound(completedRound + 1) && Match.Pool != null)
                    {
                        Match.TransitionTo(MatchPhase.SharedDraft);
                        Match.Draft = new SharedDraft(Match, catalog);
                        battles = Array.Empty<LocalPairBattle>();
                        return true;
                    }
                    Match.Draft = null;
                }
                Match.TransitionTo(MatchPhase.Preparation);refreshing=true;preparationRankUps.Clear();
                if (TryFinishMatch(Match.RoundNumber)) { refreshing = false; return true; }
                PreparePairings(Match.RoundNumber);
            }
            else if(Match.RoundNumber!=completedRound+1)return false;
            foreach(var player in Survivors) { EvolutionPointRules.GrantForPreparation(Match,player.PlayerId); TacticalPerks.Prepare(Match,player,catalog); }
            foreach(var player in Survivors)preparationRankUps.AddRange(new RankUpSystem(catalog).Resolve(Match,player.PlayerId,player.PlacementRevision));
            foreach(var player in Survivors)if(player.Shop.LastRefreshRound!=Match.RoundNumber)shops.RefreshForRound(Match,player.PlayerId);
            PreparePairings(Match.RoundNumber);
            refreshing=false;battles=Array.Empty<LocalPairBattle>();return true;
        }
    }
}



