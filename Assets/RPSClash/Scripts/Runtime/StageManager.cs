using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Tournament roster: resolves which opponent each stage uses and that opponent's action set and Clash modifiers.
    /// Supports both finite Story mode and infinite per-stage Endless scaling.
    /// </summary>
    public sealed class StageManager
    {
        private IReadOnlyList<OpponentProfileSO> _opponents = new List<OpponentProfileSO>();
        private OpponentProfileSO _runtimeEndlessClone;

        public OpponentProfileSO CurrentOpponent { get; private set; }
        public ActionSet CurrentEnemyActions { get; private set; }
        public ClashModifiers CurrentEnemyModifiers { get; private set; }
        public int StageCount => _opponents.Count;

        public void SetOpponents(IReadOnlyList<OpponentProfileSO> opponents)
        {
            _opponents = opponents ?? new List<OpponentProfileSO>();
        }

        public OpponentProfileSO BeginStage(int stageIndex, GameBalanceConfigSO balance, GameMode mode = GameMode.Story)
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
                int templateIndex = safeIndex % _opponents.Count;
                int cycle = safeIndex / _opponents.Count;
                OpponentProfileSO template = _opponents[templateIndex];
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
