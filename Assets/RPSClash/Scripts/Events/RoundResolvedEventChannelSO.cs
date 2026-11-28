using System;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class RoundResolvedChannelEvent : UnityEvent<RoundResolvedEvent> { }

    /// <summary>
    /// ScriptableObject Event Channel raised after each round outcome is recorded.
    /// </summary>
    [CreateAssetMenu(fileName = "RoundResolvedChannel", menuName = "RPS Clash/Events/Round Resolved Channel")]
    public sealed class RoundResolvedEventChannelSO : ScriptableObject
    {
        [SerializeField] private RoundResolvedChannelEvent onEventRaised = new RoundResolvedChannelEvent();

        public RoundResolvedChannelEvent OnEventRaised => onEventRaised;

        public void Raise(RoundResolvedEvent evt)
        {
            onEventRaised?.Invoke(evt);
        }
    }
}
