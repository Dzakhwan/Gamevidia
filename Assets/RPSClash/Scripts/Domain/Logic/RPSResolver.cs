using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Resolves standard RPS and same-action matchups using C# 9 tuple pattern matching.
    /// Action levels never override standard RPS counters; any mirror matchup triggers Clash.
    /// </summary>
    public static class RPSResolver
    {
        public static MatchOutcome Resolve(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel)
        {
            return ResolveDetailed(playerAction, playerLevel, aiAction, aiLevel).Outcome;
        }

        public static RoundResolution ResolveDetailed(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel)
        {
            if (playerAction != aiAction)
            {
                MatchOutcome standardOutcome = ResolveStandardRPS(playerAction, aiAction);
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

        public static MatchOutcome ResolveStandardRPS(ActionType playerAction, ActionType aiAction) =>
            (playerAction, aiAction) switch
            {
                var (p, a) when p == a => MatchOutcome.Draw,
                (ActionType.Rock, ActionType.Scissors) => MatchOutcome.PlayerWin,
                (ActionType.Paper, ActionType.Rock) => MatchOutcome.PlayerWin,
                (ActionType.Scissors, ActionType.Paper) => MatchOutcome.PlayerWin,
                _ => MatchOutcome.AIWin
            };

        public static bool DoesBeat(ActionType attacker, ActionType defender) =>
            (attacker, defender) switch
            {
                (ActionType.Rock, ActionType.Scissors) => true,
                (ActionType.Paper, ActionType.Rock) => true,
                (ActionType.Scissors, ActionType.Paper) => true,
                _ => false
            };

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
