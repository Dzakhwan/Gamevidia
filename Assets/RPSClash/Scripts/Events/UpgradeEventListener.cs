using RPSClash.Data;
using UnityEngine;

namespace RPSClash.Events
{
    /// <summary>
    /// Drop-in Inspector listener that subscribes to an <see cref="UpgradeEventChannelSO"/>.
    /// </summary>
    public sealed class UpgradeEventListener : MonoBehaviour
    {
        [SerializeField] private UpgradeEventChannelSO channel;
        [SerializeField] private UpgradeChannelEvent response = new UpgradeChannelEvent();

        public UpgradeEventChannelSO Channel => channel;
        public UpgradeChannelEvent Response => response;

        public void SetChannel(UpgradeEventChannelSO newChannel)
        {
            if (isActiveAndEnabled && channel != null)
            {
                channel.OnEventRaised.RemoveListener(OnEventRaised);
            }

            channel = newChannel;

            if (isActiveAndEnabled && channel != null)
            {
                channel.OnEventRaised.AddListener(OnEventRaised);
            }
        }

        private void OnEnable()
        {
            if (channel != null)
            {
                channel.OnEventRaised.AddListener(OnEventRaised);
            }
        }

        private void OnDisable()
        {
            if (channel != null)
            {
                channel.OnEventRaised.RemoveListener(OnEventRaised);
            }
        }

        private void OnEventRaised(UpgradeDefinitionSO upgrade)
        {
            response?.Invoke(upgrade);
        }
    }
}
