using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class CardSlotChannelEvent : UnityEvent<int> { }

    /// <summary>
    /// ScriptableObject Event Channel carrying a hand slot index (card play / discard intents).
    /// </summary>
    [CreateAssetMenu(fileName = "CardSlotChannel", menuName = "RPS Clash/Events/Card Slot Channel")]
    public sealed class CardSlotEventChannelSO : ScriptableObject
    {
        [SerializeField] private CardSlotChannelEvent onEventRaised = new CardSlotChannelEvent();

        public CardSlotChannelEvent OnEventRaised => onEventRaised;

        public void Raise(int slotIndex)
        {
            onEventRaised?.Invoke(slotIndex);
        }
    }
}
