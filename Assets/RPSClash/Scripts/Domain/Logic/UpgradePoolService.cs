using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Filters eligible upgrades and picks distinct randomized options for reward screens.
    /// </summary>
    public static class UpgradePoolService
    {
        public static bool IsUpgradeEligible(
            UpgradeSpec upgrade,
            ActionSet playerActions,
            IReadOnlyDictionary<string, int> ownedCounts)
        {
            if (upgrade == null || playerActions == null)
            {
                return false;
            }

            switch (upgrade.EffectType)
            {
                case UpgradeEffectType.UpgradeRock:
                    return playerActions.CanUpgrade(ActionType.Rock);
                case UpgradeEffectType.UpgradePaper:
                    return playerActions.CanUpgrade(ActionType.Paper);
                case UpgradeEffectType.UpgradeScissors:
                    return playerActions.CanUpgrade(ActionType.Scissors);
            }

            int owned = 0;
            if (ownedCounts != null && ownedCounts.TryGetValue(upgrade.Id, out int count))
            {
                owned = count;
            }

            return upgrade.StackRule switch
            {
                UpgradeStackRule.Unique => owned < 1,
                UpgradeStackRule.Stackable => owned < upgrade.MaxStacks,
                _ => true
            };
        }

        public static List<UpgradeSpec> GenerateChoices(
            IReadOnlyList<UpgradeSpec> pool,
            ActionSet playerActions,
            IReadOnlyDictionary<string, int> ownedCounts,
            int count,
            IRandomProvider rng)
        {
            if (pool == null) throw new ArgumentNullException(nameof(pool));
            if (playerActions == null) throw new ArgumentNullException(nameof(playerActions));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var eligible = new List<UpgradeSpec>();
            var seenIds = new HashSet<string>();

            foreach (UpgradeSpec spec in pool)
            {
                if (spec == null || seenIds.Contains(spec.Id))
                {
                    continue;
                }

                if (IsUpgradeEligible(spec, playerActions, ownedCounts))
                {
                    eligible.Add(spec);
                    seenIds.Add(spec.Id);
                }
            }

            var picks = new List<UpgradeSpec>();
            int targetCount = Math.Min(Math.Max(0, count), eligible.Count);

            for (int i = 0; i < targetCount; i++)
            {
                UpgradeSpec chosen = PickWeighted(eligible, rng);
                picks.Add(chosen);
                eligible.Remove(chosen);
            }

            return picks;
        }

        private static UpgradeSpec PickWeighted(List<UpgradeSpec> candidates, IRandomProvider rng)
        {
            int totalWeight = 0;
            foreach (UpgradeSpec candidate in candidates)
            {
                totalWeight += GetRarityWeight(candidate.Rarity);
            }

            int roll = rng.NextInt(0, totalWeight);
            int running = 0;

            foreach (UpgradeSpec candidate in candidates)
            {
                running += GetRarityWeight(candidate.Rarity);
                if (roll < running)
                {
                    return candidate;
                }
            }

            return candidates[candidates.Count - 1];
        }

        private static int GetRarityWeight(UpgradeRarity rarity)
        {
            return rarity switch
            {
                UpgradeRarity.Common => 60,
                UpgradeRarity.Uncommon => 30,
                UpgradeRarity.Rare => 15,
                _ => 30
            };
        }
    }
}
