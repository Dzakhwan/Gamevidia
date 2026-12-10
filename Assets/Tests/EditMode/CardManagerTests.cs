using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class CardManagerTests
    {
        private static readonly CardRules DefaultRules = new CardRules(
            handSize: 5,
            basicCopiesPerType: 6,
            commonPowerUpCopies: 2,
            uncommonPowerUpCopies: 2,
            rarePowerUpCopies: 1,
            maxDiscardsPerRound: 2,
            maxPowerUpsPerRound: 2);

        private readonly List<(int Mask, bool Reversed)> _enemyChoiceCalls = new List<(int, bool)>();

        // Deterministic enemy policy: lowest allowed action.
        private ActionType ChooseLowestAllowed(int mask, bool reversed)
        {
            _enemyChoiceCalls.Add((mask, reversed));
            for (int i = 0; i < 3; i++)
            {
                if ((mask & (1 << i)) != 0) return (ActionType)i;
            }
            return ActionType.Rock;
        }

        private CardManager CreateStartedManager(CardRules rules, int seed = 1234)
        {
            _enemyChoiceCalls.Clear();
            var manager = new CardManager(new SystemRandomProvider(seed), ChooseLowestAllowed);
            manager.StartStage(rules);
            manager.BeginRound();
            manager.InputEnabled = true;
            return manager;
        }

        private static int PutInHand(CardManager manager, CardInstance card)
        {
            manager.PlayerDeck.InsertCardIntoHandAt(0, card);
            return 0;
        }

        [Test]
        public void BeginRound_DealsFullHands_AndCommitsEnemyActionFromDeckMask()
        {
            CardManager manager = CreateStartedManager(DefaultRules);

            Assert.AreEqual(5, manager.PlayerDeck.Hand.Count);
            Assert.AreEqual(5, manager.EnemyDeck.Hand.Count);
            Assert.AreEqual(1, _enemyChoiceCalls.Count);
            Assert.AreEqual(manager.EnemyDeck.GetAvailableBasicActionsMask(), _enemyChoiceCalls[0].Mask);
            Assert.IsFalse(_enemyChoiceCalls[0].Reversed);
        }

        [Test]
        public void TryPlayCard_Basic_LocksAttackWithoutRefill()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            int slot = PutInHand(manager, CardInstance.CreateBasic(900, ActionType.Scissors));
            int before = manager.PlayerDeck.Hand.Count;

            CardPlayResult result = manager.TryPlayCard(slot);

            Assert.AreEqual(CardPlayResultKind.AttackLocked, result.Kind);
            Assert.AreEqual(ActionType.Scissors, result.Action);
            Assert.AreEqual(before - 1, manager.PlayerDeck.Hand.Count);
        }

        [Test]
        public void TryPlayCard_InvalidSlot_IsRejected()
        {
            CardManager manager = CreateStartedManager(DefaultRules);

            Assert.AreEqual(CardPlayResultKind.Rejected, manager.TryPlayCard(-1).Kind);
            Assert.AreEqual(CardPlayResultKind.Rejected, manager.TryPlayCard(99).Kind);
        }

        [Test]
        public void Lockdown_RequestsChoice_BlocksHandIntent_ThenAppliesBan()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            int slot = PutInHand(manager, CardInstance.CreatePowerUp(901, PowerUpType.Lockdown));

            CardPlayResult request = manager.TryPlayCard(slot);

            Assert.AreEqual(CardPlayResultKind.ChoiceRequested, request.Kind);
            Assert.AreEqual(PowerUpType.Lockdown, request.PowerUp);
            Assert.IsTrue(manager.HasPendingChoice);
            Assert.IsFalse(manager.CanAcceptHandIntent);

            CardPlayResult resolved = manager.ResolveChoice(ActionType.Paper);

            Assert.AreEqual(CardPlayResultKind.PowerUpApplied, resolved.Kind);
            Assert.AreEqual(ActionType.Paper, manager.Effects.LockedEnemyAction);
            Assert.IsFalse(manager.HasPendingChoice);
            Assert.AreEqual(1, manager.PowerUpsUsed);
        }

        [Test]
        public void CancelChoice_KeepsCardInHand_AndReopensHandIntent()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            int slot = PutInHand(manager, CardInstance.CreatePowerUp(904, PowerUpType.Lockdown));
            manager.TryPlayCard(slot);

            manager.CancelChoice();

            Assert.IsFalse(manager.HasPendingChoice);
            Assert.IsTrue(manager.CanAcceptHandIntent);
            Assert.IsTrue(manager.PlayerDeck.Hand.Any(c => c.InstanceId == 904));
            Assert.AreEqual(CardPlayResultKind.Rejected, manager.ResolveChoice(ActionType.Rock).Kind);
        }

        [Test]
        public void Lockdown_BansChosenAction_SpendsQuota_AndRecommitsEnemyAwayFromIt()
        {
            CardManager manager = CreateStartedManager(DefaultRules, seed: 77);
            ActionType banned = manager.CommittedEnemyAction;
            int slot = PutInHand(manager, CardInstance.CreatePowerUp(905, PowerUpType.Lockdown));
            manager.TryPlayCard(slot);

            CardPlayResult result = manager.ResolveChoice(banned);

            Assert.AreEqual(CardPlayResultKind.PowerUpApplied, result.Kind);
            Assert.AreEqual(PowerUpType.Lockdown, result.PowerUp);
            Assert.AreEqual(banned, manager.Effects.LockedEnemyAction);
            Assert.AreEqual(1, manager.PowerUpsUsed);
            Assert.AreNotEqual(banned, manager.CommittedEnemyAction);
            Assert.AreEqual(5, manager.PlayerDeck.Hand.Count, "Lockdown refills its slot.");
        }

        [Test]
        public void ImmediatePowerUps_StopAtQuota()
        {
            var rules = new CardRules(5, 6, 2, 2, 1, maxDiscardsPerRound: 2, maxPowerUpsPerRound: 1);
            CardManager manager = CreateStartedManager(rules);

            CardPlayResult first = manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(906, PowerUpType.Guard)));
            CardPlayResult second = manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(907, PowerUpType.Exchange)));

            Assert.AreEqual(CardPlayResultKind.PowerUpApplied, first.Kind);
            Assert.IsTrue(manager.Effects.PlayerGuardActive);
            Assert.AreEqual(CardPlayResultKind.Rejected, second.Kind);
            Assert.IsTrue(manager.PlayerDeck.Hand.Any(c => c.InstanceId == 907), "A rejected power-up stays in hand.");
        }

        [Test]
        public void Peek_RevealsAllEnemyHandCards()
        {
            CardManager manager = CreateStartedManager(DefaultRules);

            CardPlayResult result = manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(908, PowerUpType.Peek)));

            Assert.AreEqual(CardPlayResultKind.PowerUpApplied, result.Kind);
            Assert.IsNotNull(manager.Effects.PeekedEnemyHand);
            Assert.AreEqual(manager.EnemyDeck.Hand.Count, manager.Effects.PeekedEnemyHand.Count);
        }

        [Test]
        public void TryDiscard_StopsAtQuota_AndKeepsHandSize()
        {
            CardManager manager = CreateStartedManager(DefaultRules);

            Assert.IsTrue(manager.TryDiscard(0));
            Assert.IsTrue(manager.TryDiscard(1));
            Assert.IsFalse(manager.TryDiscard(2));
            Assert.AreEqual(0, manager.DiscardsRemaining);
            Assert.AreEqual(5, manager.PlayerDeck.Hand.Count);
        }

        [Test]
        public void BeginRound_ResetsQuotasEffectsAndPendingChoice()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            manager.TryDiscard(0);
            manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(909, PowerUpType.Guard)));
            manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(910, PowerUpType.Lockdown)));

            manager.BeginRound();

            Assert.AreEqual(0, manager.DiscardsUsed);
            Assert.AreEqual(0, manager.PowerUpsUsed);
            Assert.IsFalse(manager.Effects.PlayerGuardActive);
            Assert.IsFalse(manager.HasPendingChoice);
        }

        [Test]
        public void CanAcceptHandIntent_RequiresInputEnabled()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            Assert.IsTrue(manager.CanAcceptHandIntent);

            manager.InputEnabled = false;

            Assert.IsFalse(manager.CanAcceptHandIntent);
        }

        [Test]
        public void UnlimitedQuotas_ReportNinetyNineRemaining()
        {
            var rules = new CardRules(5, 6, 2, 2, 1, maxDiscardsPerRound: 0, maxPowerUpsPerRound: 0);
            CardManager manager = CreateStartedManager(rules);

            Assert.AreEqual(99, manager.DiscardsRemaining);
            Assert.AreEqual(99, manager.PowerUpsRemaining);
        }

        [Test]
        public void TryPlayAndDiscard_AreRejectedWhileActionChoiceIsPending()
        {
            var rules = new CardRules(5, 6, 2, 2, 1, maxDiscardsPerRound: 2, maxPowerUpsPerRound: 2);
            CardManager manager = CreateStartedManager(rules);
            int lockdownSlot = PutInHand(manager, CardInstance.CreatePowerUp(911, PowerUpType.Lockdown));

            CardPlayResult lockdownResult = manager.TryPlayCard(lockdownSlot);
            Assert.AreEqual(CardPlayResultKind.ChoiceRequested, lockdownResult.Kind);
            Assert.IsTrue(manager.HasPendingChoice);

            int otherSlot = lockdownSlot == 0 ? 1 : 0;
            Assert.AreEqual(CardPlayResultKind.Rejected, manager.TryPlayCard(otherSlot).Kind);
            Assert.IsFalse(manager.TryDiscard(otherSlot));
        }

        [Test]
        public void ExchangePowerUp_KeepsEnemyHandPureBasicAndPlayable()
        {
            for (int seed = 100; seed < 115; seed++)
            {
                CardManager manager = CreateStartedManager(DefaultRules, seed);
                for (int i = 0; i < 4; i++)
                {
                    manager.PlayerDeck.InsertCardIntoHandAt(0, CardInstance.CreatePowerUp(950 + i, PowerUpType.Guard));
                }
                int exchangeSlot = PutInHand(manager, CardInstance.CreatePowerUp(955, PowerUpType.Exchange));

                CardPlayResult result = manager.TryPlayCard(exchangeSlot);

                Assert.AreEqual(CardPlayResultKind.PowerUpApplied, result.Kind);
                for (int i = 0; i < manager.EnemyDeck.Hand.Count; i++)
                {
                    Assert.IsTrue(manager.EnemyDeck.Hand[i].IsBasic, "Enemy hand should only contain Basic cards.");
                }
                Assert.AreNotEqual(0, manager.EnemyDeck.GetAvailableBasicActionsMask());
            }
        }

        [Test]
        public void TryExecuteEnemySkillCard_ZeroChance_DoesNothing()
        {
            CardManager manager = CreateStartedManager(DefaultRules, seed: 12);
            PowerUpType? used = manager.TryExecuteEnemySkillCard(0f, ActionType.Rock, 5, 5);
            Assert.IsNull(used);
            Assert.IsFalse(manager.Effects.EnemyGuardActive);
            Assert.IsNull(manager.Effects.LockedPlayerAction);
            Assert.IsNull(manager.Effects.EnemyUsedPowerUpThisRound);
        }

        [Test]
        public void TryExecuteEnemySkillCard_AppliesSkillAndNeverSoftlocksPlayer()
        {
            bool sawGuard = false, sawLockdown = false, sawExchange = false, sawPeek = false;

            for (int seed = 1; seed <= 40; seed++)
            {
                CardManager manager = CreateStartedManager(DefaultRules, seed);
                PowerUpType? used = manager.TryExecuteEnemySkillCard(1.0f, ActionType.Rock, 2, 5);
                Assert.IsNotNull(used);
                Assert.AreEqual(used, manager.Effects.EnemyUsedPowerUpThisRound);

                switch (used.Value)
                {
                    case PowerUpType.Guard: sawGuard = true; Assert.IsTrue(manager.Effects.EnemyGuardActive); break;
                    case PowerUpType.Lockdown: sawLockdown = true; Assert.AreEqual(ActionType.Rock, manager.Effects.LockedPlayerAction); break;
                    case PowerUpType.Exchange: sawExchange = true; break;
                    case PowerUpType.Peek: sawPeek = true; break;
                }

                // Verify player always has at least 1 playable basic card (no softlock).
                int otherMask = manager.PlayerDeck.GetAvailableBasicActionsMask(manager.Effects.LockedPlayerAction);
                Assert.AreNotEqual(0, otherMask);
            }

            Assert.IsTrue(sawGuard, "Expected Enemy Guard to activate across seeds.");
            Assert.IsTrue(sawLockdown || sawExchange || sawPeek, "Expected offensive enemy skill cards to activate.");
        }

        [Test]
        public void LockedPlayerAction_RejectsBannedActionWhenAlternativeExists()
        {
            CardManager manager = CreateStartedManager(DefaultRules, seed: 7);
            int rockSlot = PutInHand(manager, CardInstance.CreateBasic(990, ActionType.Rock));
            int paperSlot = rockSlot == 0 ? 1 : 0;
            manager.PlayerDeck.InsertCardIntoHandAt(paperSlot, CardInstance.CreateBasic(991, ActionType.Paper));

            manager.Effects.LockedPlayerAction = ActionType.Rock;

            Assert.AreEqual(CardPlayResultKind.Rejected, manager.TryPlayCard(rockSlot).Kind);
            Assert.AreEqual(CardPlayResultKind.AttackLocked, manager.TryPlayCard(paperSlot).Kind);
        }
    }
}
