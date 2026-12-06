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

        [Header("VS Clash Art (@2x)")]
        [SerializeField] private Sprite vsBackgroundSprite;
        [SerializeField] private Sprite vsTextSprite;
        [SerializeField] private Sprite vsBoxTextSprite;
        [SerializeField] private Sprite vsPanelBlueSprite;
        [SerializeField] private Sprite vsBarChallengerSprite;
        [SerializeField] private Sprite vsBarEnemySprite;

        private GameObject _vsBgObj;
        private GameObject _vsEmblemObj;

        private ClashModifiers _playerModifiers;
        private int _aiLevel = 1;
        private Vector2 _panelBasePos;
        private bool _baseCaptured;
        private bool _jojoStyled;
        private Coroutine _shakeRoutine;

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
            ApplyJojoStyle();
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
                spacePromptText.text = "[ ORA ORA!! MASH SPACE! ]";
                spacePromptText.color = new Color(1f, 0.88f, 0.18f, 1f);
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
                playerFormulaText.text = $"YOU (Lv.{_playerModifiers.ActionLevel}): {playerScore}";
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

        private void ApplyJojoStyle()
        {
            if (_jojoStyled) return;
            _jojoStyled = true;

            if (vsBackgroundSprite != null && visualRoot != null && _vsBgObj == null)
            {
                _vsBgObj = new GameObject("VS_Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _vsBgObj.transform.SetParent(visualRoot.transform, false);
                _vsBgObj.transform.SetAsFirstSibling();
                var bgRect = _vsBgObj.GetComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.offsetMin = Vector2.zero;
                bgRect.offsetMax = Vector2.zero;
                var bgImg = _vsBgObj.GetComponent<Image>();
                bgImg.sprite = vsBackgroundSprite;
                bgImg.preserveAspect = false;
                bgImg.raycastTarget = false;
            }

            if (vsTextSprite != null && visualRoot != null && _vsEmblemObj == null)
            {
                _vsEmblemObj = new GameObject("VS_Emblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _vsEmblemObj.transform.SetParent(visualRoot.transform, false);
                var vsRect = _vsEmblemObj.GetComponent<RectTransform>();
                vsRect.anchorMin = new Vector2(0.5f, 0.5f);
                vsRect.anchorMax = new Vector2(0.5f, 0.5f);
                vsRect.anchoredPosition = new Vector2(0f, 18f);
                vsRect.sizeDelta = new Vector2(220f, 220f);
                var vsImg = _vsEmblemObj.GetComponent<Image>();
                vsImg.sprite = vsTextSprite;
                vsImg.preserveAspect = true;
                vsImg.raycastTarget = false;
            }

            if (titleText != null && vsBoxTextSprite != null)
            {
                var boxBg = titleText.transform.parent != null ? titleText.transform.parent.GetComponent<Image>() : null;
                if (boxBg != null && boxBg.gameObject != visualRoot && (panelRect == null || boxBg.gameObject != panelRect.gameObject))
                {
                    boxBg.sprite = vsBoxTextSprite;
                    boxBg.color = Color.white;
                }
            }

            if (panelRect != null)
            {
                Image bg = panelRect.GetComponent<Image>();
                if (bg != null)
                {
                    if (vsPanelBlueSprite != null)
                    {
                        bg.sprite = vsPanelBlueSprite;
                        bg.type = Image.Type.Simple;
                        bg.preserveAspect = true;
                        bg.color = Color.white;
                    }
                    else
                    {
                        bg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                        bg.type = Image.Type.Simple;
                        bg.color = new Color(0.11f, 0.07f, 0.19f, 0.96f);
                    }
                }
                panelRect.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            }

            if (playerBarFill != null)
            {
                Image pImg = playerBarFill.GetComponent<Image>();
                if (pImg != null && vsBarChallengerSprite != null)
                {
                    pImg.sprite = vsBarChallengerSprite;
                    pImg.type = Image.Type.Simple;
                    pImg.color = Color.white;
                }
            }

            EnsureTextFx(titleText, new Color(1f, 0.18f, 0.72f, 0.9f));
            EnsureTextFx(countdownText, new Color(0.20f, 0.92f, 1f, 0.9f));
            EnsureTextFx(spacePromptText, new Color(0.55f, 0.12f, 0.85f, 0.95f));
            EnsureTextFx(clashResultText, new Color(0.05f, 0.04f, 0.08f, 1f));
        }

        private static void EnsureTextFx(Text txt, Color shadowColor)
        {
            if (txt == null) return;
            txt.fontStyle = FontStyle.BoldAndItalic;
            var ol = txt.GetComponent<Outline>() ?? txt.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.04f, 0.02f, 0.06f, 1f);
            ol.effectDistance = new Vector2(2.5f, -2.5f);
            Shadow sh = null;
            foreach (Shadow s in txt.GetComponents<Shadow>())
            {
                if (!(s is Outline)) { sh = s; break; }
            }
            if (sh == null) sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = shadowColor;
            sh.effectDistance = new Vector2(4f, -3f);
        }

        private IEnumerator TapPulseAndShakeRoutine()
        {
            if (spacePromptText != null) spacePromptText.transform.localScale = new Vector3(1.26f, 1.26f, 1f);
            if (vsBackgroundSprite != null && visualRoot != null && _vsBgObj == null)
            {
                _vsBgObj = new GameObject("VS_Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _vsBgObj.transform.SetParent(visualRoot.transform, false);
                _vsBgObj.transform.SetAsFirstSibling();
                var bgRect = _vsBgObj.GetComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.offsetMin = Vector2.zero;
                bgRect.offsetMax = Vector2.zero;
                var bgImg = _vsBgObj.GetComponent<Image>();
                bgImg.sprite = vsBackgroundSprite;
                bgImg.preserveAspect = false;
                bgImg.raycastTarget = false;
            }

            if (vsTextSprite != null && visualRoot != null && _vsEmblemObj == null)
            {
                _vsEmblemObj = new GameObject("VS_Emblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _vsEmblemObj.transform.SetParent(visualRoot.transform, false);
                var vsRect = _vsEmblemObj.GetComponent<RectTransform>();
                vsRect.anchorMin = new Vector2(0.5f, 0.5f);
                vsRect.anchorMax = new Vector2(0.5f, 0.5f);
                vsRect.anchoredPosition = new Vector2(0f, 18f);
                vsRect.sizeDelta = new Vector2(220f, 220f);
                var vsImg = _vsEmblemObj.GetComponent<Image>();
                vsImg.sprite = vsTextSprite;
                vsImg.preserveAspect = true;
                vsImg.raycastTarget = false;
            }

            if (titleText != null && vsBoxTextSprite != null)
            {
                var boxBg = titleText.transform.parent != null ? titleText.transform.parent.GetComponent<Image>() : null;
                if (boxBg != null && boxBg.gameObject != visualRoot && (panelRect == null || boxBg.gameObject != panelRect.gameObject))
                {
                    boxBg.sprite = vsBoxTextSprite;
                    boxBg.color = Color.white;
                }
            }

            if (panelRect != null)
            {
                panelRect.anchoredPosition = _panelBasePos + (Random.insideUnitCircle * 12f);
                panelRect.localRotation = Quaternion.Euler(0f, 0f, -1.5f + Random.Range(-2.5f, 2.5f));
            }
            yield return new WaitForSeconds(0.055f);
            if (spacePromptText != null) spacePromptText.transform.localScale = Vector3.one;
            if (vsBackgroundSprite != null && visualRoot != null && _vsBgObj == null)
            {
                _vsBgObj = new GameObject("VS_Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _vsBgObj.transform.SetParent(visualRoot.transform, false);
                _vsBgObj.transform.SetAsFirstSibling();
                var bgRect = _vsBgObj.GetComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.offsetMin = Vector2.zero;
                bgRect.offsetMax = Vector2.zero;
                var bgImg = _vsBgObj.GetComponent<Image>();
                bgImg.sprite = vsBackgroundSprite;
                bgImg.preserveAspect = false;
                bgImg.raycastTarget = false;
            }

            if (vsTextSprite != null && visualRoot != null && _vsEmblemObj == null)
            {
                _vsEmblemObj = new GameObject("VS_Emblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _vsEmblemObj.transform.SetParent(visualRoot.transform, false);
                var vsRect = _vsEmblemObj.GetComponent<RectTransform>();
                vsRect.anchorMin = new Vector2(0.5f, 0.5f);
                vsRect.anchorMax = new Vector2(0.5f, 0.5f);
                vsRect.anchoredPosition = new Vector2(0f, 18f);
                vsRect.sizeDelta = new Vector2(220f, 220f);
                var vsImg = _vsEmblemObj.GetComponent<Image>();
                vsImg.sprite = vsTextSprite;
                vsImg.preserveAspect = true;
                vsImg.raycastTarget = false;
            }

            if (titleText != null && vsBoxTextSprite != null)
            {
                var boxBg = titleText.transform.parent != null ? titleText.transform.parent.GetComponent<Image>() : null;
                if (boxBg != null && boxBg.gameObject != visualRoot && (panelRect == null || boxBg.gameObject != panelRect.gameObject))
                {
                    boxBg.sprite = vsBoxTextSprite;
                    boxBg.color = Color.white;
                }
            }

            if (panelRect != null)
            {
                panelRect.anchoredPosition = _panelBasePos;
                panelRect.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            }
        }
    }
}
