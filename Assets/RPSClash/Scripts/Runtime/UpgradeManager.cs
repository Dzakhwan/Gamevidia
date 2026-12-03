using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Drafts upgrade choices from the pool (weighting handled by <see cref="UpgradePoolService"/>) and applies picks.
    /// </summary>
    public sealed class UpgradeManager
    {
        private readonly IRandomProvider _rng;
        private IReadOnlyList<UpgradeDefinitionSO> _pool = new List<UpgradeDefinitionSO>();

        public UpgradeManager(IRandomProvider rng)
        {
            _rng = rng;
        }

        public void SetPool(IReadOnlyList<UpgradeDefinitionSO> pool)
        {
            _pool = pool ?? new List<UpgradeDefinitionSO>();
        }

        public List<UpgradeDefinitionSO> PickChoices(int count, TournamentStateSO state)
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

            List<UpgradeSpec> pickedSpecs = UpgradePoolService.GenerateChoices(
                specs,
                state.PlayerActions,
                state.OwnedUpgradeCounts,
                count,
                _rng);

            var result = new List<UpgradeDefinitionSO>();
            foreach (UpgradeSpec spec in pickedSpecs)
            {
                if (lookup.TryGetValue(spec.Id, out UpgradeDefinitionSO def))
                {
                    result.Add(def);
                }
            }
            return result;
        }

        public void Apply(TournamentStateSO state, UpgradeDefinitionSO chosen)
        {
            state.ApplyPlayerUpgrade(chosen);
        }
    }
}
