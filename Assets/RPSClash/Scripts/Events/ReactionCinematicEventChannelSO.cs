using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ReactionCinematicChannelEvent : UnityEvent<ReactionCinematicPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised for RPS semantic reactions, outcome reactions, winner zoom-in, and Clash winner laugh.
    /// </summary>
    [CreateAssetMenu(fileName = "ReactionCinematicChannel", menuName = "RPS Clash/Events/Reaction Cinematic Event Channel")]
    public sealed class ReactionCinematicEventChannelSO : ScriptableObject
    {
        [SerializeField] private ReactionCinematicChannelEvent onEventRaised = new ReactionCinematicChannelEvent();

        public ReactionCinematicChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ReactionCinematicPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
