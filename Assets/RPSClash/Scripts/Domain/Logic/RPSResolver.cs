using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Resolves standard RPS and same-action level matchups.
    /// Action levels never override standard RPS counters.
    /// </summary>
    public static class RPSResolver
    {
        public static MatchOutcome Resolve(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel)
        {
            if (playerAction != aiAction)
            {
                return ResolveStandardRPS(playerAction, aiAction);
            }

            if (playerLevel > aiLevel)
            {
                return MatchOutcome.PlayerWin;
            }

            if (playerLevel < aiLevel)
            {
                return MatchOutcome.AIWin;
            }

            return MatchOutcome.Clash;
        }

        public static MatchOutcome ResolveStandardRPS(ActionType playerAction, ActionType aiAction)
        {
            if (playerAction == aiAction)
            {
                return MatchOutcome.Draw;
            }

            return DoesBeat(playerAction, aiAction)
                ? MatchOutcome.PlayerWin
                : MatchOutcome.AIWin;
        }

        public static bool DoesBeat(ActionType attacker, ActionType defender)
        {
            return (attacker == ActionType.Rock && defender == ActionType.Scissors)
                || (attacker == ActionType.Paper && defender == ActionType.Rock)
                || (attacker == ActionType.Scissors && defender == ActionType.Paper);
        }

        public static ActionType GetCounterTo(ActionType target)
        {
            return target switch
            {
                ActionType.Rock => ActionType.Paper,
                ActionType.Paper => ActionType.Scissors,
                ActionType.Scissors => ActionType.Rock,
                _ => throw new ArgumentOutOfRangeException(nameof(target), target, null)
            };
        }
    }
}
