using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Random;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Match
{
    [Serializable] public sealed class SharedDraftCard
    {
        public int id, cost;
        public string definitionId, itemId, pickedBy;
        public SharedDraftPing[] pings;
    }

    [Serializable] public sealed class SharedDraftPing
    {
        public string playerId;
        public int sequence;
        public double remainingSeconds;
    }

    [Serializable] public sealed class SharedDraftView
    {
        public SharedDraftCard[] cards;
        public string[] order;
        public string currentPlayer;
        public bool revealing;
        public double remainingSeconds;
    }

    internal sealed class SharedDraft
    {
        private const double RevealSeconds = 1;
        private readonly MatchState match;
        private readonly PokemonCatalog catalog;
        private readonly DeterministicRandom random;
        private readonly string[] order;
        private readonly SharedDraftCard[] cards;
        private readonly Dictionary<string, string> pending = new Dictionary<string, string>();
        private readonly Dictionary<string, (int card, int sequence, double expires)> pings = new();
        private double elapsed;
        private int pingSequence;
        private int turn = -2;
        private double remaining = RevealSeconds;
        private double finalCaptureRemaining;
        internal int Revision { get; private set; }
        internal bool ReadyToLeave => Complete && finalCaptureRemaining <= 0;
        internal bool Complete => turn >= order.Length || cards.All(card => card.pickedBy != null) ||
            match.Players.Count(player => !player.IsEliminated && player.HP > 0) < 2;
        private string Current => turn >= 0 && !Complete ? order[turn] : null;

        internal SharedDraft(MatchState match, PokemonCatalog catalog)
        {
            this.match = match;
            this.catalog = catalog;
            random = new DeterministicRandom(match.MatchSeed ^ ((ulong)match.RoundNumber << 32) ^ 0x4452414654UL);
            order = SharedDraftRules.PickOrder(match.Players, random);
            var stock = SharedDraftRules.SelectCandidates(match.RoundNumber, order.Length, match.Pool.Stocks, random);
            var items = SharedDraftRules.SelectItems(match.RoundNumber, stock.Length, random);
            cards = stock.Select((entry, index) => new SharedDraftCard { id = index, cost = entry.Cost,
                definitionId = entry.DefinitionId, itemId = items[index] }).ToArray();
            foreach (var card in cards) match.Pool.ReserveDraftCopy(card.definitionId);
        }

        internal SharedDraftView Snapshot() => new SharedDraftView {
            cards = cards.Select(card => new SharedDraftCard { id = card.id, cost = card.cost,
                definitionId = card.definitionId, itemId = card.itemId, pickedBy = card.pickedBy,
                pings = pings.Where(pair => pair.Value.card == card.id).Select(pair => new SharedDraftPing {
                    playerId = pair.Key, sequence = pair.Value.sequence,
                    remainingSeconds = pair.Value.expires - elapsed }).ToArray() }).ToArray(),
            order = (string[])order.Clone(), currentPlayer = Current, revealing = turn == -2,
            remainingSeconds = Complete ? finalCaptureRemaining : remaining
        };

        internal void Advance(double seconds)
        {
            elapsed += seconds;
            finalCaptureRemaining = Math.Max(0, finalCaptureRemaining - seconds);
            if (pings.Count > 0)
                foreach (var playerId in order)
                    if (pings.TryGetValue(playerId, out var ping) && ping.expires <= elapsed)
                    {
                        pings.Remove(playerId);
                        Revision++;
                    }
            if (Complete) return;
            while (!Complete && seconds >= remaining)
            {
                seconds -= remaining;
                if (turn < 0)
                {
                    turn++;
                    remaining = turn == -1 ? SharedDraftRules.InspectionSeconds : SharedDraftRules.TurnSeconds;
                    Revision++;
                    continue;
                }
                var player = match.GetPlayer(Current);
                if (!player.IsEliminated && player.HP > 0 && !HasPicked(player.PlayerId))
                {
                    var available = cards.Where(card => card.pickedBy == null).ToArray();
                    Pick(player.PlayerId, available[random.NextInt(available.Length)].id);
                    if (turn == order.Length - 1 || Complete)
                        finalCaptureRemaining = SharedDraftRules.FinalCaptureSeconds;
                }
                AdvanceTurn();
            }
            if (!Complete) remaining -= seconds;
        }

        private bool HasPicked(string playerId) => cards.Any(card => card.pickedBy == playerId);

        internal bool Pick(string playerId, int id)
        {
            if (match.Phase != MatchPhase.SharedDraft || Current == null || Current != playerId || HasPicked(playerId) ||
                id < 0 || id >= cards.Length || cards[id].pickedBy != null) return false;
            var player = match.GetPlayer(playerId);
            if (player.IsEliminated || player.HP == 0) return false;
            var card = cards[id];
            player.ShopEvolutions.TryGetValue(card.definitionId, out var evolution);
            string unitId = match.NextUnitId(out long sequence);
            var source = catalog.CreateUnit(unitId, evolution?.DefinitionId ?? card.definitionId,
                playerId, UnitRank.One, evolution?.Stage ?? 0, UnitPlacement.OnBench(player.Rules.BenchCapacity));
            var canMerge = player.Units.Count(unit => unit.Placement.Kind != PlacementKind.Unplaced &&
                unit.DefinitionId == source.DefinitionId && unit.EvolutionStage == source.EvolutionStage &&
                unit.Rank == UnitRank.One) >= 2;
            var plan = canMerge || player.FindFirstEmptyBenchSlot().HasValue ?
                RankUpPlan.Build(player, catalog, new[] { source }) : null;
            match.Pool.ReturnDraftCopy(card.definitionId);
            try
            {
                if (plan != null)
                    RankUpSystem.Commit(match, player, plan, new[] { match.Pool.ValidateAcquire(source, card.definitionId) });
                else
                {
                    source.SetPlacement(UnitPlacement.Unplaced);
                    SharedPoolSystem.RegisterUnit(match, source, card.definitionId);
                    pending.Add(playerId, unitId);
                }
            }
            catch
            {
                match.Pool.ReserveDraftCopy(card.definitionId);
                throw;
            }
            match.CommitUnitSequence(sequence);
            player.GrantItemReward(match.RoundNumber, new[] { $"item:{card.itemId}:draft-{match.RoundNumber}:{playerId}" });
            card.pickedBy = playerId;
            foreach (var sender in order)
                if (sender == playerId || (pings.TryGetValue(sender, out var ping) && ping.card == id))
                    pings.Remove(sender);
            // Reward immediately, but only the turn clock may advance the order.
            Revision++;
            if (Complete || turn == order.Length - 1)
                finalCaptureRemaining = Math.Max(remaining, SharedDraftRules.FinalCaptureSeconds);
            return true;
        }

        internal bool Ping(string playerId, int id)
        {
            if (match.Phase != MatchPhase.SharedDraft || Complete || turn == -2 ||
                !order.Contains(playerId) || (Current == playerId && !HasPicked(playerId)) ||
                id < 0 || id >= cards.Length || cards[id].pickedBy != null)
                return false;
            pings[playerId] = (id, ++pingSequence, elapsed + SharedDraftRules.PingSeconds);
            Revision++;
            return true;
        }

        private void AdvanceTurn()
        {
            turn++;
            Revision++;
            remaining = SharedDraftRules.TurnSeconds;
        }

        internal void ReleaseUnclaimed()
        {
            foreach (var card in cards.Where(entry => entry.pickedBy == null)) match.Pool.ReturnDraftCopy(card.definitionId);
        }

        internal bool ResolvePending(bool sell)
        {
            bool changed = false;
            foreach (var entry in pending.ToArray())
            {
                var player = match.GetPlayer(entry.Key);
                var unit = player.Units.FirstOrDefault(candidate => candidate.InstanceId == entry.Value);
                if (unit == null) { pending.Remove(entry.Key); continue; }
                var bench = player.FindFirstEmptyBenchSlot();
                if (bench.HasValue)
                {
                    player.SetPlacement(unit.InstanceId, UnitPlacement.OnBench(bench.Value));
                    new RankUpSystem(catalog).Resolve(match, player.PlayerId, player.PlacementRevision);
                }
                else if (sell)
                {
                    int gold = checked(player.Gold + new ShopTransactionSystem(catalog).SalePrice(unit));
                    var returned = match.Pool.ValidateRelease(new[] { unit });
                    player.RemoveUnit(unit.InstanceId);
                    match.Pool.Release(returned);
                    player.SetProgress(gold, player.XP, player.Level);
                }
                else continue;
                pending.Remove(entry.Key);
                changed = true;
            }
            return changed;
        }
    }

    public static class SharedDraftRules
    {
        public const int InspectionSeconds = 8;
        public const double PingSeconds = 1.5;
        public const int TurnSeconds = 7;
        internal const double FinalCaptureSeconds = .85;

        public static bool IsDraftRound(int round) => round >= 6 && round % 6 == 0;
        internal static bool IsNextBattleRound(int previous, int current) =>
            (long)previous + 1 == current || (long)previous + 2 == current && IsDraftRound(current - 1);
        internal static bool IsEvolutionGrantRound(int round) => IsDraftRound(round + 1);

        internal static string[] PickOrder(IEnumerable<PlayerState> players, DeterministicRandom random)
        {
            var alive = players.Where(player => !player.IsEliminated && player.HP > 0)
                .OrderBy(player => player.PlayerId, StringComparer.Ordinal).ToArray();
            for (int i = alive.Length - 1; i > 0; i--)
            {
                int swap = random.NextInt(i + 1);
                (alive[i], alive[swap]) = (alive[swap], alive[i]);
            }
            return alive.OrderBy(player => player.HP).ThenByDescending(player => player.LoseStreak)
                .Select(player => player.PlayerId).ToArray();
        }

        internal static int[] CandidateCosts(int round, int participants)
        {
            if (!IsDraftRound(round)) throw new ArgumentOutOfRangeException(nameof(round));
            if (participants < 2) throw new ArgumentOutOfRangeException(nameof(participants));
            var costs = new List<int>(participants + 2);
            int stage = round / 6 + 1;
            int lower = stage == 2 ? 2 : stage == 3 ? 3 : 4;
            costs.Add(stage <= 3 ? 1 : 2);
            if (stage >= 3) costs.Add(stage == 3 ? 2 : 3);
            int remaining = participants + 2 - costs.Count;
            for (int i = 0; i < remaining / 2; i++)
            {
                costs.Add(lower);
                costs.Add(lower + 1);
            }
            if (remaining % 2 == 1) costs.Add(stage == 2 ? 3 : stage == 3 ? 2 : 1);
            return costs.ToArray();
        }

        internal static PoolStock[] SelectCandidates(int round, int participants,
            IEnumerable<PoolStock> stock, DeterministicRandom random)
        {
            var available = stock.Where(entry => entry.Available > 0)
                .OrderBy(entry => entry.DefinitionId, StringComparer.Ordinal).ToList();
            var selected = new List<PoolStock>();
            var missing = new List<int>();
            foreach (int cost in CandidateCosts(round, participants))
            {
                if (!Take(cost)) missing.Add(cost);
            }
            foreach (int cost in missing)
            {
                foreach (int alternative in Enumerable.Range(1, 5)
                    .OrderBy(value => Math.Abs(value - cost)).ThenBy(value => value))
                {
                    if (Take(alternative)) break;
                }
            }
            return selected.ToArray();

            bool Take(int cost)
            {
                var options = available.Where(entry => entry.Cost == cost).ToArray();
                if (options.Length == 0) return false;
                var entry = options[random.NextInt(options.Length)];
                selected.Add(entry);
                available.Remove(entry);
                return true;
            }
        }

        internal static string[] SelectItems(int round, int count, DeterministicRandom random)
        {
            bool completed = round >= 24;
            var available = (completed ? ItemCatalog.Completed : ItemCatalog.Components)
                .Where(item => item.Id != ItemCatalog.Moonstone).ToList();
            var result = new string[count];
            for (int index = 0; index < count; index++)
            {
                var item = available[random.NextInt(available.Count)];
                result[index] = item.Id;
                if (completed || item.Id == ItemCatalog.Everstone) available.Remove(item);
            }
            return result;
        }
    }
}
