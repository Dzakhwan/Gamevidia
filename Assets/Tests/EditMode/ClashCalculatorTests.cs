using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class ClashCalculatorTests
    {
        [Test]
        public void CalculateScore_BaseModifiers_ReturnsClampedInputs()
        {
            var mods = new ClashModifiers();
            Assert.AreEqual(15, ClashCalculator.CalculateScore(15, mods));
            Assert.AreEqual(20, ClashCalculator.CalculateScore(30, mods)); // Capped at 20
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
        public void CalculateScore_EnduranceAndCriticalTap_RaisesCapAndAppliesCrit()
        {
            var mods = new ClashModifiers();
            var endurance = new UpgradeSpec(
                "endurance", "Endurance", "+6 cap", UpgradeCategory.Clash,
                UpgradeRarity.Uncommon, UpgradeEffectType.Endurance, 6f, 0.03f, UpgradeStackRule.Unique, 1);
            var crit = new UpgradeSpec(
                "critical_tap", "Critical Tap", "+3/10", UpgradeCategory.Clash,
                UpgradeRarity.Rare, UpgradeEffectType.CriticalTap, 3f, 0f, UpgradeStackRule.Stackable, 2);
            var reflex = new UpgradeSpec(
                "quick_reflex", "Quick Reflex", "+5", UpgradeCategory.Clash,
                UpgradeRarity.Common, UpgradeEffectType.QuickReflex, 5f, 0f, UpgradeStackRule.Stackable, 2);

            mods.ApplyUpgrade(endurance);
            mods.ApplyUpgrade(crit);
            mods.ApplyUpgrade(reflex);

            // Cap raised 20 -> 26; 26 * 1 + 5 + floor(26/10)*3 = 26 + 5 + 6 = 37
            Assert.AreEqual(26, mods.MaxValidInputs);
            Assert.AreEqual(37, ClashCalculator.CalculateScore(30, mods));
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
