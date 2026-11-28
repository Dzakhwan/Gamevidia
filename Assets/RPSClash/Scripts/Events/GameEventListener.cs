using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    /// <summary>
    /// Drop-in Inspector listener that subscribes to a <see cref="GameEventChannelSO"/>
    /// and triggers any UnityEvent response without custom glue scripts.
    /// </summary>
    public sealed class GameEventListener : MonoBehaviour
    {
        [SerializeField] private GameEventChannelSO channel;
        [SerializeField] private UnityEvent response = new UnityEvent();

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

        private void OnEventRaised()
        {
            response?.Invoke();
        }
    }
}
