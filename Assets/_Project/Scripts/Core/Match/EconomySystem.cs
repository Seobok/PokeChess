using System;

namespace PokeChess.Core.Match
{
    public sealed class EconomySystem
    {
        public EconomyRules Rules { get; }
        public EconomySystem(EconomyRules rules = null) => Rules = rules ?? new EconomyRules();

        // Recomputes from current state; a preview cannot later be submitted as a stale payout.
        public RoundIncome Preview(PlayerState player, int roundNumber, RoundOutcome outcome)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (roundNumber <= 0) throw new ArgumentOutOfRangeException(nameof(roundNumber));
            if (!Enum.IsDefined(typeof(RoundOutcome), outcome)) throw new ArgumentOutOfRangeException(nameof(outcome));
            if (!SharedDraftRules.IsNextBattleRound(player.LastEconomyRound, roundNumber))
                throw new InvalidOperationException("Economy rounds must be settled once, in order.");
            bool wild = player.Rules.EnableWildRounds && WildRoundSystem.IsWildRound(roundNumber);
            bool afterOpening = player.Rules.EnableWildRounds && roundNumber > 3;
            int baseIncome = checked(Rules.BaseIncome + (afterOpening ? 1 : 0));
            int wins = wild ? player.WinStreak : outcome == RoundOutcome.Win ? checked(player.WinStreak + 1) : 0;
            int losses = wild ? player.LoseStreak : outcome == RoundOutcome.Loss ? checked(player.LoseStreak + 1) : 0;
            int interest = Math.Min(player.Gold / Rules.GoldPerInterest, Rules.MaxInterest + (player.Perks.Has(TacticalPerks.Wealth) ? 2 : 0));
            int bonus = Rules.StreakBonus(Math.Max(wins, losses));
            return new RoundIncome(player.PlayerId, roundNumber, outcome, player.Gold,
                baseIncome, interest, bonus, wins, losses,
                wildClearBonus: wild && outcome == RoundOutcome.Win ? (afterOpening ? 5 : 2) : 0,
                victoryBonus: !wild && player.VictoryPaidRound != roundNumber && outcome == RoundOutcome.Win ? Rules.VictoryBonus : 0);
        }

        // Host round coordinator calls during Result after determining eligible recipients.
        // Phase, elimination and pairing policy are outside this calculation service.
        public RoundIncome Settle(PlayerState player, int roundNumber, RoundOutcome outcome)
        {
            var income = Preview(player, roundNumber, outcome);
            player.ApplyRoundIncome(income);
            return income;
        }
    }
}
