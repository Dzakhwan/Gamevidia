using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Zero-allocation AI RPS decision engine using a fixed ring buffer and stackalloc Span&lt;int&gt;.
    /// </summary>
    public sealed class AIDecisionEngine
    {
        private const int HistoryWindowSize = 6;
        private readonly ActionType[] _ringBuffer = new ActionType[HistoryWindowSize];
        private int _head;
        private int _count;

        public void ResetHistory()
        {
            _head = 0;
            _count = 0;
        }

        public void ObservePlayerAction(ActionType playerAction)
        {
            _ringBuffer[_head] = playerAction;
            _head = (_head + 1) % HistoryWindowSize;
            if (_count < HistoryWindowSize)
            {
                _count++;
            }
        }

        public ActionType ChooseAction(AIDifficulty difficulty, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            return difficulty switch
            {
                AIDifficulty.Medium when TryPredictPlayerNextAction(out ActionType medPredicted, requireStreakOrDominance: true)
                    && rng.NextDouble() < 0.45 => RPSResolver.GetCounterTo(medPredicted),

                AIDifficulty.Hard when TryPredictPlayerNextAction(out ActionType hardPredicted, requireStreakOrDominance: false)
                    && rng.NextDouble() < 0.60 => RPSResolver.GetCounterTo(hardPredicted),

                _ => PickRandomAction(rng)
            };
        }

        public int GenerateSimulatedRawInputs(int minInclusive, int maxInclusive, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            int low = Math.Max(0, Math.Min(minInclusive, maxInclusive));
            int high = Math.Max(low, Math.Max(minInclusive, maxInclusive));
            return rng.NextInt(low, high + 1);
        }

        private static ActionType PickRandomAction(IRandomProvider rng) =>
            (ActionType)rng.NextInt(0, 3);

        private bool TryPredictPlayerNextAction(out ActionType predicted, bool requireStreakOrDominance)
        {
            predicted = ActionType.Rock;
            if (_count < 2)
            {
                return false;
            }

            ActionType latest = GetHistoryFromLatest(0);
            ActionType previous = GetHistoryFromLatest(1);
            if (latest == previous)
            {
                predicted = latest;
                return true;
            }

            // Zero-allocation frequency count on the stack via Span<int>.
            Span<int> counts = stackalloc int[3];
            for (int i = 0; i < _count; i++)
            {
                counts[(int)GetHistoryFromLatest(i)]++;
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

            if (tie || (requireStreakOrDominance && counts[bestIdx] < 3))
            {
                return false;
            }

            predicted = (ActionType)bestIdx;
            return true;
        }

        private ActionType GetHistoryFromLatest(int offsetFromLatest)
        {
            int idx = (_head - 1 - offsetFromLatest + HistoryWindowSize * 2) % HistoryWindowSize;
            return _ringBuffer[idx];
        }
    }
}
