using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Resolves standard/reversed RPS and same-action matchups using C# 9 tuple pattern matching.
    /// Action levels never override RPS counters; any mirror matchup triggers Clash.
    /// </summary>
    public static class RPSResolver
    {
        public static MatchOutcome Resolve(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            bool isReversed = false)
        {
            return ResolveDetailed(playerAction, playerLevel, aiAction, aiLevel, isReversed).Outcome;
        }

        public static RoundResolution ResolveDetailed(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            bool isReversed = false)
        {
            if (playerAction != aiAction)
            {
                MatchOutcome standardOutcome = ResolveStandardRPS(playerAction, aiAction, isReversed);
                return new RoundResolution(
                    playerAction,
                    playerLevel,
                    aiAction,
                    aiLevel,
                    standardOutcome,
                    ResolutionReason.StandardCounter);
            }

            return new RoundResolution(
                playerAction,
                playerLevel,
                aiAction,
                aiLevel,
                MatchOutcome.Clash,
                ResolutionReason.SameActionClash);
        }

        public static MatchOutcome ResolveStandardRPS(
            ActionType playerAction,
            ActionType aiAction,
            bool isReversed = false)
        {
            if (playerAction == aiAction) return MatchOutcome.Draw;
            return DoesBeat(playerAction, aiAction, isReversed) ? MatchOutcome.PlayerWin : MatchOutcome.AIWin;
        }

        public static bool DoesBeat(ActionType attacker, ActionType defender, bool isReversed = false)
        {
            if (!isReversed)
            {
                return (attacker, defender) switch
                {
                    (ActionType.Rock, ActionType.Scissors) => true,
                    (ActionType.Paper, ActionType.Rock) => true,
                    (ActionType.Scissors, ActionType.Paper) => true,
                    _ => false
                };
            }

            return (attacker, defender) switch
            {
                (ActionType.Rock, ActionType.Paper) => true,
                (ActionType.Paper, ActionType.Scissors) => true,
                (ActionType.Scissors, ActionType.Rock) => true,
                _ => false
            };
        }

        public static ActionType GetCounterTo(ActionType target) =>
            target switch
            {
                ActionType.Rock => ActionType.Paper,
                ActionType.Paper => ActionType.Scissors,
                ActionType.Scissors => ActionType.Rock,
                _ => throw new ArgumentOutOfRangeException(nameof(target), target, null)
            };
    }
}
