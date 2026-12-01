using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class AudioCueChannelEvent : UnityEvent<AudioCuePayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to trigger audio cues via UnityEvents.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioCueChannel", menuName = "RPS Clash/Events/Audio Cue Channel")]
    public sealed class AudioCueEventChannelSO : ScriptableObject
    {
        [SerializeField] private AudioCueChannelEvent onEventRaised = new AudioCueChannelEvent();

        public AudioCueChannelEvent OnEventRaised => onEventRaised;

        public void Raise(AudioCuePayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
