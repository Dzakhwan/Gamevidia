using System.Collections;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Urgent 5-second Clash overlay featuring Countdown, Tug-of-War gauge,
    /// live formula breakdown, and Space prompt pulse.
    /// Keeps root GameObject active so event listeners remain subscribed, toggling <see cref="visualRoot"/> instead.
    /// </summary>
    public sealed class ClashOverlayView : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private ClashStartEventChannelSO onClashStartChannel;
        [SerializeField] private ClashUpdateEventChannelSO onClashUpdatedChannel;
        [SerializeField] private ClashFinishedEventChannelSO onClashFinishedChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private GameEventChannelSO onHideClashOverlayChannel;

        [Header("Visual References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private RectTransform panelRect;
        [SerializeField] private Text titleText;
        [SerializeField] private Text countdownText;
        [SerializeField] private Text playerFormulaText;
        [SerializeField] private Text aiScoreText;
        [SerializeField] private Text spacePromptText;
        [SerializeField] private Text clashResultText;

        [Header("Tug-of-War Bar")]
        [SerializeField] private RectTransform playerBarFill;
        [SerializeField] private RectTransform tugMarker;

        private ClashModifiers _playerModifiers;
        private int _aiLevel = 1;
        private Vector2 _panelBasePos;
        private bool _baseCaptured;
        private Coroutine _shakeRoutine;

        public void BindReferences(
            RectTransform panel,
            Text title,
            Text countdown,
            Text playerFormula,
            Text aiScore,
            Text spacePrompt,
            Text resultText,
            RectTransform pBarFill,
            RectTransform marker,
            GameObject rootVisual = null)
        {
            panelRect = panel;
            titleText = title;
            countdownText = countdown;
            playerFormulaText = playerFormula;
            aiScoreText = aiScore;
            spacePromptText = spacePrompt;
            clashResultText = resultText;
            playerBarFill = pBarFill;
            tugMarker = marker;
            if (rootVisual != null) visualRoot = rootVisual;
            CaptureBase();
        }

        public void BindEventChannels(
            ClashStartEventChannelSO clashStartChannel,
            ClashUpdateEventChannelSO clashUpdatedChannel,
            ClashFinishedEventChannelSO clashFinishedChannel,
            GameEventChannelSO hideOverlaysChannel,
            GameEventChannelSO hideClashOverlayChannel)
        {
            UnsubscribeChannels();

            if (clashStartChannel != null) onClashStartChannel = clashStartChannel;
            if (clashUpdatedChannel != null) onClashUpdatedChannel = clashUpdatedChannel;
            if (clashFinishedChannel != null) onClashFinishedChannel = clashFinishedChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;
            if (hideClashOverlayChannel != null) onHideClashOverlayChannel = hideClashOverlayChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void ShowClashStart(
            ActionType matchedAction,
            int playerLevel,
            int aiLevel,
            ClashModifiers playerModifiers,
            ClashModifiers aiModifiers)
        {
            SetVisualActive(true);
            CaptureBase();
            _playerModifiers = playerModifiers ?? new ClashModifiers();
            _aiLevel = Mathf.Max(1, aiLevel);

            if (titleText != null)
            {
                titleText.text = $"CLASH!!  ({matchedAction.ToString().ToUpperInvariant()} Lv.{playerLevel} vs Lv.{_aiLevel})";
            }

            if (clashResultText != null)
            {
                clashResultText.text = string.Empty;
            }

            if (spacePromptText != null)
            {
                spacePromptText.text = "[ MASH SPACE! ]";
                spacePromptText.color = new Color(1f, 0.90f, 0.25f, 1f);
                spacePromptText.transform.localScale = Vector3.one;
            }

            int pInitial = _playerModifiers.FlatBonus + _playerModifiers.ActionLevelFlatBonus;
            int aiInitial = aiModifiers != null ? aiModifiers.FlatBonus + aiModifiers.ActionLevelFlatBonus : 0;
            UpdateClashProgress(5f, 0, _playerModifiers.MaxValidInputs, pInitial, aiInitial, false, false);
        }

        public void UpdateClashProgress(
            float timeRemaining,
            int playerInputs,
            int playerMaxInputs,
            int playerScore,
            int aiScore,
            bool inputAccepted,
            bool inputCapped)
        {
            if (countdownText != null)
            {
                countdownText.text = $"{timeRemaining:0.0}s";
                countdownText.color = timeRemaining <= 1.5f
                    ? new Color(1f, 0.34f, 0.30f, 1f)
                    : Color.white;
            }

            if (playerFormulaText != null && _playerModifiers != null)
            {
                int critCount = _playerModifiers.CritEveryN > 0 ? playerInputs / _playerModifiers.CritEveryN : 0;
                int critPts = critCount * _playerModifiers.CritBonus;
                playerFormulaText.text =
                    $"YOU (Lv.{_playerModifiers.ActionLevel}): {playerInputs} taps ×{_playerModifiers.InputMultiplier}" +
                    $" +{_playerModifiers.FlatBonus} +{_playerModifiers.ActionLevelFlatBonus}lv +{critPts}crit = {playerScore}";
            }

            if (aiScoreText != null)
            {
                aiScoreText.text = $"FOE Lv.{_aiLevel} SCORE: {aiScore}";
            }

            // Tug-of-War ratio: 0.5 = tie, >0.5 = player pushing right, <0.5 = AI pushing left.
            float total = Mathf.Max(1f, playerScore + aiScore);
            float ratio = (playerScore == 0 && aiScore == 0) ? 0.5f : Mathf.Clamp(playerScore / total, 0.08f, 0.92f);

            if (playerBarFill != null)
            {
                playerBarFill.anchorMin = new Vector2(0f, 0f);
                playerBarFill.anchorMax = new Vector2(ratio, 1f);
                playerBarFill.offsetMin = Vector2.zero;
                playerBarFill.offsetMax = Vector2.zero;
            }

            if (tugMarker != null)
            {
                tugMarker.anchorMin = new Vector2(ratio, 0.5f);
                tugMarker.anchorMax = new Vector2(ratio, 0.5f);
                tugMarker.anchoredPosition = Vector2.zero;
            }

            if (inputAccepted)
            {
                TriggerTapJuice();
            }
        }

        public void ShowClashFinished(int playerFinal, int aiFinal, MatchOutcome outcome)
        {
            if (clashResultText != null)
            {
                clashResultText.text = outcome switch
                {
                    MatchOutcome.PlayerWin => $"CLASH WON!  {playerFinal} vs {aiFinal}",
                    MatchOutcome.AIWin => $"CLASH LOST!  {playerFinal} vs {aiFinal}",
                    _ => $"CLASH DRAW!  {playerFinal} vs {aiFinal}"
                };

                clashResultText.color = outcome switch
                {
                    MatchOutcome.PlayerWin => new Color(0.36f, 0.95f, 0.52f, 1f),
                    MatchOutcome.AIWin => new Color(0.98f, 0.36f, 0.36f, 1f),
                    _ => new Color(1f, 0.88f, 0.32f, 1f)
                };
            }

            if (spacePromptText != null)
            {
                spacePromptText.text = "CLASH COMPLETE";
                spacePromptText.transform.localScale = Vector3.one;
            }
        }

        public void Hide()
        {
            if (_shakeRoutine != null)
            {
                StopCoroutine(_shakeRoutine);
                _shakeRoutine = null;
            }
            if (panelRect != null && _baseCaptured) panelRect.anchoredPosition = _panelBasePos;
            SetVisualActive(false);
        }

        private void SetVisualActive(bool active)
        {
            GameObject target = visualRoot != null ? visualRoot : gameObject;
            target.SetActive(active);
        }

        private void SubscribeChannels()
        {
            if (onClashStartChannel != null)
            {
                onClashStartChannel.OnEventRaised.RemoveListener(HandleClashStart);
                onClashStartChannel.OnEventRaised.AddListener(HandleClashStart);
            }

            if (onClashUpdatedChannel != null)
            {
                onClashUpdatedChannel.OnEventRaised.RemoveListener(HandleClashUpdated);
                onClashUpdatedChannel.OnEventRaised.AddListener(HandleClashUpdated);
            }

            if (onClashFinishedChannel != null)
            {
                onClashFinishedChannel.OnEventRaised.RemoveListener(HandleClashFinished);
                onClashFinishedChannel.OnEventRaised.AddListener(HandleClashFinished);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
                onHideOverlaysChannel.OnEventRaised.AddListener(Hide);
            }

            if (onHideClashOverlayChannel != null)
            {
                onHideClashOverlayChannel.OnEventRaised.RemoveListener(Hide);
                onHideClashOverlayChannel.OnEventRaised.AddListener(Hide);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onClashStartChannel != null)
            {
                onClashStartChannel.OnEventRaised.RemoveListener(HandleClashStart);
            }

            if (onClashUpdatedChannel != null)
            {
                onClashUpdatedChannel.OnEventRaised.RemoveListener(HandleClashUpdated);
            }

            if (onClashFinishedChannel != null)
            {
                onClashFinishedChannel.OnEventRaised.RemoveListener(HandleClashFinished);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
            }

            if (onHideClashOverlayChannel != null)
            {
                onHideClashOverlayChannel.OnEventRaised.RemoveListener(Hide);
            }
        }

        private void HandleClashStart(ClashStartPayload payload)
        {
            ShowClashStart(
                payload.MatchedAction,
                payload.PlayerLevel,
                payload.AiLevel,
                payload.PlayerModifiers,
                payload.AiModifiers);
        }

        private void HandleClashUpdated(ClashUpdateData data)
        {
            bool isVisible = visualRoot != null ? visualRoot.activeSelf : gameObject.activeSelf;
            if (!isVisible) return;

            UpdateClashProgress(
                data.TimeRemaining,
                data.PlayerInputs,
                data.PlayerMaxInputs,
                data.PlayerScore,
                data.AiScore,
                data.InputAccepted,
                data.InputCapped);
        }

        private void HandleClashFinished(ClashFinishedPayload payload)
        {
            ShowClashFinished(payload.PlayerFinalScore, payload.AiFinalScore, payload.Outcome);
        }

        private void CaptureBase()
        {
            if (_baseCaptured || panelRect == null) return;
            _panelBasePos = panelRect.anchoredPosition;
            _baseCaptured = true;
        }

        private void TriggerTapJuice()
        {
            if (!gameObject.activeInHierarchy) return;
            if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
            _shakeRoutine = StartCoroutine(TapPulseAndShakeRoutine());
        }

        private IEnumerator TapPulseAndShakeRoutine()
        {
            if (spacePromptText != null) spacePromptText.transform.localScale = new Vector3(1.16f, 1.16f, 1f);
            if (panelRect != null) panelRect.anchoredPosition = _panelBasePos + (Random.insideUnitCircle * 6f);
            yield return new WaitForSeconds(0.05f);
            if (spacePromptText != null) spacePromptText.transform.localScale = Vector3.one;
            if (panelRect != null) panelRect.anchoredPosition = _panelBasePos;
        }
    }
}
