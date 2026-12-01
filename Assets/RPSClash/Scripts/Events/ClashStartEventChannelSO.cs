using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ClashStartChannelEvent : UnityEvent<ClashStartPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised with matched action & modifiers when a Clash begins.
    /// </summary>
    [CreateAssetMenu(fileName = "ClashStartChannel", menuName = "RPS Clash/Events/Clash Start Channel")]
    public sealed class ClashStartEventChannelSO : ScriptableObject
    {
        [SerializeField] private ClashStartChannelEvent onEventRaised = new ClashStartChannelEvent();

        public ClashStartChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ClashStartPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
