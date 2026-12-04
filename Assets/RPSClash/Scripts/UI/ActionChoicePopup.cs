using RPSClash.Data;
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

        [Header("Hand Visuals")]
        [SerializeField] private ActionVisualSetSO actionVisualSet;
        [SerializeField] private Image rockIconImage;
        [SerializeField] private Image paperIconImage;
        [SerializeField] private Image scissorsIconImage;

        public bool IsOpen => visualRoot != null && visualRoot.activeSelf;

        private void Awake()
        {
            WireButtons();
            ApplyActionIcons();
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
            ApplyActionIcons();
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

        private void ApplyActionIcons()
        {
            ApplyActionIcon(rockIconImage, ActionType.Rock);
            ApplyActionIcon(paperIconImage, ActionType.Paper);
            ApplyActionIcon(scissorsIconImage, ActionType.Scissors);
        }

        private void ApplyActionIcon(Image iconImg, ActionType action)
        {
            if (iconImg == null) return;
            Sprite sprite = actionVisualSet != null ? actionVisualSet.GetSprite(action, 1) : null;
            iconImg.sprite = sprite;
            iconImg.type = Image.Type.Simple;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.gameObject.SetActive(sprite != null);
        }
    }
}
