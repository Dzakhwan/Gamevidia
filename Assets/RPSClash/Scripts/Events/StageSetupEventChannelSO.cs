using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class StageSetupChannelEvent : UnityEvent<StageSetupPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised when a new tournament stage is initialized.
    /// </summary>
    [CreateAssetMenu(fileName = "StageSetupChannel", menuName = "RPS Clash/Events/Stage Setup Channel")]
    public sealed class StageSetupEventChannelSO : ScriptableObject
    {
        [SerializeField] private StageSetupChannelEvent onEventRaised = new StageSetupChannelEvent();

        public StageSetupChannelEvent OnEventRaised => onEventRaised;

        public void Raise(StageSetupPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
