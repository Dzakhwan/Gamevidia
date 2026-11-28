using System;
using RPSClash.Data;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class UpgradeChannelEvent : UnityEvent<UpgradeDefinitionSO> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when an upgrade is acquired by the player.
    /// </summary>
    [CreateAssetMenu(fileName = "UpgradeEventChannel", menuName = "RPS Clash/Events/Upgrade Event Channel")]
    public sealed class UpgradeEventChannelSO : ScriptableObject
    {
        [SerializeField] private UpgradeChannelEvent onEventRaised = new UpgradeChannelEvent();

        public UpgradeChannelEvent OnEventRaised => onEventRaised;

        public void Raise(UpgradeDefinitionSO upgrade)
        {
            onEventRaised?.Invoke(upgrade);
        }
    }
}
