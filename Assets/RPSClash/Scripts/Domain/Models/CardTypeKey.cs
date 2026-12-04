using System;
using System.Collections.Generic;

namespace RPSClash.Domain.Models
{
    /// <summary>
    /// Identifies a card type for progression: one of the three basic attacks or one power-up kind.
    /// Every copy of a type shares one level.
    /// </summary>
    public readonly struct CardTypeKey : IEquatable<CardTypeKey>
    {
        public readonly bool IsBasic;
        public readonly ActionType BasicAction;
        public readonly PowerUpType PowerUp;

        private CardTypeKey(bool isBasic, ActionType basicAction, PowerUpType powerUp)
        {
            IsBasic = isBasic;
            BasicAction = basicAction;
            PowerUp = powerUp;
        }

        public static CardTypeKey Basic(ActionType action) => new CardTypeKey(true, action, PowerUpType.None);
        public static CardTypeKey PowerUpCard(PowerUpType powerUp) => new CardTypeKey(false, ActionType.Rock, powerUp);

        public static CardTypeKey From(CardInstance card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            return card.IsBasic ? Basic(card.BasicAction) : PowerUpCard(card.PowerUp);
        }

        /// <summary>The three basic attacks followed by every power-up, in deck order.</summary>
        public static IReadOnlyList<CardTypeKey> All { get; } = new[]
        {
            Basic(ActionType.Rock),
            Basic(ActionType.Paper),
            Basic(ActionType.Scissors),
            PowerUpCard(PowerUpType.Peek),
            PowerUpCard(PowerUpType.Exchange),
            PowerUpCard(PowerUpType.Guard),
            PowerUpCard(PowerUpType.Tracker),
            PowerUpCard(PowerUpType.Pickpocket),
            PowerUpCard(PowerUpType.Lockdown),
            PowerUpCard(PowerUpType.Reverse),
            PowerUpCard(PowerUpType.MindReader),
            PowerUpCard(PowerUpType.Wildcard)
        };

        /// <summary>A representative card of this type, for titles, rarity and visuals.</summary>
        public CardInstance CreateSample(int instanceId = 0) =>
            IsBasic ? CardInstance.CreateBasic(instanceId, BasicAction) : CardInstance.CreatePowerUp(instanceId, PowerUp);

        public bool Equals(CardTypeKey other) =>
            IsBasic == other.IsBasic && (IsBasic ? BasicAction == other.BasicAction : PowerUp == other.PowerUp);

        public override bool Equals(object obj) => obj is CardTypeKey other && Equals(other);

        public override int GetHashCode() => IsBasic ? (int)BasicAction : 100 + (int)PowerUp;

        public override string ToString() => IsBasic ? BasicAction.ToString() : PowerUp.ToString();
    }
}
