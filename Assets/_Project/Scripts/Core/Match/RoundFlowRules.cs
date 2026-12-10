using System;

namespace PokeChess.Core.Match
{
    public sealed class RoundFlowRules
    {
        public const double DefaultResultSeconds = 5;
        public const double DefaultTacticalPerkExtraSeconds = 15;
        public double PreparationSeconds { get; }
        public double TacticalPerkExtraSeconds { get; }
        public double ResultSeconds { get; }
        public int MaxCombatTicksPerUpdate { get; }

        public RoundFlowRules(double preparationSeconds = 30, double resultSeconds = DefaultResultSeconds,
            int maxCombatTicksPerUpdate = 60, double tacticalPerkExtraSeconds = DefaultTacticalPerkExtraSeconds)
        {
            ValidateDuration(preparationSeconds, nameof(preparationSeconds));
            if (double.IsNaN(tacticalPerkExtraSeconds) || double.IsInfinity(tacticalPerkExtraSeconds)
                || tacticalPerkExtraSeconds < 0 || double.IsInfinity(preparationSeconds + tacticalPerkExtraSeconds))
                throw new ArgumentOutOfRangeException(nameof(tacticalPerkExtraSeconds));
            if (double.IsNaN(resultSeconds) || double.IsInfinity(resultSeconds) || resultSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(resultSeconds));
            if (maxCombatTicksPerUpdate < 1)
                throw new ArgumentOutOfRangeException(nameof(maxCombatTicksPerUpdate));
            PreparationSeconds = preparationSeconds;
            TacticalPerkExtraSeconds = tacticalPerkExtraSeconds;
            ResultSeconds = resultSeconds;
            MaxCombatTicksPerUpdate = maxCombatTicksPerUpdate;
        }

        // Round-based so choosing early never shortens or restarts the shared preparation clock.
        public double PreparationDuration(int round) => PreparationSeconds
            + (TacticalPerks.IsSelectionRound(round) ? TacticalPerkExtraSeconds : 0);

        private static void ValidateDuration(double seconds, string name)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0)
                throw new ArgumentOutOfRangeException(name);
        }
    }
}
