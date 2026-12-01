using System.Collections.Generic;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Data
{
    [CreateAssetMenu(fileName = "OpponentProfile", menuName = "RPS Clash/Opponent Profile")]
    public sealed class OpponentProfileSO : ScriptableObject
    {
        [Header("Identity")]
        public string opponentName = "Rookie";
        public string stageTitle = "Stage 1";
        public AIDifficulty difficulty = AIDifficulty.Easy;
        public Color themeColor = new Color(0.35f, 0.75f, 0.45f, 1f);

        [Header("Stage Rules (Pokemon HP Mapping)")]
        [Min(1)] public int targetWins = 3;
        [Min(1)] public int eliminationLosses = 2;

        [Header("AI Action Levels (1..3)")]
        [Range(1, 3)] public int rockLevel = 1;
        [Range(1, 3)] public int paperLevel = 1;
        [Range(1, 3)] public int scissorsLevel = 1;

        [Header("AI Clash Simulation")]
        [Min(0)] public int rawClashInputsMin = 6;
        [Min(0)] public int rawClashInputsMax = 9;
        public List<UpgradeDefinitionSO> startingUpgrades = new List<UpgradeDefinitionSO>();

        [Header("Dialogue")]
        [TextArea(2, 3)] public string introDialogue = "Hehe... this should be easy. I always pick Rock!";
        [TextArea(2, 3)] public string winRoundDialogue = "Ha! Didn't see that coming, did you?";
        [TextArea(2, 3)] public string loseRoundDialogue = "Whoa! Lucky shot!";
        [TextArea(2, 3)] public string clashStartDialogue = "Same move?! Let's settle this in a CLASH!";
        [TextArea(2, 3)] public string defeatDialogue = "No way... I got outplayed!";

        [Header("Expression Sprites (Optional)")]
        public Sprite idleSprite;
        public Sprite confidentSprite;
        public Sprite surprisedSprite;
        public Sprite happySprite;
        public Sprite angrySprite;
        public Sprite defeatedSprite;
        public Sprite laughSprite;

        [Header("Audio Overrides (Optional)")]
        public AudioClip laughAudioClip;

        public ActionSet BuildActionSet()
        {
            return new ActionSet(rockLevel, paperLevel, scissorsLevel);
        }

        public ClashModifiers BuildClashModifiers(GameBalanceConfigSO balance)
        {
            float minInterval = balance != null ? balance.baseMinInputInterval : ClashModifiers.DefaultMinInputInterval;
            var mods = new ClashModifiers(ClashModifiers.DefaultMaxValidInputs, minInterval);

            if (startingUpgrades != null)
            {
                foreach (UpgradeDefinitionSO upgrade in startingUpgrades)
                {
                    if (upgrade != null)
                    {
                        mods.ApplyUpgrade(upgrade.ToSpec());
                    }
                }
            }

            return mods;
        }

        public Sprite GetExpressionSprite(NpcExpression expression)
        {
            Sprite candidate = expression switch
            {
                NpcExpression.Confident => confidentSprite,
                NpcExpression.Surprised => surprisedSprite,
                NpcExpression.Happy => happySprite,
                NpcExpression.Angry => angrySprite,
                NpcExpression.Defeated => defeatedSprite,
                NpcExpression.Laugh => laughSprite != null ? laughSprite : happySprite,
                _ => idleSprite
            };

            return candidate != null ? candidate : idleSprite;
        }
    }
}
