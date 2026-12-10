using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic.AI
{
    /// <summary>
    /// Adaptive Online ML Enemy AI combining:
    /// 1) FrequencyDecayPredictor
    /// 2) MarkovTransitionPredictor (Order-1 &amp; Order-2)
    /// 3) OutcomeConditionedPredictor (Win-Stay / Lose-Shift)
    /// 4) TabularQLearningPolicy (Online RL)
    /// Aggregated via Hedge (Multiplicative Weights) + Level-Aware Expected Utility + Boltzmann Softmax.
    /// </summary>
    public sealed class OnlineEnsembleAIPolicy : IAIDecisionPolicy
    {
        private const int ExpertCount = 3;
        private const double MinExpertWeightFloor = 0.05;

        private readonly FrequencyDecayPredictor _frequency = new FrequencyDecayPredictor();
        private readonly MarkovTransitionPredictor _markov = new MarkovTransitionPredictor();
        private readonly OutcomeConditionedPredictor _outcome = new OutcomeConditionedPredictor();
        private readonly TabularQLearningPolicy _qLearning = new TabularQLearningPolicy();

        private readonly double[] _expertWeights = new double[ExpertCount];
        private readonly double[,] _lastExpertPredictions = new double[ExpertCount, 3];

        private AIMLConfig _config;
        private bool _hasPendingPredictions;
        private int _observedRounds;
        private AIMLTelemetry _lastTelemetry;

        public OnlineEnsembleAIPolicy() : this(AIMLConfig.Default) { }

        public OnlineEnsembleAIPolicy(AIMLConfig config)
        {
            _config = config;
            Reset();
        }

        public void Configure(AIMLConfig config)
        {
            _config = config;
        }

        public void Reset()
        {
            _frequency.Reset();
            _markov.Reset();
            _outcome.Reset();
            _qLearning.Reset();

            for (int i = 0; i < ExpertCount; i++)
            {
                _expertWeights[i] = 1.0 / ExpertCount;
            }

            Array.Clear(_lastExpertPredictions, 0, _lastExpertPredictions.Length);
            _hasPendingPredictions = false;
            _observedRounds = 0;
            _lastTelemetry = new AIMLTelemetry(
                ActionType.Rock,
                1f / 3f, 1f / 3f, 1f / 3f,
                1f / 3f,
                "Init",
                1f / 3f, 1f / 3f, 1f / 3f,
                0);
        }

        public ActionType ChooseAction(in AIDecisionContext context, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            Span<double> pFreq = stackalloc double[3];
            Span<double> pMarkov = stackalloc double[3];
            Span<double> pOutcome = stackalloc double[3];

            _frequency.Predict(pFreq);
            _markov.Predict(pMarkov);
            _outcome.Predict(pOutcome);

            CacheExpertPredictions(pFreq, pMarkov, pOutcome);

            Span<double> pCombined = stackalloc double[3];
            string strategyName;
            double temperature;
            double qWeight;

            switch (context.Difficulty)
            {
                case AIDifficulty.Easy:
                    // Friendly stage 1: almost uniform random with tiny frequency awareness.
                    for (int i = 0; i < 3; i++)
                    {
                        pCombined[i] = (0.85 * (1.0 / 3.0)) + (0.15 * pFreq[i]);
                    }
                    strategyName = "EasyExplore";
                    temperature = 2.20;
                    qWeight = 0.0;
                    break;

                case AIDifficulty.Medium:
                    // Stage 2: blends Markov + Outcome-Conditioned predictor with moderate exploration.
                    for (int i = 0; i < 3; i++)
                    {
                        pCombined[i] = (0.50 * pMarkov[i]) + (0.50 * pOutcome[i]);
                    }
                    strategyName = "Medium(Markov+Outcome)";
                    temperature = _config.MediumTemperature;
                    qWeight = 0.10;
                    break;

                default:
                    // Hard & Boss: full Hedge ensemble + Q-Learning + Level-Aware Clash utility.
                    for (int i = 0; i < 3; i++)
                    {
                        pCombined[i] =
                            (_expertWeights[0] * pFreq[i]) +
                            (_expertWeights[1] * pMarkov[i]) +
                            (_expertWeights[2] * pOutcome[i]);
                    }
                    bool isBoss = context.Difficulty == AIDifficulty.Boss;
                    strategyName = isBoss ? "Boss(Hedge+Q)" : "Hard(Hedge+Q)";
                    temperature = isBoss ? _config.HardTemperature * 0.85 : _config.HardTemperature;
                    qWeight = isBoss ? 0.42 : 0.35;
                    break;
            }

            if (context.EndlessIntensity > 0f && context.Difficulty != AIDifficulty.Easy)
            {
                // As Endless progresses, AI exploits learned player habits more aggressively.
                temperature *= (1.0 - (0.35 * context.EndlessIntensity));
                qWeight += 0.14 * context.EndlessIntensity;
                strategyName = $"{strategyName}+Endless";
            }

            Span<double> qValues = stackalloc double[3];
            _qLearning.GetQValues(qValues);

            Span<double> utilities = stackalloc double[3];
            for (int a = 0; a < 3; a++)
            {
                ActionType aiAction = (ActionType)a;
                double expectedPayoff = 0.0;
                int aiLv = context.AiActions != null ? context.AiActions.GetLevel(aiAction) : 1;

                for (int p = 0; p < 3; p++)
                {
                    ActionType playerAction = (ActionType)p;
                    double payoff;
                    if (RPSResolver.DoesBeat(aiAction, playerAction, context.IsReversed))
                    {
                        payoff = 1.0;
                    }
                    else if (RPSResolver.DoesBeat(playerAction, aiAction, context.IsReversed))
                    {
                        payoff = -1.0;
                    }
                    else
                    {
                        int playerLv = context.PlayerActions != null ? context.PlayerActions.GetLevel(playerAction) : 1;
                        payoff = (aiLv - playerLv) * _config.LevelClashAdvantageWeight;
                    }

                    expectedPayoff += pCombined[p] * payoff;
                }

                utilities[a] = expectedPayoff + (qWeight * qValues[a]);
            }

            UpdateTelemetry(pCombined, strategyName);

            return SampleBoltzmannSoftmax(utilities, temperature, context.AllowedActionsMask, rng);
        }

        public void ObserveOutcome(
            ActionType playerAction,
            ActionType aiAction,
            MatchOutcome outcome,
            int clashLevelDiff = 0)
        {
            if (_hasPendingPredictions)
            {
                UpdateHedgeWeights(playerAction);
            }

            double decay = _config.DecayFactor;
            _frequency.Update(playerAction, decay);
            _markov.Update(playerAction, decay);
            _outcome.Update(playerAction, outcome, decay);
            _qLearning.Update(
                playerAction,
                aiAction,
                outcome,
                _config.QLearningRate,
                _config.QDiscountFactor,
                clashLevelDiff,
                _config.LevelClashAdvantageWeight);

            _observedRounds++;
        }

        public AIMLTelemetry GetTelemetry() => _lastTelemetry;

        private void CacheExpertPredictions(
            ReadOnlySpan<double> pFreq,
            ReadOnlySpan<double> pMarkov,
            ReadOnlySpan<double> pOutcome)
        {
            for (int c = 0; c < 3; c++)
            {
                _lastExpertPredictions[0, c] = pFreq[c];
                _lastExpertPredictions[1, c] = pMarkov[c];
                _lastExpertPredictions[2, c] = pOutcome[c];
            }
            _hasPendingPredictions = true;
        }

        private void UpdateHedgeWeights(ActionType actualPlayerAction)
        {
            int actualIdx = (int)actualPlayerAction;
            double sum = 0.0;

            for (int e = 0; e < ExpertCount; e++)
            {
                double probAssigned = _lastExpertPredictions[e, actualIdx];
                double loss = 1.0 - probAssigned;
                _expertWeights[e] *= Math.Exp(-_config.HedgeLearningRate * loss);
                if (_expertWeights[e] < MinExpertWeightFloor)
                {
                    _expertWeights[e] = MinExpertWeightFloor;
                }
                sum += _expertWeights[e];
            }

            if (sum > 1e-9)
            {
                for (int e = 0; e < ExpertCount; e++)
                {
                    _expertWeights[e] /= sum;
                }
            }
        }

        private void UpdateTelemetry(ReadOnlySpan<double> pCombined, string strategyName)
        {
            int bestIdx = 0;
            for (int i = 1; i < 3; i++)
            {
                if (pCombined[i] > pCombined[bestIdx])
                {
                    bestIdx = i;
                }
            }

            _lastTelemetry = new AIMLTelemetry(
                (ActionType)bestIdx,
                (float)pCombined[0],
                (float)pCombined[1],
                (float)pCombined[2],
                (float)pCombined[bestIdx],
                strategyName,
                (float)_expertWeights[0],
                (float)_expertWeights[1],
                (float)_expertWeights[2],
                _observedRounds);
        }

        private static ActionType SampleBoltzmannSoftmax(
            ReadOnlySpan<double> utilities,
            double temperature,
            int allowedActionsMask,
            IRandomProvider rng)
        {
            int mask = (allowedActionsMask & AIDecisionContext.AllActionsMask) != 0
                ? (allowedActionsMask & AIDecisionContext.AllActionsMask)
                : AIDecisionContext.AllActionsMask;

            double maxU = double.NegativeInfinity;
            for (int a = 0; a < 3; a++)
            {
                if ((mask & (1 << a)) != 0 && utilities[a] > maxU)
                {
                    maxU = utilities[a];
                }
            }

            double invTemp = 1.0 / Math.Max(0.05, temperature);
            Span<double> weights = stackalloc double[3];
            double total = 0.0;
            ActionType fallbackAction = ActionType.Rock;

            for (int a = 0; a < 3; a++)
            {
                if ((mask & (1 << a)) != 0)
                {
                    weights[a] = Math.Exp((utilities[a] - maxU) * invTemp);
                    total += weights[a];
                    fallbackAction = (ActionType)a;
                }
                else
                {
                    weights[a] = 0.0;
                }
            }

            double roll = rng.NextDouble() * total;
            double accum = 0.0;
            for (int a = 0; a < 3; a++)
            {
                if (weights[a] <= 0.0) continue;
                accum += weights[a];
                if (roll < accum)
                {
                    return (ActionType)a;
                }
            }

            return fallbackAction;
        }
    }
}
