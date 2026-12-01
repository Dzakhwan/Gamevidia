using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class HandUpdatedChannelEvent : UnityEvent<HandUpdatedPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when the player's 5-card hand, discard/power-up quotas, or deck counts change.
    /// </summary>
    [CreateAssetMenu(fileName = "HandUpdatedChannel", menuName = "RPS Clash/Events/Hand Updated Channel")]
    public sealed class HandUpdatedEventChannelSO : ScriptableObject
    {
        [SerializeField] private HandUpdatedChannelEvent onEventRaised = new HandUpdatedChannelEvent();

        public HandUpdatedChannelEvent OnEventRaised => onEventRaised;

        public void Raise(HandUpdatedPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
