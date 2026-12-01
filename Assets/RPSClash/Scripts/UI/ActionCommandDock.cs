using System;
using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RPSClash.UI
{
    [Serializable]
    public sealed class ActionChosenEvent : UnityEvent<ActionType> { }

    /// <summary>
    /// Bottom Pokemon-style Command & Dialogue Dock:
    /// Left: RPG dialogue/battle log box; Right: 3 evolving Action Cards (Rock/Paper/Scissors).
    /// Keyboard shortcuts (1/2/3, A/S/D) are driven via PlayerInput (Invoke Unity Events).
    /// </summary>
    public sealed class ActionCommandDock : MonoBehaviour
    {
        [Header("Local Events")]
        [SerializeField] private ActionChosenEvent onActionChosen = new ActionChosenEvent();

        [Header("Event Channels")]
        [SerializeField] private ActionSelectedEventChannelSO onActionSelectedChannel;
        [SerializeField] private DialogueEventChannelSO onDialogueChannel;
        [SerializeField] private StageSetupEventChannelSO onStageSetupChannel;
        [SerializeField] private ArenaHudRefreshEventChannelSO onArenaHudRefreshChannel;
        [SerializeField] private GameEventChannelSO onPlayerSelectingChannel;

        public ActionChosenEvent OnActionChosen => onActionChosen;

        [Header("Dialogue Box")]
        [SerializeField] private Text dialogueSpeakerText;
        [SerializeField] private Text dialogueBodyText;

        [Header("Action Card Buttons")]
        [SerializeField] private Button rockButton;
        [SerializeField] private Image rockFrameImage;
        [SerializeField] private Image rockIconImage;
        [SerializeField] private Text rockLevelText;

        [SerializeField] private Button paperButton;
        [SerializeField] private Image paperFrameImage;
        [SerializeField] private Image paperIconImage;
        [SerializeField] private Text paperLevelText;

        [SerializeField] private Button scissorsButton;
        [SerializeField] private Image scissorsFrameImage;
        [SerializeField] private Image scissorsIconImage;
        [SerializeField] private Text scissorsLevelText;

        private bool _inputEnabled;
        private ActionSet _cachedActions;
        private Coroutine _typewriterRoutine;
        private float _lv3PulseTimer;

        public void BindReferences(
            Text speakerLbl,
            Text bodyLbl,
            Button rockBtn, Image rockFrame, Image rockIcon, Text rockLvl,
            Button paperBtn, Image paperFrame, Image paperIcon, Text paperLvl,
            Button scissorsBtn, Image scissorsFrame, Image scissorsIcon, Text scissorsLvl)
        {
            dialogueSpeakerText = speakerLbl;
            dialogueBodyText = bodyLbl;

            rockButton = rockBtn;
            rockFrameImage = rockFrame;
            rockIconImage = rockIcon;
            rockLevelText = rockLvl;

            paperButton = paperBtn;
            paperFrameImage = paperFrame;
            paperIconImage = paperIcon;
            paperLevelText = paperLvl;

            scissorsButton = scissorsBtn;
            scissorsFrameImage = scissorsFrame;
            scissorsIconImage = scissorsIcon;
            scissorsLevelText = scissorsLvl;

            WireButtonListeners();
        }

        public void BindEventChannels(
            ActionSelectedEventChannelSO actionSelectedChannel,
            DialogueEventChannelSO dialogueChannel,
            StageSetupEventChannelSO stageSetupChannel,
            ArenaHudRefreshEventChannelSO arenaHudRefreshChannel,
            GameEventChannelSO playerSelectingChannel)
        {
            UnsubscribeChannels();

            if (actionSelectedChannel != null) onActionSelectedChannel = actionSelectedChannel;
            if (dialogueChannel != null) onDialogueChannel = dialogueChannel;
            if (stageSetupChannel != null) onStageSetupChannel = stageSetupChannel;
            if (arenaHudRefreshChannel != null) onArenaHudRefreshChannel = arenaHudRefreshChannel;
            if (playerSelectingChannel != null) onPlayerSelectingChannel = playerSelectingChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            WireButtonListeners();
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        private void Update()
        {
            PulseMaxLevelCards();
        }

        /// <summary>
        /// Target for PlayerInput (Invoke Unity Events) on the ChooseRock action.
        /// </summary>
        public void OnRockInput(InputAction.CallbackContext context)
        {
            if (!context.performed) return;
            Choose(ActionType.Rock);
        }

        /// <summary>
        /// Target for PlayerInput (Invoke Unity Events) on the ChoosePaper action.
        /// </summary>
        public void OnPaperInput(InputAction.CallbackContext context)
        {
            if (!context.performed) return;
            Choose(ActionType.Paper);
        }

        /// <summary>
        /// Target for PlayerInput (Invoke Unity Events) on the ChooseScissors action.
        /// </summary>
        public void OnScissorsInput(InputAction.CallbackContext context)
        {
            if (!context.performed) return;
            Choose(ActionType.Scissors);
        }

        /// <summary>
        /// Target for GameEventListener on OnStageFinished.asset.
        /// </summary>
        public void DisableInput()
        {
            SetInputEnabled(false);
        }

        public void SetDialogue(string speaker, string message, bool typewriter = true)
        {
            if (dialogueSpeakerText != null)
            {
                dialogueSpeakerText.text = string.IsNullOrEmpty(speaker) ? "BATTLE LOG" : speaker.ToUpperInvariant();
            }

            if (dialogueBodyText == null)
            {
                return;
            }

            if (_typewriterRoutine != null)
            {
                StopCoroutine(_typewriterRoutine);
                _typewriterRoutine = null;
            }

            if (!typewriter || !gameObject.activeInHierarchy)
            {
                dialogueBodyText.text = message ?? string.Empty;
                return;
            }

            _typewriterRoutine = StartCoroutine(TypewriterRoutine(message ?? string.Empty));
        }

        public void RefreshActionCards(ActionSet actions, ActionVisualSetSO visualSet)
        {
            _cachedActions = actions;
            if (actions == null) return;

            ApplyCardVisual(ActionType.Rock, actions.RockLevel, rockFrameImage, rockIconImage, rockLevelText, visualSet);
            ApplyCardVisual(ActionType.Paper, actions.PaperLevel, paperFrameImage, paperIconImage, paperLevelText, visualSet);
            ApplyCardVisual(ActionType.Scissors, actions.ScissorsLevel, scissorsFrameImage, scissorsIconImage, scissorsLevelText, visualSet);
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (rockButton != null) rockButton.interactable = enabled;
            if (paperButton != null) paperButton.interactable = enabled;
            if (scissorsButton != null) scissorsButton.interactable = enabled;
        }

        private void SubscribeChannels()
        {
            if (onDialogueChannel != null)
            {
                onDialogueChannel.OnEventRaised.RemoveListener(HandleDialogue);
                onDialogueChannel.OnEventRaised.AddListener(HandleDialogue);
            }

            if (onStageSetupChannel != null)
            {
                onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
                onStageSetupChannel.OnEventRaised.AddListener(HandleStageSetup);
            }

            if (onArenaHudRefreshChannel != null)
            {
                onArenaHudRefreshChannel.OnEventRaised.RemoveListener(HandleArenaHudRefresh);
                onArenaHudRefreshChannel.OnEventRaised.AddListener(HandleArenaHudRefresh);
            }

            if (onPlayerSelectingChannel != null)
            {
                onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
                onPlayerSelectingChannel.OnEventRaised.AddListener(HandlePlayerSelecting);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onDialogueChannel != null)
            {
                onDialogueChannel.OnEventRaised.RemoveListener(HandleDialogue);
            }

            if (onStageSetupChannel != null)
            {
                onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
            }

            if (onArenaHudRefreshChannel != null)
            {
                onArenaHudRefreshChannel.OnEventRaised.RemoveListener(HandleArenaHudRefresh);
            }

            if (onPlayerSelectingChannel != null)
            {
                onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
            }
        }

        private void HandleDialogue(DialoguePayload payload)
        {
            SetDialogue(payload.Speaker, payload.Message, payload.Typewriter);
        }

        private void HandleStageSetup(StageSetupPayload payload)
        {
            SetInputEnabled(false);
            RefreshActionCards(payload.PlayerActions, payload.ActionVisualSet);
            if (payload.Opponent != null)
            {
                SetDialogue(payload.Opponent.opponentName, payload.Opponent.introDialogue);
            }
        }

        private void HandleArenaHudRefresh(ArenaHudRefreshPayload payload)
        {
            RefreshActionCards(payload.PlayerActions, payload.ActionVisualSet);
        }

        private void HandlePlayerSelecting()
        {
            SetInputEnabled(true);
        }

        private void WireButtonListeners()
        {
            if (rockButton != null)
            {
                rockButton.onClick.RemoveAllListeners();
                rockButton.onClick.AddListener(() => Choose(ActionType.Rock));
            }

            if (paperButton != null)
            {
                paperButton.onClick.RemoveAllListeners();
                paperButton.onClick.AddListener(() => Choose(ActionType.Paper));
            }

            if (scissorsButton != null)
            {
                scissorsButton.onClick.RemoveAllListeners();
                scissorsButton.onClick.AddListener(() => Choose(ActionType.Scissors));
            }
        }

        private void Choose(ActionType action)
        {
            if (!_inputEnabled) return;
            SetInputEnabled(false);
            onActionChosen?.Invoke(action);
            if (onActionSelectedChannel != null)
            {
                onActionSelectedChannel.Raise(action);
            }
        }

        private static void ApplyCardVisual(
            ActionType action,
            int level,
            Image frame,
            Image icon,
            Text levelText,
            ActionVisualSetSO visualSet)
        {
            Color lvColor = visualSet != null
                ? visualSet.GetFrameColor(level)
                : GetDefaultLevelColor(level);

            if (frame != null)
            {
                frame.color = lvColor;
            }

            if (icon != null && visualSet != null)
            {
                Sprite s = visualSet.GetSprite(action, level);
                if (s != null) icon.sprite = s;
            }

            if (levelText != null)
            {
                string stars = level == 3 ? "★★★ MAX" : level == 2 ? "★★" : "★";
                levelText.text = $"Lv.{level} {stars}";
                levelText.color = level >= 3
                    ? new Color(1f, 0.90f, 0.42f, 1f)
                    : level == 2
                        ? new Color(0.75f, 0.92f, 1f, 1f)
                        : new Color(0.86f, 0.88f, 0.92f, 1f);
            }
        }

        private void PulseMaxLevelCards()
        {
            if (_cachedActions == null) return;
            _lv3PulseTimer += Time.deltaTime * 4f;
            float pulse = 1f + Mathf.Sin(_lv3PulseTimer) * 0.03f;

            SetScaleIfLv3(rockButton, _cachedActions.RockLevel, pulse);
            SetScaleIfLv3(paperButton, _cachedActions.PaperLevel, pulse);
            SetScaleIfLv3(scissorsButton, _cachedActions.ScissorsLevel, pulse);
        }

        private static void SetScaleIfLv3(Button btn, int level, float pulse)
        {
            if (btn == null) return;
            btn.transform.localScale = level >= 3 ? new Vector3(pulse, pulse, 1f) : Vector3.one;
        }

        private static Color GetDefaultLevelColor(int level)
        {
            if (level >= 3) return new Color(0.82f, 0.56f, 0.14f, 1f);
            if (level == 2) return new Color(0.18f, 0.48f, 0.78f, 1f);
            return new Color(0.20f, 0.24f, 0.31f, 1f);
        }

        private IEnumerator TypewriterRoutine(string fullText)
        {
            dialogueBodyText.text = string.Empty;
            const float charDelay = 0.014f;
            for (int i = 0; i < fullText.Length; i++)
            {
                dialogueBodyText.text = fullText.Substring(0, i + 1);
                yield return new WaitForSeconds(charDelay);
            }
            _typewriterRoutine = null;
        }
    }
}
