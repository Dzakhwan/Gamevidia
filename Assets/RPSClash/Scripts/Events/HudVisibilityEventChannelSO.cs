using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class HudVisibilityChannelEvent : UnityEvent<HudVisibilityPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to animate HP plates, header, and hand dock visibility.
    /// </summary>
    [CreateAssetMenu(fileName = "HudVisibilityChannel", menuName = "RPS Clash/Events/Hud Visibility Event Channel")]
    public sealed class HudVisibilityEventChannelSO : ScriptableObject
    {
        [SerializeField] private HudVisibilityChannelEvent onEventRaised = new HudVisibilityChannelEvent();

        public HudVisibilityChannelEvent OnEventRaised => onEventRaised;

        public void Raise(HudVisibilityPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
