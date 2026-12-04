using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>Ability prices by rarity, copied from the balance config.</summary>
    public readonly struct ShopPrices
    {
        public readonly int Common;
        public readonly int Uncommon;
        public readonly int Rare;

        public ShopPrices(int common, int uncommon, int rare)
        {
            Common = common;
            Uncommon = uncommon;
            Rare = rare;
        }

        public int For(UpgradeRarity rarity) => rarity switch
        {
            UpgradeRarity.Common => Common,
            UpgradeRarity.Uncommon => Uncommon,
            UpgradeRarity.Rare => Rare,
            _ => Uncommon
        };
    }

    /// <summary>
    /// Picks the abilities offered in the between-stage shop. Card levels now come from playing cards,
    /// so only Clash abilities are sold; the weighted, eligibility-aware draw is <see cref="UpgradePoolService"/>.
    /// </summary>
    public static class ShopService
    {
        public static List<UpgradeSpec> GenerateOffers(
            IReadOnlyList<UpgradeSpec> pool,
            ActionSet playerActions,
            IReadOnlyDictionary<string, int> ownedCounts,
            int count,
            IRandomProvider rng)
        {
            if (pool == null) throw new ArgumentNullException(nameof(pool));

            var abilities = new List<UpgradeSpec>();
            foreach (UpgradeSpec spec in pool)
            {
                if (spec != null && spec.Category == UpgradeCategory.Clash) abilities.Add(spec);
            }

            return UpgradePoolService.GenerateChoices(abilities, playerActions, ownedCounts, count, rng);
        }
    }
}
