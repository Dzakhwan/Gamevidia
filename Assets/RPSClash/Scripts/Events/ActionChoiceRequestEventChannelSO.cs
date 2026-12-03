using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ActionChoiceRequestChannelEvent : UnityEvent<ActionChoiceRequestPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when the flow needs the player to pick an RPS action (Wildcard / Lockdown).
    /// </summary>
    [CreateAssetMenu(fileName = "ActionChoiceRequestChannel", menuName = "RPS Clash/Events/Action Choice Request Channel")]
    public sealed class ActionChoiceRequestEventChannelSO : ScriptableObject
    {
        [SerializeField] private ActionChoiceRequestChannelEvent onEventRaised = new ActionChoiceRequestChannelEvent();

        public ActionChoiceRequestChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ActionChoiceRequestPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
