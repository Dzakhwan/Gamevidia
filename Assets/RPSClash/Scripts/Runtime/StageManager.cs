using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Tournament roster: which opponent each stage uses and that opponent's action set and Clash modifiers.
    /// </summary>
    public sealed class StageManager
    {
        private IReadOnlyList<OpponentProfileSO> _opponents = new List<OpponentProfileSO>();

        public OpponentProfileSO CurrentOpponent { get; private set; }
        public ActionSet CurrentEnemyActions { get; private set; }
        public ClashModifiers CurrentEnemyModifiers { get; private set; }
        public int StageCount => _opponents.Count;

        public void SetOpponents(IReadOnlyList<OpponentProfileSO> opponents)
        {
            _opponents = opponents ?? new List<OpponentProfileSO>();
        }

        public OpponentProfileSO BeginStage(int stageIndex, GameBalanceConfigSO balance)
        {
            CurrentOpponent = _opponents[Mathf.Clamp(stageIndex, 0, _opponents.Count - 1)];
            CurrentEnemyActions = CurrentOpponent.BuildActionSet();
            CurrentEnemyModifiers = CurrentOpponent.BuildClashModifiers(balance);
            return CurrentOpponent;
        }
    }
}
