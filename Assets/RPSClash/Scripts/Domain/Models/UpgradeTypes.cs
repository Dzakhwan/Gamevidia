using System;

namespace RPSClash.Domain.Models
{
    public enum UpgradeCategory
    {
        Action = 0,
        Clash = 1
    }

    public enum UpgradeRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2
    }

    public enum UpgradeEffectType
    {
        UpgradeRock = 0,
        UpgradePaper = 1,
        UpgradeScissors = 2,
        QuickReflex = 3,
        Endurance = 4,
        RapidFingers = 5,
        CriticalTap = 6
    }

    public enum UpgradeStackRule
    {
        MaxLevel3 = 0,
        Unique = 1,
        Stackable = 2
    }

    /// <summary>
    /// Immutable C# 9 record describing an upgrade in the Pure C# domain layer.
    /// Supports value equality and non-destructive mutation via `with` expressions.
    /// </summary>
    public sealed record UpgradeSpec
    {
        public string Id { get; init; }
        public string DisplayName { get; init; }
        public string Description { get; init; }
        public UpgradeCategory Category { get; init; }
        public UpgradeRarity Rarity { get; init; }
        public UpgradeEffectType EffectType { get; init; }
        public float Value { get; init; }
        public float SecondaryValue { get; init; }
        public UpgradeStackRule StackRule { get; init; }
        public int MaxStacks { get; init; }

        public UpgradeSpec(
            string id,
            string displayName,
            string description,
            UpgradeCategory category,
            UpgradeRarity rarity,
            UpgradeEffectType effectType,
            float value,
            float secondaryValue = 0f,
            UpgradeStackRule stackRule = UpgradeStackRule.Unique,
            int maxStacks = 1)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Upgrade id must not be empty.", nameof(id));
            }

            Id = id;
            DisplayName = displayName ?? id;
            Description = description ?? string.Empty;
            Category = category;
            Rarity = rarity;
            EffectType = effectType;
            Value = value;
            SecondaryValue = secondaryValue;
            StackRule = stackRule;
            MaxStacks = Math.Max(1, maxStacks);
        }
    }
}
