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
        public void Wildcard_RequestsChoice_BlocksHandIntent_ThenLocksChosenAction()
        {
            CardManager manager = CreateStartedManager(DefaultRules);
            int slot = PutInHand(manager, CardInstance.CreatePowerUp(901, PowerUpType.Wildcard));

            CardPlayResult request = manager.TryPlayCard(slot);

            Assert.AreEqual(CardPlayResultKind.ChoiceRequested, request.Kind);
            Assert.AreEqual(PowerUpType.Wildcard, request.PowerUp);
            Assert.IsTrue(manager.HasPendingChoice);
            Assert.IsFalse(manager.CanAcceptHandIntent);

            CardPlayResult resolved = manager.ResolveChoice(ActionType.Paper);

            Assert.AreEqual(CardPlayResultKind.AttackLocked, resolved.Kind);
            Assert.AreEqual(ActionType.Paper, resolved.Action);
            Assert.IsFalse(manager.HasPendingChoice);
            Assert.IsFalse(manager.PlayerDeck.Hand.Any(c => c.InstanceId == 901));
            Assert.AreEqual(0, manager.PowerUpsUsed, "Wildcard is an attack and does not spend the power-up quota.");
        }

        [Test]
        public void Wildcard_IgnoresExhaustedPowerUpQuota()
        {
            var rules = new CardRules(5, 6, 2, 2, 1, maxDiscardsPerRound: 2, maxPowerUpsPerRound: 1);
            CardManager manager = CreateStartedManager(rules);
            manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(902, PowerUpType.Guard)));
            Assert.AreEqual(0, manager.PowerUpsRemaining);

            CardPlayResult result = manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(903, PowerUpType.Wildcard)));

            Assert.AreEqual(CardPlayResultKind.ChoiceRequested, result.Kind);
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
            CardPlayResult second = manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(907, PowerUpType.Reverse)));

            Assert.AreEqual(CardPlayResultKind.PowerUpApplied, first.Kind);
            Assert.IsTrue(manager.Effects.PlayerGuardActive);
            Assert.AreEqual(CardPlayResultKind.Rejected, second.Kind);
            Assert.IsFalse(manager.Effects.IsReversed);
            Assert.IsTrue(manager.PlayerDeck.Hand.Any(c => c.InstanceId == 907), "A rejected power-up stays in hand.");
        }

        [Test]
        public void MindReader_RevealsCommittedEnemyAction()
        {
            CardManager manager = CreateStartedManager(DefaultRules);

            manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(908, PowerUpType.MindReader)));

            Assert.AreEqual(manager.CommittedEnemyAction, manager.Effects.MindReadEnemyAction);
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
            manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(909, PowerUpType.Reverse)));
            manager.TryPlayCard(PutInHand(manager, CardInstance.CreatePowerUp(910, PowerUpType.Wildcard)));

            manager.BeginRound();

            Assert.AreEqual(0, manager.DiscardsUsed);
            Assert.AreEqual(0, manager.PowerUpsUsed);
            Assert.IsFalse(manager.Effects.IsReversed);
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
    }
}
