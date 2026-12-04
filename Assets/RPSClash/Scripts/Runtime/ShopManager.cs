using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Stocks the between-stage ability shop from the upgrade pool (only Clash abilities, see
    /// <see cref="ShopService"/>) and prices each offer by rarity.
    /// </summary>
    public sealed class ShopManager
    {
        private readonly IRandomProvider _rng;
        private IReadOnlyList<UpgradeDefinitionSO> _pool = new List<UpgradeDefinitionSO>();

        public ShopManager(IRandomProvider rng)
        {
            _rng = rng;
        }

        public void SetPool(IReadOnlyList<UpgradeDefinitionSO> pool)
        {
            _pool = pool ?? new List<UpgradeDefinitionSO>();
        }

        public List<UpgradeDefinitionSO> PickOffers(int count, TournamentStateSO state)
        {
            var specs = new List<UpgradeSpec>();
            var lookup = new Dictionary<string, UpgradeDefinitionSO>();
            foreach (UpgradeDefinitionSO def in _pool)
            {
                if (def == null) continue;
                UpgradeSpec spec = def.ToSpec();
                specs.Add(spec);
                lookup[spec.Id] = def;
            }

            List<UpgradeSpec> picked = ShopService.GenerateOffers(
                specs,
                state.PlayerActions,
                state.OwnedUpgradeCounts,
                count,
                _rng);

            var result = new List<UpgradeDefinitionSO>();
            foreach (UpgradeSpec spec in picked)
            {
                if (lookup.TryGetValue(spec.Id, out UpgradeDefinitionSO def))
                {
                    result.Add(def);
                }
            }
            return result;
        }

        public static int PriceOf(UpgradeDefinitionSO ability, ShopPrices prices) =>
            ability != null ? prices.For(ability.rarity) : 0;
    }
}
