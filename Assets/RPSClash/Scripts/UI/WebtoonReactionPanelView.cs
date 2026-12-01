using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Displays asymmetric Webtoon/Manhwa-style comic reaction side panels
    /// right after the RPS semantic action animation (<see cref="ReactionCinematicPhase.OutcomeReaction"/>),
    /// then slides them off-screen before the Winner Zoom-In phase.
    /// Keeps root GameObject active so Event Channel listeners stay subscribed; toggles <see cref="visualRoot"/> instead.
    /// </summary>
    public sealed class WebtoonReactionPanelView : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private ReactionCinematicEventChannelSO onReactionCinematicChannel;
        [SerializeField] private StageSetupEventChannelSO onStageSetupChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;

        [Header("Visual Root")]
        [SerializeField] private GameObject visualRoot;

        [Header("Left Panel (Player)")]
        [SerializeField] private RectTransform leftPanelRect;
        [SerializeField] private Image leftFillImage;
        [SerializeField] private Image leftBorderImage;
        [SerializeField] private Image leftPortraitImage;
        [SerializeField] private Text leftPortraitFallbackText;
        [SerializeField] private Text leftSpeakerText;
        [SerializeField] private Text leftDialogueText;
        [SerializeField] private RectTransform leftSfxRect;
        [SerializeField] private Image leftSfxBg;
        [SerializeField] private Text leftSfxText;

        [Header("Right Panel (Opponent)")]
        [SerializeField] private RectTransform rightPanelRect;
        [SerializeField] private Image rightFillImage;
        [SerializeField] private Image rightBorderImage;
        [SerializeField] private Image rightPortraitImage;
        [SerializeField] private Text rightPortraitFallbackText;
        [SerializeField] private Text rightSpeakerText;
        [SerializeField] private Text rightDialogueText;
        [SerializeField] private RectTransform rightSfxRect;
        [SerializeField] private Image rightSfxBg;
        [SerializeField] private Text rightSfxText;

        private OpponentProfileSO _currentOpponent;
        private Vector2 _leftRestPos;
        private Vector2 _rightRestPos;
        private bool _restCaptured;
        private Coroutine _animRoutine;

        public void BindReferences(
            GameObject rootVisual,
            RectTransform lPanelRect,
            Image lFillImg,
            Image lBorderImg,
            Image lPortraitImg,
            Text lSpeakerTxt,
            Text lDialogueTxt,
            RectTransform lSfxRect,
            Image lSfxBgImg,
            Text lSfxTxt,
            RectTransform rPanelRect,
            Image rFillImg,
            Image rBorderImg,
            Image rPortraitImg,
            Text rSpeakerTxt,
            Text rDialogueTxt,
            RectTransform rSfxRect,
            Image rSfxBgImg,
            Text rSfxTxt,
            Text lPortraitFallbackTxt = null,
            Text rPortraitFallbackTxt = null)
        {
            visualRoot = rootVisual;
            leftPanelRect = lPanelRect;
            leftFillImage = lFillImg;
            leftBorderImage = lBorderImg;
            leftPortraitImage = lPortraitImg;
            leftPortraitFallbackText = lPortraitFallbackTxt;
            leftSpeakerText = lSpeakerTxt;
            leftDialogueText = lDialogueTxt;
            leftSfxRect = lSfxRect;
            leftSfxBg = lSfxBgImg;
            leftSfxText = lSfxTxt;

            rightPanelRect = rPanelRect;
            rightFillImage = rFillImg;
            rightBorderImage = rBorderImg;
            rightPortraitImage = rPortraitImg;
            rightPortraitFallbackText = rPortraitFallbackTxt;
            rightSpeakerText = rSpeakerTxt;
            rightDialogueText = rDialogueTxt;
            rightSfxRect = rSfxRect;
            rightSfxBg = rSfxBgImg;
            rightSfxText = rSfxTxt;

            CaptureRestPositions();
            EnsureProceduralSprites();
            HideImmediate();
        }

        public void BindEventChannels(
            ReactionCinematicEventChannelSO reactionChannel,
            StageSetupEventChannelSO stageSetupChannel,
            GameEventChannelSO hideOverlaysChannel)
        {
            UnsubscribeChannels();

            if (reactionChannel != null) onReactionCinematicChannel = reactionChannel;
            if (stageSetupChannel != null) onStageSetupChannel = stageSetupChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            CaptureRestPositions();
            EnsureProceduralSprites();
            HideImmediate();
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void ShowOutcomePanels(ReactionCinematicPayload payload)
        {
            CaptureRestPositions();
            EnsureProceduralSprites();
            SetVisualActive(true);

            string foeName = _currentOpponent != null ? _currentOpponent.opponentName.ToUpperInvariant() : "OPPONENT";
            Color foeTheme = _currentOpponent != null ? _currentOpponent.themeColor : new Color(0.82f, 0.28f, 0.28f, 1f);

            float leftTargetScale = 0.96f;
            float rightTargetScale = 0.96f;
            float leftTiltZ = -2f;
            float rightTiltZ = 2f;
            bool leftShake = false;
            bool rightShake = false;
            bool leftWinnerPriority = false;
            bool rightWinnerPriority = false;

            if (payload.GuardTriggered)
            {
                leftTargetScale = 1.07f;
                rightTargetScale = 0.88f;
                leftTiltZ = -3f;
                rightTiltZ = 6f;
                rightShake = true;
                leftWinnerPriority = true;

                ApplyLeftPanelVisual(
                    new Color(0.10f, 0.56f, 0.78f, 1f),
                    new Color(0.24f, 0.80f, 0.98f, 1f),
                    "CHALLENGER",
                    "BLOCKED!",
                    "GUARD!!",
                    new Color(1f, 0.85f, 0.20f, 1f),
                    "[GUARD]",
                    new Color(0.08f, 0.10f, 0.14f, 1f));

                ApplyRightPanelVisual(
                    new Color(0.42f, 0.30f, 0.14f, 1f),
                    NpcExpression.Surprised,
                    foeTheme,
                    foeName,
                    "WHAT?!",
                    "HUH?!",
                    new Color(1f, 0.58f, 0.20f, 1f),
                    "[SHOCK]",
                    new Color(0.08f, 0.10f, 0.14f, 1f));
            }
            else if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                leftTargetScale = 1.08f;
                rightTargetScale = 0.88f;
                leftTiltZ = -3f;
                rightTiltZ = 6.5f;
                rightShake = true;
                leftWinnerPriority = true;

                ApplyLeftPanelVisual(
                    new Color(0.12f, 0.60f, 0.36f, 1f),
                    new Color(0.24f, 0.62f, 0.92f, 1f),
                    "CHALLENGER",
                    payload.IsReversed ? "FLIPPED IT!" : "GOTCHA!",
                    "BAM!!",
                    new Color(1f, 0.85f, 0.20f, 1f),
                    "[WIN!]",
                    new Color(0.08f, 0.10f, 0.14f, 1f));

                ApplyRightPanelVisual(
                    new Color(0.46f, 0.14f, 0.24f, 1f),
                    NpcExpression.Angry,
                    foeTheme,
                    foeName,
                    "NO WAY!!",
                    "GHHK!!",
                    new Color(0.95f, 0.30f, 0.24f, 1f),
                    "[OUCH!]",
                    Color.white);
            }
            else if (payload.Outcome == MatchOutcome.AIWin)
            {
                leftTargetScale = 0.88f;
                rightTargetScale = 1.08f;
                leftTiltZ = -6.5f;
                rightTiltZ = 3f;
                leftShake = true;
                rightWinnerPriority = true;

                ApplyLeftPanelVisual(
                    new Color(0.46f, 0.14f, 0.22f, 1f),
                    new Color(0.68f, 0.26f, 0.30f, 1f),
                    "CHALLENGER",
                    "UH OH!!",
                    "OUCH!!",
                    new Color(0.95f, 0.30f, 0.24f, 1f),
                    "[HIT!]",
                    Color.white);

                Color winFill = Color.Lerp(foeTheme, new Color(0.14f, 0.18f, 0.28f, 1f), 0.38f);
                ApplyRightPanelVisual(
                    winFill,
                    NpcExpression.Happy,
                    foeTheme,
                    foeName,
                    payload.IsReversed ? "REVERSED!" : "TOO EASY!",
                    "HEH!!",
                    new Color(1f, 0.85f, 0.20f, 1f),
                    "[SMUG!]",
                    new Color(0.08f, 0.10f, 0.14f, 1f));
            }
            else
            {
                ApplyLeftPanelVisual(
                    new Color(0.24f, 0.34f, 0.48f, 1f),
                    new Color(0.24f, 0.62f, 0.92f, 1f),
                    "CHALLENGER",
                    "EVEN!",
                    "CLANK!",
                    new Color(0.95f, 0.78f, 0.26f, 1f),
                    "[EVEN]",
                    new Color(0.08f, 0.10f, 0.14f, 1f));

                ApplyRightPanelVisual(
                    new Color(0.32f, 0.30f, 0.44f, 1f),
                    NpcExpression.Confident,
                    foeTheme,
                    foeName,
                    "NOT BAD!",
                    "EVEN!",
                    new Color(0.95f, 0.78f, 0.26f, 1f),
                    "[HMM]",
                    new Color(0.08f, 0.10f, 0.14f, 1f));
            }

            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            if (gameObject.activeInHierarchy)
            {
                _animRoutine = StartCoroutine(PlaySlamInRoutine(
                    leftTargetScale,
                    rightTargetScale,
                    leftTiltZ,
                    rightTiltZ,
                    leftShake,
                    rightShake,
                    leftWinnerPriority,
                    rightWinnerPriority));
            }
        }

        public void SlideOutAndHide(float duration = 0.18f)
        {
            if (visualRoot != null && !visualRoot.activeSelf) return;

            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            if (!gameObject.activeInHierarchy || duration <= 0.01f)
            {
                HideImmediate();
                return;
            }

            _animRoutine = StartCoroutine(PlaySlideOutRoutine(duration));
        }

        public void HideImmediate()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            SetVisualActive(false);
        }

        private void SetVisualActive(bool active)
        {
            GameObject target = visualRoot != null ? visualRoot : gameObject;
            target.SetActive(active);
        }

        private void SubscribeChannels()
        {
            if (onReactionCinematicChannel != null)
            {
                onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReactionCinematic);
                onReactionCinematicChannel.OnEventRaised.AddListener(HandleReactionCinematic);
            }

            if (onStageSetupChannel != null)
            {
                onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
                onStageSetupChannel.OnEventRaised.AddListener(HandleStageSetup);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(HideImmediate);
                onHideOverlaysChannel.OnEventRaised.AddListener(HideImmediate);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onReactionCinematicChannel != null)
            {
                onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReactionCinematic);
            }

            if (onStageSetupChannel != null)
            {
                onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(HideImmediate);
            }
        }

        private void HandleStageSetup(StageSetupPayload payload)
        {
            _currentOpponent = payload.Opponent;
            HideImmediate();
        }

        private void HandleReactionCinematic(ReactionCinematicPayload payload)
        {
            if (payload.Phase == ReactionCinematicPhase.OutcomeReaction)
            {
                ShowOutcomePanels(payload);
            }
            else if (payload.Phase == ReactionCinematicPhase.WinnerZoom
                || payload.Phase == ReactionCinematicPhase.Reset
                || payload.Phase == ReactionCinematicPhase.SemanticAction)
            {
                SlideOutAndHide(0.18f);
            }
        }

        private void CaptureRestPositions()
        {
            if (_restCaptured) return;
            if (leftPanelRect != null) _leftRestPos = leftPanelRect.anchoredPosition;
            if (rightPanelRect != null) _rightRestPos = rightPanelRect.anchoredPosition;
            if (leftPanelRect != null || rightPanelRect != null) _restCaptured = true;
        }

        private void EnsureProceduralSprites()
        {
            if (leftFillImage != null && leftFillImage.sprite == null)
            {
                leftFillImage.sprite = UiFontHelper.GetWebtoonPanelLeftFillSprite();
                leftFillImage.type = Image.Type.Simple;
            }
            if (leftBorderImage != null && leftBorderImage.sprite == null)
            {
                leftBorderImage.sprite = UiFontHelper.GetWebtoonPanelLeftBorderSprite();
                leftBorderImage.type = Image.Type.Simple;
            }
            if (rightFillImage != null && rightFillImage.sprite == null)
            {
                rightFillImage.sprite = UiFontHelper.GetWebtoonPanelRightFillSprite();
                rightFillImage.type = Image.Type.Simple;
            }
            if (rightBorderImage != null && rightBorderImage.sprite == null)
            {
                rightBorderImage.sprite = UiFontHelper.GetWebtoonPanelRightBorderSprite();
                rightBorderImage.type = Image.Type.Simple;
            }

            EnsureRoundedSliced(leftPortraitImage);
            if (rightPortraitImage != null && rightPortraitImage.sprite == null) EnsureRoundedSliced(rightPortraitImage);
            EnsureRoundedSliced(leftSfxBg);
            EnsureRoundedSliced(rightSfxBg);
        }

        private static void EnsureRoundedSliced(Image img)
        {
            if (img == null || img.sprite != null) return;
            Sprite rounded = UiFontHelper.GetRoundedRectSprite();
            img.sprite = rounded;
            img.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        private void ApplyLeftPanelVisual(
            Color fillColor,
            Color portraitColor,
            string speaker,
            string dialogue,
            string sfxLabel,
            Color sfxColor,
            string portraitFallbackTag,
            Color sfxTextColor)
        {
            if (leftFillImage != null) leftFillImage.color = fillColor;
            if (leftPortraitImage != null)
            {
                EnsureRoundedSliced(leftPortraitImage);
                leftPortraitImage.color = portraitColor;
            }
            if (leftPortraitFallbackText != null) leftPortraitFallbackText.text = $"PLAYER\n{portraitFallbackTag}";
            if (leftSpeakerText != null) leftSpeakerText.text = speaker;
            if (leftDialogueText != null) leftDialogueText.text = dialogue;
            if (leftSfxBg != null) leftSfxBg.color = sfxColor;
            if (leftSfxText != null)
            {
                leftSfxText.text = sfxLabel;
                leftSfxText.color = sfxTextColor;
            }
        }

        private void ApplyRightPanelVisual(
            Color fillColor,
            NpcExpression expression,
            Color foeTheme,
            string speaker,
            string dialogue,
            string sfxLabel,
            Color sfxColor,
            string portraitFallbackTag,
            Color sfxTextColor)
        {
            if (rightFillImage != null) rightFillImage.color = fillColor;
            if (rightPortraitImage != null)
            {
                Sprite exprSprite = _currentOpponent != null ? _currentOpponent.GetExpressionSprite(expression) : null;
                if (exprSprite != null)
                {
                    rightPortraitImage.sprite = exprSprite;
                    rightPortraitImage.type = Image.Type.Simple;
                    rightPortraitImage.color = Color.white;
                    if (rightPortraitFallbackText != null) rightPortraitFallbackText.text = string.Empty;
                }
                else
                {
                    Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                    rightPortraitImage.sprite = rounded;
                    rightPortraitImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    rightPortraitImage.color = Color.Lerp(foeTheme, expression == NpcExpression.Angry ? new Color(0.95f, 0.25f, 0.25f, 1f) : Color.white, 0.25f);
                    if (rightPortraitFallbackText != null) rightPortraitFallbackText.text = $"{speaker}\n{portraitFallbackTag}";
                }
            }
            if (rightSpeakerText != null) rightSpeakerText.text = speaker;
            if (rightDialogueText != null) rightDialogueText.text = dialogue;
            if (rightSfxBg != null) rightSfxBg.color = sfxColor;
            if (rightSfxText != null)
            {
                rightSfxText.text = sfxLabel;
                rightSfxText.color = sfxTextColor;
            }
        }

        private IEnumerator PlaySlamInRoutine(
            float leftTargetScale,
            float rightTargetScale,
            float leftTiltZ,
            float rightTiltZ,
            bool leftShake,
            bool rightShake,
            bool leftWinnerPriority,
            bool rightWinnerPriority)
        {
            Vector2 lOff = _leftRestPos + new Vector2(-440f, 0f);
            Vector2 rOff = _rightRestPos + new Vector2(440f, 0f);

            float lDelay = rightWinnerPriority ? 0.07f : 0f;
            float rDelay = leftWinnerPriority ? 0.07f : 0f;
            const float slamDur = 0.18f;
            const float shakeDur = 0.22f;

            if (leftPanelRect != null)
            {
                leftPanelRect.anchoredPosition = lOff;
                leftPanelRect.localRotation = Quaternion.Euler(0f, 0f, leftTiltZ);
                leftPanelRect.localScale = Vector3.one * leftTargetScale;
            }
            if (rightPanelRect != null)
            {
                rightPanelRect.anchoredPosition = rOff;
                rightPanelRect.localRotation = Quaternion.Euler(0f, 0f, rightTiltZ);
                rightPanelRect.localScale = Vector3.one * rightTargetScale;
            }
            if (leftSfxRect != null) leftSfxRect.localScale = Vector3.zero;
            if (rightSfxRect != null) rightSfxRect.localScale = Vector3.zero;

            float totalIn = Mathf.Max(lDelay, rDelay) + slamDur + shakeDur;
            float elapsed = 0f;

            while (elapsed < totalIn)
            {
                elapsed += Time.deltaTime;

                UpdatePanelSlamFrame(
                    leftPanelRect, leftSfxRect, lOff, _leftRestPos, leftTargetScale,
                    lDelay, slamDur, shakeDur, leftShake, elapsed);

                UpdatePanelSlamFrame(
                    rightPanelRect, rightSfxRect, rOff, _rightRestPos, rightTargetScale,
                    rDelay, slamDur, shakeDur, rightShake, elapsed);

                yield return null;
            }

            if (leftPanelRect != null)
            {
                leftPanelRect.anchoredPosition = _leftRestPos;
                leftPanelRect.localScale = Vector3.one * leftTargetScale;
            }
            if (rightPanelRect != null)
            {
                rightPanelRect.anchoredPosition = _rightRestPos;
                rightPanelRect.localScale = Vector3.one * rightTargetScale;
            }
            if (leftSfxRect != null) leftSfxRect.localScale = Vector3.one;
            if (rightSfxRect != null) rightSfxRect.localScale = Vector3.one;
            _animRoutine = null;
        }

        private static void UpdatePanelSlamFrame(
            RectTransform panelRect,
            RectTransform sfxRect,
            Vector2 offPos,
            Vector2 restPos,
            float targetScale,
            float delay,
            float slamDur,
            float shakeDur,
            bool applyShake,
            float elapsed)
        {
            if (panelRect == null) return;

            float localTime = elapsed - delay;
            if (localTime <= 0f)
            {
                panelRect.anchoredPosition = offPos;
                if (sfxRect != null) sfxRect.localScale = Vector3.zero;
                return;
            }

            if (localTime < slamDur)
            {
                float u = Mathf.Clamp01(localTime / slamDur);
                float ease = Mathf.SmoothStep(0f, 1f, u);
                panelRect.anchoredPosition = Vector2.Lerp(offPos, restPos, ease);
                float popScale = Mathf.Lerp(targetScale * 1.07f, targetScale, ease);
                panelRect.localScale = Vector3.one * popScale;

                if (sfxRect != null)
                {
                    float sfxU = Mathf.Clamp01((u - 0.35f) / 0.65f);
                    float sfxScale = sfxU > 0f ? Mathf.Lerp(1.85f, 1f, Mathf.SmoothStep(0f, 1f, sfxU)) : 0f;
                    sfxRect.localScale = Vector3.one * sfxScale;
                }
                return;
            }

            float postTime = localTime - slamDur;
            panelRect.localScale = Vector3.one * targetScale;
            if (sfxRect != null) sfxRect.localScale = Vector3.one;

            if (applyShake && postTime < shakeDur)
            {
                float damper = 1f - Mathf.Clamp01(postTime / shakeDur);
                panelRect.anchoredPosition = restPos + Random.insideUnitCircle * (14f * damper);
            }
            else
            {
                panelRect.anchoredPosition = restPos;
            }
        }

        private IEnumerator PlaySlideOutRoutine(float duration)
        {
            Vector2 lStart = leftPanelRect != null ? leftPanelRect.anchoredPosition : _leftRestPos;
            Vector2 lEnd = _leftRestPos + new Vector2(-440f, 0f);
            Vector2 rStart = rightPanelRect != null ? rightPanelRect.anchoredPosition : _rightRestPos;
            Vector2 rEnd = _rightRestPos + new Vector2(440f, 0f);

            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                if (leftPanelRect != null) leftPanelRect.anchoredPosition = Vector2.Lerp(lStart, lEnd, t);
                if (rightPanelRect != null) rightPanelRect.anchoredPosition = Vector2.Lerp(rStart, rEnd, t);
                yield return null;
            }

            HideImmediate();
        }
    }
}
