using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using PokeChess.Core.Pokemon;
using PokeChess.Core.Random;

namespace PokeChess.Core.Match
{
    public sealed class ShopSystem
    {
        private readonly IShopCandidateSource candidates;
        public ShopRules Rules { get; }
        // Pool-only mode: use MatchStateFactory.CreateWithPool.
        public ShopSystem() : this(null, true) { }
        private ShopSystem(ShopRules rules, bool poolOnly) { Rules = rules ?? new ShopRules(); }
        public static ShopSystem ForSharedPool(ShopRules rules = null) => new ShopSystem(rules, true);
        public ShopSystem(IShopCandidateSource candidates, ShopRules rules = null)
        {
            this.candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
            Rules = rules ?? new ShopRules();
        }
        private PlayerState ShopPlayer(MatchState match, string playerId, bool allowCombat = false)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            var player = match.GetPlayer(playerId);
            if (player.IsEliminated || player.HP == 0) throw new InvalidOperationException("Player is eliminated.");
            if (match.Phase != MatchPhase.Preparation && !(allowCombat && match.Phase.IsBattlePhase()))
                throw new InvalidOperationException("Shop commands require Preparation.");
            return player;
        }
        private ReadOnlyCollection<ShopSlot> Generate(MatchState match, PlayerState player, out ulong state, out long drawCount, bool freeReroll = false)
        {
            if (player.Rules.MaxLevel != Rules.MaxLevel)
                throw new ArgumentException("Match maximum level must match the shop probability table.");
            if (match.Pool == null && candidates == null) throw new InvalidOperationException("Match has no shared pool.");
            var probabilities = Rules.ForLevel(player.Level);
            var lists = new PokemonDefinition[5][];
            for (int cost=1;cost<=5;cost++)
            {
                if (probabilities[cost-1] == 0 || match.Pool != null) continue;
                var input = candidates.GetCandidates(cost);
                if (input == null) throw new ArgumentException("Null candidate list.");
                var copy = input.ToArray();
                if (copy.Length == 0 || copy.Any(d => d == null || d.Cost != cost)
                    || copy.Select(d => d.Id).Distinct(StringComparer.Ordinal).Count() != copy.Length)
                    throw new ArgumentException("Invalid, empty or duplicate candidates for a positive-probability cost.");
                lists[cost-1] = copy.OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
            }
            var random = new DeterministicRandom(player.Shop.RandomState);
            var slots = new ShopSlot[ShopRules.SlotCount];
            for (int i=0;i<slots.Length;i++)
            {
                int cost = Rules.SelectCost(player.Level, random.NextInt(100));
                PokemonDefinition definition;
                string favoredOrigin = null;
                if (match.Pool != null)
                {
                    int total = match.Pool.TotalAvailable(cost);
                    if (total == 0) { slots[i] = new ShopSlot(i); continue; }
                    definition = match.Pool.SelectDefinition(cost, random.NextInt(total));
                    if(i==0&&freeReroll&&player.Synergy.ProphecyOrigin!=null&&player.Synergy.MysticTier>=6) {
                        var available=match.Pool.Stocks.Where(s=>s.Cost==cost&&s.Available>0&&PokeChess.Core.Battle.SynergyTraits.ForPokemon(s.DefinitionId).Contains(player.Synergy.ProphecyOrigin)).ToArray();
                        int weight=available.Sum(s=>s.Available);
                        if(weight>0){favoredOrigin=player.Synergy.ProphecyOrigin;int roll=random.NextInt(weight);foreach(var entry in available){if(roll<entry.Available){definition=match.Pool.Definition(entry.DefinitionId);break;}roll-=entry.Available;}}
                    }
                }
                else
                {
                    var list = lists[cost-1];
                    definition = list[random.NextInt(list.Length)];
                }
                slots[i] = player.ShopEvolutions.TryGetValue(definition.Id, out var evolution)
                    ? new ShopSlot(i, evolution.DefinitionId, cost, definition.Id, evolution.Stage, favoredOrigin)
                    : new ShopSlot(i, definition.Id, cost, prophecyOrigin: favoredOrigin);
            }
            state = random.State;
            drawCount = checked(player.Shop.RandomDrawCount + random.DrawCount);
            return Array.AsReadOnly(slots);
        }
        // Returns false when locked; even a skipped refresh completes the round once.
        public bool RefreshForRound(MatchState match, string playerId)
        {
            var player = ShopPlayer(match, playerId);
            var shop = player.Shop;
            if (!SharedDraftRules.IsNextBattleRound(shop.LastRefreshRound, match.RoundNumber))
                throw new InvalidOperationException("Automatic shop refresh must run once per round, in order.");
            if (shop.IsInitialized && shop.IsLocked)
            {
                shop.RecordLockedRefresh(match.RoundNumber);
                return false;
            }
            var revision = checked(player.Shop.Revision + 1);
            var slots = Generate(match, player, out var state, out var count);
            shop.Apply(slots, state, count, match.RoundNumber, revision);
            player.Perks.PlannedRefund = false;
            return true;
        }
        public IReadOnlyList<ShopSlot> Reroll(MatchState match, string playerId)
        {
            var player = ShopPlayer(match, playerId, allowCombat: true);
            if (!player.Shop.IsInitialized || player.Shop.LastRefreshRound != match.RoundNumber)
                throw new InvalidOperationException("Automatic shop refresh must complete before shop commands.");
            bool perkFree = player.Perks.HasFreeReroll;
            bool mysticFree = !perkFree && SynergyProgress.IsFreeRerollAvailable(player.Synergy.FreeRerollRound, match.RoundNumber);
            bool free = perkFree || mysticFree;
            if (!free && player.Gold < Rules.RerollGoldCost) throw new InvalidOperationException("Insufficient gold.");
            var revision = checked(player.Shop.Revision + 1);
            var slots = Generate(match, player, out var state, out var count, mysticFree);
            player.SetProgress(player.Gold - (free?0:Rules.RerollGoldCost), player.XP, player.Level);
            player.Perks.PlannedRefund = !free && player.Perks.Has(TacticalPerks.PlannedBuy) && player.Perks.PaidRerolls < 4;
            if (perkFree)
            {
                if (player.Perks.RoundRerolls > 0) player.Perks.RoundRerolls--;
                else player.Perks.StoredRerolls--;
            }
            if (mysticFree)
            {
                player.Synergy.FreeRerollRound = 0;
                player.Synergy.MysticBattles = 0;
                player.Synergy.FreeRerollConsumedRound = match.RoundNumber;
            }
            if (player.Perks.Has(TacticalPerks.Ticket) &&
                TacticalPerks.Random(match, player, 7400 + player.Perks.TicketRolls++).NextInt(100) < 40)
                player.Perks.GrantStoredRerolls(1);
            player.Shop.Apply(slots, state, count, null, revision);
            return slots;
        }
        public void SetLocked(MatchState match, string playerId, bool locked)
        {
            var player = ShopPlayer(match, playerId, allowCombat: true);
            if (!player.Shop.IsInitialized || player.Shop.LastRefreshRound != match.RoundNumber)
                throw new InvalidOperationException("Automatic shop refresh must complete before shop commands.");
            player.Shop.SetLocked(locked);
        }
    }
}
