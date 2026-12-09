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

        [Header("Player Emots")]
        [SerializeField] private CharacterEmotSetSO playerEmotSet;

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
                leftTargetScale = 1.10f;
                rightTargetScale = 0.86f;
                leftTiltZ = -6.5f;
                rightTiltZ = 9.5f;
                rightShake = true;
                leftWinnerPriority = true;

                ApplyLeftPanelVisual(
                    new Color(0.08f, 0.56f, 0.82f, 1f),
                    NpcExpression.Surprised,
                    new Color(0.24f, 0.80f, 0.98f, 1f),
                    "CHALLENGER",
                    "YARE YARE!",
                    "GUARD!!",
                    new Color(1f, 0.88f, 0.18f, 1f),
                    "[GUARD]",
                    new Color(0.08f, 0.08f, 0.12f, 1f));

                ApplyRightPanelVisual(
                    new Color(0.42f, 0.24f, 0.12f, 1f),
                    NpcExpression.Surprised,
                    foeTheme,
                    foeName,
                    "NANI?!",
                    "MASAKA!!",
                    new Color(1f, 0.36f, 0.68f, 1f),
                    "[SHOCK]",
                    Color.white);
            }
            else if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                leftTargetScale = 1.12f;
                rightTargetScale = 0.86f;
                leftTiltZ = -7.5f;
                rightTiltZ = 9.5f;
                rightShake = true;
                leftWinnerPriority = true;

                ApplyLeftPanelVisual(
                    new Color(0.10f, 0.62f, 0.38f, 1f),
                    payload.IsReversed ? NpcExpression.Laugh : NpcExpression.Happy,
                    new Color(0.24f, 0.62f, 0.92f, 1f),
                    "CHALLENGER",
                    payload.IsReversed ? "OUTSMARTED!!" : "YARE YARE!!",
                    "ORA!!",
                    new Color(1f, 0.88f, 0.18f, 1f),
                    "[WIN!]",
                    new Color(0.08f, 0.08f, 0.12f, 1f));

                ApplyRightPanelVisual(
                    new Color(0.48f, 0.10f, 0.28f, 1f),
                    NpcExpression.Angry,
                    foeTheme,
                    foeName,
                    "MASAKA!!",
                    "NANI?!",
                    new Color(1f, 0.22f, 0.56f, 1f),
                    "[OUCH!]",
                    Color.white);
            }
            else if (payload.Outcome == MatchOutcome.AIWin)
            {
                leftTargetScale = 0.86f;
                rightTargetScale = 1.12f;
                leftTiltZ = -9.5f;
                rightTiltZ = 7.5f;
                leftShake = true;
                rightWinnerPriority = true;

                ApplyLeftPanelVisual(
                    new Color(0.48f, 0.10f, 0.26f, 1f),
                    NpcExpression.Surprised,
                    new Color(0.68f, 0.26f, 0.30f, 1f),
                    "CHALLENGER",
                    "NANI?!",
                    "GHHK!!",
                    new Color(1f, 0.22f, 0.56f, 1f),
                    "[HIT!]",
                    Color.white);

                Color winFill = Color.Lerp(foeTheme, new Color(0.14f, 0.12f, 0.28f, 1f), 0.35f);
                ApplyRightPanelVisual(
                    winFill,
                    NpcExpression.Happy,
                    foeTheme,
                    foeName,
                    payload.IsReversed ? "WRYYYY!!" : "MUDA DA!!",
                    "BAM!!",
                    new Color(1f, 0.88f, 0.18f, 1f),
                    "[SMUG!]",
                    new Color(0.08f, 0.08f, 0.12f, 1f));
            }
            else
            {
                leftTiltZ = -6f;
                rightTiltZ = 6f;
                leftShake = true;
                rightShake = true;

                ApplyLeftPanelVisual(
                    new Color(0.22f, 0.28f, 0.52f, 1f),
                    NpcExpression.Angry,
                    new Color(0.24f, 0.62f, 0.92f, 1f),
                    "CHALLENGER",
                    "HO? MUKATTE?!",
                    "CLASH!!",
                    new Color(1f, 0.84f, 0.22f, 1f),
                    "[EVEN]",
                    new Color(0.08f, 0.08f, 0.12f, 1f));

                ApplyRightPanelVisual(
                    new Color(0.36f, 0.18f, 0.48f, 1f),
                    NpcExpression.Confident,
                    foeTheme,
                    foeName,
                    "CHIKAZUKANAI!!",
                    "MENACING!",
                    new Color(0.76f, 0.32f, 1f, 1f),
                    "[HMM]",
                    Color.white);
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
            EnsureSpikyBurst(leftSfxBg, leftSfxRect);
            EnsureSpikyBurst(rightSfxBg, rightSfxRect);
        }

        private static void EnsureSpikyBurst(Image img, RectTransform sfxRect)
        {
            if (img != null)
            {
                img.sprite = UiFontHelper.GetSpikyBurstSprite();
                img.type = Image.Type.Simple;
                img.preserveAspect = false;
            }
            if (sfxRect != null)
            {
                sfxRect.sizeDelta = new Vector2(Mathf.Max(sfxRect.sizeDelta.x, 196f), Mathf.Max(sfxRect.sizeDelta.y, 88f));
            }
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
            NpcExpression playerExpression,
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
                Sprite emotSprite = playerEmotSet != null ? playerEmotSet.GetEmot(playerExpression) : null;
                if (emotSprite != null)
                {
                    leftPortraitImage.sprite = emotSprite;
                    leftPortraitImage.type = Image.Type.Simple;
                    leftPortraitImage.preserveAspect = true;
                    leftPortraitImage.color = Color.white;
                    if (leftPortraitFallbackText != null) leftPortraitFallbackText.text = string.Empty;
                }
                else
                {
                    Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                    leftPortraitImage.sprite = rounded;
                    leftPortraitImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    leftPortraitImage.preserveAspect = false;
                    leftPortraitImage.color = portraitColor;
                    if (leftPortraitFallbackText != null) leftPortraitFallbackText.text = $"PLAYER\n{portraitFallbackTag}";
                }
            }
            else if (leftPortraitFallbackText != null)
            {
                leftPortraitFallbackText.text = $"PLAYER\n{portraitFallbackTag}";
            }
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
                Sprite exprSprite = _currentOpponent != null ? _currentOpponent.GetPortraitSprite(expression) : null;
                if (exprSprite != null)
                {
                    rightPortraitImage.sprite = exprSprite;
                    rightPortraitImage.type = Image.Type.Simple;
                    rightPortraitImage.preserveAspect = true;
                    rightPortraitImage.color = Color.white;
                    if (rightPortraitFallbackText != null) rightPortraitFallbackText.text = string.Empty;
                }
                else
                {
                    Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                    rightPortraitImage.sprite = rounded;
                    rightPortraitImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    rightPortraitImage.preserveAspect = false;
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

            float lDelay = rightWinnerPriority ? 0.05f : 0f;
            float rDelay = leftWinnerPriority ? 0.05f : 0f;
            const float slamDur = 0.14f;
            const float holdChaosDur = 1.65f;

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

            float totalIn = Mathf.Max(lDelay, rDelay) + slamDur + holdChaosDur;
            float elapsed = 0f;

            while (elapsed < totalIn)
            {
                elapsed += Time.deltaTime;

                UpdatePanelSlamFrame(
                    leftPanelRect, leftSfxRect, lOff, _leftRestPos, leftTargetScale, leftTiltZ,
                    lDelay, slamDur, leftShake, leftWinnerPriority, elapsed);

                UpdatePanelSlamFrame(
                    rightPanelRect, rightSfxRect, rOff, _rightRestPos, rightTargetScale, rightTiltZ,
                    rDelay, slamDur, rightShake, rightWinnerPriority, elapsed);

                yield return null;
            }

            if (leftPanelRect != null)
            {
                leftPanelRect.anchoredPosition = _leftRestPos;
                leftPanelRect.localRotation = Quaternion.Euler(0f, 0f, leftTiltZ);
                leftPanelRect.localScale = Vector3.one * leftTargetScale;
            }
            if (rightPanelRect != null)
            {
                rightPanelRect.anchoredPosition = _rightRestPos;
                rightPanelRect.localRotation = Quaternion.Euler(0f, 0f, rightTiltZ);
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
            float baseTiltZ,
            float delay,
            float slamDur,
            bool applyPanicShake,
            bool isWinnerDominant,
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
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                panelRect.anchoredPosition = Vector2.Lerp(offPos, restPos, ease);
                float popScale = Mathf.Lerp(targetScale * 1.32f, targetScale, ease);
                panelRect.localScale = Vector3.one * popScale;
                panelRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(baseTiltZ * 2.1f, baseTiltZ, ease));

                if (sfxRect != null)
                {
                    float sfxU = Mathf.Clamp01((u - 0.25f) / 0.75f);
                    float sfxScale = sfxU > 0f ? Mathf.Lerp(2.15f, 1f, Mathf.SmoothStep(0f, 1f, sfxU)) : 0f;
                    sfxRect.localScale = Vector3.one * sfxScale;
                }
                return;
            }

            float postTime = localTime - slamDur;
            if (applyPanicShake)
            {
                // Continuous chaotic manga panic jitter on the shocked loser panel!
                float burst = postTime < 0.26f ? 22f : 9.5f;
                panelRect.anchoredPosition = restPos + Random.insideUnitCircle * burst;
                panelRect.localRotation = Quaternion.Euler(0f, 0f, baseTiltZ + Random.Range(-3.2f, 3.2f));
                panelRect.localScale = Vector3.one * (targetScale * (1f + Mathf.Sin(postTime * 34f) * 0.03f));
            }
            else if (isWinnerDominant)
            {
                // Dominant pulsing Stand-pose energy on the winner panel!
                float pulse = 1f + Mathf.Sin(postTime * 16f) * 0.045f;
                panelRect.anchoredPosition = restPos + new Vector2(0f, Mathf.Sin(postTime * 12f) * 4f);
                panelRect.localRotation = Quaternion.Euler(0f, 0f, baseTiltZ + Mathf.Sin(postTime * 10f) * 1.6f);
                panelRect.localScale = Vector3.one * (targetScale * pulse);
            }
            else
            {
                panelRect.anchoredPosition = restPos;
                panelRect.localScale = Vector3.one * targetScale;
            }

            if (sfxRect != null)
            {
                float sfxPulse = 1f + Mathf.Abs(Mathf.Sin(postTime * 22f)) * 0.14f;
                sfxRect.localScale = Vector3.one * sfxPulse;
                sfxRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(postTime * 28f) * 6f);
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
