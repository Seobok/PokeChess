using System;
using System.Linq;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Match
{
    [Serializable] public sealed class PublicBoardUnit
    {
        public string id,definitionId;public int rank,column,row,evolutionStage;public string[] items,synergyIds;
    }
    [Serializable] public sealed class PublicBenchUnit
    {
        public string id,definitionId;
        public int rank,bench,evolutionStage;
        public string[] items;
    }
    [Serializable] public sealed class PublicPlayer
    {
        public string id,eliminationReason;public int hp,maxHP,level,placement,eliminationRound;public bool eliminated,disconnected;public double reconnectDeadline;public PublicBoardUnit[] board;
        public string[] tacticalPerks = Array.Empty<string>();
        public PublicBenchUnit[] bench = Array.Empty<PublicBenchUnit>();
        public CombatCellView[] rockTiles = Array.Empty<CombatCellView>();
    }
    [Serializable] public sealed class PublicRoundResult
    {
        public string playerId,opponentId,outcome;public bool shadow;public int opponentSurvivors;
    }
    [Serializable] public sealed class PublicMatchState
    {
        public string matchId,winnerPlayerId;public int round;
        public int resultRound;public MatchPhase phase;public long revision;
        public bool wildRound;public string wildPreview;
        public SharedDraftView sharedDraft;
        // Deadline uses the Host network clock; absent outside timed phases.
        public bool hasPhaseDeadline;public double phaseEndsAt;public PublicPlayer[] players;public PublicRoundResult[] results;
    }
    [Serializable] public sealed class OwnerRoundReward
    {
        public int round,baseIncome,interest,streakBonus,totalIncome,goldBefore,goldAfter;
        public int wildClearBonus, victoryBonus;
        public int hpBefore,hpAfter,damage,baseDamage,survivorDamage,xpGranted,levelBefore,levelAfter;
    }
    [Serializable] public sealed class MatchStateSnapshot
    {
        public int protocol=2;public PublicMatchState publicState;public OwnerMatchState ownerState;
    }
    public static class MatchStateProjection
    {
        public static OwnerRoundReward Reward(LocalRoundCoordinator rounds,string playerId)
        {
            if(rounds.LastResult==null||!rounds.LastResult.Income.TryGetValue(playerId,out var value))return null;
            rounds.LastResult.Damage.TryGetValue(playerId,out var damage);rounds.LastResult.XP.TryGetValue(playerId,out var xp);
            return new OwnerRoundReward{round=value.RoundNumber,baseIncome=value.BaseIncome,interest=value.Interest,streakBonus=value.StreakBonus,victoryBonus=value.VictoryBonus,wildClearBonus=value.WildClearBonus,totalIncome=value.TotalIncome,goldBefore=value.GoldBefore,goldAfter=value.GoldAfter,
                hpBefore=damage?.HPBefore??0,hpAfter=damage?.HPAfter??0,damage=damage?.AppliedDamage??0,baseDamage=damage?.BaseDamage??0,survivorDamage=damage?.SurvivorDamage??0,
                xpGranted=xp?.XPGranted??0,levelBefore=xp?.LevelBefore??0,levelAfter=xp?.LevelAfter??0};
        }
        internal static PublicBoardUnit[] Board(PlayerState player, Func<UnitInstance,PlayerState,string[]> traits)
        {
            return player.Units.Where(u => u.Placement.Kind == PlacementKind.Board)
                .Select(u => new PublicBoardUnit {
                    id = u.InstanceId, definitionId = u.DefinitionId, rank = (int)u.Rank,
                    evolutionStage = u.EvolutionStage, column = u.Placement.Position.Value.Column,
                    row = u.Placement.Position.Value.Row, items = u.ItemInstanceIds.ToArray(),
                    synergyIds = traits(u, player)
                }).ToArray();
        }

        private static PublicBoardUnit[] FinishedBoard(PlayerElimination elimination)
        {
            // Public snapshots must not share mutable arrays with the elimination record.
            return elimination.FinalBoard.Select(u => new PublicBoardUnit {
                id = u.id, definitionId = u.definitionId, rank = u.rank, evolutionStage = u.evolutionStage,
                column = u.column, row = u.row, items = u.items.ToArray(), synergyIds = u.synergyIds.ToArray()
            }).ToArray();
        }

        public static PublicMatchState Public(MatchState match,LocalRoundCoordinator rounds,long version)
        {
            return new PublicMatchState{matchId=match.MatchId,round=match.RoundNumber,resultRound=rounds.LastResult?.Round??0,phase=match.Phase,revision=version,sharedDraft=match.SharedDraft,
                wildRound=WildRoundSystem.IsWild(match),wildPreview=WildRoundSystem.IsWild(match)?WildRoundSystem.Preview(match.RoundNumber):null,
                winnerPlayerId=match.FinalResult?.WinnerPlayerId,
                players=match.Players.Select(p=>new PublicPlayer{id=p.PlayerId,hp=p.HP,maxHP=p.Rules.StartingHP,level=p.Level,eliminated=p.IsEliminated,
                    tacticalPerks=p.Perks.Selected.ToArray(),placement=match.FinalResult?.Standings.FirstOrDefault(r=>r.PlayerId==p.PlayerId)?.Placement??p.FinalPlacement??0,eliminationReason=p.Elimination?.Reason.ToString(),eliminationRound=p.Elimination?.Round??0,
                    rockTiles=match.Phase==MatchPhase.Preparation&&!p.IsEliminated
                        ?rounds.BoardRocks(p).Select(tile=>new CombatCellView{column=tile.Column,row=tile.Row}).ToArray():Array.Empty<CombatCellView>(),
                    bench=p.Units.Where(u=>u.Placement.Kind==PlacementKind.Bench).OrderBy(u=>u.Placement.BenchSlot.Value)
                        .Select(u=>new PublicBenchUnit{id=u.InstanceId,definitionId=u.DefinitionId,rank=(int)u.Rank,
                            bench=u.Placement.BenchSlot.Value,evolutionStage=u.EvolutionStage,items=u.ItemInstanceIds.ToArray()}).ToArray(),
                    board=match.Phase == MatchPhase.Finished && p.Elimination?.FinalBoard != null
                        ? FinishedBoard(p.Elimination) : Board(p, rounds.BoardTraits)}).ToArray(),
                results=rounds.LastResult?.PlayerResults.Values.Select(r=>new PublicRoundResult{playerId=r.PlayerId,opponentId=r.OpponentId,outcome=r.Outcome.ToString(),shadow=r.IsShadow,opponentSurvivors=r.OpponentSurvivors}).ToArray()??Array.Empty<PublicRoundResult>()};
        }
    }
    // Applies a whole version atomically; never accepts partial state as an initial baseline.
    public sealed class MatchSnapshotStore
    {
        public PublicMatchState Public {get;private set;}
        public OwnerMatchState Owner {get;private set;}
        public bool Apply(MatchStateSnapshot snapshot,string matchId,string playerId)
        {
            var p=snapshot?.publicState;var o=snapshot?.ownerState;
            if(snapshot?.protocol!=2||p==null||o==null||p.matchId!=matchId||o.matchId!=matchId||o.playerId!=playerId||p.revision!=o.revision||p.round!=o.round||p.phase!=o.phase||
                p.players==null||p.players.Length<2||p.players.Length>8||p.players.Any(v=>v==null||string.IsNullOrEmpty(v.id)||(v.rockTiles!=null&&(v.rockTiles.Length>2||v.rockTiles.Any(tile=>tile==null||tile.column<0||tile.column>=7||tile.row<0||tile.row>=4)))||(v.bench!=null&&(v.bench.Length>9||v.bench.Any(u=>u==null||string.IsNullOrEmpty(u.id)||string.IsNullOrEmpty(u.definitionId)||u.items==null||u.bench<0||u.bench>=9)||v.bench.Select(u=>u.bench).Distinct().Count()!=v.bench.Length))||v.board==null||v.board.Length>28||v.board.Any(u=>u==null||string.IsNullOrEmpty(u.id)||string.IsNullOrEmpty(u.definitionId)||u.items==null||u.column<0||u.column>=7||u.row<0||u.row>=4))||
                p.players.Select(v=>v.id).Distinct().Count()!=p.players.Length||!p.players.Any(v=>v.id==playerId)||p.results==null||o.shop==null||o.shop.Length!=5||o.shop.Any(s=>s==null)||o.units==null||o.inventory==null||o.nextSequence<1||p.revision<0)return false;
            if(Public!=null&&(p.revision<Public.revision||o.nextSequence<Owner.nextSequence))return false;
            Public=p;Owner=o;return true;
        }
        public void Clear(){Public=null;Owner=null;}
    }
}
