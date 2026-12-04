using System;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ActionSelectedChannelEvent : UnityEvent<ActionType> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when the player selects Rock, Paper, or Scissors.
    /// </summary>
    [CreateAssetMenu(fileName = "ActionSelectedChannel", menuName = "RPS Clash/Events/Action Selected Channel")]
    public sealed class ActionSelectedEventChannelSO : ScriptableObject
    {
        [SerializeField] private ActionSelectedChannelEvent onEventRaised = new ActionSelectedChannelEvent();

        public ActionSelectedChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ActionType action)
        {
            onEventRaised?.Invoke(action);
        }
    }
}
