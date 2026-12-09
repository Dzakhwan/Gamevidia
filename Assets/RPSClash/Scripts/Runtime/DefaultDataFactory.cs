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

            var goldfish = ScriptableObject.CreateInstance<OpponentProfileSO>();
            goldfish.opponentName = "Goldfish";
            goldfish.stageTitle = "Stage 1";
            goldfish.difficulty = AIDifficulty.Easy;
            goldfish.themeColor = new Color(0.95f, 0.56f, 0.22f, 1f);
            goldfish.portraitFocusTopCrop = false;
            goldfish.targetWins = 3;
            goldfish.eliminationLosses = 2;
            goldfish.rockLevel = 1;
            goldfish.paperLevel = 1;
            goldfish.scissorsLevel = 1;
            goldfish.rawClashInputsMin = 10;
            goldfish.rawClashInputsMax = 14;
            goldfish.introDialogue = "Blub... blub! Even a goldfish remembers three moves—show me yours!";
            goldfish.winRoundDialogue = "Splash! Caught you in my current!";
            goldfish.loseRoundDialogue = "Glub?! That stung my fins!";
            goldfish.clashStartDialogue = "Fin to fin! Let the Clash decide!";
            goldfish.defeatDialogue = "Blub... well played. Swim onward to Stage 2!";

            var bunny = ScriptableObject.CreateInstance<OpponentProfileSO>();
            bunny.opponentName = "Bunny";
            bunny.stageTitle = "Stage 2";
            bunny.difficulty = AIDifficulty.Medium;
            bunny.themeColor = new Color(0.92f, 0.44f, 0.68f, 1f);
            bunny.portraitFocusTopCrop = false;
            bunny.targetWins = 4;
            bunny.eliminationLosses = 3;
            bunny.rockLevel = 1;
            bunny.paperLevel = 2;
            bunny.scissorsLevel = 1;
            bunny.rawClashInputsMin = 16;
            bunny.rawClashInputsMax = 20;
            if (quickReflex != null) bunny.startingUpgrades.Add(quickReflex);
            bunny.introDialogue = "Hop, hop! Think you can catch a reflex faster than a rabbit?";
            bunny.winRoundDialogue = "Too slow! Already three hops ahead!";
            bunny.loseRoundDialogue = "Eek! My ears didn't twitch in time!";
            bunny.clashStartDialogue = "Quick Reflex ready! Let's bounce!";
            bunny.defeatDialogue = "Okay, okay, you're fast! Wait till Moth sees you.";

            var moth = ScriptableObject.CreateInstance<OpponentProfileSO>();
            moth.opponentName = "Moth";
            moth.stageTitle = "Stage 3";
            moth.difficulty = AIDifficulty.Hard;
            moth.themeColor = new Color(0.58f, 0.40f, 0.90f, 1f);
            moth.portraitFocusTopCrop = false;
            moth.targetWins = 5;
            moth.eliminationLosses = 4;
            moth.rockLevel = 2;
            moth.paperLevel = 2;
            moth.scissorsLevel = 2;
            moth.rawClashInputsMin = 20;
            moth.rawClashInputsMax = 25;
            if (quickReflex != null) moth.startingUpgrades.Add(quickReflex);
            moth.introDialogue = "Drawn to the flame of battle... let me read your pattern.";
            moth.winRoundDialogue = "Dust settles, and your hand is sealed.";
            moth.loseRoundDialogue = "Tch... a bright spark! My wings felt that!";
            moth.clashStartDialogue = "Wingbeat Clash! Do not blink!";
            moth.defeatDialogue = "Your light outshines the night. Only Seraph remains.";

            var seraph = ScriptableObject.CreateInstance<OpponentProfileSO>();
            seraph.opponentName = "Seraph";
            seraph.stageTitle = "Stage 4";
            seraph.difficulty = AIDifficulty.Boss;
            seraph.themeColor = new Color(0.92f, 0.34f, 0.28f, 1f);
            seraph.portraitFocusTopCrop = false;
            seraph.targetWins = 7;
            seraph.eliminationLosses = 6;
            seraph.rockLevel = 2;
            seraph.paperLevel = 3;
            seraph.scissorsLevel = 3;
            seraph.rawClashInputsMin = 24;
            seraph.rawClashInputsMax = 29;
            if (quickReflex != null) seraph.startingUpgrades.Add(quickReflex);
            if (criticalTap != null) seraph.startingUpgrades.Add(criticalTap);
            seraph.introDialogue = "All trials lead to this final judgment. Show me your resolve!";
            seraph.winRoundDialogue = "A flawless decree. Keep up, challenger!";
            seraph.loseRoundDialogue = "Impossible... you pierced my guard!";
            seraph.clashStartDialogue = "A celestial Clash! Give me everything you've got!";
            seraph.defeatDialogue = "Magnificent! You are the new RPS Clash Champion!";

            return new List<OpponentProfileSO> { goldfish, bunny, moth, seraph };
        }
    }
}
