using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class ClashCalculatorTests
    {
        [Test]
        public void CalculateScore_BaseModifiers_HasNoInputCap()
        {
            var mods = new ClashModifiers();
            Assert.IsFalse(mods.HasInputCap);
            Assert.AreEqual(15, ClashCalculator.CalculateScore(15, mods));
            Assert.AreEqual(30, ClashCalculator.CalculateScore(30, mods));
            Assert.AreEqual(45, ClashCalculator.CalculateScore(45, mods));
        }

        [Test]
        public void CalculateScore_BriefExample_15InputsWith2xMultiplierEquals30()
        {
            var mods = new ClashModifiers();
            var rapid = new UpgradeSpec(
                "rapid_fingers", "Rapid Fingers", "x2", UpgradeCategory.Clash,
                UpgradeRarity.Rare, UpgradeEffectType.RapidFingers, 2f, 0f, UpgradeStackRule.Unique, 1);

            Assert.IsTrue(mods.ApplyUpgrade(rapid));
            Assert.AreEqual(30, ClashCalculator.CalculateScore(15, mods));
        }

        [Test]
        public void CalculateScore_EnduranceReducesCooldownAndCriticalTapUnbounded()
        {
            var mods = new ClashModifiers();
            var endurance = new UpgradeSpec(
                "endurance", "Endurance", "-0.05s cooldown", UpgradeCategory.Clash,
                UpgradeRarity.Uncommon, UpgradeEffectType.Endurance, 0f, 0.05f, UpgradeStackRule.Unique, 1);
            var crit = new UpgradeSpec(
                "critical_tap", "Critical Tap", "+3/10", UpgradeCategory.Clash,
                UpgradeRarity.Rare, UpgradeEffectType.CriticalTap, 3f, 0f, UpgradeStackRule.Stackable, 2);
            var reflex = new UpgradeSpec(
                "quick_reflex", "Quick Reflex", "+5", UpgradeCategory.Clash,
                UpgradeRarity.Common, UpgradeEffectType.QuickReflex, 5f, 0f, UpgradeStackRule.Stackable, 2);

            mods.ApplyUpgrade(endurance);
            mods.ApplyUpgrade(crit);
            mods.ApplyUpgrade(reflex);

            // Cooldown reduced 0.12s -> 0.07s; no cap on 30 inputs: 30 * 1 + 5 + floor(30/10)*3 = 30 + 5 + 9 = 44
            Assert.AreEqual(0.07f, mods.MinInputInterval, 0.0001f);
            Assert.IsFalse(mods.HasInputCap);
            Assert.AreEqual(44, ClashCalculator.CalculateScore(30, mods));
        }

        [Test]
        public void WithActionLevel_AppliesFlatBonusWithoutMutatingBase()
        {
            var baseMods = new ClashModifiers();
            ClashModifiers lv1 = baseMods.WithActionLevel(1);
            ClashModifiers lv2 = baseMods.WithActionLevel(2);
            ClashModifiers lv3 = baseMods.WithActionLevel(3);

            Assert.AreEqual(1, baseMods.ActionLevel);
            Assert.AreEqual(0, baseMods.ActionLevelFlatBonus);

            Assert.AreEqual(0, lv1.ActionLevelFlatBonus);
            Assert.AreEqual(4, lv2.ActionLevelFlatBonus);
            Assert.AreEqual(8, lv3.ActionLevelFlatBonus);

            Assert.AreEqual(10, ClashCalculator.CalculateScore(10, lv1));
            Assert.AreEqual(14, ClashCalculator.CalculateScore(10, lv2));
            Assert.AreEqual(18, ClashCalculator.CalculateScore(10, lv3));
        }

        [Test]
        public void Evaluate_LowerLevelCanBeatHigherLevelInClashWithMoreTapsOrUpgrades()
        {
            var baseMods = new ClashModifiers();
            ClashModifiers playerLv1 = baseMods.WithActionLevel(1);
            ClashModifiers aiLv2 = baseMods.WithActionLevel(2);

            // Player (Scissors Lv.1) taps 20 times -> 20 pts; AI (Scissors Lv.2) taps 12 times -> 12 + 4 = 16 pts.
            ClashResult result = ClashCalculator.Evaluate(20, playerLv1, 12, aiLv2);
            Assert.AreEqual(20, result.PlayerFinalScore);
            Assert.AreEqual(16, result.AIFinalScore);
            Assert.AreEqual(MatchOutcome.PlayerWin, result.Outcome);
        }

        [Test]
        public void ResolveClash_EqualScores_ReturnsDraw()
        {
            Assert.AreEqual(MatchOutcome.Draw, ClashCalculator.ResolveClash(18, 18));
            Assert.AreEqual(MatchOutcome.PlayerWin, ClashCalculator.ResolveClash(21, 18));
            Assert.AreEqual(MatchOutcome.AIWin, ClashCalculator.ResolveClash(15, 20));
        }
    }
}
