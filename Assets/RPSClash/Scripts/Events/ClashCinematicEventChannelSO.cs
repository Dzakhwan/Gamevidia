using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ClashCinematicChannelEvent : UnityEvent<ClashCinematicPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised before a Clash battle to play the 2-character VS face-off cinematic.
    /// </summary>
    [CreateAssetMenu(fileName = "ClashCinematicChannel", menuName = "RPS Clash/Events/Clash Cinematic Event Channel")]
    public sealed class ClashCinematicEventChannelSO : ScriptableObject
    {
        [SerializeField] private ClashCinematicChannelEvent onEventRaised = new ClashCinematicChannelEvent();

        public ClashCinematicChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ClashCinematicPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
