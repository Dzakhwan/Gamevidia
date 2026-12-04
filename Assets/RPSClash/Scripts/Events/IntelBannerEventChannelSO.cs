using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class IntelBannerChannelEvent : UnityEvent<IntelBannerPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to update the active Power-Up &amp; Intel strip above the 5-card hand.
    /// </summary>
    [CreateAssetMenu(fileName = "IntelBannerChannel", menuName = "RPS Clash/Events/Intel Banner Channel")]
    public sealed class IntelBannerEventChannelSO : ScriptableObject
    {
        [SerializeField] private IntelBannerChannelEvent onEventRaised = new IntelBannerChannelEvent();

        public IntelBannerChannelEvent OnEventRaised => onEventRaised;

        public void Raise(IntelBannerPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
