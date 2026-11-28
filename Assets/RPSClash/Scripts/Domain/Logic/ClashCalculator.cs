using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Calculates Clash scores and winners using the shared player/AI formula.
    /// </summary>
    public static class ClashCalculator
    {
        public static int CalculateScore(int validInputs, ClashModifiers modifiers)
        {
            if (modifiers == null)
            {
                throw new ArgumentNullException(nameof(modifiers));
            }

            int clampedInputs = ClampInputs(validInputs, modifiers.MaxValidInputs);
            int baseScore = clampedInputs * modifiers.InputMultiplier;
            int critTriggers = modifiers.CritEveryN > 0 ? clampedInputs / modifiers.CritEveryN : 0;
            int critScore = critTriggers * modifiers.CritBonus;

            return baseScore + modifiers.FlatBonus + critScore;
        }

        public static int ClampInputs(int validInputs, int maxValidInputs)
        {
            if (validInputs <= 0) return 0;
            if (validInputs >= maxValidInputs) return maxValidInputs;
            return validInputs;
        }

        public static MatchOutcome ResolveClash(int playerScore, int aiScore)
        {
            if (playerScore > aiScore) return MatchOutcome.PlayerWin;
            if (playerScore < aiScore) return MatchOutcome.AIWin;
            return MatchOutcome.Draw;
        }
    }
}
