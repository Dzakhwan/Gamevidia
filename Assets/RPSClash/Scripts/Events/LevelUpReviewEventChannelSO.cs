using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class LevelUpReviewChannelEvent : UnityEvent<LevelUpReviewPayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised after a cleared stage to review which card types levelled up.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelUpReviewChannel", menuName = "RPS Clash/Events/LevelUpReview Channel")]
    public sealed class LevelUpReviewEventChannelSO : ScriptableObject
    {
        [SerializeField] private LevelUpReviewChannelEvent onEventRaised = new LevelUpReviewChannelEvent();

        public LevelUpReviewChannelEvent OnEventRaised => onEventRaised;

        public void Raise(LevelUpReviewPayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
