using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class UpgradePoolServiceTests
    {
        private static List<UpgradeSpec> CreateDefaultPool()
        {
            return new List<UpgradeSpec>
            {
                new UpgradeSpec("upg_rock", "Rock Upgrade", "+1 Rock", UpgradeCategory.Action, UpgradeRarity.Common, UpgradeEffectType.UpgradeRock, 1f, 0f, UpgradeStackRule.MaxLevel3, 2),
                new UpgradeSpec("upg_paper", "Paper Upgrade", "+1 Paper", UpgradeCategory.Action, UpgradeRarity.Common, UpgradeEffectType.UpgradePaper, 1f, 0f, UpgradeStackRule.MaxLevel3, 2),
                new UpgradeSpec("upg_scissors", "Scissors Upgrade", "+1 Scissors", UpgradeCategory.Action, UpgradeRarity.Common, UpgradeEffectType.UpgradeScissors, 1f, 0f, UpgradeStackRule.MaxLevel3, 2),
                new UpgradeSpec("quick_reflex", "Quick Reflex", "+5 Clash", UpgradeCategory.Clash, UpgradeRarity.Common, UpgradeEffectType.QuickReflex, 5f, 0f, UpgradeStackRule.Stackable, 2),
                new UpgradeSpec("endurance", "Endurance", "+6 Cap", UpgradeCategory.Clash, UpgradeRarity.Uncommon, UpgradeEffectType.Endurance, 6f, 0.03f, UpgradeStackRule.Unique, 1),
                new UpgradeSpec("rapid_fingers", "Rapid Fingers", "x2 Mult", UpgradeCategory.Clash, UpgradeRarity.Rare, UpgradeEffectType.RapidFingers, 2f, 0f, UpgradeStackRule.Unique, 1),
                new UpgradeSpec("critical_tap", "Critical Tap", "+3 per 10", UpgradeCategory.Clash, UpgradeRarity.Rare, UpgradeEffectType.CriticalTap, 3f, 0f, UpgradeStackRule.Stackable, 2)
            };
        }

        [Test]
        public void GenerateChoices_ExcludesMaxLevelActionAndOwnedUniqueUpgrades()
        {
            var pool = CreateDefaultPool();
            var actions = new ActionSet(rockLevel: ActionSet.MaxLevel, paperLevel: 1, scissorsLevel: 2);
            var owned = new Dictionary<string, int>
            {
                { "rapid_fingers", 1 },
                { "endurance", 1 }
            };
            var rng = new SystemRandomProvider(42);

            for (int i = 0; i < 15; i++)
            {
                List<UpgradeSpec> picks = UpgradePoolService.GenerateChoices(pool, actions, owned, 3, rng);
                Assert.AreEqual(3, picks.Count);
                Assert.AreEqual(3, picks.Select(p => p.Id).Distinct().Count());
                Assert.IsFalse(picks.Any(p => p.Id == "upg_rock"));
                Assert.IsFalse(picks.Any(p => p.Id == "rapid_fingers"));
                Assert.IsFalse(picks.Any(p => p.Id == "endurance"));
            }
        }

        [Test]
        public void TournamentSession_OfferUpgradesAfterStage1And2Only()
        {
            var session = new TournamentSession();

            session.StartStage(0, 3, 2);
            for (int i = 0; i < 3; i++) session.CurrentMatch.RecordRoundOutcome(MatchOutcome.PlayerWin);
            Assert.IsTrue(session.ShouldOfferUpgradeAfterCurrentStage(3));

            session.StartStage(1, 5, 4);
            for (int i = 0; i < 5; i++) session.CurrentMatch.RecordRoundOutcome(MatchOutcome.PlayerWin);
            Assert.IsTrue(session.ShouldOfferUpgradeAfterCurrentStage(3));

            session.StartStage(2, 7, 6);
            for (int i = 0; i < 7; i++) session.CurrentMatch.RecordRoundOutcome(MatchOutcome.PlayerWin);
            Assert.IsFalse(session.ShouldOfferUpgradeAfterCurrentStage(3));
        }
    }
}
