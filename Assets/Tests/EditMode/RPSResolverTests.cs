using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class RPSResolverTests
    {
        [TestCase(ActionType.Rock, ActionType.Scissors, MatchOutcome.PlayerWin)]
        [TestCase(ActionType.Paper, ActionType.Rock, MatchOutcome.PlayerWin)]
        [TestCase(ActionType.Scissors, ActionType.Paper, MatchOutcome.PlayerWin)]
        [TestCase(ActionType.Scissors, ActionType.Rock, MatchOutcome.AIWin)]
        [TestCase(ActionType.Rock, ActionType.Paper, MatchOutcome.AIWin)]
        [TestCase(ActionType.Paper, ActionType.Scissors, MatchOutcome.AIWin)]
        public void Resolve_DifferentActions_FollowsStandardRPS(
            ActionType player, ActionType ai, MatchOutcome expected)
        {
            Assert.AreEqual(expected, RPSResolver.Resolve(player, 1, ai, 1));
        }

        [Test]
        public void Resolve_ActionLevelNeverOverridesStandardRPSCounter()
        {
            // Rock Lv.3 must still lose to Paper Lv.1.
            Assert.AreEqual(MatchOutcome.AIWin, RPSResolver.Resolve(ActionType.Rock, 3, ActionType.Paper, 1));
            // Scissors Lv.1 must still beat Paper Lv.3.
            Assert.AreEqual(MatchOutcome.PlayerWin, RPSResolver.Resolve(ActionType.Scissors, 1, ActionType.Paper, 3));
        }

        [Test]
        public void Resolve_SameActionDifferentLevels_AlwaysTriggersClash()
        {
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Rock, 2, ActionType.Rock, 1));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Paper, 3, ActionType.Paper, 2));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Scissors, 1, ActionType.Scissors, 2));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Scissors, 1, ActionType.Scissors, 3));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Rock, 1, ActionType.Rock, 3));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Resolve_SameActionEqualLevel_TriggersClash(int level)
        {
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Rock, level, ActionType.Rock, level));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Paper, level, ActionType.Paper, level));
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Scissors, level, ActionType.Scissors, level));
        }
    }
}
