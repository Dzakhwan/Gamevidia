using System;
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
        [Range(0f, 1f)] public float skillCardUseChance = 0f;
        [HideInInspector] public int endlessStageNumber = 0;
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

        [Header("World Character Sprites & Action Loops (Optional)")]
        public RuntimeAnimatorController animatorController;
        public Sprite[] idleFrames = new Sprite[0];
        [Min(1f)] public float idleFramesPerSecond = 6f;
        public Sprite[] rockActionFrames = new Sprite[0];
        public Sprite[] paperActionFrames = new Sprite[0];
        public Sprite[] scissorsActionFrames = new Sprite[0];
        public Sprite winPoseSprite;
        public Sprite hitPoseSprite;
        public Sprite defeatedPoseSprite;
        public bool portraitFocusTopCrop = false;

        [Header("Audio Overrides (Optional)")]
        public AudioClip laughAudioClip;

        [NonSerialized] private Dictionary<Sprite, Sprite> _portraitCropCache;

        public bool HasWorldSprites => animatorController != null || (idleFrames != null && idleFrames.Length > 0) || idleSprite != null;
        public bool HasDedicatedEmotSprites =>
            confidentSprite != null || surprisedSprite != null || happySprite != null
            || angrySprite != null || defeatedSprite != null || laughSprite != null;

        public ActionSet BuildActionSet()
        {
            return new ActionSet(rockLevel, paperLevel, scissorsLevel);
        }

        /// <summary>
        /// Creates a runtime scaled clone of this opponent for Endless Mode stages.
        /// Keeps all sprites, AnimatorController, portraits, and dialogues intact while
        /// starting Stage 1 at the easiest baseline and scaling difficulty, action levels,
        /// Clash speeds, and skill-card usage progressively every stage.
        /// </summary>
        public OpponentProfileSO CreateEndlessVariant(int stageNumber, int cycle)
        {
            const int EndlessEqualHp = 5;
            const int EndlessMaxInputsCap = 36;

            int safeStage = Mathf.Max(1, stageNumber);
            OpponentProfileSO clone = Instantiate(this);
            clone.name = $"{opponentName}_Endless_S{safeStage}";
            clone.stageTitle = $"Stage {safeStage}";
            clone.endlessStageNumber = safeStage;
            clone.targetWins = EndlessEqualHp;
            clone.eliminationLosses = EndlessEqualHp;
            clone.opponentName = cycle > 0 ? $"{opponentName} +{cycle}" : opponentName;

            int rot = (safeStage + Mathf.Abs(opponentName != null ? opponentName.GetHashCode() : 0)) % 3;
            int[] levels = { 1, 1, 1 };

            if (safeStage == 1)
            {
                clone.difficulty = AIDifficulty.Easy;
                clone.rawClashInputsMin = 5;
                clone.rawClashInputsMax = 8;
                clone.skillCardUseChance = 0f;
            }
            else if (safeStage == 2)
            {
                clone.difficulty = AIDifficulty.Easy;
                levels[rot] = 2;
                clone.rawClashInputsMin = 7;
                clone.rawClashInputsMax = 10;
                clone.skillCardUseChance = 0.20f;
            }
            else if (safeStage == 3)
            {
                clone.difficulty = AIDifficulty.Medium;
                levels[rot] = 2;
                levels[(rot + 1) % 3] = 2;
                clone.rawClashInputsMin = 9;
                clone.rawClashInputsMax = 12;
                clone.skillCardUseChance = 0.30f;
            }
            else if (safeStage == 4)
            {
                clone.difficulty = AIDifficulty.Hard;
                levels[0] = levels[1] = levels[2] = 2;
                clone.rawClashInputsMin = 11;
                clone.rawClashInputsMax = 15;
                clone.skillCardUseChance = 0.40f;
            }
            else if (safeStage == 5)
            {
                clone.difficulty = AIDifficulty.Hard;
                levels[0] = levels[1] = levels[2] = 2;
                levels[rot] = 3;
                clone.rawClashInputsMin = 13;
                clone.rawClashInputsMax = 18;
                clone.skillCardUseChance = 0.48f;
            }
            else if (safeStage == 6)
            {
                clone.difficulty = AIDifficulty.Boss;
                levels[0] = levels[1] = levels[2] = 3;
                levels[(rot + 2) % 3] = 2;
                clone.rawClashInputsMin = 15;
                clone.rawClashInputsMax = 20;
                clone.skillCardUseChance = 0.55f;
            }
            else
            {
                clone.difficulty = AIDifficulty.Boss;
                levels[0] = levels[1] = levels[2] = 3;
                int extra = safeStage - 6;
                clone.rawClashInputsMin = Mathf.Min(EndlessMaxInputsCap - 2, 15 + extra * 2);
                clone.rawClashInputsMax = Mathf.Clamp(20 + extra * 2, clone.rawClashInputsMin, EndlessMaxInputsCap);
                clone.skillCardUseChance = Mathf.Min(0.70f, 0.55f + extra * 0.03f);
            }

            clone.rockLevel = levels[0];
            clone.paperLevel = levels[1];
            clone.scissorsLevel = levels[2];

            return clone;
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

        public Sprite[] GetActionFrames(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => rockActionFrames,
                ActionType.Paper => paperActionFrames,
                ActionType.Scissors => scissorsActionFrames,
                _ => null
            };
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

            if (candidate != null) return candidate;
            if (idleSprite != null) return idleSprite;
            return idleFrames != null && idleFrames.Length > 0 ? idleFrames[0] : null;
        }

        public Sprite GetPortraitSprite(NpcExpression expression)
        {
            Sprite dedicated = expression switch
            {
                NpcExpression.Confident => confidentSprite,
                NpcExpression.Surprised => surprisedSprite,
                NpcExpression.Happy => happySprite,
                NpcExpression.Angry => angrySprite,
                NpcExpression.Defeated => defeatedSprite,
                NpcExpression.Laugh => laughSprite != null ? laughSprite : happySprite,
                _ => idleSprite
            };

            if (dedicated != null)
            {
                return dedicated;
            }

            Sprite worldFallback = expression switch
            {
                NpcExpression.Happy or NpcExpression.Confident or NpcExpression.Laugh =>
                    (paperActionFrames != null && paperActionFrames.Length > 0 ? paperActionFrames[0] : null) ?? GetExpressionSprite(expression),
                NpcExpression.Angry =>
                    (rockActionFrames != null && rockActionFrames.Length > 0 ? rockActionFrames[0] : null) ?? GetExpressionSprite(expression),
                NpcExpression.Surprised =>
                    (scissorsActionFrames != null && scissorsActionFrames.Length > 0 ? scissorsActionFrames[0] : null) ?? GetExpressionSprite(expression),
                _ => GetExpressionSprite(expression)
            };

            if (worldFallback == null) return null;
            if (!portraitFocusTopCrop || worldFallback.texture == null) return worldFallback;

            Rect r = worldFallback.rect;
            if (r.height <= r.width * 1.35f) return worldFallback;

            _portraitCropCache ??= new Dictionary<Sprite, Sprite>();
            if (_portraitCropCache.TryGetValue(worldFallback, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Rect cropRect = new Rect(r.x, r.y + r.height * 0.56f, r.width, r.height * 0.44f);
            Sprite cropped = Sprite.Create(worldFallback.texture, cropRect, new Vector2(0.5f, 0.5f), worldFallback.pixelsPerUnit);
            cropped.name = $"{worldFallback.name}_HeadCrop";
            _portraitCropCache[worldFallback] = cropped;
            return cropped;
        }
    }
}
