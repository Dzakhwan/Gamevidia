using System;
using System.Threading;
using RPSClash.Data;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Full-screen "Player VS Opponent" pre-stage intro using character mascot/emot sprites.
    /// Played before the Russian Roulette deck spin at game start and every stage/opponent transition.
    /// Visual objects are baked into the Gameplay.unity Hierarchy under <see cref="visualRoot"/>.
    /// </summary>
    public sealed class StageMatchupIntroOverlay : MonoBehaviour, IPointerClickHandler
    {
        [Header("Player Emots")]
        [SerializeField] private CharacterEmotSetSO playerEmotSet;

        [Header("VS Art & Font")]
        [SerializeField] private Sprite vsBackgroundSprite;
        [SerializeField] private Sprite vsEmblemSprite;
        [SerializeField] private Sprite vsBoxTextSprite;
        [SerializeField] private Font uiFont;

        [Header("Hierarchy References (Baked)")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private RectTransform playerCardRect;
        [SerializeField] private Image playerMascotImage;
        [SerializeField] private Text playerNameText;
        [SerializeField] private Text playerSubText;

        [SerializeField] private RectTransform enemyCardRect;
        [SerializeField] private Image enemyMascotImage;
        [SerializeField] private Text enemyNameText;
        [SerializeField] private Text enemySubText;

        [SerializeField] private RectTransform vsEmblemRect;
        [SerializeField] private Image vsEmblemImage;
        [SerializeField] private Image stageBannerBoxImage;
        [SerializeField] private Text stageBannerText;
        [SerializeField] private Text skipHintText;

        [Header("Timing")]
        [SerializeField, Min(0.5f)] private float defaultDuration = 1.95f;
        [SerializeField, Min(0.1f)] private float slideDuration = 0.28f;

        private bool _skipRequested;

        private void Awake()
        {
            HideImmediate();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            _skipRequested = true;
        }

        public void HideImmediate()
        {
            _skipRequested = false;
            if (visualRoot != null) visualRoot.SetActive(false);
        }

        public async Awaitable PlayIntroAsync(
            OpponentProfileSO opponent,
            ActionSet playerActions,
            int stageNumber,
            GameMode mode,
            CancellationToken ct)
        {
            if (visualRoot == null)
            {
                return;
            }

            _skipRequested = false;
            PopulateVisuals(opponent, playerActions, stageNumber, mode);
            visualRoot.SetActive(true);

            Vector2 playerRest = new Vector2(-390f, 30f);
            Vector2 enemyRest = new Vector2(390f, 30f);
            Vector2 playerStart = new Vector2(-980f, 30f);
            Vector2 enemyStart = new Vector2(980f, 30f);

            float elapsed = 0f;
            float total = Mathf.Max(0.6f, defaultDuration);
            float slide = Mathf.Max(0.12f, slideDuration);

            while (elapsed < total && !_skipRequested)
            {
                ct.ThrowIfCancellationRequested();

                float tSlide = Mathf.Clamp01(elapsed / slide);
                float eased = 1f - Mathf.Pow(1f - tSlide, 3f);

                if (playerCardRect != null) playerCardRect.anchoredPosition = Vector2.Lerp(playerStart, playerRest, eased);
                if (enemyCardRect != null) enemyCardRect.anchoredPosition = Vector2.Lerp(enemyStart, enemyRest, eased);

                if (vsEmblemRect != null)
                {
                    float vsScale = Mathf.Lerp(2.3f, 1.0f, eased);
                    vsEmblemRect.localScale = new Vector3(vsScale, vsScale, 1f);
                    vsEmblemRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-16f, 0f, eased));
                }

                if (elapsed >= 0.25f && IsSkipKeyPressed())
                {
                    _skipRequested = true;
                    break;
                }

                elapsed += Time.unscaledDeltaTime;
                await Awaitable.NextFrameAsync(ct);
            }

            HideImmediate();
        }

        private void PopulateVisuals(OpponentProfileSO opponent, ActionSet playerActions, int stageNumber, GameMode mode)
        {
            if (backgroundImage != null && vsBackgroundSprite != null)
            {
                backgroundImage.sprite = vsBackgroundSprite;
                backgroundImage.preserveAspect = false;
                backgroundImage.color = Color.white;
            }

            if (vsEmblemImage != null && vsEmblemSprite != null)
            {
                vsEmblemImage.sprite = vsEmblemSprite;
                vsEmblemImage.preserveAspect = true;
                vsEmblemImage.color = Color.white;
            }

            if (stageBannerBoxImage != null && vsBoxTextSprite != null)
            {
                stageBannerBoxImage.sprite = vsBoxTextSprite;
                stageBannerBoxImage.color = Color.white;
            }

            if (playerNameText != null) playerNameText.text = "CHALLENGER (YOU)";
            if (playerSubText != null)
            {
                playerSubText.text = playerActions != null
                    ? $"LV.{playerActions.RockLevel} / {playerActions.PaperLevel} / {playerActions.ScissorsLevel}"
                    : "READY";
            }

            if (playerMascotImage != null)
            {
                Sprite playerSprite = playerEmotSet != null
                    ? (playerEmotSet.GetEmot(NpcExpression.Confident) ?? playerEmotSet.idleEmot)
                    : null;
                playerMascotImage.sprite = playerSprite;
                playerMascotImage.preserveAspect = true;
                playerMascotImage.color = playerSprite != null ? Color.white : new Color(0.22f, 0.56f, 0.88f, 1f);
            }

            string foeName = opponent != null ? opponent.opponentName.ToUpperInvariant() : "OPPONENT";
            string diffLabel = opponent != null ? opponent.difficulty.ToString().ToUpperInvariant() : "EASY";

            if (enemyNameText != null) enemyNameText.text = foeName;
            if (enemySubText != null)
            {
                enemySubText.text = opponent != null
                    ? $"{diffLabel}  •  LV.{opponent.rockLevel}/{opponent.paperLevel}/{opponent.scissorsLevel}"
                    : diffLabel;
            }

            if (enemyMascotImage != null)
            {
                Sprite enemySprite = opponent != null
                    ? (opponent.GetPortraitSprite(NpcExpression.Confident) ?? opponent.GetPortraitSprite(NpcExpression.Idle))
                    : null;
                enemyMascotImage.sprite = enemySprite;
                enemyMascotImage.preserveAspect = true;
                enemyMascotImage.color = enemySprite != null
                    ? Color.white
                    : (opponent != null ? opponent.themeColor : new Color(0.84f, 0.28f, 0.28f, 1f));
            }

            if (stageBannerText != null)
            {
                string titlePrefix = mode == GameMode.Endless ? $"ENDLESS STAGE {stageNumber}" : $"STAGE {stageNumber}";
                string detail = mode == GameMode.Endless
                    ? $"{diffLabel}"
                    : (opponent != null && !string.IsNullOrWhiteSpace(opponent.stageTitle)
                        ? opponent.stageTitle.ToUpperInvariant()
                        : diffLabel);
                stageBannerText.text = $"{titlePrefix}  •  {detail}";
            }

            if (skipHintText != null)
            {
                skipHintText.text = "CLICK OR PRESS SPACE";
            }
        }

        private static bool IsSkipKeyPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                return true;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                return true;
            }
            return false;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Bakes every StageMatchupIntroOverlay child GameObject cleanly into the active scene Hierarchy.
        /// </summary>
        public void BakeIntoHierarchy(
            CharacterEmotSetSO emotSet,
            Sprite bgSprite,
            Sprite emblemSprite,
            Sprite boxSprite,
            Font fontAsset)
        {
            if (emotSet != null) playerEmotSet = emotSet;
            if (bgSprite != null) vsBackgroundSprite = bgSprite;
            if (emblemSprite != null) vsEmblemSprite = emblemSprite;
            if (boxSprite != null) vsBoxTextSprite = boxSprite;
            if (fontAsset != null) uiFont = fontAsset;

            Font resolvedFont = uiFont != null ? uiFont : UiFontHelper.GetCustomFont();

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(transform.GetChild(i).gameObject);
            }

            var rootRt = GetComponent<RectTransform>() ?? gameObject.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var vrObj = new GameObject("VisualRoot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            vrObj.transform.SetParent(transform, false);
            var vrRt = vrObj.GetComponent<RectTransform>();
            vrRt.anchorMin = Vector2.zero;
            vrRt.anchorMax = Vector2.one;
            vrRt.offsetMin = Vector2.zero;
            vrRt.offsetMax = Vector2.zero;
            var vrImg = vrObj.GetComponent<Image>();
            vrImg.color = new Color(0f, 0f, 0f, 0.01f);
            vrImg.raycastTarget = true;
            visualRoot = vrObj;

            var bgObj = new GameObject("VS_Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgObj.transform.SetParent(vrObj.transform, false);
            var bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            backgroundImage = bgObj.GetComponent<Image>();
            backgroundImage.sprite = vsBackgroundSprite;
            backgroundImage.preserveAspect = false;
            backgroundImage.color = vsBackgroundSprite != null ? Color.white : new Color(0.08f, 0.14f, 0.34f, 0.96f);
            backgroundImage.raycastTarget = false;

            CreateCombatantCard(
                vrObj.transform,
                "PlayerCard",
                new Vector2(-390f, 30f),
                new Color(0.11f, 0.14f, 0.24f, 0.96f),
                new Color(0.24f, 0.78f, 1.0f, 1f),
                resolvedFont,
                out playerCardRect,
                out playerMascotImage,
                out playerNameText,
                out playerSubText);

            CreateCombatantCard(
                vrObj.transform,
                "EnemyCard",
                new Vector2(390f, 30f),
                new Color(0.14f, 0.10f, 0.20f, 0.96f),
                new Color(0.98f, 0.28f, 0.56f, 1f),
                resolvedFont,
                out enemyCardRect,
                out enemyMascotImage,
                out enemyNameText,
                out enemySubText);

            var vsObj = new GameObject("VSEmblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            vsObj.transform.SetParent(vrObj.transform, false);
            vsEmblemRect = vsObj.GetComponent<RectTransform>();
            vsEmblemRect.anchorMin = new Vector2(0.5f, 0.5f);
            vsEmblemRect.anchorMax = new Vector2(0.5f, 0.5f);
            vsEmblemRect.pivot = new Vector2(0.5f, 0.5f);
            vsEmblemRect.anchoredPosition = new Vector2(0f, 30f);
            vsEmblemRect.sizeDelta = new Vector2(260f, 260f);
            vsEmblemImage = vsObj.GetComponent<Image>();
            vsEmblemImage.sprite = vsEmblemSprite;
            vsEmblemImage.preserveAspect = true;
            vsEmblemImage.color = Color.white;
            vsEmblemImage.raycastTarget = false;

            var bannerObj = new GameObject("StageBannerBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bannerObj.transform.SetParent(vrObj.transform, false);
            var bannerRt = bannerObj.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 0.5f);
            bannerRt.anchorMax = new Vector2(0.5f, 0.5f);
            bannerRt.pivot = new Vector2(0.5f, 0.5f);
            bannerRt.anchoredPosition = new Vector2(0f, -350f);
            bannerRt.sizeDelta = new Vector2(980f, 110f);
            stageBannerBoxImage = bannerObj.GetComponent<Image>();
            stageBannerBoxImage.sprite = vsBoxTextSprite ?? UiFontHelper.GetJojoHudPlateSprite();
            stageBannerBoxImage.color = vsBoxTextSprite != null ? Color.white : new Color(0.11f, 0.12f, 0.20f, 0.96f);
            stageBannerBoxImage.raycastTarget = false;

            var bannerTxtObj = new GameObject("StageBannerText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            bannerTxtObj.transform.SetParent(bannerObj.transform, false);
            var bannerTxtRt = bannerTxtObj.GetComponent<RectTransform>();
            bannerTxtRt.anchorMin = Vector2.zero;
            bannerTxtRt.anchorMax = Vector2.one;
            bannerTxtRt.offsetMin = new Vector2(30f, 12f);
            bannerTxtRt.offsetMax = new Vector2(-30f, -12f);
            stageBannerText = bannerTxtObj.GetComponent<Text>();
            stageBannerText.font = resolvedFont;
            stageBannerText.fontSize = 34;
            stageBannerText.fontStyle = FontStyle.Bold;
            stageBannerText.alignment = TextAnchor.MiddleCenter;
            stageBannerText.color = new Color(1f, 0.88f, 0.24f, 1f);
            stageBannerText.text = "ENDLESS STAGE 1 • EASY";
            stageBannerText.raycastTarget = false;
            var bOut = bannerTxtObj.AddComponent<Outline>();
            bOut.effectColor = new Color(0.04f, 0.02f, 0.08f, 1f);
            bOut.effectDistance = new Vector2(2f, -2f);

            var hintObj = new GameObject("SkipHintText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            hintObj.transform.SetParent(vrObj.transform, false);
            var hintRt = hintObj.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0.5f, 0f);
            hintRt.anchorMax = new Vector2(0.5f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0f, 34f);
            hintRt.sizeDelta = new Vector2(560f, 44f);
            skipHintText = hintObj.GetComponent<Text>();
            skipHintText.font = resolvedFont;
            skipHintText.fontSize = 20;
            skipHintText.fontStyle = FontStyle.Bold;
            skipHintText.alignment = TextAnchor.MiddleCenter;
            skipHintText.color = new Color(0.96f, 0.96f, 1f, 0.85f);
            skipHintText.text = "CLICK OR PRESS SPACE";
            skipHintText.raycastTarget = false;

            visualRoot.SetActive(false);
        }

        private static void CreateCombatantCard(
            Transform parent,
            string cardName,
            Vector2 anchoredPos,
            Color plateColor,
            Color accentColor,
            Font resolvedFont,
            out RectTransform cardRect,
            out Image mascotImg,
            out Text nameTxt,
            out Text subTxt)
        {
            var cardObj = new GameObject(cardName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            cardObj.transform.SetParent(parent, false);
            cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = anchoredPos;
            cardRect.sizeDelta = new Vector2(460f, 560f);

            var plateImg = cardObj.GetComponent<Image>();
            plateImg.sprite = UiFontHelper.GetRoundedRectSprite();
            plateImg.type = plateImg.sprite != null && plateImg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            plateImg.color = plateColor;
            plateImg.raycastTarget = false;

            var cardOutline = cardObj.GetComponent<Outline>();
            cardOutline.effectColor = accentColor;
            cardOutline.effectDistance = new Vector2(5f, -5f);

            var mascotObj = new GameObject("MascotImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            mascotObj.transform.SetParent(cardObj.transform, false);
            var mascotRt = mascotObj.GetComponent<RectTransform>();
            mascotRt.anchorMin = new Vector2(0.08f, 0.25f);
            mascotRt.anchorMax = new Vector2(0.92f, 0.94f);
            mascotRt.offsetMin = Vector2.zero;
            mascotRt.offsetMax = Vector2.zero;
            mascotImg = mascotObj.GetComponent<Image>();
            mascotImg.preserveAspect = true;
            mascotImg.color = Color.white;
            mascotImg.raycastTarget = false;

            var nameObj = new GameObject("NameText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            nameObj.transform.SetParent(cardObj.transform, false);
            var nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.05f, 0.12f);
            nameRt.anchorMax = new Vector2(0.95f, 0.25f);
            nameRt.offsetMin = Vector2.zero;
            nameRt.offsetMax = Vector2.zero;
            nameTxt = nameObj.GetComponent<Text>();
            nameTxt.font = resolvedFont;
            nameTxt.fontSize = 36;
            nameTxt.fontStyle = FontStyle.Bold;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.color = Color.white;
            nameTxt.raycastTarget = false;
            var nameOut = nameObj.GetComponent<Outline>();
            nameOut.effectColor = new Color(0.04f, 0.02f, 0.08f, 1f);
            nameOut.effectDistance = new Vector2(2f, -2f);

            var subObj = new GameObject("SubText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            subObj.transform.SetParent(cardObj.transform, false);
            var subRt = subObj.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.05f, 0.03f);
            subRt.anchorMax = new Vector2(0.95f, 0.13f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;
            subTxt = subObj.GetComponent<Text>();
            subTxt.font = resolvedFont;
            subTxt.fontSize = 24;
            subTxt.fontStyle = FontStyle.Bold;
            subTxt.alignment = TextAnchor.MiddleCenter;
            subTxt.color = accentColor;
            subTxt.raycastTarget = false;
            var subOut = subObj.GetComponent<Outline>();
            subOut.effectColor = new Color(0.04f, 0.02f, 0.08f, 1f);
            subOut.effectDistance = new Vector2(2f, -2f);
        }
#endif
    }
}
