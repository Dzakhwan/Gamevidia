using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Data
{
    [CreateAssetMenu(fileName = "UpgradeDefinition", menuName = "RPS Clash/Upgrade Definition")]
    public sealed class UpgradeDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        public string id = "upgrade_id";
        public string displayName = "New Upgrade";
        [TextArea(2, 4)] public string description = "Upgrade description.";

        [Header("Classification")]
        public UpgradeCategory category = UpgradeCategory.Action;
        public UpgradeRarity rarity = UpgradeRarity.Common;

        [Header("Effect")]
        public UpgradeEffectType effectType = UpgradeEffectType.UpgradeRock;
        public float value = 1f;
        public float secondaryValue = 0f;
        public UpgradeStackRule stackRule = UpgradeStackRule.Unique;
        [Min(1)] public int maxStacks = 1;

        [Header("Visuals")]
        public Sprite icon;
        public Color accentColor = new Color(0.25f, 0.72f, 0.95f, 1f);

        public UpgradeSpec ToSpec()
        {
            return new UpgradeSpec(
                id,
                displayName,
                description,
                category,
                rarity,
                effectType,
                value,
                secondaryValue,
                stackRule,
                maxStacks);
        }

        public static UpgradeDefinitionSO CreateRuntime(
            string id,
            string displayName,
            string description,
            UpgradeCategory category,
            UpgradeRarity rarity,
            UpgradeEffectType effectType,
            float value,
            float secondaryValue,
            UpgradeStackRule stackRule,
            int maxStacks,
            Color accentColor)
        {
            var so = CreateInstance<UpgradeDefinitionSO>();
            so.id = id;
            so.displayName = displayName;
            so.description = description;
            so.category = category;
            so.rarity = rarity;
            so.effectType = effectType;
            so.value = value;
            so.secondaryValue = secondaryValue;
            so.stackRule = stackRule;
            so.maxStacks = maxStacks;
            so.accentColor = accentColor;
            return so;
        }
    }
}
