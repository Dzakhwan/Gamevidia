using System;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Events
{
    [Serializable]
    public sealed class DialogueChannelEvent : UnityEvent<DialoguePayload> { }

    /// <summary>
    /// ScriptableObject Event Channel raised to update the bottom RPG dialogue & battle log box.
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueChannel", menuName = "RPS Clash/Events/Dialogue Channel")]
    public sealed class DialogueEventChannelSO : ScriptableObject
    {
        [SerializeField] private DialogueChannelEvent onEventRaised = new DialogueChannelEvent();

        public DialogueChannelEvent OnEventRaised => onEventRaised;

        public void Raise(DialoguePayload payload)
        {
            onEventRaised?.Invoke(payload);
        }
    }
}
