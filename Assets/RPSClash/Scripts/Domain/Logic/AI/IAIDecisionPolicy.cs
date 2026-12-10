using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic.AI
{
    /// <summary>
    /// Hyperparameters for the Online Adaptive ML Enemy AI ensemble.
    /// </summary>
    public readonly struct AIMLConfig
    {
        public float DecayFactor { get; }
        public float QLearningRate { get; }
        public float QDiscountFactor { get; }
        public float MediumTemperature { get; }
        public float HardTemperature { get; }
        public float LevelClashAdvantageWeight { get; }
        public float HedgeLearningRate { get; }

        public AIMLConfig(
            float decayFactor,
            float qLearningRate,
            float qDiscountFactor,
            float mediumTemperature,
            float hardTemperature,
            float levelClashAdvantageWeight,
            float hedgeLearningRate)
        {
            DecayFactor = Clamp(decayFactor, 0.50f, 0.99f);
            QLearningRate = Clamp(qLearningRate, 0.05f, 0.90f);
            QDiscountFactor = Clamp(qDiscountFactor, 0.00f, 0.95f);
            MediumTemperature = Math.Max(0.05f, mediumTemperature);
            HardTemperature = Math.Max(0.05f, hardTemperature);
            LevelClashAdvantageWeight = Math.Max(0f, levelClashAdvantageWeight);
            HedgeLearningRate = Math.Max(0.05f, hedgeLearningRate);
        }

        public static AIMLConfig Default => new AIMLConfig(
            decayFactor: 0.85f,
            qLearningRate: 0.25f,
            qDiscountFactor: 0.60f,
            mediumTemperature: 0.65f,
            hardTemperature: 0.28f,
            levelClashAdvantageWeight: 0.15f,
            hedgeLearningRate: 0.65f);

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }

    /// <summary>
    /// Context passed to an AI decision policy (supports level-aware utility, hand/lockdown masks, and future ML/Sentis adapters).
    /// </summary>
    public readonly struct AIDecisionContext
    {
        public const int AllActionsMask = 7;

        public AIDifficulty Difficulty { get; }
        public ActionSet PlayerActions { get; }
        public ActionSet AiActions { get; }
        public int AllowedActionsMask { get; }
        public bool IsReversed { get; }
        public float EndlessIntensity { get; }

        public AIDecisionContext(
            AIDifficulty difficulty,
            ActionSet playerActions = null,
            ActionSet aiActions = null,
            int allowedActionsMask = AllActionsMask,
            bool isReversed = false,
            float endlessIntensity = 0f)
        {
            Difficulty = difficulty;
            PlayerActions = playerActions;
            AiActions = aiActions;
            AllowedActionsMask = (allowedActionsMask & AllActionsMask) != 0 ? (allowedActionsMask & AllActionsMask) : AllActionsMask;
            IsReversed = isReversed;
            EndlessIntensity = endlessIntensity < 0f ? 0f : (endlessIntensity > 1f ? 1f : endlessIntensity);
        }

        public bool IsActionAllowed(ActionType action) => (AllowedActionsMask & (1 << (int)action)) != 0;
    }

    /// <summary>
    /// Snapshot of the AI's live Online ML predictions and Hedge expert weights for telemetry / debug UI.
    /// </summary>
    public readonly struct AIMLTelemetry
    {
        public ActionType PredictedPlayerAction { get; }
        public float ProbRock { get; }
        public float ProbPaper { get; }
        public float ProbScissors { get; }
        public float Confidence { get; }
        public string ActiveStrategyName { get; }
        public float WeightFrequency { get; }
        public float WeightMarkov { get; }
        public float WeightOutcome { get; }
        public int ObservedRounds { get; }

        public AIMLTelemetry(
            ActionType predictedPlayerAction,
            float probRock,
            float probPaper,
            float probScissors,
            float confidence,
            string activeStrategyName,
            float weightFrequency,
            float weightMarkov,
            float weightOutcome,
            int observedRounds)
        {
            PredictedPlayerAction = predictedPlayerAction;
            ProbRock = probRock;
            ProbPaper = probPaper;
            ProbScissors = probScissors;
            Confidence = confidence;
            ActiveStrategyName = activeStrategyName ?? "None";
            WeightFrequency = weightFrequency;
            WeightMarkov = weightMarkov;
            WeightOutcome = weightOutcome;
            ObservedRounds = observedRounds;
        }

        public string FormatCompact()
        {
            return $"AI Pred: {PredictedPlayerAction} ({Confidence * 100f:0}%) | {ActiveStrategyName} | " +
                   $"W[F:{WeightFrequency:0.00} M:{WeightMarkov:0.00} O:{WeightOutcome:0.00}] R:{ObservedRounds}";
        }
    }

    /// <summary>
    /// Abstraction for Enemy AI decision policies (allows swapping Online ML or future Unity Sentis/ML-Agents ONNX models).
    /// </summary>
    public interface IAIDecisionPolicy
    {
        void Reset();
        ActionType ChooseAction(in AIDecisionContext context, IRandomProvider rng);
        void ObserveOutcome(ActionType playerAction, ActionType aiAction, MatchOutcome outcome, int clashLevelDiff = 0);
        AIMLTelemetry GetTelemetry();
    }
}
