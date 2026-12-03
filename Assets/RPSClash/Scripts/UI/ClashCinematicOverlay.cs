using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Full-screen Pre-Clash 2-character VS face-off cinematic overlay.
    /// Keeps root GameObject active so Event Channel listeners remain subscribed, toggling <see cref="visualRoot"/> instead.
    /// </summary>
    public sealed class ClashCinematicOverlay : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private ClashCinematicEventChannelSO onClashCinematicChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private GameEventChannelSO onHideClashCinematicChannel;

        [Header("Visual References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private RectTransform letterboxTop;
        [SerializeField] private RectTransform letterboxBottom;
        [SerializeField] private Image leftSplitBg;
        [SerializeField] private Image rightSplitBg;

        [SerializeField] private RectTransform playerCardRect;
        [SerializeField] private Image playerPortraitImage;
        [SerializeField] private Text playerNameText;
        [SerializeField] private Text playerMoveText;

        [SerializeField] private RectTransform enemyCardRect;
        [SerializeField] private Image enemyPortraitImage;
        [SerializeField] private Text enemyNameText;
        [SerializeField] private Text enemyMoveText;

        [SerializeField] private RectTransform vsBadgeRect;
        [SerializeField] private Text vsBadgeText;
        [SerializeField] private Text clashSubBannerText;
        [SerializeField] private Image impactFlashImage;

        private Coroutine _animRoutine;

        public void BindReferences(
            GameObject rootVisual,
            RectTransform topBar,
            RectTransform bottomBar,
            Image leftBg,
            Image rightBg,
            RectTransform pCardRect,
            Image pPortrait,
            Text pName,
            Text pMove,
            RectTransform eCardRect,
            Image ePortrait,
            Text eName,
            Text eMove,
            RectTransform vsRect,
            Text vsTxt,
            Text subBannerTxt,
            Image flashImg)
        {
            visualRoot = rootVisual;
            letterboxTop = topBar;
            letterboxBottom = bottomBar;
            leftSplitBg = leftBg;
            rightSplitBg = rightBg;
            playerCardRect = pCardRect;
            playerPortraitImage = pPortrait;
            playerNameText = pName;
            playerMoveText = pMove;
            enemyCardRect = eCardRect;
            enemyPortraitImage = ePortrait;
            enemyNameText = eName;
            enemyMoveText = eMove;
            vsBadgeRect = vsRect;
            vsBadgeText = vsTxt;
            clashSubBannerText = subBannerTxt;
            impactFlashImage = flashImg;

            EnsureProceduralSprites();
            Hide();
        }

        public void BindEventChannels(
            ClashCinematicEventChannelSO clashCinematicChannel,
            GameEventChannelSO hideOverlaysChannel,
            GameEventChannelSO hideClashCinematicChannel = null)
        {
            UnsubscribeChannels();

            if (clashCinematicChannel != null) onClashCinematicChannel = clashCinematicChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;
            if (hideClashCinematicChannel != null) onHideClashCinematicChannel = hideClashCinematicChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            EnsureProceduralSprites();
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

        public void ShowClashCinematic(ClashCinematicPayload payload)
        {
            EnsureProceduralSprites();
            SetVisualActive(true);

            OpponentProfileSO opponent = payload.Opponent;
            string actionUpper = payload.MatchedAction.ToString().ToUpperInvariant();
            string foeName = opponent != null ? opponent.opponentName.ToUpperInvariant() : "OPPONENT";
            Color foeTheme = opponent != null ? opponent.themeColor : new Color(0.82f, 0.28f, 0.28f, 1f);

            if (leftSplitBg != null) leftSplitBg.color = new Color(0.11f, 0.30f, 0.58f, 0.92f);
            if (rightSplitBg != null) rightSplitBg.color = Color.Lerp(foeTheme, new Color(0.18f, 0.08f, 0.12f, 1f), 0.55f);

            if (playerNameText != null) playerNameText.text = "CHALLENGER";
            if (playerMoveText != null) playerMoveText.text = $"{actionUpper}\nLv.{payload.PlayerLevel}";
            if (playerPortraitImage != null) playerPortraitImage.color = new Color(0.22f, 0.56f, 0.88f, 1f);

            if (enemyNameText != null) enemyNameText.text = foeName;
            if (enemyMoveText != null) enemyMoveText.text = $"{actionUpper}\nLv.{payload.AiLevel}";

            if (enemyPortraitImage != null)
            {
                Sprite foeSprite = opponent != null ? opponent.GetExpressionSprite(NpcExpression.Surprised) : null;
                if (foeSprite != null)
                {
                    enemyPortraitImage.sprite = foeSprite;
                    enemyPortraitImage.type = Image.Type.Simple;
                    enemyPortraitImage.color = Color.white;
                }
                else
                {
                    enemyPortraitImage.sprite = UiFontHelper.GetRoundedRectSprite();
                    enemyPortraitImage.type = Image.Type.Sliced;
                    enemyPortraitImage.color = foeTheme;
                }
            }

            if (vsBadgeText != null) vsBadgeText.text = "VS";
            if (clashSubBannerText != null)
            {
                clashSubBannerText.text = $"CLASH!  {actionUpper}  Lv.{payload.PlayerLevel}  vs  Lv.{payload.AiLevel}";
            }

            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            if (gameObject.activeInHierarchy)
            {
                _animRoutine = StartCoroutine(PlayFaceOffRoutine(Mathf.Max(0.55f, payload.Duration)));
            }
        }

        public void Hide()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            if (impactFlashImage != null)
            {
                impactFlashImage.color = new Color(1f, 1f, 1f, 0f);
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
            if (onClashCinematicChannel != null)
            {
                onClashCinematicChannel.OnEventRaised.RemoveListener(ShowClashCinematic);
                onClashCinematicChannel.OnEventRaised.AddListener(ShowClashCinematic);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
                onHideOverlaysChannel.OnEventRaised.AddListener(Hide);
            }

            if (onHideClashCinematicChannel != null)
            {
                onHideClashCinematicChannel.OnEventRaised.RemoveListener(Hide);
                onHideClashCinematicChannel.OnEventRaised.AddListener(Hide);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onClashCinematicChannel != null)
            {
                onClashCinematicChannel.OnEventRaised.RemoveListener(ShowClashCinematic);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
            }

            if (onHideClashCinematicChannel != null)
            {
                onHideClashCinematicChannel.OnEventRaised.RemoveListener(Hide);
            }
        }

        private void EnsureProceduralSprites()
        {
            EnsureRoundedSliced(playerPortraitImage);
            EnsureRoundedSliced(enemyPortraitImage);
            if (playerCardRect != null) EnsureRoundedSliced(playerCardRect.GetComponent<Image>());
            if (enemyCardRect != null) EnsureRoundedSliced(enemyCardRect.GetComponent<Image>());
            if (vsBadgeRect != null)
            {
                Image vsImg = vsBadgeRect.GetComponent<Image>();
                if (vsImg != null && vsImg.sprite == null)
                {
                    vsImg.sprite = UiFontHelper.GetCircleSprite();
                    vsImg.type = Image.Type.Simple;
                }
            }
        }

        private static void EnsureRoundedSliced(Image img)
        {
            if (img == null || img.sprite != null) return;
            Sprite rounded = UiFontHelper.GetRoundedRectSprite();
            img.sprite = rounded;
            img.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        private IEnumerator PlayFaceOffRoutine(float totalDuration)
        {
            Vector2 pStart = new Vector2(-1250f, -30f);
            Vector2 pEnd = new Vector2(-420f, -20f);
            Vector2 eStart = new Vector2(1250f, 30f);
            Vector2 eEnd = new Vector2(420f, 20f);

            const float slideDuration = 0.32f;
            const float slamDuration = 0.20f;

            if (playerCardRect != null)
            {
                playerCardRect.anchoredPosition = pStart;
                playerCardRect.localRotation = Quaternion.Euler(0f, 0f, 6f);
            }
            if (enemyCardRect != null)
            {
                enemyCardRect.anchoredPosition = eStart;
                enemyCardRect.localRotation = Quaternion.Euler(0f, 0f, -6f);
            }
            if (vsBadgeRect != null) vsBadgeRect.localScale = Vector3.zero;
            if (impactFlashImage != null) impactFlashImage.color = new Color(1f, 1f, 1f, 0f);
            SetLetterboxHeight(0f);

            // Phase 1: Letterbox & portraits slide in dramatically from opposite corners
            float elapsed = 0f;
            while (elapsed < slideDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / slideDuration));
                SetLetterboxHeight(Mathf.Lerp(0f, 96f, t));
                if (playerCardRect != null) playerCardRect.anchoredPosition = Vector2.Lerp(pStart, pEnd, t);
                if (enemyCardRect != null) enemyCardRect.anchoredPosition = Vector2.Lerp(eStart, eEnd, t);
                yield return null;
            }

            SetLetterboxHeight(96f);

            // Phase 2: VS emblem slams in with overshoot + white flash + micro shake
            elapsed = 0f;
            while (elapsed < slamDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / slamDuration);
                float vsScale = Mathf.Lerp(2.4f, 1f, Mathf.SmoothStep(0f, 1f, u));
                if (vsBadgeRect != null) vsBadgeRect.localScale = Vector3.one * vsScale;

                if (impactFlashImage != null)
                {
                    float alpha = (1f - u) * 0.65f;
                    impactFlashImage.color = new Color(1f, 1f, 1f, alpha);
                }

                Vector2 shake = Random.insideUnitCircle * (14f * (1f - u));
                if (playerCardRect != null) playerCardRect.anchoredPosition = pEnd + shake;
                if (enemyCardRect != null) enemyCardRect.anchoredPosition = eEnd - shake;
                yield return null;
            }

            if (vsBadgeRect != null) vsBadgeRect.localScale = Vector3.one;
            if (impactFlashImage != null) impactFlashImage.color = new Color(1f, 1f, 1f, 0f);

            // Phase 3: Tension hold & pulse
            float holdDuration = Mathf.Max(0.1f, totalDuration - slideDuration - slamDuration);
            elapsed = 0f;
            while (elapsed < holdDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / holdDuration);
                float drift = Mathf.Sin(elapsed * 5f) * 6f;
                float inward = progress * 22f;
                if (playerCardRect != null) playerCardRect.anchoredPosition = pEnd + new Vector2(inward, drift * 0.4f);
                if (enemyCardRect != null) enemyCardRect.anchoredPosition = eEnd + new Vector2(-inward, -drift * 0.4f);
                if (vsBadgeRect != null)
                {
                    float pulse = 1f + Mathf.Sin(elapsed * 14f) * 0.06f;
                    vsBadgeRect.localScale = new Vector3(pulse, pulse, 1f);
                }
                yield return null;
            }
        }

        private void SetLetterboxHeight(float height)
        {
            if (letterboxTop != null)
            {
                letterboxTop.sizeDelta = new Vector2(letterboxTop.sizeDelta.x, height);
            }
            if (letterboxBottom != null)
            {
                letterboxBottom.sizeDelta = new Vector2(letterboxBottom.sizeDelta.x, height);
            }
        }
    }
}
