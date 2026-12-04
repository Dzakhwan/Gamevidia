using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class DomainModernizationTests
    {
        [Test]
        public void UpgradeSpec_RecordValueEqualityAndWithExpression_WorksCorrectly()
        {
            var baseSpec = new UpgradeSpec(
                "quick_reflex", "Quick Reflex", "+5 Clash", UpgradeCategory.Clash,
                UpgradeRarity.Common, UpgradeEffectType.QuickReflex, 5f, 0f, UpgradeStackRule.Stackable, 2);

            var sameCopy = baseSpec with { };
            var boosted = baseSpec with { Value = 10f, DisplayName = "Quick Reflex+" };

            Assert.AreEqual(baseSpec, sameCopy);
            Assert.AreNotEqual(baseSpec, boosted);
            Assert.AreEqual(10f, boosted.Value);
            Assert.AreEqual("quick_reflex", boosted.Id);
        }

        [Test]
        public void DomainEventBus_PublishesStronglyTypedStructsAndDisposesCleanly()
        {
            var bus = new DomainEventBus();
            var session = new TournamentSession(eventBus: bus);

            int stagesStarted = 0;
            int roundsResolved = 0;
            int upgradesApplied = 0;
            bool stageWonEventFired = false;

            using var s1 = bus.Subscribe((in StageStartedEvent e) => stagesStarted++);
            using var s2 = bus.Subscribe((in RoundResolvedEvent e) => roundsResolved++);
            using var s3 = bus.Subscribe((in UpgradeAppliedEvent e) => upgradesApplied++);
            var s4 = bus.Subscribe((in StageFinishedEvent e) => stageWonEventFired = e.PlayerWon);

            session.StartStage(0, targetWins: 2, eliminationLosses: 2);
            session.RecordRoundOutcome(MatchOutcome.PlayerWin);
            session.RecordRoundOutcome(MatchOutcome.PlayerWin);

            var upg = new UpgradeSpec(
                "upg_rock", "Rock Upgrade", "+1 Rock", UpgradeCategory.Action,
                UpgradeRarity.Common, UpgradeEffectType.UpgradeRock, 1f, 0f, UpgradeStackRule.MaxLevel3, 2);
            session.ApplyPlayerUpgrade(upg);

            Assert.AreEqual(1, stagesStarted);
            Assert.AreEqual(2, roundsResolved);
            Assert.AreEqual(1, upgradesApplied);
            Assert.IsTrue(stageWonEventFired);

            // Dispose subscription token and ensure no further callbacks fire.
            s4.Dispose();
            stageWonEventFired = false;
            session.StartStage(1, targetWins: 1, eliminationLosses: 1);
            session.RecordRoundOutcome(MatchOutcome.PlayerWin);
            Assert.IsFalse(stageWonEventFired);
        }

        [Test]
        public void RPSResolver_ResolveDetailed_ReportsAccurateResolutionReason()
        {
            RoundResolution counter = RPSResolver.ResolveDetailed(ActionType.Rock, 1, ActionType.Scissors, 3);
            Assert.AreEqual(MatchOutcome.PlayerWin, counter.Outcome);
            Assert.AreEqual(ResolutionReason.StandardCounter, counter.Reason);

            RoundResolution diffLevelMirror = RPSResolver.ResolveDetailed(ActionType.Paper, 3, ActionType.Paper, 2);
            Assert.AreEqual(MatchOutcome.Clash, diffLevelMirror.Outcome);
            Assert.AreEqual(ResolutionReason.SameActionClash, diffLevelMirror.Reason);

            RoundResolution sameLevelMirror = RPSResolver.ResolveDetailed(ActionType.Scissors, 2, ActionType.Scissors, 2);
            Assert.AreEqual(MatchOutcome.Clash, sameLevelMirror.Outcome);
            Assert.AreEqual(ResolutionReason.SameActionClash, sameLevelMirror.Reason);
        }

        [Test]
        public void ClashCalculator_Evaluate_ReturnsFullClashResultStruct()
        {
            var playerMods = new ClashModifiers();
            var aiMods = new ClashModifiers();
            playerMods.ApplyUpgrade(new UpgradeSpec(
                "rapid_fingers", "Rapid Fingers", "x2", UpgradeCategory.Clash,
                UpgradeRarity.Rare, UpgradeEffectType.RapidFingers, 2f, 0f, UpgradeStackRule.Unique, 1));

            ClashResult result = ClashCalculator.Evaluate(12, playerMods, 18, aiMods);
            Assert.AreEqual(24, result.PlayerFinalScore);
            Assert.AreEqual(18, result.AIFinalScore);
            Assert.AreEqual(MatchOutcome.PlayerWin, result.Outcome);
        }
    }
}
