using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic.AI
{
    /// <summary>
    /// Online statistical predictor using exponentially-decayed action frequency counts.
    /// </summary>
    public sealed class FrequencyDecayPredictor
    {
        private const double InitialPrior = 0.5;
        private readonly double[] _counts = new double[3];

        public FrequencyDecayPredictor()
        {
            Reset();
        }

        public void Reset()
        {
            _counts[0] = InitialPrior;
            _counts[1] = InitialPrior;
            _counts[2] = InitialPrior;
        }

        public void Predict(Span<double> probs)
        {
            double sum = _counts[0] + _counts[1] + _counts[2];
            if (sum <= 1e-9)
            {
                probs[0] = 1.0 / 3.0;
                probs[1] = 1.0 / 3.0;
                probs[2] = 1.0 / 3.0;
                return;
            }

            probs[0] = _counts[0] / sum;
            probs[1] = _counts[1] / sum;
            probs[2] = _counts[2] / sum;
        }

        public void Update(ActionType actualPlayerAction, double decayFactor)
        {
            for (int i = 0; i < 3; i++)
            {
                _counts[i] *= decayFactor;
            }

            _counts[(int)actualPlayerAction] += 1.0;
        }
    }
}
