using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ClashUpdateChannelEvent : UnityEvent<ClashUpdateData> { }

    /// <summary>
    /// ScriptableObject Event Channel raised continuously during an active Clash duel.
    /// </summary>
    [CreateAssetMenu(fileName = "ClashUpdateChannel", menuName = "RPS Clash/Events/Clash Update Channel")]
    public sealed class ClashUpdateEventChannelSO : ScriptableObject
    {
        [SerializeField] private ClashUpdateChannelEvent onEventRaised = new ClashUpdateChannelEvent();

        public ClashUpdateChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ClashUpdateData data)
        {
            onEventRaised?.Invoke(data);
        }
    }
}
