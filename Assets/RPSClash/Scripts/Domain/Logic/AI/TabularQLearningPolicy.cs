using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic.AI
{
    /// <summary>
    /// Online Tabular Q-Learning reinforcement learner over 9 discrete round states x 3 AI actions.
    /// </summary>
    public sealed class TabularQLearningPolicy
    {
        private readonly double[,] _qTable = new double[9, 3];
        private bool _hasLastState;
        private int _lastState;

        public void Reset()
        {
            Array.Clear(_qTable, 0, _qTable.Length);
            _hasLastState = false;
            _lastState = 0;
        }

        public void GetQValues(Span<double> qOut)
        {
            if (!_hasLastState)
            {
                qOut[0] = 0.0;
                qOut[1] = 0.0;
                qOut[2] = 0.0;
                return;
            }

            qOut[0] = _qTable[_lastState, 0];
            qOut[1] = _qTable[_lastState, 1];
            qOut[2] = _qTable[_lastState, 2];
        }

        public void Update(
            ActionType playerAction,
            ActionType aiAction,
            MatchOutcome outcome,
            double learningRate,
            double discountFactor,
            int clashLevelDiff = 0,
            double levelAdvantageWeight = 0.0)
        {
            int nextState = OutcomeConditionedPredictor.ComputeStateIndex(playerAction, outcome);

            double reward = outcome switch
            {
                MatchOutcome.AIWin => 1.0,
                MatchOutcome.PlayerWin => -1.0,
                _ => clashLevelDiff * levelAdvantageWeight
            };

            if (_hasLastState)
            {
                double maxNextQ = Math.Max(_qTable[nextState, 0], Math.Max(_qTable[nextState, 1], _qTable[nextState, 2]));
                int aIdx = (int)aiAction;
                double tdError = reward + (discountFactor * maxNextQ) - _qTable[_lastState, aIdx];
                _qTable[_lastState, aIdx] += learningRate * tdError;
            }

            _lastState = nextState;
            _hasLastState = true;
        }
    }
}
