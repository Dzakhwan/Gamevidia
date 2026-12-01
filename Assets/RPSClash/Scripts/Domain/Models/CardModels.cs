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
        MindReader = 2,
        Tracker = 3,
        Pickpocket = 4,
        Lockdown = 5,
        Exchange = 6,
        Wildcard = 7,
        Reverse = 8,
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
        public bool IsWildcard => PowerUp == PowerUpType.Wildcard;
        public bool IsPlayableAttackCard => IsBasic || IsWildcard;
        public bool RequiresActionChoice => PowerUp == PowerUpType.Wildcard || PowerUp == PowerUpType.Lockdown;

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
                    CardRarity.Common, "PEEK", "Reveal 1 random foe card", "PEEK"),
                PowerUpType.MindReader => new CardInstance(
                    instanceId, CardCategory.Information, ActionType.Rock, PowerUpType.MindReader,
                    CardRarity.Rare, "MIND READ", "Reveal foe's next play", "MIND"),
                PowerUpType.Tracker => new CardInstance(
                    instanceId, CardCategory.Information, ActionType.Rock, PowerUpType.Tracker,
                    CardRarity.Uncommon, "TRACKER", "Count foe's draw pile", "TRK"),
                PowerUpType.Pickpocket => new CardInstance(
                    instanceId, CardCategory.Manipulation, ActionType.Rock, PowerUpType.Pickpocket,
                    CardRarity.Uncommon, "PICKPOCKET", "Steal 1 random foe basic", "STL"),
                PowerUpType.Lockdown => new CardInstance(
                    instanceId, CardCategory.Manipulation, ActionType.Rock, PowerUpType.Lockdown,
                    CardRarity.Uncommon, "LOCKDOWN", "Ban 1 foe type this rnd", "LOCK"),
                PowerUpType.Exchange => new CardInstance(
                    instanceId, CardCategory.Manipulation, ActionType.Rock, PowerUpType.Exchange,
                    CardRarity.Common, "EXCHANGE", "Swap 1 random card", "SWAP"),
                PowerUpType.Wildcard => new CardInstance(
                    instanceId, CardCategory.RPS, ActionType.Rock, PowerUpType.Wildcard,
                    CardRarity.Rare, "WILDCARD", "Play as any RPS type", "WILD"),
                PowerUpType.Reverse => new CardInstance(
                    instanceId, CardCategory.RPS, ActionType.Rock, PowerUpType.Reverse,
                    CardRarity.Uncommon, "REVERSE", "Flip RPS rules this rnd", "REV"),
                PowerUpType.Guard => new CardInstance(
                    instanceId, CardCategory.RPS, ActionType.Rock, PowerUpType.Guard,
                    CardRarity.Common, "GUARD", "Negate loss this round", "GRD"),
                _ => throw new ArgumentOutOfRangeException(nameof(powerUp), powerUp, null)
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
        public ActionType? LockedEnemyAction { get; set; }
        public CardInstance PeekedEnemyCard { get; set; }
        public ActionType? MindReadEnemyAction { get; set; }
        public bool HasTrackedEnemyDeck { get; set; }
        public int TrackedRockCount { get; set; }
        public int TrackedPaperCount { get; set; }
        public int TrackedScissorsCount { get; set; }
        public string LastStatusNote { get; set; } = string.Empty;

        public bool HasAnyActiveInfo =>
            IsReversed
            || PlayerGuardActive
            || LockedEnemyAction.HasValue
            || PeekedEnemyCard != null
            || MindReadEnemyAction.HasValue
            || HasTrackedEnemyDeck
            || !string.IsNullOrEmpty(LastStatusNote);

        public void Reset()
        {
            IsReversed = false;
            PlayerGuardActive = false;
            LockedEnemyAction = null;
            PeekedEnemyCard = null;
            MindReadEnemyAction = null;
            HasTrackedEnemyDeck = false;
            TrackedRockCount = 0;
            TrackedPaperCount = 0;
            TrackedScissorsCount = 0;
            LastStatusNote = string.Empty;
        }

        public string FormatIntelSummary()
        {
            var parts = new List<string>(7);

            if (IsReversed) parts.Add("REVERSE!");
            if (PlayerGuardActive) parts.Add("GUARD ON");
            if (LockedEnemyAction.HasValue) parts.Add($"LOCKED: {LockedEnemyAction.Value.ToString().ToUpperInvariant()}");
            if (MindReadEnemyAction.HasValue) parts.Add($"MIND READ: {MindReadEnemyAction.Value.ToString().ToUpperInvariant()}");
            if (PeekedEnemyCard != null) parts.Add($"PEEK: {PeekedEnemyCard.Title}");
            if (HasTrackedEnemyDeck) parts.Add($"FOE DECK: R{TrackedRockCount} P{TrackedPaperCount} S{TrackedScissorsCount}");
            if (!string.IsNullOrEmpty(LastStatusNote)) parts.Add(LastStatusNote);

            return parts.Count > 0 ? string.Join("  |  ", parts) : string.Empty;
        }
    }
}
