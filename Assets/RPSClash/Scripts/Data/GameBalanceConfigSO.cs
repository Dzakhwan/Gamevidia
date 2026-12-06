using RPSClash.Domain.Logic;
using RPSClash.Domain.Logic.AI;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Data
{
    [CreateAssetMenu(fileName = "GameBalanceConfig", menuName = "RPS Clash/Game Balance Config")]
    public sealed class GameBalanceConfigSO : ScriptableObject
    {
        [Header("Clash Settings (Unlimited Taps)")]
        [Min(1f)] public float clashDuration = 5f;
        [Min(0.02f)] public float baseMinInputInterval = ClashModifiers.DefaultMinInputInterval;

        [Header("Action Level Clash Scaling")]
        [Min(0)] public int actionLevelClashFlatBonus = ClashModifiers.DefaultActionLevelFlatBonus;

        [Header("Endurance Upgrade Tuning")]
        [Range(0f, 0.08f)] public float enduranceCooldownReduction = 0.05f;

        [Header("Flow Pacing (Seconds)")]
        [Min(0.2f)] public float preparingMatchDuration = 1.0f;
        [Min(0.3f)] public float revealDuration = 1.15f;
        [Min(0.3f)] public float roundResultDuration = 1.35f;
        [Min(0.5f)] public float stageResultDuration = 1.6f;

        [Header("Cinematic & Reaction Pacing (Seconds)")]
        [Min(0.2f)] public float semanticActionReactionDuration = 0.75f;
        [Min(0.2f)] public float outcomeReactionDuration = 0.95f;
        [Min(0.3f)] public float winnerZoomInDuration = 1.05f;
        [Min(0.1f)] public float hudFadeDuration = 0.35f;
        [Min(0.4f)] public float clashIntroCinematicDuration = 1.35f;
        [Min(0.4f)] public float clashWinnerLaughDuration = 1.45f;

        [Header("Card & Power-Up Settings")]
        [Range(3, 7)] public int handSize = 5;
        [Min(2)] public int basicCopiesPerType = 6;
        [Min(0)] public int maxDiscardsPerRound = 2;
        [Min(0)] public int maxPowerUpsPerRound = 1;
        [Min(1)] public int commonPowerUpCopies = 2;
        [Min(1)] public int uncommonPowerUpCopies = 2;
        [Min(1)] public int rarePowerUpCopies = 1;

        [Header("Stage Payout (Money After A Cleared Stage)")]
        [Min(0)] public int stagePayoutBase = 5;
        [Min(0)] public int payoutPerRemainingHp = 1;
        [Tooltip("+1 interest for every this many coins already saved.")]
        [Min(1)] public int interestStep = 5;
        [Min(0)] public int interestCap = 5;

        [Header("Ability Shop")]
        [Range(1, 3)] public int shopOfferCount = 3;
        [Min(0)] public int shopPriceCommon = 4;
        [Min(0)] public int shopPriceUncommon = 6;
        [Min(0)] public int shopPriceRare = 8;

        [Header("AI Machine Learning Tuning")]
        [Range(0.50f, 0.99f)] public float aiDecayFactor = 0.85f;
        [Range(0.05f, 0.80f)] public float aiQLearningRate = 0.25f;
        [Range(0.00f, 0.95f)] public float aiQDiscountFactor = 0.60f;
        [Range(0.05f, 2.00f)] public float aiMediumTemperature = 0.65f;
        [Range(0.05f, 1.50f)] public float aiHardTemperature = 0.28f;
        [Range(0.00f, 0.50f)] public float aiLevelClashAdvantageWeight = 0.15f;
        [Range(0.10f, 2.00f)] public float aiHedgeLearningRate = 0.65f;

        public AIMLConfig BuildAIMLConfig()
        {
            return new AIMLConfig(
                aiDecayFactor,
                aiQLearningRate,
                aiQDiscountFactor,
                aiMediumTemperature,
                aiHardTemperature,
                aiLevelClashAdvantageWeight,
                aiHedgeLearningRate);
        }

        public PayoutRules BuildPayoutRules() => new PayoutRules(stagePayoutBase, payoutPerRemainingHp, interestStep, interestCap);

        public ShopPrices BuildShopPrices() => new ShopPrices(shopPriceCommon, shopPriceUncommon, shopPriceRare);

        public static GameBalanceConfigSO CreateRuntimeDefault()
        {
            return CreateInstance<GameBalanceConfigSO>();
        }
    }
}
