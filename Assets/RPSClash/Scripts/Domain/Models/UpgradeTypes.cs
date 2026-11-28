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
    /// Pure C# upgrade specification used by domain logic and tests.
    /// </summary>
    public sealed class UpgradeSpec
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public UpgradeCategory Category { get; }
        public UpgradeRarity Rarity { get; }
        public UpgradeEffectType EffectType { get; }
        public float Value { get; }
        public float SecondaryValue { get; }
        public UpgradeStackRule StackRule { get; }
        public int MaxStacks { get; }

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
