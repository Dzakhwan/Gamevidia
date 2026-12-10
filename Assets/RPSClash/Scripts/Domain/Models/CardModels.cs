using System;
using System.Collections.Generic;

namespace RPSClash.Domain.Models
{
    public enum CardCategory
    {
        Basic = 0,
        Information = 1,
        Manipulation = 2,
        RPS = 3
    }

    public enum PowerUpType
    {
        None = 0,
        Peek = 1,
        Lockdown = 5,
        Exchange = 6,
        Guard = 9
    }

    public enum CardRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2
    }

    /// <summary>
    /// Immutable runtime card instance held in draw piles, 5-card hands, and discard piles.
    /// </summary>
    public sealed class CardInstance
    {
        public int InstanceId { get; }
        public CardCategory Category { get; }
        public ActionType BasicAction { get; }
        public PowerUpType PowerUp { get; }
        public CardRarity Rarity { get; }
        public string Title { get; }
        public string ShortDescription { get; }
        public string IconTag { get; }

        public bool IsBasic => Category == CardCategory.Basic;
        public bool IsPlayableAttackCard => IsBasic;
        public bool RequiresActionChoice => PowerUp == PowerUpType.Lockdown;

        private CardInstance(
            int instanceId,
            CardCategory category,
            ActionType basicAction,
            PowerUpType powerUp,
            CardRarity rarity,
            string title,
            string shortDescription,
            string iconTag)
        {
            InstanceId = instanceId;
            Category = category;
            BasicAction = basicAction;
            PowerUp = powerUp;
            Rarity = rarity;
            Title = title;
            ShortDescription = shortDescription;
            IconTag = iconTag;
        }

        public static CardInstance CreateBasic(int instanceId, ActionType action)
        {
            return action switch
            {
                ActionType.Rock => new CardInstance(
                    instanceId, CardCategory.Basic, ActionType.Rock, PowerUpType.None,
                    CardRarity.Common, "ROCK", "Basic Attack", "R"),
                ActionType.Paper => new CardInstance(
                    instanceId, CardCategory.Basic, ActionType.Paper, PowerUpType.None,
                    CardRarity.Common, "PAPER", "Basic Attack", "P"),
                ActionType.Scissors => new CardInstance(
                    instanceId, CardCategory.Basic, ActionType.Scissors, PowerUpType.None,
                    CardRarity.Common, "SCISSORS", "Basic Attack", "S"),
                _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
            };
        }

        public static CardInstance CreatePowerUp(int instanceId, PowerUpType powerUp)
        {
            return powerUp switch
            {
                PowerUpType.Peek => new CardInstance(
                    instanceId, CardCategory.Information, ActionType.Rock, PowerUpType.Peek,
                    CardRarity.Common, "PEEK", "Preview all foe cards", "PEEK"),
                PowerUpType.Lockdown => new CardInstance(
                    instanceId, CardCategory.Manipulation, ActionType.Rock, PowerUpType.Lockdown,
                    CardRarity.Uncommon, "LOCKDOWN", "Ban 1 foe type this rnd", "LOCK"),
                PowerUpType.Exchange => new CardInstance(
                    instanceId, CardCategory.Manipulation, ActionType.Rock, PowerUpType.Exchange,
                    CardRarity.Common, "EXCHANGE", "Swap 1 random card", "SWAP"),
                PowerUpType.Guard => new CardInstance(
                    instanceId, CardCategory.RPS, ActionType.Rock, PowerUpType.Guard,
                    CardRarity.Common, "GUARD", "Negate loss this round", "GRD"),
                _ => throw new ArgumentOutOfRangeException(nameof(powerUp), powerUp, $"Unsupported power-up: {powerUp}")
            };
        }
    }

    /// <summary>
    /// Tracks active per-round Power-Up effects and gathered opponent intel.
    /// </summary>
    public sealed class RoundCardEffects
    {
        public bool IsReversed { get; set; }
        public bool PlayerGuardActive { get; set; }
        public bool EnemyGuardActive { get; set; }
        public ActionType? LockedEnemyAction { get; set; }
        public ActionType? LockedPlayerAction { get; set; }
        public PowerUpType? EnemyUsedPowerUpThisRound { get; set; }
        public IReadOnlyList<CardInstance> PeekedEnemyHand { get; set; }
        public string LastStatusNote { get; set; } = string.Empty;

        public bool HasAnyActiveInfo =>
            IsReversed
            || PlayerGuardActive
            || EnemyGuardActive
            || LockedEnemyAction.HasValue
            || LockedPlayerAction.HasValue
            || EnemyUsedPowerUpThisRound.HasValue
            || (PeekedEnemyHand != null && PeekedEnemyHand.Count > 0)
            || !string.IsNullOrEmpty(LastStatusNote);

        public void Reset()
        {
            IsReversed = false;
            PlayerGuardActive = false;
            EnemyGuardActive = false;
            LockedEnemyAction = null;
            LockedPlayerAction = null;
            EnemyUsedPowerUpThisRound = null;
            PeekedEnemyHand = null;
            LastStatusNote = string.Empty;
        }

        public string FormatIntelSummary()
        {
            var parts = new List<string>(6);

            if (IsReversed) parts.Add("REVERSE!");
            if (PlayerGuardActive) parts.Add("GUARD ON");
            if (EnemyGuardActive) parts.Add("ENEMY GUARD!");
            if (LockedEnemyAction.HasValue) parts.Add($"LOCKED: {LockedEnemyAction.Value.ToString().ToUpperInvariant()}");
            if (LockedPlayerAction.HasValue) parts.Add($"YOU LOCKED: {LockedPlayerAction.Value.ToString().ToUpperInvariant()}");
            if (PeekedEnemyHand != null && PeekedEnemyHand.Count > 0)
            {
                var cardNames = new List<string>(PeekedEnemyHand.Count);
                for (int i = 0; i < PeekedEnemyHand.Count; i++)
                {
                    if (PeekedEnemyHand[i] != null) cardNames.Add(PeekedEnemyHand[i].Title);
                }
                parts.Add($"PEEK: {string.Join(", ", cardNames)}");
            }
            if (!string.IsNullOrEmpty(LastStatusNote)) parts.Add(LastStatusNote);

            return parts.Count > 0 ? string.Join("  |  ", parts) : string.Empty;
        }
    }
}
