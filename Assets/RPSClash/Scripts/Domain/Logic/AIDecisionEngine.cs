using System;
using RPSClash.Domain.Logic.AI;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Adaptive Enemy AI decision engine backed by <see cref="IAIDecisionPolicy"/>
    /// (default: Online Ensemble ML combining Frequency Decay, Multi-Order Markov,
    /// Outcome-Conditioned transitions, Tabular Q-Learning, and Hedge weights).
    /// </summary>
    public sealed class AIDecisionEngine
    {
        private readonly IAIDecisionPolicy _policy;
        private ActionType _lastChosenAction = ActionType.Rock;

        public AIDecisionEngine() : this(null) { }

        public AIDecisionEngine(IAIDecisionPolicy policy)
        {
            _policy = policy ?? new OnlineEnsembleAIPolicy(AIMLConfig.Default);
        }

        public AIMLTelemetry LastTelemetry => _policy.GetTelemetry();

        public void Configure(AIMLConfig config)
        {
            if (_policy is OnlineEnsembleAIPolicy ensemble)
            {
                ensemble.Configure(config);
            }
        }

        public void ResetHistory()
        {
            _lastChosenAction = ActionType.Rock;
            _policy.Reset();
        }

        public void ObservePlayerAction(ActionType playerAction)
        {
            _policy.ObserveOutcome(playerAction, _lastChosenAction, MatchOutcome.Draw);
        }

        public void ObserveRoundResult(
            ActionType playerAction,
            ActionType aiAction,
            MatchOutcome outcome,
            int clashLevelDiff = 0)
        {
            _policy.ObserveOutcome(playerAction, aiAction, outcome, clashLevelDiff);
        }

        public ActionType ChooseAction(AIDifficulty difficulty, IRandomProvider rng)
        {
            return ChooseAction(new AIDecisionContext(difficulty), rng);
        }

        public ActionType ChooseAction(in AIDecisionContext context, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            _lastChosenAction = _policy.ChooseAction(in context, rng);
            return _lastChosenAction;
        }

        public int GenerateSimulatedRawInputs(int minInclusive, int maxInclusive, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            int low = Math.Max(0, Math.Min(minInclusive, maxInclusive));
            int high = Math.Max(low, Math.Max(minInclusive, maxInclusive));
            return rng.NextInt(low, high + 1);
        }
    }
}
