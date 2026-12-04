using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic.AI
{
    /// <summary>
    /// Outcome-conditioned transition model (9x3) capturing Win-Stay / Lose-Shift player psychology.
    /// State = (lastPlayerAction, lastOutcomeBucket).
    /// </summary>
    public sealed class OutcomeConditionedPredictor
    {
        private const double LaplaceAlpha = 0.15;
        private readonly double[,] _transitions = new double[9, 3];
        private bool _hasLastRound;
        private int _lastState;

        public void Reset()
        {
            Array.Clear(_transitions, 0, _transitions.Length);
            _hasLastRound = false;
            _lastState = 0;
        }

        public void Predict(Span<double> probs)
        {
            if (!_hasLastRound)
            {
                probs[0] = 1.0 / 3.0;
                probs[1] = 1.0 / 3.0;
                probs[2] = 1.0 / 3.0;
                return;
            }

            double c0 = _transitions[_lastState, 0] + LaplaceAlpha;
            double c1 = _transitions[_lastState, 1] + LaplaceAlpha;
            double c2 = _transitions[_lastState, 2] + LaplaceAlpha;
            double sum = c0 + c1 + c2;

            probs[0] = c0 / sum;
            probs[1] = c1 / sum;
            probs[2] = c2 / sum;
        }

        public void Update(ActionType actualPlayerAction, MatchOutcome outcome, double decayFactor)
        {
            if (_hasLastRound)
            {
                for (int r = 0; r < 9; r++)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        _transitions[r, c] *= decayFactor;
                    }
                }

                _transitions[_lastState, (int)actualPlayerAction] += 1.0;
            }

            _lastState = ComputeStateIndex(actualPlayerAction, outcome);
            _hasLastRound = true;
        }

        public static int ComputeStateIndex(ActionType playerAction, MatchOutcome outcome)
        {
            int outcomeBucket = outcome switch
            {
                MatchOutcome.PlayerWin => 0,
                MatchOutcome.AIWin => 1,
                _ => 2
            };
            return ((int)playerAction * 3) + outcomeBucket;
        }
    }
}
