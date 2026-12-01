using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Events
{
    /// <summary>
    /// Drop-in Inspector listener that subscribes to a <see cref="RoundResolvedEventChannelSO"/>.
    /// </summary>
    public sealed class RoundResolvedEventListener : MonoBehaviour
    {
        [SerializeField] private RoundResolvedEventChannelSO channel;
        [SerializeField] private RoundResolvedChannelEvent response = new RoundResolvedChannelEvent();

        public RoundResolvedEventChannelSO Channel => channel;
        public RoundResolvedChannelEvent Response => response;

        public void SetChannel(RoundResolvedEventChannelSO newChannel)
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

        private void OnEventRaised(RoundResolvedEvent evt)
        {
            response?.Invoke(evt);
        }
    }
}
