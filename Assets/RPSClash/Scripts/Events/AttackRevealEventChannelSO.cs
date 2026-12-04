using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class AttackRevealChannelEvent : UnityEvent<AttackRevealPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to display the diagonal Player vs AI attack reveal overlay.
    /// </summary>
    [CreateAssetMenu(fileName = "AttackRevealChannel", menuName = "RPS Clash/Events/Attack Reveal Channel")]
    public sealed class AttackRevealEventChannelSO : ScriptableObject
    {
        [SerializeField] private AttackRevealChannelEvent onEventRaised = new AttackRevealChannelEvent();

        public AttackRevealChannelEvent OnEventRaised => onEventRaised;

        public void Raise(AttackRevealPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
