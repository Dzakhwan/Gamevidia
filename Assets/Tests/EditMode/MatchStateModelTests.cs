using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class MatchStateModelTests
    {
        [Test]
        public void RecordRoundOutcome_DrawsDoNotChangeWinLossOrFinishStage()
        {
            var match = new MatchStateModel(targetWins: 3, eliminationLosses: 2);

            match.RecordRoundOutcome(MatchOutcome.Draw, wasFromClash: true);
            match.RecordRoundOutcome(MatchOutcome.Draw, wasFromClash: true);

            Assert.AreEqual(0, match.PlayerWins);
            Assert.AreEqual(0, match.AIWins);
            Assert.AreEqual(3, match.EnemyRemainingHp);
            Assert.AreEqual(2, match.PlayerRemainingHp);
            Assert.AreEqual(2, match.ConsecutiveClashDraws);
            Assert.IsFalse(match.IsStageFinished);
        }

        [Test]
        public void RecordRoundOutcome_ReachingTargetWins_FinishesStageAsPlayerVictory()
        {
            var match = new MatchStateModel(targetWins: 3, eliminationLosses: 2);

            match.RecordRoundOutcome(MatchOutcome.PlayerWin);
            match.RecordRoundOutcome(MatchOutcome.AIWin);
            match.RecordRoundOutcome(MatchOutcome.PlayerWin);
            match.RecordRoundOutcome(MatchOutcome.PlayerWin);

            Assert.IsTrue(match.IsPlayerStageWinner);
            Assert.IsFalse(match.IsPlayerEliminated);
            Assert.IsTrue(match.IsStageFinished);
            Assert.AreEqual(0, match.EnemyRemainingHp);
            Assert.AreEqual(1, match.PlayerRemainingHp);
        }

        [Test]
        public void RecordRoundOutcome_ReachingEliminationLosses_FinishesStageAsDefeat()
        {
            var match = new MatchStateModel(targetWins: 5, eliminationLosses: 4);

            for (int i = 0; i < 4; i++)
            {
                match.RecordRoundOutcome(MatchOutcome.AIWin);
            }

            Assert.IsTrue(match.IsPlayerEliminated);
            Assert.IsFalse(match.IsPlayerStageWinner);
            Assert.AreEqual(0, match.PlayerRemainingHp);
        }
    }
}
