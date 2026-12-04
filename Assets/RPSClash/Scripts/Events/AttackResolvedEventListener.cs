using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Events
{
    /// <summary>
    /// Drop-in Inspector listener that subscribes to an <see cref="AttackResolvedEventChannelSO"/>.
    /// </summary>
    public sealed class AttackResolvedEventListener : MonoBehaviour
    {
        [SerializeField] private AttackResolvedEventChannelSO channel;
        [SerializeField] private AttackResolvedChannelEvent response = new AttackResolvedChannelEvent();

        public AttackResolvedEventChannelSO Channel => channel;
        public AttackResolvedChannelEvent Response => response;

        public void SetChannel(AttackResolvedEventChannelSO newChannel)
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

        private void OnEventRaised(ActionType playerAction, ActionType aiAction, MatchOutcome outcome)
        {
            response?.Invoke(playerAction, aiAction, outcome);
        }
    }
}
