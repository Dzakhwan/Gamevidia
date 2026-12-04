using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Single source of truth for the default balance config, 7 upgrades, and 3 tournament opponents.
    /// Used both by the Editor asset generator and as a safe runtime fallback.
    /// </summary>
    public static class DefaultDataFactory
    {
        public static List<UpgradeDefinitionSO> CreateDefaultUpgrades()
        {
            return new List<UpgradeDefinitionSO>
            {
                UpgradeDefinitionSO.CreateRuntime(
                    "upg_rock",
                    "Rock Upgrade",
                    "Level up ROCK (+1 Lv, max Lv.3). Grants +4 Clash bonus points per level in mirror Clashes.",
                    UpgradeCategory.Action,
                    UpgradeRarity.Common,
                    UpgradeEffectType.UpgradeRock,
                    1f, 0f,
                    UpgradeStackRule.MaxLevel3, 2,
                    new Color(0.86f, 0.36f, 0.28f, 1f)),

                UpgradeDefinitionSO.CreateRuntime(
                    "upg_paper",
                    "Paper Upgrade",
                    "Level up PAPER (+1 Lv, max Lv.3). Grants +4 Clash bonus points per level in mirror Clashes.",
                    UpgradeCategory.Action,
                    UpgradeRarity.Common,
                    UpgradeEffectType.UpgradePaper,
                    1f, 0f,
                    UpgradeStackRule.MaxLevel3, 2,
                    new Color(0.27f, 0.64f, 0.92f, 1f)),

                UpgradeDefinitionSO.CreateRuntime(
                    "upg_scissors",
                    "Scissors Upgrade",
                    "Level up SCISSORS (+1 Lv, max Lv.3). Grants +4 Clash bonus points per level in mirror Clashes.",
                    UpgradeCategory.Action,
                    UpgradeRarity.Common,
                    UpgradeEffectType.UpgradeScissors,
                    1f, 0f,
                    UpgradeStackRule.MaxLevel3, 2,
                    new Color(0.92f, 0.68f, 0.20f, 1f)),

                UpgradeDefinitionSO.CreateRuntime(
                    "quick_reflex",
                    "Quick Reflex",
                    "Start every Clash with +5 flat bonus points.",
                    UpgradeCategory.Clash,
                    UpgradeRarity.Common,
                    UpgradeEffectType.QuickReflex,
                    5f, 0f,
                    UpgradeStackRule.Stackable, 2,
                    new Color(0.32f, 0.80f, 0.52f, 1f)),

                UpgradeDefinitionSO.CreateRuntime(
                    "endurance",
                    "Endurance",
                    "Reduce Clash tap cooldown by 0.05s so you can mash SPACE faster.",
                    UpgradeCategory.Clash,
                    UpgradeRarity.Uncommon,
                    UpgradeEffectType.Endurance,
                    0f, 0.05f,
                    UpgradeStackRule.Unique, 1,
                    new Color(0.38f, 0.84f, 0.80f, 1f)),

                UpgradeDefinitionSO.CreateRuntime(
                    "rapid_fingers",
                    "Rapid Fingers",
                    "Each valid Space tap counts as 2 points (x2 multiplier) in Clash.",
                    UpgradeCategory.Clash,
                    UpgradeRarity.Rare,
                    UpgradeEffectType.RapidFingers,
                    2f, 0f,
                    UpgradeStackRule.Unique, 1,
                    new Color(0.95f, 0.72f, 0.18f, 1f)),

                UpgradeDefinitionSO.CreateRuntime(
                    "critical_tap",
                    "Critical Tap",
                    "Every 10 valid inputs in a Clash grants +3 bonus points.",
                    UpgradeCategory.Clash,
                    UpgradeRarity.Rare,
                    UpgradeEffectType.CriticalTap,
                    3f, 0f,
                    UpgradeStackRule.Stackable, 2,
                    new Color(0.76f, 0.45f, 0.95f, 1f))
            };
        }

        public static List<OpponentProfileSO> CreateDefaultOpponents(IReadOnlyList<UpgradeDefinitionSO> upgrades)
        {
            UpgradeDefinitionSO FindUpgrade(string id)
            {
                if (upgrades == null) return null;
                foreach (UpgradeDefinitionSO u in upgrades)
                {
                    if (u != null && u.id == id) return u;
                }
                return null;
            }

            UpgradeDefinitionSO quickReflex = FindUpgrade("quick_reflex");
            UpgradeDefinitionSO criticalTap = FindUpgrade("critical_tap");

            var priest = ScriptableObject.CreateInstance<OpponentProfileSO>();
            priest.opponentName = "Priest";
            priest.stageTitle = "Stage 1";
            priest.difficulty = AIDifficulty.Easy;
            priest.themeColor = new Color(0.68f, 0.34f, 0.24f, 1f);
            priest.portraitFocusTopCrop = true;
            priest.targetWins = 3;
            priest.eliminationLosses = 2;
            priest.rockLevel = 1;
            priest.paperLevel = 1;
            priest.scissorsLevel = 1;
            priest.rawClashInputsMin = 6;
            priest.rawClashInputsMax = 9;
            priest.introDialogue = "Fate has already spoken. Come, challenger—show me your hand!";
            priest.winRoundDialogue = "The tides favor faith over haste.";
            priest.loseRoundDialogue = "A sharp strike! You read the currents well.";
            priest.clashStartDialogue = "Identical convictions! Let the Clash judge us!";
            priest.defeatDialogue = "Well fought, challenger. Take this blessing before Stage 2.";

            var trickster = ScriptableObject.CreateInstance<OpponentProfileSO>();
            trickster.opponentName = "Trickster";
            trickster.stageTitle = "Stage 2";
            trickster.difficulty = AIDifficulty.Medium;
            trickster.themeColor = new Color(0.58f, 0.40f, 0.90f, 1f);
            trickster.targetWins = 5;
            trickster.eliminationLosses = 4;
            trickster.rockLevel = 1;
            trickster.paperLevel = 2;
            trickster.scissorsLevel = 1;
            trickster.rawClashInputsMin = 9;
            trickster.rawClashInputsMax = 12;
            if (quickReflex != null) trickster.startingUpgrades.Add(quickReflex);
            trickster.introDialogue = "You think you can read me? Let's make things interesting.";
            trickster.winRoundDialogue = "Predicted! Never repeat yourself twice.";
            trickster.loseRoundDialogue = "Tch... clever mix-up!";
            trickster.clashStartDialogue = "Mirror match! My Quick Reflex won't lose!";
            trickster.defeatDialogue = "Hmph... not bad. Let's see how you handle the Champion.";

            var champion = ScriptableObject.CreateInstance<OpponentProfileSO>();
            champion.opponentName = "Champion";
            champion.stageTitle = "Stage 3";
            champion.difficulty = AIDifficulty.Hard;
            champion.themeColor = new Color(0.92f, 0.34f, 0.28f, 1f);
            champion.targetWins = 7;
            champion.eliminationLosses = 6;
            champion.rockLevel = 2;
            champion.paperLevel = 2;
            champion.scissorsLevel = 3;
            champion.rawClashInputsMin = 12;
            champion.rawClashInputsMax = 15;
            if (quickReflex != null) champion.startingUpgrades.Add(quickReflex);
            if (criticalTap != null) champion.startingUpgrades.Add(criticalTap);
            champion.introDialogue = "Three victories won't save you here. Show me what you've got.";
            champion.winRoundDialogue = "Too predictable. Keep up!";
            champion.loseRoundDialogue = "Impressive... you broke my guard!";
            champion.clashStartDialogue = "A true Clash! Give me everything you've got!";
            champion.defeatDialogue = "Unbelievable! You are the new RPS Clash Champion!";

            return new List<OpponentProfileSO> { priest, trickster, champion };
        }
    }
}
