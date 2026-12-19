using System;
using System.Collections.Generic;
using System.Linq;
using PokeChess.Core.Battle;
using PokeChess.Core.Pokemon;

namespace PokeChess.Core.Match
{
    public enum BotDifficulty { Easy, Normal, Hard }
    public enum BotStyle { Balanced, Economy, Reroll, Tempo }

    public readonly struct BotProfile
    {
        public readonly BotDifficulty Difficulty;
        public readonly BotStyle Style;
        public BotProfile(BotDifficulty difficulty, BotStyle style)
        {
            Difficulty = difficulty;
            Style = style;
        }
    }

    public sealed partial class LocalSimulationBot
    {
        private readonly EconomyRules economy = new EconomyRules();
        private readonly ItemSystem items = new ItemSystem();
        private static readonly BotProfile[] profiles =
        {
            new BotProfile(BotDifficulty.Normal, BotStyle.Balanced),
            new BotProfile(BotDifficulty.Easy, BotStyle.Tempo),
            new BotProfile(BotDifficulty.Hard, BotStyle.Economy),
            new BotProfile(BotDifficulty.Normal, BotStyle.Reroll),
            new BotProfile(BotDifficulty.Easy, BotStyle.Economy),
            new BotProfile(BotDifficulty.Hard, BotStyle.Reroll),
            new BotProfile(BotDifficulty.Normal, BotStyle.Tempo)
        };

        // Rotate the seven seats without consuming shop or combat randomness.
        public BotProfile ProfileFor(string playerId)
        {
            if (!playerId.StartsWith("p", StringComparison.Ordinal) ||
                !int.TryParse(playerId.Substring(1), out int seat) || seat < 2) return profiles[0];
            return profiles[(int)((seed + (ulong)(seat - 2)) % (ulong)profiles.Length)];
        }

        private PokemonDefinition Definition(UnitInstance unit) => catalog.Get(unit.DefinitionId);
        private static bool Tank(PokemonDefinition d) => d.RoleId.EndsWith("-tank", StringComparison.Ordinal);

        private static int Fit(PokemonDefinition candidate, PokemonDefinition[] team, BotProfile profile)
        {
            var family = SynergyTraits.Family(candidate.Id);
            if (team.Any(d => SynergyTraits.Family(d.Id) == family)) return -4;
            int score = Tank(candidate) && !team.Any(Tank) ? 5 : 0;
            foreach (var trait in candidate.TraitIds)
            {
                int count = team.Where(d => d.TraitIds.Contains(trait))
                    .Select(d => SynergyTraits.Family(d.Id)).Distinct().Count();
                if (count == 0) continue;
                score += SynergyTraits.Thresholds(trait).Contains(count + 1) ? 8 : 3;
            }
            return profile.Difficulty == BotDifficulty.Easy ? score / 2 : score;
        }

        private UnitInstance[] SelectTeam(PlayerState p, BotProfile profile)
        {
            // Draft rewards waiting for bench space belong to the player but cannot move yet.
            var candidates = p.Units.Where(u => u.Placement.Kind != PlacementKind.Unplaced)
                .OrderBy(u => u.InstanceId, StringComparer.Ordinal).ToList();
            var team = new List<UnitInstance>();
            while (team.Count < p.BoardCapacity && candidates.Count > 0)
            {
                var chosen = team.Select(Definition).ToArray();
                var next = candidates.OrderByDescending(u => 15 * (int)u.Rank + 3 * Definition(u).Cost
                    + 3 * u.ItemInstanceIds.Count + Fit(Definition(u), chosen, profile)).First();
                team.Add(next);
                candidates.Remove(next);
            }
            return team.OrderByDescending(u => Tank(Definition(u))).ThenBy(u => Definition(u).BaseStats.AttackRange).ToArray();
        }

        private int PreferredRow(PlayerState p, UnitInstance unit, bool hasLongRange)
        {
            var d = Definition(unit);
            int front = p.Rules.BoardHeight - 1;
            if (Tank(d)) return front;
            int range = d.BaseStats.AttackRange;
            if (range >= 5) return 0;
            if (range == 4 && hasLongRange) return Math.Min(1, front);
            return Math.Max(0, front + 1 - range);
        }

        private PlayerBoardCell Destination(PlayerState p, int row, int rowSize, HashSet<BoardPosition> taken)
        {
            int width = p.Rules.BoardWidth;
            int center = width / 2;
            // Leave a lane between allies where space permits. Fill from the center out.
            int spread = Math.Min(rowSize - 1, (width - 1) / 2);
            bool PreferredColumn(int column) => Math.Abs(column - center) <= spread &&
                (column - center + spread) % 2 == 0;
            var rocks = SynergyPreparation.PreparationRocks(p, catalog);
            var guardian = SynergyPreparation.PreparationGuardian(p, catalog);
            return p.BoardCells.Where(c => !taken.Contains(c.Position) && !rocks.Contains(c.Position)
                    && !Nullable.Equals(guardian, c.Position))
                .OrderBy(c => Math.Abs(c.Position.Row - row))
                .ThenByDescending(c => PreferredColumn(c.Position.Column))
                .ThenBy(c => Math.Abs(c.Position.Column - center))
                .ThenBy(c => c.Position.Column).First();
        }

        private int Reserve(PlayerState p, BotProfile profile)
        {
            if (p.HP * 3 <= p.MaxHP || p.Level == p.Rules.MaxLevel) return 0;
            int step = economy.GoldPerInterest;
            int cap = profile.Style == BotStyle.Tempo ? 2 : profile.Style == BotStyle.Reroll ? 3 : economy.MaxInterest;
            if (profile.Difficulty == BotDifficulty.Hard && p.LoseStreak >= 3) cap = 1;
            return step * Math.Min(cap, p.Gold / step);
        }

        private void ManageShop(MatchState match, PlayerState p, BotProfile profile)
        {
            int reserve = Reserve(p, profile);
            // Sell surplus singles only. Keep pairs, upgrades, equipped units and active board intact.
            var board = p.Board.Select(Definition).ToArray();
            int keep = profile.Style == BotStyle.Reroll ? 6 : 4;
            var surplus = p.Units.Where(u => u.Placement.Kind == PlacementKind.Bench &&
                u.Rank == UnitRank.One && u.ItemInstanceIds.Count == 0 && u.EvolutionStage == 0 &&
                p.Units.Count(other => other.DefinitionId == u.DefinitionId) == 1)
                .OrderBy(u => Fit(Definition(u), board, profile) + 3 * Definition(u).Cost).ToArray();
            foreach (var unit in surplus)
            {
                if (p.Units.Count <= p.BoardCapacity + Math.Min(keep, p.Rules.BenchCapacity - 1)) break;
                trades.Sell(match, p.PlayerId, unit.InstanceId);
            }
            BuyOffers(match, p, profile, reserve);
            int xpBuys = profile.Style == BotStyle.Tempo ? 3 : profile.Style == BotStyle.Reroll ? 1 : 2;
            int saving = profile.Style == BotStyle.Economy && reserve < economy.MaxInterest * economy.GoldPerInterest
                && p.HP * 3 > p.MaxHP ? economy.GoldPerInterest : 0;
            while (xpBuys-- > 0 && p.Level < p.Rules.MaxLevel && p.Units.Count > p.BoardCapacity &&
                p.Gold >= reserve + saving + levels.Rules.PurchaseGoldCost)
                levels.BuyXP(match, p.PlayerId);

            int rolls = profile.Difficulty == BotDifficulty.Easy ? 1 : profile.Style == BotStyle.Reroll ? 4 : 2;
            if (profile.Difficulty == BotDifficulty.Hard && p.HP * 3 <= p.MaxHP) rolls = 6;
            for (int i = 0; i < rolls; i++)
            {
                bool free = p.Perks.HasFreeReroll || SynergyProgress.IsFreeRerollAvailable(p.Synergy.FreeRerollRound, match.RoundNumber);
                if (!free && (p.Gold < reserve + saving + shops.Rules.RerollGoldCost + 2 ||
                    (match.RoundNumber <= 3 && p.Units.Count >= p.BoardCapacity))) break;
                shops.Reroll(match, p.PlayerId);
                BuyOffers(match, p, profile, reserve);
            }
        }

        private void BuyOffers(MatchState match, PlayerState p, BotProfile profile, int reserve)
        {
            for (int attempt = 0; attempt < ShopRules.SlotCount; attempt++)
            {
                var team = SelectTeam(p, profile).Select(Definition).ToArray();
                int best = -1, bestScore = int.MinValue;
                foreach (var slot in p.Shop.Slots)
                {
                    if (slot.IsEmpty || slot.Cost > p.Gold) continue;
                    var d = catalog.Get(slot.DefinitionId);
                    if (p.Units.Any(u => u.DefinitionId == d.Id && u.Rank == UnitRank.Three)) continue;
                    PurchasePreview preview;
                    try { preview = trades.PreviewBuy(match, p.PlayerId, slot.Index, p.Shop.Revision); }
                    catch (InvalidOperationException) { continue; } // Stock or bench unavailable.
                    bool upgrade = preview.RankUpCount > 0;
                    bool needed = team.Length < p.BoardCapacity;
                    if (!needed && !upgrade && p.Gold - preview.Price < reserve) continue;
                    bool owned = p.Units.Any(u => u.DefinitionId == d.Id);
                    int fit = Fit(d, team, profile);
                    if (!needed && !owned && !upgrade && p.Units.Count >= p.BoardCapacity + 2 &&
                        fit < 5 && d.Cost < 4) continue;
                    int score = (upgrade ? 40 : 0) + (owned ? (profile.Style == BotStyle.Reroll ? 19 : 13) : 0)
                        + fit + (needed && p.Gold < 6 ? -d.Cost : 2 * d.Cost);
                    if (score > bestScore) { best = slot.Index; bestScore = score; }
                }
                if (best < 0) break;
                var id = p.Shop.Slots[best].DefinitionId;
                var purchase = trades.BuyWithRankUp(match, p.PlayerId, best, p.Shop.Revision);
                purchaseCounts.TryGetValue(id, out int count);
                purchaseCounts[id] = count + purchase.PurchasedSlots.Count;
            }
        }

        private void EquipTeam(MatchState match, PlayerState p, UnitInstance[] team)
        {
            foreach (string item in p.ItemInventory.ToArray())
            {
                string id = ItemCatalog.DefinitionId(item);
                if (id == null || id == ItemCatalog.Duplicator) continue;
                UnitInstance target = null;
                int best = int.MinValue;
                foreach (var u in team)
                {
                    var d = Definition(u);
                    string component = ItemCatalog.IsComponent(item) ? u.ItemInstanceIds.FirstOrDefault(ItemCatalog.IsComponent) : null;
                    if (component == null && u.ItemInstanceIds.Count >= UnitInstance.MaxItems) continue;
                    var result = component == null ? ItemCatalog.Get(id) : ItemCatalog.Recipe(ItemCatalog.DefinitionId(component), id);
                    if (result == null) continue;
                    if (result.Id.StartsWith("emblem-", StringComparison.Ordinal) &&
                        (d.TraitIds.Contains(result.Id.Substring(7)) || ItemCatalog.Has(u.ItemInstanceIds, result.Id))) continue;
                    var stats = result.Stats;
                    bool ap = d.RoleId.StartsWith("ap-", StringComparison.Ordinal);
                    int defense = stats.armor + stats.resistance + stats.hp / 8;
                    int offense = ap ? stats.power + stats.energy : stats.attack + stats.speed + stats.crit;
                    int score = (Tank(d) ? defense * 2 : defense / 2) + (Tank(d) ? offense / 2 : offense * 2)
                        + 3 * (int)u.Rank + d.Cost - 2 * u.ItemInstanceIds.Count;
                    if (result.Id == ItemCatalog.Moonstone)
                    {
                        if (ItemCatalog.Has(u.ItemInstanceIds, result.Id)) continue;
                        if (!Tank(d)) score += 8;
                    }
                    // Do not strand a damage component on a tank just to finish a mixed recipe.
                    if (component != null)
                    {
                        var incoming = ItemCatalog.Get(id).Stats;
                        bool defensive = incoming.armor + incoming.resistance + incoming.hp > 0;
                        bool offensive = incoming.attack + incoming.power + incoming.speed + incoming.crit + incoming.energy > 0;
                        if (defensive && !Tank(d) || offensive && Tank(d)) score -= 30;
                        else score += 12;
                    }
                    if (score > best) { best = score; target = u; }
                }
                if (target != null) items.Equip(match, p.PlayerId, target.InstanceId, item, p.ItemRevision);
            }
        }
    }
}
