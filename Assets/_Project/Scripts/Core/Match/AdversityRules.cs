using System;
using System.Linq;
using PokeChess.Core.Random;

namespace PokeChess.Core.Match
{
    [Serializable]
    public sealed class AdversityReward
    {
        public int gold;
        public string[] items;

        internal void Grant(PlayerState player, int round)
        {
            player.SetProgress(checked(player.Gold + gold), player.XP, player.Level);
            for (int i = 0; i < items.Length; i++)
                player.AddInventoryItem($"item:{items[i]}:adversity:{player.PlayerId}:{round}:{i}");
        }
    }

    public static class AdversityRules
    {
        public const int ChoiceThreshold = 18;
        private static readonly (int minimum, int gold, int gear, int components, int emblems)[] Table =
        {
            (1, 1, 0, 0, 0), (4, 5, 0, 0, 0), (6, 8, 0, 0, 0),
            (10, 12, 0, 1, 0), (14, 16, 0, 2, 0), (18, 22, 1, 0, 0),
            (24, 28, 1, 1, 0), (30, 35, 2, 0, 0), (36, 45, 2, 0, 1), (45, 60, 3, 0, 1)
        };
        private static readonly string[] Gear = ItemCatalog.Completed
            .Where(x => x.Id != ItemCatalog.Moonstone && !x.Id.StartsWith("emblem-", StringComparison.Ordinal))
            .Select(x => x.Id).ToArray();
        private static readonly string[] Materials = ItemCatalog.Components
            .Where(x => x.Id != ItemCatalog.Everstone).Select(x => x.Id).ToArray();
        private static readonly string[] Emblems = ItemCatalog.Completed
            .Where(x => x.Id.StartsWith("emblem-", StringComparison.Ordinal)).Select(x => x.Id).ToArray();

        public static int NextGain(int tier, int losses) => tier == 0 ? 0 : tier / 2 + Math.Min(4, losses / 2);
        public static int Power(int points) => points >= 45 ? 20 : points >= 30 ? 15 : points >= 18 ? 10 : points >= 10 ? 5 : 0;
        public static int Grade(int points) => Array.FindLastIndex(Table, x => points >= x.minimum) + 1;
        public static int NextTarget(int points) => Table.FirstOrDefault(x => x.minimum > points).minimum;

        public static string Preview(int points)
        {
            if (points <= 0) return "보상 없음";
            var row = Table[Grade(points) - 1];
            return (points < 4 ? points : row.gold) + "G"
                + (row.gear > 0 ? " 장비" + row.gear : "")
                + (row.components > 0 ? " 재료" + row.components : "")
                + (row.emblems > 0 ? " 상징" + row.emblems : "");
        }

        private static AdversityReward[] Roll(DeterministicRandom random, int points)
        {
            var row = Table[Grade(points) - 1];
            AdversityReward Bundle(int gold, int gear, int materials, int emblems)
            {
                var ids = new string[gear + materials + emblems];
                for (int i = 0; i < ids.Length; i++)
                {
                    var pool = i < gear ? Gear : i < gear + materials ? Materials : Emblems;
                    ids[i] = pool[random.NextInt(pool.Length)];
                }
                return new AdversityReward { gold = gold, items = ids };
            }
            var standard = Bundle(points < 4 ? points : row.gold, row.gear, row.components, row.emblems);
            if (points < ChoiceThreshold) return new[] { standard };
            // Trade equipment for liquidity or an extra emblem. Keep the standard bundle in slot 1.
            return new[] {
                Bundle(row.gold + 8 * row.gear + 4 * row.components + 10 * row.emblems - 1, 0, 1, 0),
                standard,
                Bundle(row.gold - 10, row.gear - 1, row.components, row.emblems + 1)
            };
        }

        internal static void Settle(PlayerState player, int tier, int round, RoundOutcome outcome)
        {
            var p = player.Synergy;
            int before = p.Resolve;
            var result = new AdversitySettlement { round = round };
            if (tier > 0 && outcome == RoundOutcome.Loss)
            {
                p.Resolve = checked(before + NextGain(tier, p.AdversityLosses));
                p.AdversityLosses++;
            }
            else
            {
                p.AdversityLosses = 0;
                if (outcome == RoundOutcome.Win && before > 0)
                {
                    if (tier == 0) p.Resolve /= 2;
                    else
                    {
                        var offers = Roll(p.RewardRandom, before);
                        result.choice = offers.Length > 1;
                        if (result.choice) p.PendingRewards.Enqueue((round, offers));
                        else
                        {
                            offers[0].Grant(player, round);
                            result.gold = offers[0].gold;
                            result.materials = offers[0].items.Length;
                        }
                        if (tier == 6) p.AdversityPower = Math.Max(p.AdversityPower, Power(before));
                        p.Resolve = 0;
                    }
                }
            }
            result.resolveDelta = p.Resolve - before;
            p.LastAdversitySettlement = result;
        }

        internal static void Choose(PlayerState player, int slot)
        {
            var p = player.Synergy;
            if (p.PendingRewards.Count == 0 || slot < 0 || slot > 2)
                throw new InvalidOperationException("선택할 보상이 없습니다.");
            var pending = p.PendingRewards.Peek();
            int sequence = checked(p.LastAdversityChoice.sequence + 1);
            pending.offers[slot].Grant(player, pending.round);
            p.PendingRewards.Dequeue();
            p.LastAdversityChoice = new AdversityChoice { sequence = sequence, slot = slot };
        }
    }
}
