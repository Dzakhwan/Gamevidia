using UnityEngine;

namespace RPSClash.Events
{
    /// <summary>
    /// Drop-in Inspector listener that subscribes to an <see cref="AudioCueEventChannelSO"/>.
    /// </summary>
    public sealed class AudioCueEventListener : MonoBehaviour
    {
        [SerializeField] private AudioCueEventChannelSO channel;
        [SerializeField] private AudioCueChannelEvent response = new AudioCueChannelEvent();

        public AudioCueEventChannelSO Channel => channel;
        public AudioCueChannelEvent Response => response;

        public void SetChannel(AudioCueEventChannelSO newChannel)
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

        private void OnEventRaised(AudioCuePayload payload)
        {
            response?.Invoke(payload);
        }
    }
}
