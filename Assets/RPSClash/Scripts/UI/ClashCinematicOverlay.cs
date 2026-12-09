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

        [Header("Player Emots")]
        [SerializeField] private CharacterEmotSetSO playerEmotSet;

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

        [Header("VS Intro Art (@2x)")]
        [SerializeField] private Sprite vsBackgroundSprite;
        [SerializeField] private Sprite vsEmblemSprite;
        [SerializeField] private Sprite vsBoxTextSprite;

        private GameObject _vsBgObj;

        private Coroutine _animRoutine;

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

            if (vsBackgroundSprite != null && visualRoot != null)
            {
                if (_vsBgObj == null)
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
                _vsBgObj.SetActive(true);
                if (leftSplitBg != null) leftSplitBg.enabled = false;
                if (rightSplitBg != null) rightSplitBg.enabled = false;
            }
            else
            {
                if (leftSplitBg != null) { leftSplitBg.enabled = true; leftSplitBg.color = new Color(0.11f, 0.30f, 0.58f, 0.92f); }
                if (rightSplitBg != null) { rightSplitBg.enabled = true; rightSplitBg.color = Color.Lerp(foeTheme, new Color(0.18f, 0.08f, 0.12f, 1f), 0.55f); }
            }

            if (vsEmblemSprite != null && vsBadgeRect != null)
            {
                Image vsImg = vsBadgeRect.GetComponent<Image>();
                if (vsImg != null)
                {
                    vsImg.sprite = vsEmblemSprite;
                    vsImg.type = Image.Type.Simple;
                    vsImg.preserveAspect = true;
                    vsImg.color = Color.white;
                }
                if (vsBadgeText != null) vsBadgeText.gameObject.SetActive(false);
            }

            if (vsBoxTextSprite != null && clashSubBannerText != null && clashSubBannerText.transform.parent != null)
            {
                Image boxImg = clashSubBannerText.transform.parent.GetComponent<Image>();
                if (boxImg != null && boxImg.gameObject != visualRoot)
                {
                    boxImg.sprite = vsBoxTextSprite;
                    boxImg.type = Image.Type.Simple;
                    boxImg.color = Color.white;
                }
            }

            if (playerNameText != null) playerNameText.text = "CHALLENGER";
            if (playerMoveText != null) playerMoveText.text = $"{actionUpper}\nLv.{payload.PlayerLevel}";
            if (playerPortraitImage != null)
            {
                Sprite playerEmot = playerEmotSet != null ? playerEmotSet.GetEmot(NpcExpression.Angry) : null;
                if (playerEmot != null)
                {
                    playerPortraitImage.sprite = playerEmot;
                    playerPortraitImage.type = Image.Type.Simple;
                    playerPortraitImage.preserveAspect = true;
                    playerPortraitImage.color = Color.white;
                }
                else
                {
                    Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                    playerPortraitImage.sprite = rounded;
                    playerPortraitImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    playerPortraitImage.preserveAspect = false;
                    playerPortraitImage.color = new Color(0.22f, 0.56f, 0.88f, 1f);
                }
            }

            if (enemyNameText != null) enemyNameText.text = foeName;
            if (enemyMoveText != null) enemyMoveText.text = $"{actionUpper}\nLv.{payload.AiLevel}";

            if (enemyPortraitImage != null)
            {
                Sprite foeSprite = opponent != null ? opponent.GetPortraitSprite(NpcExpression.Surprised) : null;
                if (foeSprite != null)
                {
                    enemyPortraitImage.sprite = foeSprite;
                    enemyPortraitImage.type = Image.Type.Simple;
                    enemyPortraitImage.preserveAspect = true;
                    enemyPortraitImage.color = Color.white;
                }
                else
                {
                    Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                    enemyPortraitImage.sprite = rounded;
                    enemyPortraitImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    enemyPortraitImage.preserveAspect = false;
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
                if (vsImg != null)
                {
                    vsImg.sprite = UiFontHelper.GetSpikyBurstSprite();
                    vsImg.type = Image.Type.Simple;
                    vsImg.color = new Color(1f, 0.86f, 0.16f, 1f);
                }
                vsBadgeRect.sizeDelta = new Vector2(Mathf.Max(vsBadgeRect.sizeDelta.x, 220f), Mathf.Max(vsBadgeRect.sizeDelta.y, 220f));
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

            // Phase 2: VS emblem slams in with overshoot + bizarre JoJo palette flash + chaotic shake
            Color[] clashPalette =
            {
                new Color(1f, 1f, 1f, 0.85f),
                new Color(1f, 0.16f, 0.78f, 0.65f),
                new Color(0.18f, 0.95f, 1f, 0.50f)
            };
            elapsed = 0f;
            while (elapsed < slamDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / slamDuration);
                float vsScale = Mathf.Lerp(2.9f, 1.05f, 1f - Mathf.Pow(1f - u, 3f));
                if (vsBadgeRect != null)
                {
                    vsBadgeRect.localScale = Vector3.one * vsScale;
                    vsBadgeRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-32f, 0f, u));
                }

                if (impactFlashImage != null)
                {
                    int cIdx = Mathf.Min(clashPalette.Length - 1, Mathf.FloorToInt(u * clashPalette.Length));
                    Color fc = clashPalette[cIdx];
                    fc.a *= (1f - u * 0.55f);
                    impactFlashImage.color = fc;
                }

                Vector2 shake = Random.insideUnitCircle * (28f * (1f - u * 0.4f));
                if (playerCardRect != null)
                {
                    playerCardRect.anchoredPosition = pEnd + shake;
                    playerCardRect.localRotation = Quaternion.Euler(0f, 0f, 8.5f + Random.Range(-3f, 3f));
                }
                if (enemyCardRect != null)
                {
                    enemyCardRect.anchoredPosition = eEnd - shake;
                    enemyCardRect.localRotation = Quaternion.Euler(0f, 0f, -8.5f + Random.Range(-3f, 3f));
                }
                yield return null;
            }

            if (vsBadgeRect != null) vsBadgeRect.localScale = Vector3.one;
            if (impactFlashImage != null) impactFlashImage.color = new Color(1f, 1f, 1f, 0f);

            // Phase 3: Chaotic Stand-off tension tremor & pulse
            float holdDuration = Mathf.Max(0.1f, totalDuration - slideDuration - slamDuration);
            elapsed = 0f;
            while (elapsed < holdDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / holdDuration);
                float inward = progress * 34f;
                Vector2 pTremor = Random.insideUnitCircle * 9f;
                Vector2 eTremor = Random.insideUnitCircle * 9f;
                if (playerCardRect != null)
                {
                    playerCardRect.anchoredPosition = pEnd + new Vector2(inward, 0f) + pTremor;
                    playerCardRect.localRotation = Quaternion.Euler(0f, 0f, 8f + Mathf.Sin(elapsed * 30f) * 2f);
                }
                if (enemyCardRect != null)
                {
                    enemyCardRect.anchoredPosition = eEnd + new Vector2(-inward, 0f) + eTremor;
                    enemyCardRect.localRotation = Quaternion.Euler(0f, 0f, -8f - Mathf.Sin(elapsed * 30f) * 2f);
                }
                if (vsBadgeRect != null)
                {
                    float pulse = 1.06f + Mathf.Sin(elapsed * 26f) * 0.12f;
                    vsBadgeRect.localScale = new Vector3(pulse, pulse, 1f);
                    vsBadgeRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 22f) * 9f);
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
