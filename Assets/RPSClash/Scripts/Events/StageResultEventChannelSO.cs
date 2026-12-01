using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class StageResultChannelEvent : UnityEvent<StageResultPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when a stage ends with player victory or defeat.
    /// </summary>
    [CreateAssetMenu(fileName = "StageResultChannel", menuName = "RPS Clash/Events/Stage Result Channel")]
    public sealed class StageResultEventChannelSO : ScriptableObject
    {
        [SerializeField] private StageResultChannelEvent onEventRaised = new StageResultChannelEvent();

        public StageResultChannelEvent OnEventRaised => onEventRaised;

        public void Raise(StageResultPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
