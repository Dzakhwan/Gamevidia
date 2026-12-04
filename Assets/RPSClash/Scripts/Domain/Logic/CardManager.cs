using System;
using System.Collections.Generic;
using RPSClash.Domain.Logic.AI;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Deck and hand tuning for one stage, copied from the balance config so the card rules stay engine-free.
    /// </summary>
    public readonly struct CardRules
    {
        public readonly int HandSize;
        public readonly int BasicCopiesPerType;
        public readonly int CommonPowerUpCopies;
        public readonly int UncommonPowerUpCopies;
        public readonly int RarePowerUpCopies;
        public readonly int MaxDiscardsPerRound;
        public readonly int MaxPowerUpsPerRound;

        /// <summary>Extra player-deck copies per power-up (from card levels); null means none.</summary>
        public readonly Func<PowerUpType, int> PowerUpBonusCopies;

        public CardRules(
            int handSize,
            int basicCopiesPerType,
            int commonPowerUpCopies,
            int uncommonPowerUpCopies,
            int rarePowerUpCopies,
            int maxDiscardsPerRound,
            int maxPowerUpsPerRound,
            Func<PowerUpType, int> powerUpBonusCopies = null)
        {
            PowerUpBonusCopies = powerUpBonusCopies;
            HandSize = handSize;
            BasicCopiesPerType = basicCopiesPerType;
            CommonPowerUpCopies = commonPowerUpCopies;
            UncommonPowerUpCopies = uncommonPowerUpCopies;
            RarePowerUpCopies = rarePowerUpCopies;
            MaxDiscardsPerRound = maxDiscardsPerRound;
            MaxPowerUpsPerRound = maxPowerUpsPerRound;
        }
    }

    public enum CardPlayResultKind
    {
        Rejected,
        AttackLocked,
        ChoiceRequested,
        PowerUpApplied
    }

    public readonly struct CardPlayResult
    {
        public readonly CardPlayResultKind Kind;
        public readonly ActionType Action;
        public readonly PowerUpType PowerUp;

        private CardPlayResult(CardPlayResultKind kind, ActionType action, PowerUpType powerUp)
        {
            Kind = kind;
            Action = action;
            PowerUp = powerUp;
        }

        public static CardPlayResult Rejected => new CardPlayResult(CardPlayResultKind.Rejected, ActionType.Rock, PowerUpType.None);
        public static CardPlayResult Attack(ActionType action) => new CardPlayResult(CardPlayResultKind.AttackLocked, action, PowerUpType.None);
        public static CardPlayResult Choice(PowerUpType powerUp) => new CardPlayResult(CardPlayResultKind.ChoiceRequested, ActionType.Rock, powerUp);
        public static CardPlayResult Applied(PowerUpType powerUp) => new CardPlayResult(CardPlayResultKind.PowerUpApplied, ActionType.Rock, powerUp);
    }

    /// <summary>
    /// Owns both decks and the per-round card state: discard / power-up quotas, active power-up effects,
    /// the pending Wildcard / Lockdown choice, and the enemy action committed for the round.
    /// </summary>
    public sealed class CardManager
    {
        private const int UnlimitedRemaining = 99;

        /// <summary>Chooses the enemy action for the round from (allowedActionsMask, isReversed).</summary>
        private readonly Func<int, bool, ActionType> _chooseEnemyAction;
        private readonly IRandomProvider _rng;
        private readonly HashSet<CardTypeKey> _playedThisStage = new HashSet<CardTypeKey>();
        private CardRules _rules;
        private int _pendingChoiceHandIndex = -1;

        public CardManager(IRandomProvider rng, Func<int, bool, ActionType> chooseEnemyAction)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _chooseEnemyAction = chooseEnemyAction ?? throw new ArgumentNullException(nameof(chooseEnemyAction));
        }

        public CardDeckModel PlayerDeck { get; private set; }
        public CardDeckModel EnemyDeck { get; private set; }
        public RoundCardEffects Effects { get; } = new RoundCardEffects();
        public ActionType CommittedEnemyAction { get; private set; } = ActionType.Rock;
        public int DiscardsUsed { get; private set; }
        public int PowerUpsUsed { get; private set; }
        public PowerUpType PendingChoicePowerUp { get; private set; } = PowerUpType.None;
        public bool HasPendingChoice => _pendingChoiceHandIndex >= 0;
        public CardRules Rules => _rules;

        /// <summary>Card types the player actually played (not discarded) since the stage started.</summary>
        public IReadOnlyCollection<CardTypeKey> PlayedThisStage => _playedThisStage;

        /// <summary>Mirrors whether the hand UI currently accepts input (set whenever the hand is published).</summary>
        public bool InputEnabled { get; set; }

        public int DiscardsRemaining => _rules.MaxDiscardsPerRound > 0
            ? Math.Max(0, _rules.MaxDiscardsPerRound - DiscardsUsed)
            : UnlimitedRemaining;

        public int PowerUpsRemaining => _rules.MaxPowerUpsPerRound > 0
            ? Math.Max(0, _rules.MaxPowerUpsPerRound - PowerUpsUsed)
            : UnlimitedRemaining;

        public bool CanAcceptHandIntent => PlayerDeck != null && InputEnabled && !HasPendingChoice;

        public void StartStage(CardRules rules)
        {
            _rules = rules;

            PlayerDeck = CardDeckModel.CreateDeck(
                rules.BasicCopiesPerType,
                includePowerUps: true,
                rules.CommonPowerUpCopies,
                rules.UncommonPowerUpCopies,
                rules.RarePowerUpCopies,
                _rng,
                rules.PowerUpBonusCopies);
            PlayerDeck.DrawToHandSize(rules.HandSize, _rng, ensurePlayableAttackCard: true);

            EnemyDeck = CardDeckModel.CreateDeck(
                rules.BasicCopiesPerType,
                includePowerUps: false,
                0, 0, 0,
                _rng);
            EnemyDeck.DrawToHandSize(rules.HandSize, _rng, ensurePlayableAttackCard: true);

            _playedThisStage.Clear();
            ResetRoundState();
        }

        public void BeginRound()
        {
            ResetRoundState();
            PlayerDeck?.DrawToHandSize(_rules.HandSize, _rng, ensurePlayableAttackCard: true);
            EnemyDeck?.DrawToHandSize(_rules.HandSize, _rng, ensurePlayableAttackCard: true);
            CommitEnemyAction();
        }

        public CardPlayResult TryPlayCard(int slotIndex)
        {
            if (PlayerDeck == null || slotIndex < 0 || slotIndex >= PlayerDeck.Hand.Count)
            {
                return CardPlayResult.Rejected;
            }

            CardInstance card = PlayerDeck.Hand[slotIndex];
            if (card == null) return CardPlayResult.Rejected;

            if (card.IsBasic)
            {
                PlayerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                _playedThisStage.Add(CardTypeKey.Basic(card.BasicAction));
                return CardPlayResult.Attack(card.BasicAction);
            }

            // Wildcard is an attack, so it ignores the power-up quota.
            if (card.IsWildcard)
            {
                SetPendingChoice(slotIndex, PowerUpType.Wildcard);
                return CardPlayResult.Choice(PowerUpType.Wildcard);
            }

            if (_rules.MaxPowerUpsPerRound > 0 && PowerUpsUsed >= _rules.MaxPowerUpsPerRound)
            {
                return CardPlayResult.Rejected;
            }

            if (card.PowerUp == PowerUpType.Lockdown)
            {
                SetPendingChoice(slotIndex, PowerUpType.Lockdown);
                return CardPlayResult.Choice(PowerUpType.Lockdown);
            }

            if (!ApplyImmediatePowerUp(slotIndex, card.PowerUp))
            {
                return CardPlayResult.Rejected;
            }

            _playedThisStage.Add(CardTypeKey.PowerUpCard(card.PowerUp));
            return CardPlayResult.Applied(card.PowerUp);
        }

        public CardPlayResult ResolveChoice(ActionType chosenAction)
        {
            if (PlayerDeck == null || !HasPendingChoice)
            {
                CancelChoice();
                return CardPlayResult.Rejected;
            }

            int slotIndex = _pendingChoiceHandIndex;
            PowerUpType powerUp = PendingChoicePowerUp;
            CancelChoice();

            if (powerUp == PowerUpType.Wildcard)
            {
                PlayerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                _playedThisStage.Add(CardTypeKey.PowerUpCard(PowerUpType.Wildcard));
                return CardPlayResult.Attack(chosenAction);
            }

            if (powerUp == PowerUpType.Lockdown)
            {
                PlayerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, _rules.HandSize, ensurePlayableAttackCard: true);
                _playedThisStage.Add(CardTypeKey.PowerUpCard(PowerUpType.Lockdown));
                Effects.LockedEnemyAction = chosenAction;
                EnemyDeck?.ForceReplaceLockedHandIfNeeded(chosenAction, _rng);
                RevalidateCommittedEnemyAction();
                PowerUpsUsed++;
                return CardPlayResult.Applied(PowerUpType.Lockdown);
            }

            return CardPlayResult.Rejected;
        }

        public void CancelChoice()
        {
            _pendingChoiceHandIndex = -1;
            PendingChoicePowerUp = PowerUpType.None;
        }

        public bool TryDiscard(int slotIndex)
        {
            if (PlayerDeck == null || slotIndex < 0 || slotIndex >= PlayerDeck.Hand.Count)
            {
                return false;
            }

            if (_rules.MaxDiscardsPerRound > 0 && DiscardsUsed >= _rules.MaxDiscardsPerRound)
            {
                return false;
            }

            PlayerDeck.DiscardAndRedraw(slotIndex, _rng, _rules.HandSize, ensurePlayableAttackCard: true);
            DiscardsUsed++;
            return true;
        }

        public void ConsumeEnemyAttack(ActionType action)
        {
            EnemyDeck?.ConsumeBasicCard(action, _rng, _rules.HandSize);
        }

        public void CommitEnemyAction()
        {
            int allowedMask = EnemyDeck != null
                ? EnemyDeck.GetAvailableBasicActionsMask(Effects.LockedEnemyAction)
                : AIDecisionContext.AllActionsMask;
            CommittedEnemyAction = _chooseEnemyAction(allowedMask, Effects.IsReversed);
        }

        private void RevalidateCommittedEnemyAction()
        {
            if (EnemyDeck == null) return;

            int allowedMask = EnemyDeck.GetAvailableBasicActionsMask(Effects.LockedEnemyAction);
            if ((allowedMask & (1 << (int)CommittedEnemyAction)) == 0)
            {
                CommitEnemyAction();
            }

            if (Effects.MindReadEnemyAction.HasValue)
            {
                Effects.MindReadEnemyAction = CommittedEnemyAction;
            }
        }

        private bool ApplyImmediatePowerUp(int slotIndex, PowerUpType powerUp)
        {
            switch (powerUp)
            {
                case PowerUpType.Peek:
                    PlayAndRefill(slotIndex);
                    Effects.PeekedEnemyCard = EnemyDeck != null ? EnemyDeck.PeekRandomCard(_rng) : null;
                    break;

                case PowerUpType.MindReader:
                    PlayAndRefill(slotIndex);
                    Effects.MindReadEnemyAction = CommittedEnemyAction;
                    break;

                case PowerUpType.Tracker:
                    PlayAndRefill(slotIndex);
                    if (EnemyDeck != null)
                    {
                        (int rock, int paper, int scissors) = EnemyDeck.CountRemainingBasicCards();
                        Effects.HasTrackedEnemyDeck = true;
                        Effects.TrackedRockCount = rock;
                        Effects.TrackedPaperCount = paper;
                        Effects.TrackedScissorsCount = scissors;
                    }
                    break;

                case PowerUpType.Pickpocket:
                    PlayerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                    CardInstance stolen = EnemyDeck != null ? EnemyDeck.StealRandomBasicCard(_rng, _rules.HandSize) : null;
                    if (stolen != null)
                    {
                        PlayerDeck.InsertCardIntoHandAt(slotIndex, stolen);
                        Effects.LastStatusNote = $"STOLE {stolen.Title}!";
                    }
                    else
                    {
                        PlayerDeck.DrawToHandSize(_rules.HandSize, _rng, ensurePlayableAttackCard: true);
                        Effects.LastStatusNote = "NO BASIC TO STEAL";
                    }
                    RevalidateCommittedEnemyAction();
                    break;

                case PowerUpType.Exchange:
                    PlayerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                    if (EnemyDeck != null)
                    {
                        (CardInstance given, CardInstance received) = PlayerDeck.SwapRandomCardWith(EnemyDeck, _rng);
                        Effects.LastStatusNote = (given != null && received != null)
                            ? $"SWAPPED {given.Title} ↔ {received.Title}"
                            : "EXCHANGE FAILED";
                    }
                    PlayerDeck.DrawToHandSize(_rules.HandSize, _rng, ensurePlayableAttackCard: true);
                    RevalidateCommittedEnemyAction();
                    break;

                case PowerUpType.Reverse:
                    PlayAndRefill(slotIndex);
                    Effects.IsReversed = true;
                    break;

                case PowerUpType.Guard:
                    PlayAndRefill(slotIndex);
                    Effects.PlayerGuardActive = true;
                    break;

                default:
                    return false;
            }

            PowerUpsUsed++;
            return true;
        }

        private void PlayAndRefill(int slotIndex)
        {
            PlayerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, _rules.HandSize, ensurePlayableAttackCard: true);
        }

        private void SetPendingChoice(int slotIndex, PowerUpType powerUp)
        {
            _pendingChoiceHandIndex = slotIndex;
            PendingChoicePowerUp = powerUp;
        }

        private void ResetRoundState()
        {
            Effects.Reset();
            DiscardsUsed = 0;
            PowerUpsUsed = 0;
            CancelChoice();
        }
    }
}
