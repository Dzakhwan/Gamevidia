using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>One card type's level change from a finished stage.</summary>
    public readonly struct CardLevelChange
    {
        public readonly CardTypeKey Card;
        public readonly int PreviousLevel;
        public readonly int NewLevel;

        public CardLevelChange(CardTypeKey card, int previousLevel, int newLevel)
        {
            Card = card;
            PreviousLevel = previousLevel;
            NewLevel = newLevel;
        }

        public bool LeveledUp => NewLevel > PreviousLevel;
        public bool IsMaxLevel => NewLevel >= CardProgression.MaxLevel;
    }

    /// <summary>
    /// Per-card-type levels for a run. Every type the player played during a stage gains one level when the
    /// stage is won, up to <see cref="MaxLevel"/>. Basic attack levels live in the player's <see cref="ActionSet"/>
    /// (they drive the Clash level bonus); power-up levels add extra copies of that power-up to the deck.
    /// </summary>
    public sealed class CardProgression
    {
        public const int MaxLevel = ActionSet.MaxLevel;
        public const int FirstBonusCopyLevel = 3;
        public const int SecondBonusCopyLevel = 5;

        private readonly ActionSet _basicLevels;
        private readonly Dictionary<PowerUpType, int> _powerUpLevels = new Dictionary<PowerUpType, int>();

        public CardProgression(ActionSet basicLevels)
        {
            _basicLevels = basicLevels ?? throw new ArgumentNullException(nameof(basicLevels));
        }

        public ActionSet BasicLevels => _basicLevels;

        public int GetLevel(CardTypeKey card)
        {
            if (card.IsBasic) return _basicLevels.GetLevel(card.BasicAction);
            return GetPowerUpLevel(card.PowerUp);
        }

        public int GetPowerUpLevel(PowerUpType powerUp)
        {
            return _powerUpLevels.TryGetValue(powerUp, out int level) ? level : ActionSet.MinLevel;
        }

        /// <summary>Extra deck copies a power-up earns from its level: +1 at Lv.3, +2 at Lv.5.</summary>
        public int GetBonusCopies(PowerUpType powerUp)
        {
            int level = GetPowerUpLevel(powerUp);
            if (level >= SecondBonusCopyLevel) return 2;
            if (level >= FirstBonusCopyLevel) return 1;
            return 0;
        }

        public bool LevelUp(CardTypeKey card)
        {
            if (card.IsBasic) return _basicLevels.Upgrade(card.BasicAction);

            int level = GetPowerUpLevel(card.PowerUp);
            if (level >= MaxLevel) return false;
            _powerUpLevels[card.PowerUp] = level + 1;
            return true;
        }

        /// <summary>
        /// Raises each distinct played type by one level. Returns a change for every played type, including
        /// ones already at max (so the review screen can show them as MAX).
        /// </summary>
        public List<CardLevelChange> ApplyStageLevelUps(IEnumerable<CardTypeKey> playedThisStage)
        {
            var changes = new List<CardLevelChange>();
            if (playedThisStage == null) return changes;

            var seen = new HashSet<CardTypeKey>();
            foreach (CardTypeKey card in playedThisStage)
            {
                if (!seen.Add(card)) continue;
                int before = GetLevel(card);
                LevelUp(card);
                changes.Add(new CardLevelChange(card, before, GetLevel(card)));
            }

            return changes;
        }
    }
}
