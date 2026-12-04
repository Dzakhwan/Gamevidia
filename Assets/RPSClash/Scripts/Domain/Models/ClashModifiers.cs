using System;
using System.Collections.Generic;

namespace RPSClash.Domain.Models
{
    /// <summary>
    /// Stores Clash scoring modifiers, tap cooldown, action-level Clash bonus, and owned Clash upgrades.
    /// MaxValidInputs &lt;= 0 represents unlimited taps (no tap cap).
    /// </summary>
    public sealed class ClashModifiers
    {
        public const int DefaultInputMultiplier = 1;
        public const int DefaultMaxValidInputs = 0;
        public const float DefaultMinInputInterval = 0.12f;
        public const int DefaultCritEveryN = 10;
        public const int DefaultActionLevelFlatBonus = 4;

        private readonly Dictionary<string, int> _ownedUpgradeCounts = new Dictionary<string, int>();
        private readonly List<string> _ownedLabels = new List<string>();

        public int InputMultiplier { get; private set; }
        public int FlatBonus { get; private set; }
        public int CritEveryN { get; private set; }
        public int CritBonus { get; private set; }
        public int MaxValidInputs { get; private set; }
        public float MinInputInterval { get; private set; }
        public int ActionLevel { get; private set; }
        public int ActionLevelFlatBonus { get; private set; }

        public bool HasInputCap => MaxValidInputs > 0;
        public IReadOnlyDictionary<string, int> OwnedUpgradeCounts => _ownedUpgradeCounts;
        public IReadOnlyList<string> OwnedLabels => _ownedLabels;

        public ClashModifiers(
            int maxValidInputs = DefaultMaxValidInputs,
            float minInputInterval = DefaultMinInputInterval)
        {
            InputMultiplier = DefaultInputMultiplier;
            FlatBonus = 0;
            CritEveryN = DefaultCritEveryN;
            CritBonus = 0;
            MaxValidInputs = Math.Max(0, maxValidInputs);
            MinInputInterval = Math.Max(0.01f, minInputInterval);
            ActionLevel = 1;
            ActionLevelFlatBonus = 0;
        }

        public bool ApplyUpgrade(UpgradeSpec upgrade)
        {
            if (upgrade == null)
            {
                throw new ArgumentNullException(nameof(upgrade));
            }

            if (upgrade.Category != UpgradeCategory.Clash)
            {
                return false;
            }

            int currentCount = _ownedUpgradeCounts.TryGetValue(upgrade.Id, out int count) ? count : 0;
            if (upgrade.StackRule == UpgradeStackRule.Unique && currentCount >= 1)
            {
                return false;
            }

            if (upgrade.StackRule == UpgradeStackRule.Stackable && currentCount >= upgrade.MaxStacks)
            {
                return false;
            }

            switch (upgrade.EffectType)
            {
                case UpgradeEffectType.QuickReflex:
                    FlatBonus += (int)Math.Round(upgrade.Value);
                    break;
                case UpgradeEffectType.Endurance:
                    float cooldownReduction = upgrade.SecondaryValue > 0f ? upgrade.SecondaryValue : upgrade.Value;
                    MinInputInterval = Math.Max(0.05f, MinInputInterval - Math.Max(0f, cooldownReduction));
                    break;
                case UpgradeEffectType.RapidFingers:
                    // Prevent unrestricted multiplier stacking.
                    InputMultiplier = Math.Max(InputMultiplier, (int)Math.Round(upgrade.Value));
                    break;
                case UpgradeEffectType.CriticalTap:
                    CritBonus += (int)Math.Round(upgrade.Value);
                    break;
                default:
                    return false;
            }

            _ownedUpgradeCounts[upgrade.Id] = currentCount + 1;
            _ownedLabels.Add(upgrade.DisplayName);
            return true;
        }

        public ClashModifiers Clone()
        {
            var copy = new ClashModifiers(MaxValidInputs, MinInputInterval)
            {
                InputMultiplier = InputMultiplier,
                FlatBonus = FlatBonus,
                CritEveryN = CritEveryN,
                CritBonus = CritBonus,
                ActionLevel = ActionLevel,
                ActionLevelFlatBonus = ActionLevelFlatBonus
            };

            foreach (var kvp in _ownedUpgradeCounts)
            {
                copy._ownedUpgradeCounts[kvp.Key] = kvp.Value;
            }

            copy._ownedLabels.AddRange(_ownedLabels);
            return copy;
        }

        /// <summary>
        /// Returns a non-mutating copy with Action Level Clash bonus applied for a specific mirror Clash.
        /// </summary>
        public ClashModifiers WithActionLevel(
            int actionLevel,
            int flatBonusPerLevel = DefaultActionLevelFlatBonus)
        {
            int clampedLevel = Math.Max(1, actionLevel);
            int extraLevels = clampedLevel - 1;

            ClashModifiers copy = Clone();
            copy.ActionLevel = clampedLevel;
            copy.ActionLevelFlatBonus = extraLevels * Math.Max(0, flatBonusPerLevel);
            return copy;
        }
    }
}
