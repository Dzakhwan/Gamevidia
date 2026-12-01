using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic.AI
{
    /// <summary>
    /// Sequential probabilistic predictor combining Order-1 (3x3) and Order-2 (9x3) Markov transition matrices
    /// with Laplace smoothing and exponential decay.
    /// </summary>
    public sealed class MarkovTransitionPredictor
    {
        private const double LaplaceAlpha = 0.15;
        private readonly double[,] _order1 = new double[3, 3];
        private readonly double[,] _order2 = new double[9, 3];

        private bool _hasPrev1;
        private bool _hasPrev2;
        private ActionType _prev1;
        private ActionType _prev2;

        public void Reset()
        {
            Array.Clear(_order1, 0, _order1.Length);
            Array.Clear(_order2, 0, _order2.Length);
            _hasPrev1 = false;
            _hasPrev2 = false;
            _prev1 = ActionType.Rock;
            _prev2 = ActionType.Rock;
        }

        public void Predict(Span<double> probs)
        {
            if (!_hasPrev1)
            {
                probs[0] = 1.0 / 3.0;
                probs[1] = 1.0 / 3.0;
                probs[2] = 1.0 / 3.0;
                return;
            }

            Span<double> p1 = stackalloc double[3];
            NormalizeRow(_order1, (int)_prev1, p1);

            if (_hasPrev2)
            {
                int state2 = ((int)_prev2 * 3) + (int)_prev1;
                double row2Total = _order2[state2, 0] + _order2[state2, 1] + _order2[state2, 2];
                if (row2Total > 0.25)
                {
                    Span<double> p2 = stackalloc double[3];
                    NormalizeRow(_order2, state2, p2);
                    for (int i = 0; i < 3; i++)
                    {
                        probs[i] = (0.70 * p2[i]) + (0.30 * p1[i]);
                    }
                    return;
                }
            }

            probs[0] = p1[0];
            probs[1] = p1[1];
            probs[2] = p1[2];
        }

        public void Update(ActionType actualPlayerAction, double decayFactor)
        {
            if (_hasPrev1)
            {
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        _order1[r, c] *= decayFactor;
                    }
                }
                _order1[(int)_prev1, (int)actualPlayerAction] += 1.0;

                if (_hasPrev2)
                {
                    for (int r = 0; r < 9; r++)
                    {
                        for (int c = 0; c < 3; c++)
                        {
                            _order2[r, c] *= decayFactor;
                        }
                    }
                    int state2 = ((int)_prev2 * 3) + (int)_prev1;
                    _order2[state2, (int)actualPlayerAction] += 1.0;
                }

                _prev2 = _prev1;
                _hasPrev2 = true;
            }

            _prev1 = actualPlayerAction;
            _hasPrev1 = true;
        }

        private static void NormalizeRow(double[,] matrix, int row, Span<double> probs)
        {
            double c0 = matrix[row, 0] + LaplaceAlpha;
            double c1 = matrix[row, 1] + LaplaceAlpha;
            double c2 = matrix[row, 2] + LaplaceAlpha;
            double sum = c0 + c1 + c2;

            probs[0] = c0 / sum;
            probs[1] = c1 / sum;
            probs[2] = c2 / sum;
        }
    }
}
