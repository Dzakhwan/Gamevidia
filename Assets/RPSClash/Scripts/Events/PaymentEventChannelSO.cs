using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class PaymentChannelEvent : UnityEvent<PaymentPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to show the stage payout before it is cashed out.
    /// </summary>
    [CreateAssetMenu(fileName = "PaymentChannel", menuName = "RPS Clash/Events/Payment Channel")]
    public sealed class PaymentEventChannelSO : ScriptableObject
    {
        [SerializeField] private PaymentChannelEvent onEventRaised = new PaymentChannelEvent();

        public PaymentChannelEvent OnEventRaised => onEventRaised;

        public void Raise(PaymentPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
