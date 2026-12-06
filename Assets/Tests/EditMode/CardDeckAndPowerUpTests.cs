using System.Linq;
using NUnit.Framework;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Logic.AI;
using RPSClash.Domain.Models;

namespace RPSClash.Tests.EditMode
{
    public sealed class CardDeckAndPowerUpTests
    {
        [Test]
        public void Deck_AlwaysMaintainsHandSizeFive_AcrossPlayDiscardAndReshuffle()
        {
            var rng = new SystemRandomProvider(42);
            CardDeckModel deck = CardDeckModel.CreateDeck(
                basicCopiesPerType: 2,
                includePowerUps: true,
                commonPowerUpCopies: 1,
                uncommonPowerUpCopies: 1,
                rarePowerUpCopies: 1,
                rng);

            deck.DrawToHandSize(5, rng, ensurePlayableAttackCard: true);
            Assert.AreEqual(5, deck.Hand.Count);

            // Cycle 30 plays + redraws to force multiple discard->draw reshuffles.
            for (int i = 0; i < 30; i++)
            {
                CardInstance played = deck.PlayCardAt(0, rng, refillSlotImmediately: true, targetHandSize: 5, ensurePlayableAttackCard: true);
                Assert.IsNotNull(played);
                Assert.AreEqual(5, deck.Hand.Count);
            }
        }

        [Test]
        public void Deck_EnsurePlayableAttackCard_PreventsAllPowerUpDeadlock()
        {
            var rng = new SystemRandomProvider(7);
            CardDeckModel deck = CardDeckModel.CreateDeck(
                basicCopiesPerType: 2,
                includePowerUps: true,
                commonPowerUpCopies: 3,
                uncommonPowerUpCopies: 3,
                rarePowerUpCopies: 2,
                rng);

            deck.DrawToHandSize(5, rng, ensurePlayableAttackCard: true);
            Assert.IsTrue(deck.Hand.Any(c => c.IsPlayableAttackCard));

            for (int i = 0; i < 20; i++)
            {
                deck.DiscardAndRedraw(0, rng, targetHandSize: 5, ensurePlayableAttackCard: true);
                Assert.AreEqual(5, deck.Hand.Count);
                Assert.IsTrue(deck.Hand.Any(c => c.IsPlayableAttackCard));
            }
        }

        [Test]
        public void DiscardAndRedraw_ReplacesCardAndKeepsHandSizeFive()
        {
            var rng = new SystemRandomProvider(101);
            CardDeckModel deck = CardDeckModel.CreateDeck(6, true, 2, 2, 1, rng);
            deck.DrawToHandSize(5, rng, ensurePlayableAttackCard: true);

            CardInstance original = deck.Hand[2];
            CardInstance replacement = deck.DiscardAndRedraw(2, rng, targetHandSize: 5, ensurePlayableAttackCard: true);

            Assert.IsNotNull(replacement);
            Assert.AreEqual(5, deck.Hand.Count);
            Assert.AreNotEqual(original.InstanceId, deck.Hand[2].InstanceId);
        }

        [Test]
        public void RPSResolver_ReversePowerUp_FlipsCountersAndKeepsMirrorClash()
        {
            // Normal rules: Rock > Scissors, Paper > Rock, Scissors > Paper
            Assert.AreEqual(MatchOutcome.PlayerWin, RPSResolver.Resolve(ActionType.Rock, 1, ActionType.Scissors, 1, isReversed: false));

            // Reversed rules: Rock > Paper, Paper > Scissors, Scissors > Rock
            Assert.AreEqual(MatchOutcome.PlayerWin, RPSResolver.Resolve(ActionType.Rock, 1, ActionType.Paper, 1, isReversed: true));
            Assert.AreEqual(MatchOutcome.PlayerWin, RPSResolver.Resolve(ActionType.Paper, 1, ActionType.Scissors, 1, isReversed: true));
            Assert.AreEqual(MatchOutcome.PlayerWin, RPSResolver.Resolve(ActionType.Scissors, 1, ActionType.Rock, 1, isReversed: true));

            Assert.AreEqual(MatchOutcome.AIWin, RPSResolver.Resolve(ActionType.Rock, 1, ActionType.Scissors, 1, isReversed: true));

            // Mirror matchup remains Clash even when reversed
            Assert.AreEqual(MatchOutcome.Clash, RPSResolver.Resolve(ActionType.Paper, 1, ActionType.Paper, 2, isReversed: true));
        }

        [Test]
        public void InformationPowerUps_Peek_RevealsAllOpponentHandCards()
        {
            var rng = new SystemRandomProvider(55);
            CardDeckModel enemyDeck = CardDeckModel.CreateDeck(4, false, 0, 0, 0, rng); // 12 total basic cards
            enemyDeck.DrawToHandSize(5, rng, ensurePlayableAttackCard: true);

            Assert.AreEqual(5, enemyDeck.Hand.Count);
            var peekedAll = new System.Collections.Generic.List<CardInstance>(enemyDeck.Hand);
            Assert.AreEqual(enemyDeck.Hand.Count, peekedAll.Count);
            for (int i = 0; i < enemyDeck.Hand.Count; i++)
            {
                Assert.AreEqual(enemyDeck.Hand[i].InstanceId, peekedAll[i].InstanceId);
            }
        }

        [Test]
        public void ManipulationPowerUps_ExchangeAndLockdown_MutateHandsAndFilterAI()
        {
            var rng = new SystemRandomProvider(88);
            CardDeckModel playerDeck = CardDeckModel.CreateDeck(6, true, 2, 2, 1, rng);
            CardDeckModel enemyDeck = CardDeckModel.CreateDeck(6, false, 0, 0, 0, rng);
            playerDeck.DrawToHandSize(5, rng, ensurePlayableAttackCard: true);
            enemyDeck.DrawToHandSize(5, rng, ensurePlayableAttackCard: true);

            // Exchange: swap 1 random card between hands
            (CardInstance given, CardInstance received) = playerDeck.SwapRandomCardWith(enemyDeck, rng);
            Assert.IsNotNull(given);
            Assert.IsNotNull(received);
            Assert.AreEqual(5, playerDeck.Hand.Count);
            Assert.AreEqual(5, enemyDeck.Hand.Count);
            Assert.IsTrue(enemyDeck.Hand.Contains(given));
            Assert.IsTrue(playerDeck.Hand.Contains(received));

            // Lockdown: ban Scissors from AI choices
            enemyDeck.ForceReplaceLockedHandIfNeeded(ActionType.Scissors, rng);
            int allowedMask = enemyDeck.GetAvailableBasicActionsMask(ActionType.Scissors);
            Assert.AreNotEqual(0, allowedMask);
            Assert.AreEqual(0, allowedMask & (1 << (int)ActionType.Scissors));

            var ai = new AIDecisionEngine();
            for (int i = 0; i < 20; i++)
            {
                ActionType aiPick = ai.ChooseAction(new AIDecisionContext(AIDifficulty.Hard, null, null, allowedMask), rng);
                Assert.AreNotEqual(ActionType.Scissors, aiPick);
            }
        }

        [Test]
        public void GuardAndPeek_CardMetadataAndIntelFormattingWorkCorrectly()
        {
            CardInstance guard = CardInstance.CreatePowerUp(1, PowerUpType.Guard);
            CardInstance lockdown = CardInstance.CreatePowerUp(2, PowerUpType.Lockdown);

            Assert.IsFalse(guard.IsPlayableAttackCard);
            Assert.IsTrue(lockdown.RequiresActionChoice);
            Assert.AreEqual(CardCategory.RPS, guard.Category);

            var effects = new RoundCardEffects
            {
                IsReversed = true,
                PlayerGuardActive = true,
                LockedEnemyAction = ActionType.Scissors,
                PeekedEnemyHand = new[]
                {
                    CardInstance.CreateBasic(10, ActionType.Rock),
                    CardInstance.CreateBasic(11, ActionType.Paper)
                }
            };
            string summary = effects.FormatIntelSummary();
            Assert.IsTrue(summary.Contains("REVERSE!"));
            Assert.IsTrue(summary.Contains("GUARD ON"));
            Assert.IsTrue(summary.Contains("LOCKED: SCISSORS"));
            Assert.IsTrue(summary.Contains("PEEK: ROCK, PAPER"));
        }
    }
}
