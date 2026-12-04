using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Events
{
    /// <summary>
    /// Drop-in Inspector listener that subscribes to an <see cref="ActionSelectedEventChannelSO"/>.
    /// </summary>
    public sealed class ActionSelectedEventListener : MonoBehaviour
    {
        [SerializeField] private ActionSelectedEventChannelSO channel;
        [SerializeField] private ActionSelectedChannelEvent response = new ActionSelectedChannelEvent();

        public ActionSelectedEventChannelSO Channel => channel;
        public ActionSelectedChannelEvent Response => response;

        public void SetChannel(ActionSelectedEventChannelSO newChannel)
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

        private void OnEventRaised(ActionType action)
        {
            response?.Invoke(action);
        }
    }
}
