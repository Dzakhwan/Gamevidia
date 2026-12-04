using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ClashFinishedChannelEvent : UnityEvent<ClashFinishedPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when the 5-second Clash duel finishes.
    /// </summary>
    [CreateAssetMenu(fileName = "ClashFinishedChannel", menuName = "RPS Clash/Events/Clash Finished Channel")]
    public sealed class ClashFinishedEventChannelSO : ScriptableObject
    {
        [SerializeField] private ClashFinishedChannelEvent onEventRaised = new ClashFinishedChannelEvent();

        public ClashFinishedChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ClashFinishedPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
