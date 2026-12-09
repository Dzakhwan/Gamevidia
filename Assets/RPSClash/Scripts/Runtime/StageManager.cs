using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Tournament roster: resolves which opponent each stage uses and that opponent's action set and Clash modifiers.
    /// Supports both finite Story mode and infinite per-stage Endless scaling with randomized opponent order.
    /// </summary>
    public sealed class StageManager
    {
        private IReadOnlyList<OpponentProfileSO> _opponents = new List<OpponentProfileSO>();
        private readonly List<OpponentProfileSO> _endlessOrder = new List<OpponentProfileSO>();
        private int _endlessShuffledCycle = -1;
        private OpponentProfileSO _runtimeEndlessClone;

        public OpponentProfileSO CurrentOpponent { get; private set; }
        public ActionSet CurrentEnemyActions { get; private set; }
        public ClashModifiers CurrentEnemyModifiers { get; private set; }
        public int StageCount => _opponents.Count;

        public void SetOpponents(IReadOnlyList<OpponentProfileSO> opponents)
        {
            _opponents = opponents ?? new List<OpponentProfileSO>();
            _endlessOrder.Clear();
            _endlessShuffledCycle = -1;
        }

        public void ShuffleEndlessRoster(IRandomProvider rng = null)
        {
            BuildEndlessCycleOrder(0, null, rng);
        }

        public OpponentProfileSO BeginStage(int stageIndex, GameBalanceConfigSO balance, GameMode mode = GameMode.Story, IRandomProvider rng = null)
        {
            ReleaseEndlessClone();

            if (_opponents.Count == 0)
            {
                CurrentOpponent = null;
                CurrentEnemyActions = new ActionSet();
                CurrentEnemyModifiers = new ClashModifiers();
                return null;
            }

            if (mode == GameMode.Endless)
            {
                int safeIndex = Mathf.Max(0, stageIndex);
                int cycle = safeIndex / _opponents.Count;
                int slotInCycle = safeIndex % _opponents.Count;

                if (_endlessOrder.Count != _opponents.Count || cycle != _endlessShuffledCycle)
                {
                    OpponentProfileSO lastOpponent = _endlessOrder.Count > 0 ? _endlessOrder[_endlessOrder.Count - 1] : null;
                    BuildEndlessCycleOrder(cycle, lastOpponent, rng);
                }

                OpponentProfileSO template = _endlessOrder[slotInCycle];
                _runtimeEndlessClone = template.CreateEndlessVariant(safeIndex + 1, cycle);
                CurrentOpponent = _runtimeEndlessClone;
            }
            else
            {
                CurrentOpponent = _opponents[Mathf.Clamp(stageIndex, 0, _opponents.Count - 1)];
            }

            CurrentEnemyActions = CurrentOpponent.BuildActionSet();
            CurrentEnemyModifiers = CurrentOpponent.BuildClashModifiers(balance);
            return CurrentOpponent;
        }

        private void BuildEndlessCycleOrder(int cycle, OpponentProfileSO avoidFirst, IRandomProvider rng)
        {
            _endlessOrder.Clear();
            _endlessShuffledCycle = cycle;
            for (int i = 0; i < _opponents.Count; i++)
            {
                _endlessOrder.Add(_opponents[i]);
            }

            for (int i = _endlessOrder.Count - 1; i > 0; i--)
            {
                int j = rng != null ? rng.NextInt(0, i + 1) : Random.Range(0, i + 1);
                OpponentProfileSO temp = _endlessOrder[i];
                _endlessOrder[i] = _endlessOrder[j];
                _endlessOrder[j] = temp;
            }

            if (_endlessOrder.Count > 1 && avoidFirst != null && _endlessOrder[0] == avoidFirst)
            {
                int swapIndex = _endlessOrder.Count - 1;
                _endlessOrder[0] = _endlessOrder[swapIndex];
                _endlessOrder[swapIndex] = avoidFirst;
            }
        }

        public void Cleanup()
        {
            ReleaseEndlessClone();
            CurrentOpponent = null;
        }

        private void ReleaseEndlessClone()
        {
            if (_runtimeEndlessClone != null)
            {
                if (Application.isPlaying) Object.Destroy(_runtimeEndlessClone);
                else Object.DestroyImmediate(_runtimeEndlessClone);
                _runtimeEndlessClone = null;
            }
        }
    }
}
