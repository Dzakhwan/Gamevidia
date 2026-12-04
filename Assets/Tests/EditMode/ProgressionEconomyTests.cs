using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class ProgressionEconomyTests
    {
        private static readonly CardRules DefaultRules = new CardRules(5, 6, 2, 2, 1, maxDiscardsPerRound: 2, maxPowerUpsPerRound: 2);

        private static CardManager CreateStartedManager(CardRules rules)
        {
            var manager = new CardManager(new SystemRandomProvider(7), (mask, reversed) => ActionType.Rock);
            manager.StartStage(rules);
            manager.BeginRound();
            manager.InputEnabled = true;
            return manager;
        }

        [Test]
        public void ApplyStageLevelUps_RaisesEachPlayedTypeOnce()
        {
            var progression = new CardProgression(new ActionSet());
            var played = new[]
            {
                CardTypeKey.Basic(ActionType.Rock),
                CardTypeKey.Basic(ActionType.Rock),
                CardTypeKey.PowerUpCard(PowerUpType.Guard)
            };

            List<CardLevelChange> changes = progression.ApplyStageLevelUps(played);

            Assert.AreEqual(2, changes.Count, "Duplicates of a type count once per stage.");
            Assert.AreEqual(2, progression.GetLevel(CardTypeKey.Basic(ActionType.Rock)));
            Assert.AreEqual(2, progression.GetLevel(CardTypeKey.PowerUpCard(PowerUpType.Guard)));
            Assert.AreEqual(1, progression.GetLevel(CardTypeKey.Basic(ActionType.Paper)), "Unplayed types stay put.");
            Assert.IsTrue(changes.All(c => c.LeveledUp && c.PreviousLevel == 1 && c.NewLevel == 2));
        }

        [Test]
        public void BasicLevelUps_WriteThroughToTheActionSetUsedByClash()
        {
            var actions = new ActionSet();
            var progression = new CardProgression(actions);

            progression.ApplyStageLevelUps(new[] { CardTypeKey.Basic(ActionType.Scissors) });

            Assert.AreEqual(2, actions.ScissorsLevel);
        }

        [Test]
        public void Levels_StopAtFive_AndReportMaxWithoutChange()
        {
            var progression = new CardProgression(new ActionSet());
            var peek = CardTypeKey.PowerUpCard(PowerUpType.Peek);
            for (int i = 0; i < 10; i++) progression.LevelUp(peek);

            List<CardLevelChange> changes = progression.ApplyStageLevelUps(new[] { peek });

            Assert.AreEqual(CardProgression.MaxLevel, progression.GetLevel(peek));
            Assert.AreEqual(1, changes.Count);
            Assert.IsFalse(changes[0].LeveledUp);
            Assert.IsTrue(changes[0].IsMaxLevel);
        }

        [Test]
        public void PowerUpBonusCopies_ArriveAtLevelThreeAndFive()
        {
            var progression = new CardProgression(new ActionSet());
            var tracker = CardTypeKey.PowerUpCard(PowerUpType.Tracker);
            var expected = new[] { 0, 0, 1, 1, 2 };

            for (int level = 1; level <= 5; level++)
            {
                Assert.AreEqual(expected[level - 1], progression.GetBonusCopies(PowerUpType.Tracker), $"Lv.{level}");
                progression.LevelUp(tracker);
            }
        }

        [Test]
        public void CreateDeck_AddsBonusPowerUpCopies()
        {
            var rng = new SystemRandomProvider(3);
            CardDeckModel plain = CardDeckModel.CreateDeck(2, true, 1, 1, 1, rng);
            CardDeckModel boosted = CardDeckModel.CreateDeck(2, true, 1, 1, 1, rng, type => type == PowerUpType.Guard ? 2 : 0);

            Assert.AreEqual(plain.DrawPileCount + 2, boosted.DrawPileCount);
        }

        [Test]
        public void CardManager_TracksPlayedTypes_ButNotDiscards()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            manager.PlayerDeck.InsertCardIntoHandAt(0, CardInstance.CreateBasic(900, ActionType.Paper));
            manager.TryPlayCard(0);
            manager.PlayerDeck.InsertCardIntoHandAt(0, CardInstance.CreatePowerUp(901, PowerUpType.Reverse));
            manager.TryPlayCard(0);
            manager.PlayerDeck.InsertCardIntoHandAt(0, CardInstance.CreatePowerUp(902, PowerUpType.Tracker));
            manager.TryDiscard(0);

            CollectionAssert.AreEquivalent(
                new[] { CardTypeKey.Basic(ActionType.Paper), CardTypeKey.PowerUpCard(PowerUpType.Reverse) },
                manager.PlayedThisStage.ToArray());
        }

        [Test]
        public void CardManager_TracksWildcardAndLockdownOnlyWhenResolved()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            manager.PlayerDeck.InsertCardIntoHandAt(0, CardInstance.CreatePowerUp(903, PowerUpType.Wildcard));
            manager.TryPlayCard(0);
            manager.CancelChoice();
            Assert.IsEmpty(manager.PlayedThisStage, "A cancelled choice plays nothing.");

            manager.TryPlayCard(0);
            manager.ResolveChoice(ActionType.Scissors);

            CollectionAssert.AreEquivalent(new[] { CardTypeKey.PowerUpCard(PowerUpType.Wildcard) }, manager.PlayedThisStage.ToArray());
        }

        [Test]
        public void CardManager_StartStage_ClearsPlayedTypes()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            manager.PlayerDeck.InsertCardIntoHandAt(0, CardInstance.CreateBasic(904, ActionType.Rock));
            manager.TryPlayCard(0);

            manager.StartStage(DefaultRules);

            Assert.IsEmpty(manager.PlayedThisStage);
        }

        [Test]
        public void StagePayout_AddsBaseHpBonusAndCappedInterest()
        {
            var rules = new PayoutRules(basePayout: 5, perRemainingHp: 1, interestStep: 5, interestCap: 5);

            StagePayout fresh = StagePayout.Calculate(rules, savedBalance: 0, remainingHp: 2);
            StagePayout saver = StagePayout.Calculate(rules, savedBalance: 17, remainingHp: 1);
            StagePayout rich = StagePayout.Calculate(rules, savedBalance: 80, remainingHp: 0);

            Assert.AreEqual((5, 2, 0, 7), (fresh.Base, fresh.HpBonus, fresh.Interest, fresh.Total));
            Assert.AreEqual((5, 1, 3, 9), (saver.Base, saver.HpBonus, saver.Interest, saver.Total));
            Assert.AreEqual(5, rich.Interest, "Interest is capped.");
        }

        [Test]
        public void Wallet_RefusesPurchasesItCannotAfford()
        {
            var wallet = new Wallet();
            wallet.Earn(7);

            Assert.IsFalse(wallet.TrySpend(8));
            Assert.AreEqual(7, wallet.Balance);
            Assert.IsTrue(wallet.TrySpend(6));
            Assert.AreEqual(1, wallet.Balance);
        }

        [Test]
        public void ShopOffers_OnlyContainEligibleClashAbilities()
        {
            var pool = new List<UpgradeSpec>
            {
                new UpgradeSpec("upg_rock", "Rock Upgrade", "+1 Rock", UpgradeCategory.Action, UpgradeRarity.Common, UpgradeEffectType.UpgradeRock, 1f, 0f, UpgradeStackRule.MaxLevel3, 2),
                new UpgradeSpec("quick_reflex", "Quick Reflex", "+5", UpgradeCategory.Clash, UpgradeRarity.Common, UpgradeEffectType.QuickReflex, 5f, 0f, UpgradeStackRule.Stackable, 2),
                new UpgradeSpec("endurance", "Endurance", "-cd", UpgradeCategory.Clash, UpgradeRarity.Uncommon, UpgradeEffectType.Endurance, 0f, 0.05f, UpgradeStackRule.Unique, 1),
                new UpgradeSpec("rapid_fingers", "Rapid Fingers", "x2", UpgradeCategory.Clash, UpgradeRarity.Rare, UpgradeEffectType.RapidFingers, 2f, 0f, UpgradeStackRule.Unique, 1)
            };
            var owned = new Dictionary<string, int> { { "endurance", 1 } };
            var rng = new SystemRandomProvider(11);

            for (int i = 0; i < 10; i++)
            {
                List<UpgradeSpec> offers = ShopService.GenerateOffers(pool, new ActionSet(), owned, 3, rng);
                CollectionAssert.AreEquivalent(new[] { "quick_reflex", "rapid_fingers" }, offers.Select(o => o.Id).ToArray());
            }
        }

        [Test]
        public void ShopPrices_FollowRarity()
        {
            var prices = new ShopPrices(4, 6, 8);

            Assert.AreEqual(4, prices.For(UpgradeRarity.Common));
            Assert.AreEqual(6, prices.For(UpgradeRarity.Uncommon));
            Assert.AreEqual(8, prices.For(UpgradeRarity.Rare));
        }
    }
}
