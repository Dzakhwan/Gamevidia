using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Calculates Clash scores and value-type ClashResult using C# 9 relational pattern matching.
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

            return baseScore + modifiers.FlatBonus + modifiers.ActionLevelFlatBonus + critScore;
        }

        public static int ClampInputs(int validInputs, int maxValidInputs)
        {
            if (validInputs <= 0) return 0;
            if (maxValidInputs <= 0) return validInputs;
            return validInputs >= maxValidInputs ? maxValidInputs : validInputs;
        }

        public static MatchOutcome ResolveClash(int playerScore, int aiScore) =>
            (playerScore - aiScore) switch
            {
                > 0 => MatchOutcome.PlayerWin,
                < 0 => MatchOutcome.AIWin,
                _ => MatchOutcome.Draw
            };

        public static ClashResult Evaluate(
            int playerValidInputs,
            ClashModifiers playerModifiers,
            int aiValidInputs,
            ClashModifiers aiModifiers)
        {
            int pScore = CalculateScore(playerValidInputs, playerModifiers);
            int aScore = CalculateScore(aiValidInputs, aiModifiers);
            MatchOutcome outcome = ResolveClash(pScore, aScore);

            return new ClashResult(
                ClampInputs(playerValidInputs, playerModifiers.MaxValidInputs),
                pScore,
                ClampInputs(aiValidInputs, aiModifiers.MaxValidInputs),
                aScore,
                outcome);
        }
    }
}
