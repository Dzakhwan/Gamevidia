using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    /// <summary>
    /// Parameterless ScriptableObject Event Channel (modern Unity SO Architecture).
    /// Allows decoupled raising and Inspector-wireable listening across scenes and components.
    /// </summary>
    [CreateAssetMenu(fileName = "GameEventChannel", menuName = "RPS Clash/Events/Game Event Channel (Void)")]
    public sealed class GameEventChannelSO : ScriptableObject
    {
        [SerializeField] private UnityEvent onEventRaised = new UnityEvent();

        public UnityEvent OnEventRaised => onEventRaised;

        public void Raise()
        {
            onEventRaised?.Invoke();
        }
    }
}
