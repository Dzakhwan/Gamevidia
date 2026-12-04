using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Tracks round count, win/loss scores, and Pokémon-style HP remaining for a single stage.
    /// </summary>
    public sealed class MatchStateModel
    {
        public int TargetWins { get; }
        public int EliminationLosses { get; }
        public int PlayerWins { get; private set; }
        public int AIWins { get; private set; }
        public int RoundNumber { get; private set; }
        public int ConsecutiveClashDraws { get; private set; }

        public int EnemyRemainingHp => Math.Max(0, TargetWins - PlayerWins);
        public int PlayerRemainingHp => Math.Max(0, EliminationLosses - AIWins);
        public bool IsPlayerStageWinner => PlayerWins >= TargetWins;
        public bool IsPlayerEliminated => AIWins >= EliminationLosses;
        public bool IsStageFinished => IsPlayerStageWinner || IsPlayerEliminated;

        public MatchStateModel(int targetWins, int eliminationLosses)
        {
            TargetWins = Math.Max(1, targetWins);
            EliminationLosses = Math.Max(1, eliminationLosses);
            PlayerWins = 0;
            AIWins = 0;
            RoundNumber = 1;
            ConsecutiveClashDraws = 0;
        }

        public void RecordRoundOutcome(MatchOutcome outcome, bool wasFromClash = false)
        {
            switch (outcome)
            {
                case MatchOutcome.PlayerWin:
                    PlayerWins++;
                    ConsecutiveClashDraws = 0;
                    break;
                case MatchOutcome.AIWin:
                    AIWins++;
                    ConsecutiveClashDraws = 0;
                    break;
                case MatchOutcome.Draw:
                    if (wasFromClash)
                    {
                        ConsecutiveClashDraws++;
                    }
                    break;
                case MatchOutcome.Clash:
                    throw new ArgumentException("Clash must be resolved to PlayerWin, AIWin, or Draw before recording.", nameof(outcome));
            }

            if (!IsStageFinished)
            {
                RoundNumber++;
            }
        }
    }
}
