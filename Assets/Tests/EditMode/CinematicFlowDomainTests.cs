using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public class CinematicFlowDomainTests
    {
        [Test]
        public void NpcExpression_IncludesLaughDistinctFromOtherExpressions()
        {
            Assert.AreEqual(6, (int)NpcExpression.Laugh);
            Assert.AreNotEqual(NpcExpression.Happy, NpcExpression.Laugh);
            Assert.AreNotEqual(NpcExpression.Confident, NpcExpression.Laugh);
        }

        [Test]
        public void GameState_IncludesClashIntroAndClashCelebration()
        {
            Assert.AreEqual(10, (int)GameState.ClashIntro);
            Assert.AreEqual(11, (int)GameState.ClashCelebration);
            Assert.AreNotEqual(GameState.ClashIntro, GameState.Clash);
            Assert.AreNotEqual(GameState.ClashCelebration, GameState.RoundResult);
        }

        [Test]
        public void RPSResolver_ClashAndWinLossOutcomes_RemainDeterministicForCinematics()
        {
            // Identical action types enter Clash regardless of upgrade levels (triggers ClashIntro -> Clash -> Laugh flow)
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Rock, 1, ActionType.Rock, 3));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Scissors, 2, ActionType.Scissors, 2, isReversed: true));

            // Non-clash outcomes enter OutcomeReaction -> WinnerZoom flow
            Assert.AreEqual(MatchOutcome.PlayerWin, RPSResolver.Resolve(ActionType.Rock, 1, ActionType.Scissors, 3));
            Assert.AreEqual(MatchOutcome.AIWin, RPSResolver.Resolve(ActionType.Rock, 3, ActionType.Scissors, 1, isReversed: true));
        }
    }
}
