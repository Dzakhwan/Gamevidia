using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Rock/Paper/Scissors picker for Wildcard &amp; Lockdown. Opens on an action-choice request and
    /// answers with a picked / cancelled intent. Keeps its root active and toggles <see cref="visualRoot"/>
    /// so channel subscriptions survive while hidden.
    /// </summary>
    public sealed class ActionChoicePopup : MonoBehaviour
    {
        private const string DefaultTitle = "CHOOSE AN ACTION";

        [Header("Requests")]
        [SerializeField] private ActionChoiceRequestEventChannelSO onActionChoiceRequestedChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private HudVisibilityEventChannelSO onHudVisibilityChannel;

        [Header("Intents")]
        [SerializeField] private ActionSelectedEventChannelSO onActionChoicePickedChannel;
        [SerializeField] private GameEventChannelSO onActionChoiceCancelledChannel;

        [Header("Visual References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private Text titleText;
        [SerializeField] private Button rockButton;
        [SerializeField] private Button paperButton;
        [SerializeField] private Button scissorsButton;
        [SerializeField] private Button cancelButton;

        public bool IsOpen => visualRoot != null && visualRoot.activeSelf;

        public void BindReferences(
            GameObject root,
            Text title,
            Button rockBtn,
            Button paperBtn,
            Button scissorsBtn,
            Button cancelBtn)
        {
            visualRoot = root;
            titleText = title;
            rockButton = rockBtn;
            paperButton = paperBtn;
            scissorsButton = scissorsBtn;
            cancelButton = cancelBtn;
            WireButtons();
            Hide();
        }

        public void BindEventChannels(
            ActionChoiceRequestEventChannelSO actionChoiceRequestedChannel,
            GameEventChannelSO hideOverlaysChannel,
            HudVisibilityEventChannelSO hudVisibilityChannel,
            ActionSelectedEventChannelSO actionChoicePickedChannel,
            GameEventChannelSO actionChoiceCancelledChannel)
        {
            UnsubscribeChannels();

            if (actionChoiceRequestedChannel != null) onActionChoiceRequestedChannel = actionChoiceRequestedChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;
            if (hudVisibilityChannel != null) onHudVisibilityChannel = hudVisibilityChannel;
            if (actionChoicePickedChannel != null) onActionChoicePickedChannel = actionChoicePickedChannel;
            if (actionChoiceCancelledChannel != null) onActionChoiceCancelledChannel = actionChoiceCancelledChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            WireButtons();
            Hide();
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void Show(string title)
        {
            if (titleText != null)
            {
                titleText.text = string.IsNullOrEmpty(title) ? DefaultTitle : title;
            }

            if (visualRoot != null)
            {
                visualRoot.SetActive(true);
            }
        }

        public void Hide()
        {
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
            }
        }

        private void SubscribeChannels()
        {
            if (onActionChoiceRequestedChannel != null)
            {
                onActionChoiceRequestedChannel.OnEventRaised.RemoveListener(HandleChoiceRequested);
                onActionChoiceRequestedChannel.OnEventRaised.AddListener(HandleChoiceRequested);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
                onHideOverlaysChannel.OnEventRaised.AddListener(Hide);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
                onHudVisibilityChannel.OnEventRaised.AddListener(HandleHudVisibility);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onActionChoiceRequestedChannel != null) onActionChoiceRequestedChannel.OnEventRaised.RemoveListener(HandleChoiceRequested);
            if (onHideOverlaysChannel != null) onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
            if (onHudVisibilityChannel != null) onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
        }

        private void HandleChoiceRequested(ActionChoiceRequestPayload payload)
        {
            Show(payload.Title);
        }

        private void HandleHudVisibility(HudVisibilityPayload payload)
        {
            if (!payload.Visible)
            {
                Hide();
            }
        }

        private void WireButtons()
        {
            Wire(rockButton, () => Pick(ActionType.Rock));
            Wire(paperButton, () => Pick(ActionType.Paper));
            Wire(scissorsButton, () => Pick(ActionType.Scissors));
            Wire(cancelButton, Cancel);
        }

        private static void Wire(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        private void Pick(ActionType action)
        {
            Hide();
            onActionChoicePickedChannel?.Raise(action);
        }

        private void Cancel()
        {
            Hide();
            onActionChoiceCancelledChannel?.Raise();
        }
    }
}
