using System;
using System.Collections;
using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using RPSClash.Events;
using RPSClash.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Box-free, raised 5-card fanned Hand Dock with white-framed playing cards,
    /// per-card Discard buttons, smooth pointer hover-lift animation and a floating Intel pill.
    /// Card clicks are published as play / discard intents; hotkeys arrive through the InputRouter.
    /// </summary>
    public sealed class ActionCommandDock : MonoBehaviour
    {
        [Serializable]
        public sealed class CardSlotUI
        {
            public GameObject slotRoot;
            public RectTransform slotRect;
            public Button playButton;
            public Button discardButton;
            public Image shadowImage;
            public Image outerCardImage;
            public Image frameImage;
            public Image faceImage;
            public Image accentBannerImage;
            public Image discardImage;
            public Image iconImage;
            public Text iconSymbolText;
            public Text categoryBadgeText;
            public Text titleText;
            public Text subtitleText;
            public CardSlotHoverHandler hoverHandler;
        }

        private static readonly Vector2 WheelCenterOffset = new Vector2(18f, -68f);
        private const float WheelRadius = 335f;
        private const float WheelMidAngleDeg = 128f;
        private const float WheelMaxArcSpanDeg = 80f;
        private const float WheelAngleStepDeg = 19f;
        private const float IdleWheelScale = 0.66f;
        private const float HoverRadialPopOut = 116f;
        private const float HoverScale = 1.08f;
        private const float AnimSpeed = 16f;
        private static readonly Vector2 DockHiddenOffset = new Vector2(360f, -360f);

        [Header("Event Channels")]
        [SerializeField] private HandUpdatedEventChannelSO onHandUpdatedChannel;
        [SerializeField] private IntelBannerEventChannelSO onIntelBannerChannel;
        [SerializeField] private GameEventChannelSO onPlayerSelectingChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private HudVisibilityEventChannelSO onHudVisibilityChannel;

        [Header("Action Choice Tracking")]
        [SerializeField] private ActionChoiceRequestEventChannelSO onActionChoiceRequestedChannel;
        [SerializeField] private ActionSelectedEventChannelSO onActionChoicePickedChannel;
        [SerializeField] private GameEventChannelSO onActionChoiceCancelledChannel;

        [Header("Intents")]
        [SerializeField] private CardSlotEventChannelSO onCardPlayRequestedChannel;
        [SerializeField] private CardSlotEventChannelSO onCardDiscardRequestedChannel;

        [Header("HUD Visibility Transition")]
        [SerializeField] private CanvasGroup dockCanvasGroup;

        [Header("Intel & Buff Strip")]
        [SerializeField] private Image intelBannerBackground;
        [SerializeField] private Text intelBannerText;

        [Header("Centered 5-Card Hand Slots")]
        [SerializeField] private List<CardSlotUI> cardSlots = new List<CardSlotUI>();

        [Header("Illustrated Card & HUD Art (@2x)")]
        [SerializeField] private Font customUiFont;
        [SerializeField] private Sprite discardHubSprite;
        [SerializeField] private Sprite cardRockSprite;
        [SerializeField] private Sprite cardPaperSprite;
        [SerializeField] private Sprite cardScissorsSprite;
        [SerializeField] private Sprite cardHoverRockSprite;
        [SerializeField] private Sprite cardHoverPaperSprite;
        [SerializeField] private Sprite cardHoverScissorsSprite;
        [SerializeField] private Sprite cardPeekSprite;
        [SerializeField] private Sprite cardExchangeSprite;
        [SerializeField] private Sprite cardGuardSprite;
        [SerializeField] private Sprite cardLockdownSprite;

        private bool _inputEnabled;
        private bool _choicePending;
        private IReadOnlyList<CardInstance> _cachedHand;
        private ActionSet _cachedActions;
        private CardProgression _cachedLevels;
        private float _pulseTimer;
        private int _hoveredSlotIndex = -1;
        private int _lastVisibleCardCount = -1;
        private RectTransform _dockRect;
        private Vector2 _dockBasePos;
        private bool _dockBaseCaptured;
        private Coroutine _hudVisibilityRoutine;
        private Coroutine _spinWheelRoutine;
        private float _wheelSpinAngleOffset;
        private GameObject _discardHubRoot;
        private Button _discardHubButton;
        private Image _discardHubBg;
        private Text _discardHubLabel;
        private RectTransform _discardHubRect;
        private int _discardsRemaining;
        private int _maxDiscardsPerRound = 2;
        private int _draggingSlotIndex = -1;
        private Vector3 _dragTargetWorldPos;
        private bool _hasDragWorldPos;
        private bool _isDragOverDiscardHub;
        private int _suppressClickSlotIndex = -1;
        private float _suppressClickClearTime;
        private AudioManager _audioManager;
        private readonly List<(RectTransform rect, Image bg, CanvasGroup cg)> _spinFillerCards = new List<(RectTransform, Image, CanvasGroup)>();
        private float _spinProgress01 = 1f;

        public static void ComputeFanPose(
            int slotIndex,
            int totalCount,
            bool isHovered,
            out Vector2 anchoredPos,
            out float zRotation,
            out float scale)
        {
            ComputeWheelPose(slotIndex, totalCount, isHovered, out anchoredPos, out zRotation, out scale);
        }

        /// <summary>
        /// Places hand cards along a partial circular wheel anchored at the bottom-right corner of the screen
        /// so only the outer arc peeks in at rest, while hovered cards slide radially inward into full view.
        /// </summary>
        public static void ComputeWheelPose(
            int slotIndex,
            int totalCount,
            bool isHovered,
            out Vector2 anchoredPos,
            out float zRotation,
            out float scale,
            float wheelAngleOffsetDeg = 0f)
        {
            if (totalCount <= 0)
            {
                anchoredPos = WheelCenterOffset + new Vector2(-WheelRadius * 0.63f, WheelRadius * 0.78f);
                zRotation = 39f;
                scale = IdleWheelScale;
                return;
            }

            float centerIndex = (totalCount - 1) * 0.5f;
            float span = Mathf.Min(WheelMaxArcSpanDeg, (totalCount - 1) * WheelAngleStepDeg);
            float step = totalCount > 1 ? span / (totalCount - 1) : 0f;
            float angleDeg = WheelMidAngleDeg + (centerIndex - slotIndex) * step + wheelAngleOffsetDeg;
            float angleRad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));

            float radius = WheelRadius + (isHovered ? HoverRadialPopOut : 0f);
            anchoredPos = WheelCenterOffset + dir * radius;

            if (isHovered)
            {
                anchoredPos.x = Mathf.Min(anchoredPos.x, -132f);
                anchoredPos.y = Mathf.Max(anchoredPos.y, 166f);
                zRotation = (angleDeg - 90f) * 0.22f;
                scale = HoverScale;
            }
            else
            {
                zRotation = angleDeg - 90f;
                scale = IdleWheelScale;
            }
        }

        private void Awake()
        {
            if (customUiFont != null) UiFontHelper.SetCustomFont(customUiFont);
            EnsureDockCanvasGroup();
            CaptureDockBasePosition();
            EnsureWheelCornerAnchors();
            EnsureProceduralSprites();
            BindHoverHandlers();
            WireButtonListeners();
            EnsureDiscardHub();
            UpdateDiscardHubVisuals();
            ApplyFanLayoutImmediate();
            UpdateCardSiblingOrder();
            SetDockVisibleImmediate(true);
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
            if (_spinWheelRoutine != null)
            {
                StopCoroutine(_spinWheelRoutine);
                _spinWheelRoutine = null;
                _wheelSpinAngleOffset = 0f;
                SetSpinFillerActive(false);
            }

            if (_hudVisibilityRoutine != null)
            {
                StopCoroutine(_hudVisibilityRoutine);
                _hudVisibilityRoutine = null;
            }
        }

        private void Update()
        {
            PollPointerHover();
            AnimateCardFan();
        }

        private const float CardHalfWidth = 96f;
        private const float CardHalfHeight = 128f;
        private Canvas _rootCanvas;

        /// <summary>
        /// Stable hover detection: hit-tests the pointer against each card's RESTING pose (which never moves),
        /// with hysteresis for the currently hovered card. This prevents the enter/exit flicker that happened
        /// when a card popped away from under the pointer and neighbouring cards stole the hover.
        /// </summary>
        private void PollPointerHover()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;

            if (Time.timeScale == 0f || !_inputEnabled || _choicePending || _spinWheelRoutine != null || _draggingSlotIndex >= 0)
            {
                if (_hoveredSlotIndex != -1)
                {
                    _hoveredSlotIndex = -1;
                    UpdateCardSiblingOrder();
                }
                return;
            }

            if (_rootCanvas == null)
            {
                Canvas c = GetComponentInParent<Canvas>();
                _rootCanvas = c != null ? c.rootCanvas : null;
            }

            RectTransform space = null;
            for (int i = 0; i < cardSlots.Count && space == null; i++)
            {
                RectTransform r = GetSlotRect(cardSlots[i]);
                if (r != null) space = r.parent as RectTransform;
            }
            if (space == null) return;

            Camera cam = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _rootCanvas.worldCamera
                : null;
            Vector2 screen = mouse.position.ReadValue();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(space, screen, cam, out Vector2 local))
            {
                return;
            }

            // Slots are anchored to the bottom-right corner of the parent row.
            Vector2 anchorRef = new Vector2(space.rect.xMax, space.rect.yMin);
            Vector2 p = local - anchorRef;

            int activeCount = GetActiveSlotCount();

            // Hysteresis: keep the current card while the pointer stays inside its resting OR popped footprint.
            if (_hoveredSlotIndex >= 0 && _hoveredSlotIndex < cardSlots.Count)
            {
                int vi = VisibleIndexOf(_hoveredSlotIndex);
                if (vi >= 0 &&
                    (PointInCardPose(p, vi, activeCount, false) || PointInCardPose(p, vi, activeCount, true)))
                {
                    return;
                }
            }

            // Otherwise pick the top-most card (highest index draws on top) whose resting footprint contains the pointer.
            int found = -1;
            int visible = 0;
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot == null || !slot.slotRoot.activeSelf) continue;
                if (PointInCardPose(p, visible, activeCount, false))
                {
                    found = i;
                }
                visible++;
            }

            if (found != _hoveredSlotIndex)
            {
                _hoveredSlotIndex = found;
                UpdateCardSiblingOrder();
            }
        }

        private int VisibleIndexOf(int slotIndex)
        {
            int visible = 0;
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot == null || !slot.slotRoot.activeSelf) continue;
                if (i == slotIndex) return visible;
                visible++;
            }
            return -1;
        }

        private static bool PointInCardPose(Vector2 p, int visibleIndex, int activeCount, bool hovered)
        {
            ComputeWheelPose(visibleIndex, activeCount, hovered, out Vector2 pos, out float rotZ, out float scale);
            Vector2 d = p - pos;
            float rad = -rotZ * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float x = (d.x * cos - d.y * sin) / Mathf.Max(0.01f, scale);
            float y = (d.x * sin + d.y * cos) / Mathf.Max(0.01f, scale);
            return Mathf.Abs(x) <= CardHalfWidth && Mathf.Abs(y) <= CardHalfHeight;
        }

        public void SetHoveredSlot(int slotIndex)
        {
            if (!_inputEnabled || _choicePending)
            {
                return;
            }

            if (slotIndex < 0 || slotIndex >= cardSlots.Count) return;
            _hoveredSlotIndex = slotIndex;
            UpdateCardSiblingOrder();
        }

        public void ClearHoveredSlot(int slotIndex)
        {
            if (_hoveredSlotIndex != slotIndex) return;
            _hoveredSlotIndex = -1;
            UpdateCardSiblingOrder();
        }

        public void ApplyFanLayoutImmediate()
        {
            EnsureWheelCornerAnchors();
            int activeCount = GetActiveSlotCount();
            int visibleIndex = 0;

            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot == null || !slot.slotRoot.activeSelf) continue;

                RectTransform rect = GetSlotRect(slot);
                if (rect == null)
                {
                    visibleIndex++;
                    continue;
                }

                ComputeFanPose(visibleIndex, activeCount, isHovered: false, out Vector2 pos, out float rotZ, out float scale);
                rect.anchoredPosition = pos;
                rect.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                rect.localScale = Vector3.one * scale;
                visibleIndex++;
            }

            _lastVisibleCardCount = activeCount;
        }

        /// <summary>
        /// Target for the GameEventListener on the stage-finished channel.
        /// </summary>
        public void DisableInput()
        {
            SetInputEnabled(false);
            _choicePending = false;
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled)
            {
                _hoveredSlotIndex = -1;
                UpdateCardSiblingOrder();
            }

            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot == null) continue;
                if (slot.playButton != null) slot.playButton.interactable = enabled;
                if (slot.discardButton != null) slot.discardButton.interactable = enabled;
            }
        }

        public void SetIntelBanner(string text, bool hasActiveAlert)
        {
            GameObject bannerRoot = intelBannerBackground != null
                ? intelBannerBackground.gameObject
                : (intelBannerText != null ? intelBannerText.gameObject : null);
            if (bannerRoot != null && bannerRoot.activeSelf)
            {
                bannerRoot.SetActive(false);
            }

            if (intelBannerText != null && intelBannerText.gameObject.activeSelf)
            {
                intelBannerText.gameObject.SetActive(false);
            }
        }

        public void RefreshHand(HandUpdatedPayload payload)
        {
            EnsureProceduralSprites();

            _cachedHand = payload.Hand;
            _cachedActions = payload.PlayerActions;
            _cachedLevels = payload.CardLevels;
            _inputEnabled = payload.InputEnabled;
            if (!_inputEnabled)
            {
                _hoveredSlotIndex = -1;
            }

            bool hasUnlockedAlternative = HasAlternativeBasicCard(payload.Hand, payload.LockedPlayerAction);
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot == null) continue;

                bool hasCard = payload.Hand != null && i < payload.Hand.Count && payload.Hand[i] != null;
                if (slot.slotRoot != null)
                {
                    slot.slotRoot.SetActive(hasCard);
                }

                if (!hasCard) continue;

                CardInstance card = payload.Hand[i];
                ApplyCardSlotVisual(slot, i, card, LevelOf(card), payload.ActionVisualSet);

                bool isLockedByEnemy = hasUnlockedAlternative
                    && payload.LockedPlayerAction.HasValue
                    && card.IsBasic
                    && card.BasicAction == payload.LockedPlayerAction.Value;

                bool canPlayCard = payload.InputEnabled && !isLockedByEnemy;
                if (canPlayCard && !card.IsBasic && payload.MaxPowerUpsPerRound > 0)
                {
                    canPlayCard = payload.PowerUpsRemaining > 0;
                }

                if (isLockedByEnemy && slot.outerCardImage != null)
                {
                    slot.outerCardImage.color = new Color(0.45f, 0.36f, 0.48f, 0.82f);
                }

                if (slot.playButton != null)
                {
                    slot.playButton.interactable = canPlayCard;
                }

                bool canDiscard = payload.InputEnabled
                    && (payload.MaxDiscardsPerRound <= 0 || payload.DiscardsRemaining > 0);
                if (slot.discardButton != null)
                {
                    slot.discardButton.gameObject.SetActive(false);
                    slot.discardButton.interactable = canDiscard;
                }
            }

            _discardsRemaining = payload.DiscardsRemaining;
            _maxDiscardsPerRound = payload.MaxDiscardsPerRound;
            if (!payload.InputEnabled)
            {
                _draggingSlotIndex = -1;
                _isDragOverDiscardHub = false;
            }
            UpdateDiscardHubVisuals();

            int activeCount = GetActiveSlotCount();
            if (_lastVisibleCardCount != activeCount)
            {
                ApplyFanLayoutImmediate();
            }

            UpdateCardSiblingOrder();
        }

        private void SubscribeChannels()
        {
            if (onHandUpdatedChannel != null)
            {
                onHandUpdatedChannel.OnEventRaised.RemoveListener(RefreshHand);
                onHandUpdatedChannel.OnEventRaised.AddListener(RefreshHand);
            }

            if (onIntelBannerChannel != null)
            {
                onIntelBannerChannel.OnEventRaised.RemoveListener(HandleIntelBanner);
                onIntelBannerChannel.OnEventRaised.AddListener(HandleIntelBanner);
            }

            if (onPlayerSelectingChannel != null)
            {
                onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
                onPlayerSelectingChannel.OnEventRaised.AddListener(HandlePlayerSelecting);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(ClearChoicePending);
                onHideOverlaysChannel.OnEventRaised.AddListener(ClearChoicePending);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
                onHudVisibilityChannel.OnEventRaised.AddListener(HandleHudVisibility);
            }

            if (onActionChoiceRequestedChannel != null)
            {
                onActionChoiceRequestedChannel.OnEventRaised.RemoveListener(HandleChoiceRequested);
                onActionChoiceRequestedChannel.OnEventRaised.AddListener(HandleChoiceRequested);
            }

            if (onActionChoicePickedChannel != null)
            {
                onActionChoicePickedChannel.OnEventRaised.RemoveListener(HandleChoicePicked);
                onActionChoicePickedChannel.OnEventRaised.AddListener(HandleChoicePicked);
            }

            if (onActionChoiceCancelledChannel != null)
            {
                onActionChoiceCancelledChannel.OnEventRaised.RemoveListener(ClearChoicePending);
                onActionChoiceCancelledChannel.OnEventRaised.AddListener(ClearChoicePending);
            }

            DeckSpinWheelNotifier.OnDeckSpinRequested -= HandleDeckSpinRequested;
            DeckSpinWheelNotifier.OnDeckSpinRequested += HandleDeckSpinRequested;
        }

        private void UnsubscribeChannels()
        {
            if (onHandUpdatedChannel != null)
            {
                onHandUpdatedChannel.OnEventRaised.RemoveListener(RefreshHand);
            }

            if (onIntelBannerChannel != null)
            {
                onIntelBannerChannel.OnEventRaised.RemoveListener(HandleIntelBanner);
            }

            if (onPlayerSelectingChannel != null)
            {
                onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(ClearChoicePending);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
            }

            if (onActionChoiceRequestedChannel != null) onActionChoiceRequestedChannel.OnEventRaised.RemoveListener(HandleChoiceRequested);
            if (onActionChoicePickedChannel != null) onActionChoicePickedChannel.OnEventRaised.RemoveListener(HandleChoicePicked);
            if (onActionChoiceCancelledChannel != null) onActionChoiceCancelledChannel.OnEventRaised.RemoveListener(ClearChoicePending);
            DeckSpinWheelNotifier.OnDeckSpinRequested -= HandleDeckSpinRequested;
        }

        private void HandleDeckSpinRequested(float durationSeconds)
        {
            if (_spinWheelRoutine != null)
            {
                StopCoroutine(_spinWheelRoutine);
                _spinWheelRoutine = null;
            }

            if (!gameObject.activeInHierarchy)
            {
                _wheelSpinAngleOffset = 0f;
                return;
            }

            _spinWheelRoutine = StartCoroutine(PlaySpinWheelRoutine(Mathf.Max(0.4f, durationSeconds)));
        }

        private IEnumerator PlaySpinWheelRoutine(float duration)
        {
            _hoveredSlotIndex = -1;
            _draggingSlotIndex = -1;
            _isDragOverDiscardHub = false;
            UpdateDiscardHubVisuals();

            if (_audioManager == null)
            {
                _audioManager = FindFirstObjectByType<AudioManager>();
            }

            const float startAngle = 1800f; // 5 full turns: extended fast spin -> slow roulette stop
            const float pegStepDeg = 22.5f;
            int lastPegIndex = Mathf.FloorToInt(startAngle / pegStepDeg);
            EnsureSpinFillerCards();
            SetSpinFillerActive(true);
            _spinProgress01 = 0f;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                _spinProgress01 = u;
                float easeOut = 1f - Mathf.Pow(1f - u, 3.6f);
                _wheelSpinAngleOffset = Mathf.Lerp(startAngle, 0f, easeOut);

                int currentPegIndex = Mathf.FloorToInt(_wheelSpinAngleOffset / pegStepDeg);
                if (currentPegIndex != lastPegIndex)
                {
                    lastPegIndex = currentPegIndex;
                    float speed01 = Mathf.Pow(1f - u, 3f);
                    _audioManager?.PlaySpinWheelTick(speed01);
                }
                yield return null;
            }

            _wheelSpinAngleOffset = 0f;
            _spinProgress01 = 1f;
            _spinWheelRoutine = null;
            SetSpinFillerActive(false);
            _audioManager?.PlaySpinWheelStop();
        }

        private void EnsureSpinFillerCards()
        {
            if (_spinFillerCards.Count > 0) return;

            Transform parent = transform;
            for (int i = 0; i < cardSlots.Count; i++)
            {
                RectTransform r = GetSlotRect(cardSlots[i]);
                if (r != null && r.parent != null)
                {
                    parent = r.parent;
                    break;
                }
            }

            const int fillerCount = 14; // 5 hand cards + 14 filler cards = 19 cards @ ~18.95 deg = full 360° ring
            Color[] colors =
            {
                new Color(0.68f, 0.24f, 0.22f, 1f),
                new Color(0.22f, 0.46f, 0.78f, 1f),
                new Color(0.76f, 0.54f, 0.16f, 1f),
                new Color(0.46f, 0.22f, 0.68f, 1f)
            };

            for (int i = 0; i < fillerCount; i++)
            {
                var cardObj = new GameObject($"SpinFillerCard_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
                cardObj.transform.SetParent(parent, false);
                cardObj.transform.SetAsFirstSibling();

                var rect = cardObj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(CardHalfWidth * 2f, CardHalfHeight * 2f);

                var bg = cardObj.GetComponent<Image>();
                bg.sprite = UiFontHelper.GetRoundedRectSprite();
                bg.type = bg.sprite != null && bg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                bg.color = Color.white;
                bg.raycastTarget = false;

                var ol = cardObj.AddComponent<Outline>();
                ol.effectColor = new Color(0.06f, 0.03f, 0.10f, 1f);
                ol.effectDistance = new Vector2(3f, -3f);

                var innerObj = new GameObject("Inner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                innerObj.transform.SetParent(cardObj.transform, false);
                var iRect = innerObj.GetComponent<RectTransform>();
                iRect.anchorMin = Vector2.zero;
                iRect.anchorMax = Vector2.one;
                iRect.offsetMin = new Vector2(12f, 12f);
                iRect.offsetMax = new Vector2(-12f, -12f);
                var iImg = innerObj.GetComponent<Image>();
                iImg.sprite = UiFontHelper.GetRoundedRectSprite();
                iImg.type = iImg.sprite != null && iImg.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                iImg.color = colors[i % colors.Length];
                iImg.raycastTarget = false;

                var lblObj = new GameObject("Emblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                lblObj.transform.SetParent(innerObj.transform, false);
                var lRect = lblObj.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = Vector2.zero;
                lRect.offsetMax = Vector2.zero;
                var txt = lblObj.GetComponent<Text>();
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                txt.fontSize = 32;
                txt.fontStyle = FontStyle.BoldAndItalic;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.text = "RPS\n★";
                txt.color = new Color(1f, 0.90f, 0.34f, 1f);
                txt.raycastTarget = false;

                var cg = cardObj.GetComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;

                cardObj.SetActive(false);
                _spinFillerCards.Add((rect, bg, cg));
            }
        }

        private void SetSpinFillerActive(bool active)
        {
            for (int i = 0; i < _spinFillerCards.Count; i++)
            {
                if (_spinFillerCards[i].rect != null)
                {
                    _spinFillerCards[i].rect.gameObject.SetActive(active);
                }
            }
        }

        private void EnsureDiscardHub()
        {
            if (_discardHubRoot != null) return;

            var hubObj = new GameObject("CenterDiscardHub", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            hubObj.transform.SetParent(transform, false);
            hubObj.transform.SetAsLastSibling();

            var rect = hubObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-78f, 78f);
            rect.sizeDelta = new Vector2(118f, 118f);

            var bg = hubObj.GetComponent<Image>();
            bg.sprite = discardHubSprite != null ? discardHubSprite : UiFontHelper.GetCircleSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = discardHubSprite != null;
            bg.color = discardHubSprite != null ? Color.white : new Color(0.58f, 0.14f, 0.22f, 0.96f);

            if (discardHubSprite == null)
            {
                var ol = hubObj.AddComponent<Outline>();
                ol.effectColor = new Color(0.98f, 0.84f, 0.26f, 1f);
                ol.effectDistance = new Vector2(3f, -3f);
            }

            var btn = hubObj.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.interactable = false;

            var lblObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            lblObj.transform.SetParent(hubObj.transform, false);
            var lRect = lblObj.GetComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = new Vector2(10f, 10f);
            lRect.offsetMax = new Vector2(-10f, -10f);

            var txt = lblObj.GetComponent<Text>();
            txt.font = UiFontHelper.GetCustomFont(customUiFont);
            txt.fontSize = 18;
            txt.fontStyle = FontStyle.BoldAndItalic;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.raycastTarget = false;
            var txtOl = lblObj.AddComponent<Outline>();
            txtOl.effectColor = new Color(0.05f, 0.02f, 0.08f, 1f);
            txtOl.effectDistance = new Vector2(2f, -2f);

            _discardHubRoot = hubObj;
            _discardHubButton = btn;
            _discardHubBg = bg;
            _discardHubLabel = txt;
            _discardHubRect = rect;
        }

        private void UpdateDiscardHubVisuals()
        {
            if (_discardHubRoot == null) return;
            _discardHubRoot.transform.SetAsLastSibling();

            bool canDiscard = _inputEnabled && !_choicePending && (_maxDiscardsPerRound <= 0 || _discardsRemaining > 0);
            if (_discardHubRect != null)
            {
                _discardHubRect.localScale = _isDragOverDiscardHub && canDiscard
                    ? Vector3.one * 1.15f
                    : Vector3.one;
            }

            if (_discardHubBg != null)
            {
                if (discardHubSprite != null)
                {
                    _discardHubBg.sprite = discardHubSprite;
                    _discardHubBg.preserveAspect = true;
                    _discardHubBg.color = _isDragOverDiscardHub && canDiscard
                        ? new Color(1f, 0.55f, 0.55f, 1f)
                        : (canDiscard ? Color.white : new Color(0.65f, 0.65f, 0.65f, 0.78f));
                }
                else if (_isDragOverDiscardHub && canDiscard)
                {
                    _discardHubBg.color = new Color(0.98f, 0.24f, 0.24f, 1f);
                }
                else if (canDiscard)
                {
                    _discardHubBg.color = new Color(0.56f, 0.14f, 0.22f, 0.96f);
                }
                else
                {
                    _discardHubBg.color = new Color(0.24f, 0.20f, 0.26f, 0.78f);
                }
            }

            if (_discardHubLabel != null)
            {
                string countText = _maxDiscardsPerRound > 0 ? $"{_discardsRemaining}/{_maxDiscardsPerRound}" : "∞";
                _discardHubLabel.text = _isDragOverDiscardHub && canDiscard
                    ? "DROP TO\nDISCARD"
                    : $"DISCARD\n{countText}";
            }
        }

        public void BeginCardDrag(int slotIndex, Vector2 screenPos, Camera eventCamera)
        {
            if (!_inputEnabled || _choicePending || _spinWheelRoutine != null) return;
            if (slotIndex < 0 || slotIndex >= cardSlots.Count) return;
            if (_maxDiscardsPerRound > 0 && _discardsRemaining <= 0) return;

            CardSlotUI slot = cardSlots[slotIndex];
            if (slot?.slotRoot == null || !slot.slotRoot.activeSelf) return;

            _draggingSlotIndex = slotIndex;
            _hoveredSlotIndex = -1;
            UpdateCardSiblingOrder();
            UpdateCardDrag(slotIndex, screenPos, eventCamera);
        }

        public void UpdateCardDrag(int slotIndex, Vector2 screenPos, Camera eventCamera)
        {
            if (_draggingSlotIndex != slotIndex || slotIndex < 0 || slotIndex >= cardSlots.Count) return;

            RectTransform slotRect = GetSlotRect(cardSlots[slotIndex]);
            if (slotRect != null)
            {
                RectTransform refRect = slotRect.parent as RectTransform ?? slotRect;
                if (RectTransformUtility.ScreenPointToWorldPointInRectangle(refRect, screenPos, eventCamera, out Vector3 worldPoint))
                {
                    _dragTargetWorldPos = worldPoint;
                    _hasDragWorldPos = true;
                }
            }

            bool overHub = IsPointerOverDiscardHub(screenPos, eventCamera);
            if (overHub != _isDragOverDiscardHub)
            {
                _isDragOverDiscardHub = overHub;
                UpdateDiscardHubVisuals();
            }
        }

        public void EndCardDrag(int slotIndex, Vector2 screenPos, Camera eventCamera)
        {
            if (_draggingSlotIndex != slotIndex) return;

            _suppressClickSlotIndex = slotIndex;
            _suppressClickClearTime = Time.unscaledTime + 0.15f;

            bool canDiscard = _inputEnabled && !_choicePending && (_maxDiscardsPerRound <= 0 || _discardsRemaining > 0);
            bool shouldDiscard = canDiscard && IsPointerOverDiscardHub(screenPos, eventCamera);

            _draggingSlotIndex = -1;
            _hasDragWorldPos = false;
            _isDragOverDiscardHub = false;
            UpdateDiscardHubVisuals();
            UpdateCardSiblingOrder();

            if (shouldDiscard)
            {
                onCardDiscardRequestedChannel?.Raise(slotIndex);
            }
        }

        private bool IsPointerOverDiscardHub(Vector2 screenPos, Camera eventCamera)
        {
            if (_discardHubRect == null || !_discardHubRoot.activeInHierarchy) return false;
            if (RectTransformUtility.RectangleContainsScreenPoint(_discardHubRect, screenPos, eventCamera))
            {
                return true;
            }

            Vector2 hubScreen = RectTransformUtility.WorldToScreenPoint(eventCamera, _discardHubRect.position);
            return Vector2.Distance(screenPos, hubScreen) <= 92f;
        }

        private void HandleChoiceRequested(ActionChoiceRequestPayload payload)
        {
            _choicePending = true;
            _hoveredSlotIndex = -1;
            UpdateCardSiblingOrder();
        }

        private void HandleChoicePicked(ActionType action)
        {
            ClearChoicePending();
        }

        private void ClearChoicePending()
        {
            _choicePending = false;
        }

        private void HandleHudVisibility(HudVisibilityPayload payload)
        {
            EnsureDockCanvasGroup();
            CaptureDockBasePosition();

            if (!payload.Visible)
            {
                _hoveredSlotIndex = -1;
                UpdateCardSiblingOrder();
                ClearChoicePending();
            }

            if (_hudVisibilityRoutine != null)
            {
                StopCoroutine(_hudVisibilityRoutine);
                _hudVisibilityRoutine = null;
            }

            if (payload.Duration <= 0.01f || !gameObject.activeInHierarchy)
            {
                SetDockVisibleImmediate(payload.Visible);
                return;
            }

            _hudVisibilityRoutine = StartCoroutine(AnimateDockVisibilityRoutine(payload.Visible, payload.Duration));
        }

        private void EnsureDockCanvasGroup()
        {
            if (_dockRect == null) _dockRect = GetComponent<RectTransform>();
            if (dockCanvasGroup == null)
            {
                dockCanvasGroup = GetComponent<CanvasGroup>();
                if (dockCanvasGroup == null)
                {
                    dockCanvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }
        }

        private void CaptureDockBasePosition()
        {
            if (_dockBaseCaptured) return;
            if (_dockRect == null) _dockRect = GetComponent<RectTransform>();
            if (_dockRect != null)
            {
                _dockBasePos = _dockRect.anchoredPosition;
                _dockBaseCaptured = true;
            }
        }

        private void SetDockVisibleImmediate(bool visible)
        {
            EnsureDockCanvasGroup();
            CaptureDockBasePosition();

            if (_dockRect != null)
            {
                _dockRect.anchoredPosition = visible ? _dockBasePos : _dockBasePos + DockHiddenOffset;
            }

            if (dockCanvasGroup != null)
            {
                dockCanvasGroup.alpha = visible ? 1f : 0f;
                dockCanvasGroup.interactable = visible;
                dockCanvasGroup.blocksRaycasts = visible;
            }
        }

        private IEnumerator AnimateDockVisibilityRoutine(bool visible, float duration)
        {
            Vector2 startPos = _dockRect != null ? _dockRect.anchoredPosition : _dockBasePos;
            Vector2 targetPos = visible ? _dockBasePos : _dockBasePos + DockHiddenOffset;
            float startAlpha = dockCanvasGroup != null ? dockCanvasGroup.alpha : (visible ? 0f : 1f);
            float targetAlpha = visible ? 1f : 0f;

            if (dockCanvasGroup != null)
            {
                dockCanvasGroup.interactable = false;
                dockCanvasGroup.blocksRaycasts = false;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (_dockRect != null) _dockRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, t);
                if (dockCanvasGroup != null) dockCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                yield return null;
            }

            SetDockVisibleImmediate(visible);
            _hudVisibilityRoutine = null;
        }

        private void HandleIntelBanner(IntelBannerPayload payload)
        {
            SetIntelBanner(payload.BannerText, payload.HasActiveAlert);
        }

        private void HandlePlayerSelecting()
        {
            SetInputEnabled(true);
        }

        private void EnsureProceduralSprites()
        {
            EnsureRoundedSliced(intelBannerBackground);

            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot == null) continue;

                if (slot.slotRect == null && slot.slotRoot != null)
                {
                    slot.slotRect = slot.slotRoot.GetComponent<RectTransform>();
                }

                EnsureRoundedSliced(slot.shadowImage);
                EnsureRoundedSliced(slot.outerCardImage);
                EnsureRoundedSliced(slot.frameImage);
                EnsureRoundedSliced(slot.faceImage);
                EnsureRoundedSliced(slot.accentBannerImage);
                EnsureRoundedSliced(slot.discardImage);

                if (slot.iconImage != null && slot.iconImage.sprite == null)
                {
                    slot.iconImage.sprite = UiFontHelper.GetCircleSprite();
                    slot.iconImage.type = Image.Type.Simple;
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

        private void BindHoverHandlers()
        {
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot == null) continue;

                CardSlotHoverHandler handler = slot.hoverHandler != null
                    ? slot.hoverHandler
                    : slot.slotRoot.GetComponent<CardSlotHoverHandler>();
                if (handler == null)
                {
                    handler = slot.slotRoot.AddComponent<CardSlotHoverHandler>();
                }

                handler.Bind(this, i);
                slot.hoverHandler = handler;
            }
        }

        private void WireButtonListeners()
        {
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot == null) continue;

                int slotIndex = i;
                if (slot.playButton != null)
                {
                    slot.playButton.onClick.RemoveAllListeners();
                    slot.playButton.onClick.AddListener(() => TriggerCardSlot(slotIndex));
                }

                if (slot.discardButton != null)
                {
                    slot.discardButton.onClick.RemoveAllListeners();
                    slot.discardButton.onClick.AddListener(() => TriggerDiscardSlot(slotIndex));
                }
            }
        }

        private void TriggerCardSlot(int slotIndex)
        {
            if (!_inputEnabled || _choicePending || _spinWheelRoutine != null) return;
            if (slotIndex < 0 || slotIndex >= cardSlots.Count) return;

            if (_suppressClickSlotIndex == slotIndex && Time.unscaledTime <= _suppressClickClearTime)
            {
                _suppressClickSlotIndex = -1;
                return;
            }

            CardSlotUI slot = cardSlots[slotIndex];
            if (slot?.playButton != null && !slot.playButton.interactable) return;

            onCardPlayRequestedChannel?.Raise(slotIndex);
        }

        private void TriggerDiscardSlot(int slotIndex)
        {
            if (!_inputEnabled || _choicePending) return;
            if (slotIndex < 0 || slotIndex >= cardSlots.Count) return;

            CardSlotUI slot = cardSlots[slotIndex];
            if (slot?.discardButton != null && !slot.discardButton.interactable) return;

            onCardDiscardRequestedChannel?.Raise(slotIndex);
        }

        private int GetActiveSlotCount()
        {
            int count = 0;
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot != null && slot.slotRoot.activeSelf)
                {
                    count++;
                }
            }

            return count > 0 ? count : cardSlots.Count;
        }

        private static RectTransform GetSlotRect(CardSlotUI slot)
        {
            if (slot == null) return null;
            if (slot.slotRect != null) return slot.slotRect;
            if (slot.slotRoot != null)
            {
                slot.slotRect = slot.slotRoot.GetComponent<RectTransform>();
            }
            return slot.slotRect;
        }

        private void EnsureWheelCornerAnchors()
        {
            for (int i = 0; i < cardSlots.Count; i++)
            {
                RectTransform rect = GetSlotRect(cardSlots[i]);
                if (rect == null) continue;

                if (rect.parent is RectTransform rowRect)
                {
                    rowRect.anchorMin = Vector2.zero;
                    rowRect.anchorMax = Vector2.one;
                    rowRect.offsetMin = Vector2.zero;
                    rowRect.offsetMax = Vector2.zero;
                    rowRect.anchoredPosition = Vector2.zero;
                }

                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(CardHalfWidth * 2f, CardHalfHeight * 2f);
            }
        }

        private void UpdateCardSiblingOrder()
        {
            int sibling = 0;
            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot == null) continue;
                slot.slotRoot.transform.SetSiblingIndex(sibling++);
            }

            if (_hoveredSlotIndex >= 0 && _hoveredSlotIndex < cardSlots.Count)
            {
                CardSlotUI hovered = cardSlots[_hoveredSlotIndex];
                if (hovered?.slotRoot != null && hovered.slotRoot.activeSelf)
                {
                    hovered.slotRoot.transform.SetAsLastSibling();
                }
            }
        }

        private void AnimateCardFan()
        {
            _pulseTimer += Time.deltaTime * 4f;
            bool isSpinning = _spinWheelRoutine != null;
            float lerpT = 1f - Mathf.Exp(-AnimSpeed * Time.deltaTime);
            int activeCount = GetActiveSlotCount();
            int visibleIndex = 0;
            bool modalOpen = _choicePending;

            for (int i = 0; i < cardSlots.Count; i++)
            {
                CardSlotUI slot = cardSlots[i];
                if (slot?.slotRoot == null || !slot.slotRoot.activeSelf) continue;

                RectTransform rect = GetSlotRect(slot);
                if (rect == null)
                {
                    visibleIndex++;
                    continue;
                }

                if (i == _draggingSlotIndex && !isSpinning)
                {
                    if (_hasDragWorldPos)
                    {
                        rect.position = _dragTargetWorldPos;
                    }
                    rect.localRotation = Quaternion.Slerp(rect.localRotation, Quaternion.identity, lerpT);
                    rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * 0.78f, lerpT);
                    visibleIndex++;
                    continue;
                }

                bool isHovered = i == _hoveredSlotIndex && _inputEnabled && !modalOpen && !isSpinning && _draggingSlotIndex < 0;
                ComputeWheelPose(visibleIndex, activeCount, isHovered, out Vector2 targetPos, out float targetRot, out float targetScale, _wheelSpinAngleOffset);

                if (isSpinning)
                {
                    rect.anchoredPosition = targetPos;
                    rect.localRotation = Quaternion.Euler(0f, 0f, targetRot);
                    rect.localScale = Vector3.one * targetScale;
                }
                else
                {
                    if (!isHovered && IsHighlightCard(i))
                    {
                        targetScale *= 1f + Mathf.Sin(_pulseTimer) * 0.02f;
                    }

                    rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, targetPos, lerpT);
                    rect.localRotation = Quaternion.Slerp(rect.localRotation, Quaternion.Euler(0f, 0f, targetRot), lerpT);
                    rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * targetScale, lerpT);
                }
                visibleIndex++;
            }

            if (isSpinning && _spinFillerCards.Count > 0)
            {
                float step = activeCount > 1 ? Mathf.Min(WheelMaxArcSpanDeg, (activeCount - 1) * WheelAngleStepDeg) / (activeCount - 1) : WheelAngleStepDeg;
                float firstAngle = WheelMidAngleDeg + ((activeCount - 1) * 0.5f) * step;
                float fillerFade = _spinProgress01 < 0.78f ? 1f : Mathf.Clamp01(1f - (_spinProgress01 - 0.78f) / 0.22f);
                float fillerStep = (360f - (activeCount - 1) * step) / (_spinFillerCards.Count + 1);

                for (int f = 0; f < _spinFillerCards.Count; f++)
                {
                    var filler = _spinFillerCards[f];
                    if (filler.rect == null) continue;

                    float angleDeg = firstAngle + (f + 1) * fillerStep + _wheelSpinAngleOffset;
                    float angleRad = angleDeg * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));

                    filler.rect.anchoredPosition = WheelCenterOffset + dir * WheelRadius;
                    filler.rect.localRotation = Quaternion.Euler(0f, 0f, angleDeg - 90f);
                    filler.rect.localScale = Vector3.one * (IdleWheelScale * Mathf.Lerp(0.35f, 1f, fillerFade));
                    if (filler.cg != null) filler.cg.alpha = fillerFade;
                }
            }
        }

        private static bool HasAlternativeBasicCard(IReadOnlyList<CardInstance> hand, ActionType? lockedAction)
        {
            if (hand == null || !lockedAction.HasValue) return false;
            for (int i = 0; i < hand.Count; i++)
            {
                CardInstance c = hand[i];
                if (c != null && c.IsBasic && c.BasicAction != lockedAction.Value)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsHighlightCard(int slotIndex)
        {
            if (_cachedHand == null || slotIndex < 0 || slotIndex >= _cachedHand.Count) return false;
            CardInstance card = _cachedHand[slotIndex];
            if (card == null) return false;

            if (card.IsBasic && _cachedActions != null)
            {
                return LevelOf(card) >= CardProgression.MaxLevel;
            }

            return card.Rarity == CardRarity.Rare;
        }

        private Sprite ResolveCardArtSprite(CardInstance card, bool isHovered)
        {
            if (card == null) return null;
            if (card.IsBasic)
            {
                if (isHovered)
                {
                    Sprite hoverSprite = card.BasicAction switch
                    {
                        ActionType.Rock => cardHoverRockSprite,
                        ActionType.Paper => cardHoverPaperSprite,
                        ActionType.Scissors => cardHoverScissorsSprite,
                        _ => null
                    };
                    if (hoverSprite != null) return hoverSprite;
                }

                return card.BasicAction switch
                {
                    ActionType.Rock => cardRockSprite,
                    ActionType.Paper => cardPaperSprite,
                    ActionType.Scissors => cardScissorsSprite,
                    _ => null
                };
            }

            return card.PowerUp switch
            {
                PowerUpType.Peek => cardPeekSprite,
                PowerUpType.Exchange => cardExchangeSprite,
                PowerUpType.Guard => cardGuardSprite,
                PowerUpType.Lockdown => cardLockdownSprite,
                _ => null
            };
        }

        private void ApplyCardSlotVisual(
            CardSlotUI slot,
            int slotIndex,
            CardInstance card,
            int level,
            ActionVisualSetSO visualSet)
        {
            Sprite illustratedCard = ResolveCardArtSprite(card, isHovered: false);
            bool useIllustrated = illustratedCard != null && slot.outerCardImage != null;

            if (useIllustrated)
            {
                slot.outerCardImage.sprite = illustratedCard;
                slot.outerCardImage.type = Image.Type.Simple;
                slot.outerCardImage.preserveAspect = true;
                slot.outerCardImage.color = Color.white;
            }

            if (slot.frameImage != null) slot.frameImage.gameObject.SetActive(!useIllustrated);
            if (slot.faceImage != null) slot.faceImage.gameObject.SetActive(!useIllustrated);
            if (slot.accentBannerImage != null) slot.accentBannerImage.gameObject.SetActive(!useIllustrated);
            if (slot.iconImage != null) slot.iconImage.gameObject.SetActive(!useIllustrated);
            if (slot.iconSymbolText != null) slot.iconSymbolText.gameObject.SetActive(!useIllustrated);
            if (slot.categoryBadgeText != null) slot.categoryBadgeText.gameObject.SetActive(!useIllustrated);
            if (slot.titleText != null) slot.titleText.gameObject.SetActive(!useIllustrated);
            if (slot.subtitleText != null) slot.subtitleText.gameObject.SetActive(!useIllustrated);

            if (useIllustrated)
            {
                return;
            }

            if (slot.outerCardImage != null)
            {
                slot.outerCardImage.color = Color.white;
            }

            if (slot.faceImage != null)
            {
                slot.faceImage.color = new Color(0.99f, 0.99f, 0.98f, 1f);
            }

            if (card.IsBasic)
            {
                Color actionTint = CardVisualStyle.GetBasicActionTint(card.BasicAction);
                Color borderTint = CardVisualStyle.GetFrameColor(card, level);

                if (slot.frameImage != null)
                {
                    slot.frameImage.color = borderTint;
                }

                if (slot.accentBannerImage != null)
                {
                    slot.accentBannerImage.color = new Color(borderTint.r, borderTint.g, borderTint.b, 0.14f);
                }

                if (slot.iconImage != null)
                {
                    Sprite externalSprite = visualSet != null ? visualSet.GetSprite(card.BasicAction, level) : null;
                    if (externalSprite != null)
                    {
                        slot.iconImage.sprite = externalSprite;
                        slot.iconImage.type = Image.Type.Simple;
                        slot.iconImage.preserveAspect = true;
                        slot.iconImage.color = Color.white;
                        if (slot.iconSymbolText != null) slot.iconSymbolText.text = string.Empty;
                    }
                    else
                    {
                        slot.iconImage.sprite = UiFontHelper.GetCircleSprite();
                        slot.iconImage.type = Image.Type.Simple;
                        slot.iconImage.preserveAspect = false;
                        slot.iconImage.color = actionTint;
                        if (slot.iconSymbolText != null)
                        {
                            slot.iconSymbolText.text = card.IconTag;
                            slot.iconSymbolText.color = Color.white;
                        }
                    }
                }
                else if (slot.iconSymbolText != null)
                {
                    slot.iconSymbolText.text = card.IconTag;
                    slot.iconSymbolText.color = Color.white;
                }

                if (slot.categoryBadgeText != null)
                {
                    slot.categoryBadgeText.text = $"BASIC · [{slotIndex + 1}]";
                    slot.categoryBadgeText.color = borderTint;
                }

                if (slot.titleText != null)
                {
                    slot.titleText.text = card.Title.ToUpperInvariant();
                    slot.titleText.color = borderTint;
                }

                if (slot.subtitleText != null)
                {
                    slot.subtitleText.text = $"{CardVisualStyle.LevelLabel(level)} {CardVisualStyle.Stars(level)}\nStandard Attack";
                    slot.subtitleText.color = CardVisualStyle.BodyText;
                }
                return;
            }

            // Power-Up card visuals (Exploding Kittens white card + bold category frame)
            Color accent = CardVisualStyle.GetFrameColor(card, level);

            if (slot.frameImage != null)
            {
                slot.frameImage.color = accent;
            }

            if (slot.accentBannerImage != null)
            {
                slot.accentBannerImage.color = new Color(accent.r, accent.g, accent.b, 0.14f);
            }

            if (slot.iconImage != null)
            {
                slot.iconImage.sprite = UiFontHelper.GetCircleSprite();
                slot.iconImage.type = Image.Type.Simple;
                slot.iconImage.preserveAspect = false;
                slot.iconImage.color = accent;
            }

            if (slot.iconSymbolText != null)
            {
                slot.iconSymbolText.text = card.IconTag;
                slot.iconSymbolText.color = Color.white;
            }

            if (slot.categoryBadgeText != null)
            {
                string catLabel = card.Category switch
                {
                    CardCategory.Information => "INFO",
                    CardCategory.Manipulation => "MANIP",
                    _ => "RPS"
                };
                string rarityTag = card.Rarity == CardRarity.Rare
                    ? " ★RARE"
                    : card.Rarity == CardRarity.Uncommon
                        ? " ◆"
                        : string.Empty;
                slot.categoryBadgeText.text = $"{catLabel}{rarityTag} · [{slotIndex + 1}]";
                slot.categoryBadgeText.color = accent;
            }

            if (slot.titleText != null)
            {
                slot.titleText.text = card.Title.ToUpperInvariant();
                slot.titleText.color = accent;
            }

            if (slot.subtitleText != null)
            {
                slot.subtitleText.text = $"{CardVisualStyle.LevelLabel(level)} {CardVisualStyle.Stars(level)}\n{card.ShortDescription}";
                slot.subtitleText.color = CardVisualStyle.BodyText;
            }
        }

        private int LevelOf(CardInstance card)
        {
            if (_cachedLevels != null) return _cachedLevels.GetLevel(CardTypeKey.From(card));
            return card.IsBasic && _cachedActions != null ? _cachedActions.GetLevel(card.BasicAction) : ActionSet.MinLevel;
        }
    }
}
