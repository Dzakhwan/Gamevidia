using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Pure C# randomized DrawPile / 5-Card Hand / DiscardPile manager with automatic reshuffle,
    /// discard-and-redraw, anti-deadlock guarantees, and Manipulation Power-Up operations.
    /// </summary>
    public sealed class CardDeckModel
    {
        private readonly List<CardInstance> _drawPile = new List<CardInstance>();
        private readonly List<CardInstance> _hand = new List<CardInstance>();
        private readonly List<CardInstance> _discardPile = new List<CardInstance>();
        private int _nextInstanceId = 1;

        public IReadOnlyList<CardInstance> Hand => _hand;
        public int DrawPileCount => _drawPile.Count;
        public int DiscardPileCount => _discardPile.Count;

        public static CardDeckModel CreateDeck(
            int basicCopiesPerType,
            bool includePowerUps,
            int commonPowerUpCopies,
            int uncommonPowerUpCopies,
            int rarePowerUpCopies,
            IRandomProvider rng,
            Func<PowerUpType, int> bonusPowerUpCopies = null)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var deck = new CardDeckModel();
            int Copies(PowerUpType type, int baseCopies) => baseCopies + Math.Max(0, bonusPowerUpCopies?.Invoke(type) ?? 0);
            int basicCount = Math.Max(1, basicCopiesPerType);

            for (int i = 0; i < basicCount; i++)
            {
                deck._drawPile.Add(CardInstance.CreateBasic(deck._nextInstanceId++, ActionType.Rock));
                deck._drawPile.Add(CardInstance.CreateBasic(deck._nextInstanceId++, ActionType.Paper));
                deck._drawPile.Add(CardInstance.CreateBasic(deck._nextInstanceId++, ActionType.Scissors));
            }

            if (includePowerUps)
            {
                AddPowerUpCopies(deck, PowerUpType.Peek, Copies(PowerUpType.Peek, commonPowerUpCopies));
                AddPowerUpCopies(deck, PowerUpType.Exchange, Copies(PowerUpType.Exchange, commonPowerUpCopies));
                AddPowerUpCopies(deck, PowerUpType.Guard, Copies(PowerUpType.Guard, commonPowerUpCopies));

                AddPowerUpCopies(deck, PowerUpType.Lockdown, Copies(PowerUpType.Lockdown, uncommonPowerUpCopies));
            }

            Shuffle(deck._drawPile, rng);
            return deck;
        }

        public void DrawToHandSize(int targetHandSize, IRandomProvider rng, bool ensurePlayableAttackCard = false)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            int target = Math.Max(1, targetHandSize);

            while (_hand.Count < target)
            {
                CardInstance drawn = DrawSingleCard(rng);
                if (drawn == null)
                {
                    break;
                }
                _hand.Add(drawn);
            }

            if (ensurePlayableAttackCard && _hand.Count > 0 && !HasPlayableAttackCardInHand())
            {
                EnsureAtLeastOnePlayableAttackCard(rng);
            }
        }

        public CardInstance PlayCardAt(
            int handIndex,
            IRandomProvider rng,
            bool refillSlotImmediately,
            int targetHandSize = 5,
            bool ensurePlayableAttackCard = false)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (handIndex < 0 || handIndex >= _hand.Count)
            {
                return null;
            }

            CardInstance played = _hand[handIndex];
            _hand.RemoveAt(handIndex);
            _discardPile.Add(played);

            if (refillSlotImmediately && _hand.Count < targetHandSize)
            {
                CardInstance replacement = DrawSingleCard(rng);
                if (replacement != null)
                {
                    _hand.Insert(Math.Min(handIndex, _hand.Count), replacement);
                }

                DrawToHandSize(targetHandSize, rng, ensurePlayableAttackCard);
            }
            else if (ensurePlayableAttackCard && _hand.Count > 0 && !HasPlayableAttackCardInHand())
            {
                EnsureAtLeastOnePlayableAttackCard(rng);
            }

            return played;
        }

        public CardInstance DiscardAndRedraw(
            int handIndex,
            IRandomProvider rng,
            int targetHandSize = 5,
            bool ensurePlayableAttackCard = true)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (handIndex < 0 || handIndex >= _hand.Count)
            {
                return null;
            }

            CardInstance discarded = _hand[handIndex];
            _hand.RemoveAt(handIndex);

            // Try drawing before placing discarded into discard pile if draw pile is empty so we only reshuffle if needed.
            CardInstance replacement = DrawSingleCard(rng);
            _discardPile.Add(discarded);

            if (replacement == null)
            {
                replacement = DrawSingleCard(rng);
            }

            if (replacement != null)
            {
                _hand.Insert(Math.Min(handIndex, _hand.Count), replacement);
            }

            DrawToHandSize(targetHandSize, rng, ensurePlayableAttackCard);
            return replacement;
        }

        public CardInstance PeekRandomCard(IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (_hand.Count == 0) return null;
            return _hand[rng.NextInt(0, _hand.Count)];
        }

        public (int Rock, int Paper, int Scissors) CountRemainingBasicCards()
        {
            int rock = 0;
            int paper = 0;
            int scissors = 0;

            for (int i = 0; i < _drawPile.Count; i++)
            {
                CardInstance card = _drawPile[i];
                if (!card.IsBasic) continue;

                switch (card.BasicAction)
                {
                    case ActionType.Rock:
                        rock++;
                        break;
                    case ActionType.Paper:
                        paper++;
                        break;
                    case ActionType.Scissors:
                        scissors++;
                        break;
                }
            }

            return (rock, paper, scissors);
        }

        public CardInstance StealRandomBasicCard(IRandomProvider rng, int refillHandSize = 5)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var basicIndices = new List<int>(_hand.Count);
            for (int i = 0; i < _hand.Count; i++)
            {
                if (_hand[i].IsBasic)
                {
                    basicIndices.Add(i);
                }
            }

            if (basicIndices.Count == 0)
            {
                return null;
            }

            int pickIdx = basicIndices[rng.NextInt(0, basicIndices.Count)];
            CardInstance stolen = _hand[pickIdx];
            _hand.RemoveAt(pickIdx);
            DrawToHandSize(refillHandSize, rng, ensurePlayableAttackCard: true);
            return stolen;
        }

        public void InsertCardIntoHandAt(int index, CardInstance card)
        {
            if (card == null) return;
            int clamped = Math.Max(0, Math.Min(index, _hand.Count));
            _hand.Insert(clamped, card);
        }

        public (CardInstance GivenToOther, CardInstance ReceivedFromOther) SwapRandomCardWith(
            CardDeckModel other,
            IRandomProvider rng,
            bool basicOnly = false)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            int thisIdx;
            int otherIdx;
            if (basicOnly)
            {
                int thisCount = 0;
                int otherCount = 0;
                for (int i = 0; i < _hand.Count; i++)
                {
                    if (_hand[i].IsBasic) thisCount++;
                }
                for (int i = 0; i < other._hand.Count; i++)
                {
                    if (other._hand[i].IsBasic) otherCount++;
                }

                if (thisCount == 0 || otherCount == 0)
                {
                    return (null, null);
                }

                thisIdx = PickNthBasicIndex(_hand, rng.NextInt(0, thisCount));
                otherIdx = PickNthBasicIndex(other._hand, rng.NextInt(0, otherCount));
            }
            else
            {
                if (_hand.Count == 0 || other._hand.Count == 0)
                {
                    return (null, null);
                }

                thisIdx = rng.NextInt(0, _hand.Count);
                otherIdx = rng.NextInt(0, other._hand.Count);
            }

            CardInstance given = _hand[thisIdx];
            CardInstance received = other._hand[otherIdx];

            _hand[thisIdx] = received;
            other._hand[otherIdx] = given;

            return (given, received);
        }

        private static int PickNthBasicIndex(IReadOnlyList<CardInstance> hand, int targetOrder)
        {
            int seen = 0;
            for (int i = 0; i < hand.Count; i++)
            {
                if (!hand[i].IsBasic) continue;
                if (seen == targetOrder) return i;
                seen++;
            }

            return 0;
        }

        public int GetAvailableBasicActionsMask(ActionType? lockedAction = null)
        {
            int mask = 0;
            for (int i = 0; i < _hand.Count; i++)
            {
                CardInstance card = _hand[i];
                if (!card.IsBasic) continue;
                if (lockedAction.HasValue && card.BasicAction == lockedAction.Value) continue;
                mask |= 1 << (int)card.BasicAction;
            }
            return mask;
        }

        public CardInstance ConsumeBasicCard(ActionType action, IRandomProvider rng, int targetHandSize = 5)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            int idx = -1;
            for (int i = 0; i < _hand.Count; i++)
            {
                if (_hand[i].IsBasic && _hand[i].BasicAction == action)
                {
                    idx = i;
                    break;
                }
            }

            if (idx < 0)
            {
                for (int i = 0; i < _hand.Count; i++)
                {
                    if (_hand[i].IsBasic)
                    {
                        idx = i;
                        break;
                    }
                }
            }

            if (idx < 0)
            {
                return null;
            }

            CardInstance consumed = _hand[idx];
            _hand.RemoveAt(idx);
            _discardPile.Add(consumed);
            DrawToHandSize(targetHandSize, rng, ensurePlayableAttackCard: true);
            return consumed;
        }

        public bool ForceReplaceLockedHandIfNeeded(ActionType lockedAction, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (GetAvailableBasicActionsMask(lockedAction) != 0 || _hand.Count == 0)
            {
                return false;
            }

            int drawIdx = FindBasicIndexNotEqual(_drawPile, lockedAction);
            if (drawIdx < 0 && _discardPile.Count > 0)
            {
                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                Shuffle(_drawPile, rng);
                drawIdx = FindBasicIndexNotEqual(_drawPile, lockedAction);
            }

            if (drawIdx < 0)
            {
                return false;
            }

            CardInstance replacement = _drawPile[drawIdx];
            _drawPile[drawIdx] = _hand[0];
            _hand[0] = replacement;
            Shuffle(_drawPile, rng);
            return true;
        }

        private CardInstance DrawSingleCard(IRandomProvider rng)
        {
            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0)
                {
                    return null;
                }

                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                Shuffle(_drawPile, rng);
            }

            int topIdx = _drawPile.Count - 1;
            CardInstance card = _drawPile[topIdx];
            _drawPile.RemoveAt(topIdx);
            return card;
        }

        private bool HasPlayableAttackCardInHand()
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                if (_hand[i].IsPlayableAttackCard)
                {
                    return true;
                }
            }
            return false;
        }

        private void EnsureAtLeastOnePlayableAttackCard(IRandomProvider rng)
        {
            if (_hand.Count == 0) return;

            int idx = FindPlayableAttackIndex(_drawPile);
            if (idx < 0 && _discardPile.Count > 0)
            {
                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                Shuffle(_drawPile, rng);
                idx = FindPlayableAttackIndex(_drawPile);
            }

            if (idx < 0) return;

            int handSlot = _hand.Count - 1;
            CardInstance attackCard = _drawPile[idx];
            _drawPile[idx] = _hand[handSlot];
            _hand[handSlot] = attackCard;
            Shuffle(_drawPile, rng);
        }

        private static int FindPlayableAttackIndex(List<CardInstance> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].IsPlayableAttackCard)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int FindBasicIndexNotEqual(List<CardInstance> list, ActionType excluded)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].IsBasic && list[i].BasicAction != excluded)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void AddPowerUpCopies(CardDeckModel deck, PowerUpType powerUp, int copies)
        {
            int count = Math.Max(0, copies);
            for (int i = 0; i < count; i++)
            {
                deck._drawPile.Add(CardInstance.CreatePowerUp(deck._nextInstanceId++, powerUp));
            }
        }

        private static void Shuffle(List<CardInstance> list, IRandomProvider rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                CardInstance tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
