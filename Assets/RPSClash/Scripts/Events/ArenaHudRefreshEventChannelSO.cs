using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ArenaHudRefreshChannelEvent : UnityEvent<ArenaHudRefreshPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when arena HP bars, action levels, or round header need refreshing.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaHudRefreshChannel", menuName = "RPS Clash/Events/Arena HUD Refresh Channel")]
    public sealed class ArenaHudRefreshEventChannelSO : ScriptableObject
    {
        [SerializeField] private ArenaHudRefreshChannelEvent onEventRaised = new ArenaHudRefreshChannelEvent();

        public ArenaHudRefreshChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ArenaHudRefreshPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
