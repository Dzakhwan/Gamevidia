using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Selects AI RPS actions based on difficulty and simulates AI Clash input counts.
    /// </summary>
    public sealed class AIDecisionEngine
    {
        private const int HistoryWindowSize = 6;
        private readonly Queue<ActionType> _recentPlayerActions = new Queue<ActionType>();

        public void ResetHistory()
        {
            _recentPlayerActions.Clear();
        }

        public void ObservePlayerAction(ActionType playerAction)
        {
            if (_recentPlayerActions.Count >= HistoryWindowSize)
            {
                _recentPlayerActions.Dequeue();
            }

            _recentPlayerActions.Enqueue(playerAction);
        }

        public ActionType ChooseAction(AIDifficulty difficulty, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            switch (difficulty)
            {
                case AIDifficulty.Easy:
                    return PickRandomAction(rng);

                case AIDifficulty.Medium:
                    if (TryPredictPlayerNextAction(out ActionType medPredicted, requireStreakOrDominance: true)
                        && rng.NextDouble() < 0.45)
                    {
                        return RPSResolver.GetCounterTo(medPredicted);
                    }
                    return PickRandomAction(rng);

                case AIDifficulty.Hard:
                    if (TryPredictPlayerNextAction(out ActionType hardPredicted, requireStreakOrDominance: false)
                        && rng.NextDouble() < 0.60)
                    {
                        return RPSResolver.GetCounterTo(hardPredicted);
                    }
                    return PickRandomAction(rng);

                default:
                    return PickRandomAction(rng);
            }
        }

        public int GenerateSimulatedRawInputs(int minInclusive, int maxInclusive, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            int low = Math.Max(0, Math.Min(minInclusive, maxInclusive));
            int high = Math.Max(low, Math.Max(minInclusive, maxInclusive));
            return rng.NextInt(low, high + 1);
        }

        private ActionType PickRandomAction(IRandomProvider rng)
        {
            return (ActionType)rng.NextInt(0, 3);
        }

        private bool TryPredictPlayerNextAction(out ActionType predicted, bool requireStreakOrDominance)
        {
            predicted = ActionType.Rock;
            if (_recentPlayerActions.Count < 2)
            {
                return false;
            }

            ActionType[] history = _recentPlayerActions.ToArray();
            int len = history.Length;

            // Check immediate 2-streak first.
            if (history[len - 1] == history[len - 2])
            {
                predicted = history[len - 1];
                return true;
            }

            int[] counts = new int[3];
            foreach (ActionType action in history)
            {
                counts[(int)action]++;
            }

            int bestIdx = 0;
            bool tie = false;
            for (int i = 1; i < 3; i++)
            {
                if (counts[i] > counts[bestIdx])
                {
                    bestIdx = i;
                    tie = false;
                }
                else if (counts[i] == counts[bestIdx])
                {
                    tie = true;
                }
            }

            if (tie)
            {
                return false;
            }

            if (requireStreakOrDominance && counts[bestIdx] < 3)
            {
                return false;
            }

            predicted = (ActionType)bestIdx;
            return true;
        }
    }
}
