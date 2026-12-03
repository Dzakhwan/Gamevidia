using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class UpgradeChoicesChannelEvent : UnityEvent<UpgradeChoicesPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when an upgrade draft should be presented to the player.
    /// </summary>
    [CreateAssetMenu(fileName = "UpgradeChoicesChannel", menuName = "RPS Clash/Events/Upgrade Choices Channel")]
    public sealed class UpgradeChoicesEventChannelSO : ScriptableObject
    {
        [SerializeField] private UpgradeChoicesChannelEvent onEventRaised = new UpgradeChoicesChannelEvent();

        public UpgradeChoicesChannelEvent OnEventRaised => onEventRaised;

        public void Raise(UpgradeChoicesPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
