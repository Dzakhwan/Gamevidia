using System;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class AttackResolvedChannelEvent : UnityEvent<ActionType, ActionType, MatchOutcome> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when Player and AI actions are resolved.
    /// </summary>
    [CreateAssetMenu(fileName = "AttackResolvedChannel", menuName = "RPS Clash/Events/Attack Resolved Channel")]
    public sealed class AttackResolvedEventChannelSO : ScriptableObject
    {
        [SerializeField] private AttackResolvedChannelEvent onEventRaised = new AttackResolvedChannelEvent();

        public AttackResolvedChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ActionType playerAction, ActionType aiAction, MatchOutcome outcome)
        {
            onEventRaised?.Invoke(playerAction, aiAction, outcome);
        }
    }
}
