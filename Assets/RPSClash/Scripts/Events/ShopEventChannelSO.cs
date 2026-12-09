using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ShopChannelEvent : UnityEvent<ShopPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to show or refresh the between-stage ability shop.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopChannel", menuName = "RPS Clash/Events/Shop Channel")]
    public sealed class ShopEventChannelSO : ScriptableObject
    {
        [SerializeField] private ShopChannelEvent onEventRaised = new ShopChannelEvent();

        public ShopChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ShopPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
