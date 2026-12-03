using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class ResultScreenChannelEvent : UnityEvent<ResultScreenPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when the run ends and the result screen should be shown.
    /// </summary>
    [CreateAssetMenu(fileName = "ResultScreenChannel", menuName = "RPS Clash/Events/Result Screen Channel")]
    public sealed class ResultScreenEventChannelSO : ScriptableObject
    {
        [SerializeField] private ResultScreenChannelEvent onEventRaised = new ResultScreenChannelEvent();

        public ResultScreenChannelEvent OnEventRaised => onEventRaised;

        public void Raise(ResultScreenPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
