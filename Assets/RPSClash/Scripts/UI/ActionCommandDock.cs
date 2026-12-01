using System;
using System.Collections;
using System.Collections.Generic;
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

    [Serializable]
    public sealed class CardSlotEvent : UnityEvent<int> { }

    /// <summary>
    /// Box-free, raised 5-card fanned Hand Dock with white-framed playing cards,
    /// per-card Discard buttons, smooth pointer hover-lift animation, a floating Intel pill,
    /// and a Rock/Paper/Scissors picker modal for Wildcard &amp; Lockdown.
    /// Hotkeys [1]-[5] are driven via PlayerInput (Invoke Unity Events).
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

        private const float CardSpacing = 172f;
        private const float FanAngleStep = 4.5f;
        private const float FanArcDrop = 6.0f;
        private const float BaseCenterY = 186f;
        private const float HoverLiftY = 34f;
        private const float HoverScale = 1.08f;
        private const float AnimSpeed = 14f;

        [Header("Local Events")]
        [SerializeField] private CardSlotEvent onCardSlotClicked = new CardSlotEvent();
        [SerializeField] private CardSlotEvent onCardDiscardClicked = new CardSlotEvent();
        [SerializeField] private ActionChosenEvent onModalActionPicked = new ActionChosenEvent();
        [SerializeField] private UnityEvent onModalCancelled = new UnityEvent();

        [Header("Event Channels")]
        [SerializeField] private HandUpdatedEventChannelSO onHandUpdatedChannel;
        [SerializeField] private IntelBannerEventChannelSO onIntelBannerChannel;
        [SerializeField] private GameEventChannelSO onPlayerSelectingChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private HudVisibilityEventChannelSO onHudVisibilityChannel;

        [Header("HUD Visibility Transition")]
        [SerializeField] private CanvasGroup dockCanvasGroup;

        public CardSlotEvent OnCardSlotClicked => onCardSlotClicked;
        public CardSlotEvent OnCardDiscardClicked => onCardDiscardClicked;
        public ActionChosenEvent OnModalActionPicked => onModalActionPicked;
        public UnityEvent OnModalCancelled => onModalCancelled;

        [Header("Intel & Buff Strip")]
        [SerializeField] private Image intelBannerBackground;
        [SerializeField] private Text intelBannerText;

        [Header("Centered 5-Card Hand Slots")]
        [SerializeField] private List<CardSlotUI> cardSlots = new List<CardSlotUI>();

        [Header("Action Choice Modal (Wildcard / Lockdown)")]
        [SerializeField] private GameObject choiceModalVisualRoot;
        [SerializeField] private Text choiceModalTitleText;
        [SerializeField] private Button modalRockButton;
        [SerializeField] private Button modalPaperButton;
        [SerializeField] private Button modalScissorsButton;
        [SerializeField] private Button modalCancelButton;

        private bool _inputEnabled;
        private IReadOnlyList<CardInstance> _cachedHand;
        private ActionSet _cachedActions;
        private float _pulseTimer;
        private int _hoveredSlotIndex = -1;
        private int _lastVisibleCardCount = -1;
        private RectTransform _dockRect;
        private Vector2 _dockBasePos;
        private bool _dockBaseCaptured;
        private Coroutine _hudVisibilityRoutine;

        public static void ComputeFanPose(
            int slotIndex,
            int totalCount,
            bool isHovered,
            out Vector2 anchoredPos,
            out float zRotation,
            out float scale)
        {
            if (totalCount <= 0)
            {
                anchoredPos = new Vector2(0f, BaseCenterY);
                zRotation = 0f;
                scale = 1f;
                return;
            }

            float centerIndex = (totalCount - 1) * 0.5f;
            float t = slotIndex - centerIndex;
            float x = t * CardSpacing;
            float y = BaseCenterY - (t * t * FanArcDrop) + (isHovered ? HoverLiftY : 0f);
            anchoredPos = new Vector2(x, y);
            zRotation = isHovered ? 0f : -t * FanAngleStep;
            scale = isHovered ? HoverScale : 1f;
        }

        public void BindReferences(
            Image intelBg,
            Text intelTxt,
            List<CardSlotUI> slots,
            GameObject modalRoot,
            Text modalTitle,
            Button rockBtn,
            Button paperBtn,
            Button scissorsBtn,
            Button cancelBtn)
        {
            intelBannerBackground = intelBg;
            intelBannerText = intelTxt;
            cardSlots = slots ?? new List<CardSlotUI>();
            choiceModalVisualRoot = modalRoot;
            choiceModalTitleText = modalTitle;
            modalRockButton = rockBtn;
            modalPaperButton = paperBtn;
            modalScissorsButton = scissorsBtn;
            modalCancelButton = cancelBtn;

            EnsureProceduralSprites();
            BindHoverHandlers();
            WireButtonListeners();
            ApplyFanLayoutImmediate();
            UpdateCardSiblingOrder();
            HideChoiceModal();
        }

        public void BindEventChannels(
            HandUpdatedEventChannelSO handUpdatedChannel,
            IntelBannerEventChannelSO intelBannerChannel,
            GameEventChannelSO playerSelectingChannel,
            GameEventChannelSO hideOverlaysChannel,
            HudVisibilityEventChannelSO hudVisibilityChannel = null)
        {
            UnsubscribeChannels();

            if (handUpdatedChannel != null) onHandUpdatedChannel = handUpdatedChannel;
            if (intelBannerChannel != null) onIntelBannerChannel = intelBannerChannel;
            if (playerSelectingChannel != null) onPlayerSelectingChannel = playerSelectingChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;
            if (hudVisibilityChannel != null) onHudVisibilityChannel = hudVisibilityChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            EnsureDockCanvasGroup();
            CaptureDockBasePosition();
            EnsureProceduralSprites();
            BindHoverHandlers();
            WireButtonListeners();
            ApplyFanLayoutImmediate();
            UpdateCardSiblingOrder();
            HideChoiceModal();
            SetDockVisibleImmediate(true);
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
            AnimateCardFan();
        }

        public void OnCard1Input(InputAction.CallbackContext context) { if (context.performed) TriggerCardSlot(0); }
        public void OnCard2Input(InputAction.CallbackContext context) { if (context.performed) TriggerCardSlot(1); }
        public void OnCard3Input(InputAction.CallbackContext context) { if (context.performed) TriggerCardSlot(2); }
        public void OnCard4Input(InputAction.CallbackContext context) { if (context.performed) TriggerCardSlot(3); }
        public void OnCard5Input(InputAction.CallbackContext context) { if (context.performed) TriggerCardSlot(4); }

        public void SetHoveredSlot(int slotIndex)
        {
            if (!_inputEnabled || (choiceModalVisualRoot != null && choiceModalVisualRoot.activeSelf))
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
        /// Target for GameEventListener on OnStageFinished.asset.
        /// </summary>
        public void DisableInput()
        {
            SetInputEnabled(false);
            HideChoiceModal();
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

        public void ShowChoiceModal(string title)
        {
            _hoveredSlotIndex = -1;
            UpdateCardSiblingOrder();

            if (choiceModalTitleText != null)
            {
                choiceModalTitleText.text = string.IsNullOrEmpty(title) ? "CHOOSE AN ACTION" : title;
            }

            if (choiceModalVisualRoot != null)
            {
                choiceModalVisualRoot.SetActive(true);
            }
        }

        public void HideChoiceModal()
        {
            if (choiceModalVisualRoot != null)
            {
                choiceModalVisualRoot.SetActive(false);
            }
        }

        public void SetIntelBanner(string text, bool hasActiveAlert)
        {
            if (intelBannerText != null)
            {
                intelBannerText.text = text ?? string.Empty;
                intelBannerText.color = hasActiveAlert
                    ? new Color(1f, 0.92f, 0.45f, 1f)
                    : new Color(0.88f, 0.93f, 0.99f, 1f);
            }

            if (intelBannerBackground != null)
            {
                intelBannerBackground.color = hasActiveAlert
                    ? new Color(0.14f, 0.22f, 0.34f, 0.90f)
                    : new Color(0.08f, 0.11f, 0.17f, 0.80f);
            }
        }

        public void RefreshHand(HandUpdatedPayload payload)
        {
            EnsureProceduralSprites();

            _cachedHand = payload.Hand;
            _cachedActions = payload.PlayerActions;
            _inputEnabled = payload.InputEnabled;
            if (!_inputEnabled)
            {
                _hoveredSlotIndex = -1;
            }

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
                ApplyCardSlotVisual(slot, i, card, payload.PlayerActions, payload.ActionVisualSet);

                bool canPlayCard = payload.InputEnabled;
                if (canPlayCard && !card.IsBasic && !card.IsWildcard && payload.MaxPowerUpsPerRound > 0)
                {
                    canPlayCard = payload.PowerUpsRemaining > 0;
                }

                if (slot.playButton != null)
                {
                    slot.playButton.interactable = canPlayCard;
                }

                bool canDiscard = payload.InputEnabled
                    && (payload.MaxDiscardsPerRound <= 0 || payload.DiscardsRemaining > 0);
                if (slot.discardButton != null)
                {
                    slot.discardButton.interactable = canDiscard;
                }
            }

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
                onHideOverlaysChannel.OnEventRaised.RemoveListener(HideChoiceModal);
                onHideOverlaysChannel.OnEventRaised.AddListener(HideChoiceModal);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
                onHudVisibilityChannel.OnEventRaised.AddListener(HandleHudVisibility);
            }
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
                onHideOverlaysChannel.OnEventRaised.RemoveListener(HideChoiceModal);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
            }
        }

        private void HandleHudVisibility(HudVisibilityPayload payload)
        {
            EnsureDockCanvasGroup();
            CaptureDockBasePosition();

            if (!payload.Visible)
            {
                _hoveredSlotIndex = -1;
                UpdateCardSiblingOrder();
                HideChoiceModal();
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
                _dockRect.anchoredPosition = visible ? _dockBasePos : _dockBasePos + new Vector2(0f, -260f);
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
            Vector2 targetPos = visible ? _dockBasePos : _dockBasePos + new Vector2(0f, -260f);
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

            if (modalRockButton != null)
            {
                modalRockButton.onClick.RemoveAllListeners();
                modalRockButton.onClick.AddListener(() => PickModalAction(ActionType.Rock));
            }

            if (modalPaperButton != null)
            {
                modalPaperButton.onClick.RemoveAllListeners();
                modalPaperButton.onClick.AddListener(() => PickModalAction(ActionType.Paper));
            }

            if (modalScissorsButton != null)
            {
                modalScissorsButton.onClick.RemoveAllListeners();
                modalScissorsButton.onClick.AddListener(() => PickModalAction(ActionType.Scissors));
            }

            if (modalCancelButton != null)
            {
                modalCancelButton.onClick.RemoveAllListeners();
                modalCancelButton.onClick.AddListener(CancelModal);
            }
        }

        private void TriggerCardSlot(int slotIndex)
        {
            if (!_inputEnabled) return;
            if (choiceModalVisualRoot != null && choiceModalVisualRoot.activeSelf) return;
            if (slotIndex < 0 || slotIndex >= cardSlots.Count) return;

            CardSlotUI slot = cardSlots[slotIndex];
            if (slot?.playButton != null && !slot.playButton.interactable) return;

            onCardSlotClicked?.Invoke(slotIndex);
        }

        private void TriggerDiscardSlot(int slotIndex)
        {
            if (!_inputEnabled) return;
            if (choiceModalVisualRoot != null && choiceModalVisualRoot.activeSelf) return;
            if (slotIndex < 0 || slotIndex >= cardSlots.Count) return;

            CardSlotUI slot = cardSlots[slotIndex];
            if (slot?.discardButton != null && !slot.discardButton.interactable) return;

            onCardDiscardClicked?.Invoke(slotIndex);
        }

        private void PickModalAction(ActionType action)
        {
            HideChoiceModal();
            onModalActionPicked?.Invoke(action);
        }

        private void CancelModal()
        {
            HideChoiceModal();
            onModalCancelled?.Invoke();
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
            float lerpT = 1f - Mathf.Exp(-AnimSpeed * Time.deltaTime);
            int activeCount = GetActiveSlotCount();
            int visibleIndex = 0;
            bool modalOpen = choiceModalVisualRoot != null && choiceModalVisualRoot.activeSelf;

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

                bool isHovered = i == _hoveredSlotIndex && _inputEnabled && !modalOpen;
                ComputeFanPose(visibleIndex, activeCount, isHovered, out Vector2 targetPos, out float targetRot, out float targetScale);

                if (!isHovered && IsHighlightCard(i))
                {
                    targetScale *= 1f + Mathf.Sin(_pulseTimer) * 0.02f;
                }

                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, targetPos, lerpT);
                rect.localRotation = Quaternion.Slerp(rect.localRotation, Quaternion.Euler(0f, 0f, targetRot), lerpT);
                rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * targetScale, lerpT);
                visibleIndex++;
            }
        }

        private bool IsHighlightCard(int slotIndex)
        {
            if (_cachedHand == null || slotIndex < 0 || slotIndex >= _cachedHand.Count) return false;
            CardInstance card = _cachedHand[slotIndex];
            if (card == null) return false;

            if (card.IsBasic && _cachedActions != null)
            {
                return _cachedActions.GetLevel(card.BasicAction) >= 3;
            }

            return card.Rarity == CardRarity.Rare;
        }

        private static void ApplyCardSlotVisual(
            CardSlotUI slot,
            int slotIndex,
            CardInstance card,
            ActionSet actions,
            ActionVisualSetSO visualSet)
        {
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
                int level = actions != null ? actions.GetLevel(card.BasicAction) : 1;
                Color actionTint = GetBasicActionTint(card.BasicAction);
                Color borderTint = level >= 3 ? new Color(0.86f, 0.62f, 0.10f, 1f) : actionTint;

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
                        slot.iconImage.color = Color.white;
                        if (slot.iconSymbolText != null) slot.iconSymbolText.text = string.Empty;
                    }
                    else
                    {
                        slot.iconImage.sprite = UiFontHelper.GetCircleSprite();
                        slot.iconImage.type = Image.Type.Simple;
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
                    string stars = level >= 3 ? "★★★" : level == 2 ? "★★" : "★";
                    slot.subtitleText.text = $"Lv.{level} {stars}\nStandard Attack";
                    slot.subtitleText.color = new Color(0.16f, 0.19f, 0.24f, 1f);
                }
                return;
            }

            // Power-Up card visuals (Exploding Kittens white card + bold category frame)
            Color accent = GetPowerUpAccentColor(card.Category, card.Rarity);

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
                slot.subtitleText.text = card.ShortDescription;
                slot.subtitleText.color = new Color(0.16f, 0.19f, 0.24f, 1f);
            }
        }

        private static Color GetBasicActionTint(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => new Color(0.84f, 0.23f, 0.19f, 1f),
                ActionType.Paper => new Color(0.12f, 0.49f, 0.88f, 1f),
                ActionType.Scissors => new Color(0.88f, 0.56f, 0.08f, 1f),
                _ => new Color(0.4f, 0.4f, 0.45f, 1f)
            };
        }

        private static Color GetPowerUpAccentColor(CardCategory category, CardRarity rarity)
        {
            if (rarity == CardRarity.Rare)
            {
                return new Color(0.85f, 0.58f, 0.08f, 1f);
            }

            return category switch
            {
                CardCategory.Information => new Color(0.06f, 0.62f, 0.72f, 1f),
                CardCategory.Manipulation => new Color(0.82f, 0.15f, 0.47f, 1f),
                _ => new Color(0.13f, 0.66f, 0.35f, 1f)
            };
        }
    }
}
