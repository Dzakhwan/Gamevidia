using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace RPSClash.Events
{
    /// <summary>
    /// Serializable container grouping all ScriptableObject Event Channels used during Gameplay.
    /// </summary>
    [Serializable]
    public sealed class GameplayEventChannelBundle
    {
        [Header("Existing Core Channels")]
        public GameEventChannelSO onStageStartedChannel;
        public GameEventChannelSO onStageFinishedChannel;
        public AttackResolvedEventChannelSO onAttackResolvedChannel;
        public RoundResolvedEventChannelSO onRoundResolvedChannel;
        public UpgradeEventChannelSO onUpgradeAppliedChannel;
        public GameEventChannelSO onClashStartedChannel;

        [Header("Flow & Overlay Control Channels (Void)")]
        public GameEventChannelSO onPlayerSelectingChannel;
        public GameEventChannelSO onHideOverlaysChannel;
        public GameEventChannelSO onHideRevealOverlayChannel;
        public GameEventChannelSO onHideClashOverlayChannel;

        [Header("Typed Gameplay & Presentation Channels")]
        public ActionSelectedEventChannelSO onActionSelectedChannel;
        public StageSetupEventChannelSO onStageSetupChannel;
        public ArenaHudRefreshEventChannelSO onArenaHudRefreshChannel;
        public AttackRevealEventChannelSO onAttackRevealChannel;
        public ClashStartEventChannelSO onClashStartDataChannel;
        public ClashUpdateEventChannelSO onClashUpdatedChannel;
        public ClashFinishedEventChannelSO onClashFinishedChannel;
        public DialogueEventChannelSO onDialogueChannel;
        public StageResultEventChannelSO onStageResultChannel;
        public AudioCueEventChannelSO onAudioCueChannel;
        public HandUpdatedEventChannelSO onHandUpdatedChannel;
        public IntelBannerEventChannelSO onIntelBannerChannel;
        public HudVisibilityEventChannelSO onHudVisibilityChannel;
        public ClashCinematicEventChannelSO onClashCinematicChannel;
        public ReactionCinematicEventChannelSO onReactionCinematicChannel;

        [Header("UI Requests (System -> UI)")]
        public ActionChoiceRequestEventChannelSO onActionChoiceRequestedChannel;
        public ResultScreenEventChannelSO onResultScreenRequestedChannel;
        public GameEventChannelSO onHideClashCinematicChannel;

        [Header("Between-Stage Requests (System -> UI)")]
        public LevelUpReviewEventChannelSO onLevelUpReviewRequestedChannel;
        public PaymentEventChannelSO onPaymentRequestedChannel;
        public ShopEventChannelSO onShopRequestedChannel;

        [Header("Player Intents (UI / Input -> System)")]
        public CardSlotEventChannelSO onCardPlayRequestedChannel;
        public CardSlotEventChannelSO onCardDiscardRequestedChannel;
        public ActionSelectedEventChannelSO onActionChoicePickedChannel;
        public GameEventChannelSO onActionChoiceCancelledChannel;
        public GameEventChannelSO onResultPrimaryActionChannel;
        public GameEventChannelSO onResultMainMenuChannel;
        public GameEventChannelSO onToggleDebugRequestedChannel;

        [Header("Between-Stage Intents (UI -> System)")]
        public GameEventChannelSO onLevelUpContinueChannel;
        public GameEventChannelSO onPaymentCashOutChannel;
        [FormerlySerializedAs("onUpgradeChosenChannel")]
        public UpgradeEventChannelSO onShopPurchaseRequestedChannel;
        public GameEventChannelSO onShopContinueChannel;

        public void EnsureRuntimeDefaults()
        {
            if (onStageStartedChannel == null) onStageStartedChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onStageFinishedChannel == null) onStageFinishedChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onAttackResolvedChannel == null) onAttackResolvedChannel = ScriptableObject.CreateInstance<AttackResolvedEventChannelSO>();
            if (onRoundResolvedChannel == null) onRoundResolvedChannel = ScriptableObject.CreateInstance<RoundResolvedEventChannelSO>();
            if (onUpgradeAppliedChannel == null) onUpgradeAppliedChannel = ScriptableObject.CreateInstance<UpgradeEventChannelSO>();
            if (onClashStartedChannel == null) onClashStartedChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();

            if (onPlayerSelectingChannel == null) onPlayerSelectingChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onHideOverlaysChannel == null) onHideOverlaysChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onHideRevealOverlayChannel == null) onHideRevealOverlayChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onHideClashOverlayChannel == null) onHideClashOverlayChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();

            if (onActionSelectedChannel == null) onActionSelectedChannel = ScriptableObject.CreateInstance<ActionSelectedEventChannelSO>();
            if (onStageSetupChannel == null) onStageSetupChannel = ScriptableObject.CreateInstance<StageSetupEventChannelSO>();
            if (onArenaHudRefreshChannel == null) onArenaHudRefreshChannel = ScriptableObject.CreateInstance<ArenaHudRefreshEventChannelSO>();
            if (onAttackRevealChannel == null) onAttackRevealChannel = ScriptableObject.CreateInstance<AttackRevealEventChannelSO>();
            if (onClashStartDataChannel == null) onClashStartDataChannel = ScriptableObject.CreateInstance<ClashStartEventChannelSO>();
            if (onClashUpdatedChannel == null) onClashUpdatedChannel = ScriptableObject.CreateInstance<ClashUpdateEventChannelSO>();
            if (onClashFinishedChannel == null) onClashFinishedChannel = ScriptableObject.CreateInstance<ClashFinishedEventChannelSO>();
            if (onDialogueChannel == null) onDialogueChannel = ScriptableObject.CreateInstance<DialogueEventChannelSO>();
            if (onStageResultChannel == null) onStageResultChannel = ScriptableObject.CreateInstance<StageResultEventChannelSO>();
            if (onAudioCueChannel == null) onAudioCueChannel = ScriptableObject.CreateInstance<AudioCueEventChannelSO>();
            if (onHandUpdatedChannel == null) onHandUpdatedChannel = ScriptableObject.CreateInstance<HandUpdatedEventChannelSO>();
            if (onIntelBannerChannel == null) onIntelBannerChannel = ScriptableObject.CreateInstance<IntelBannerEventChannelSO>();
            if (onHudVisibilityChannel == null) onHudVisibilityChannel = ScriptableObject.CreateInstance<HudVisibilityEventChannelSO>();
            if (onClashCinematicChannel == null) onClashCinematicChannel = ScriptableObject.CreateInstance<ClashCinematicEventChannelSO>();
            if (onReactionCinematicChannel == null) onReactionCinematicChannel = ScriptableObject.CreateInstance<ReactionCinematicEventChannelSO>();

            if (onActionChoiceRequestedChannel == null) onActionChoiceRequestedChannel = ScriptableObject.CreateInstance<ActionChoiceRequestEventChannelSO>();
            if (onResultScreenRequestedChannel == null) onResultScreenRequestedChannel = ScriptableObject.CreateInstance<ResultScreenEventChannelSO>();
            if (onHideClashCinematicChannel == null) onHideClashCinematicChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();

            if (onCardPlayRequestedChannel == null) onCardPlayRequestedChannel = ScriptableObject.CreateInstance<CardSlotEventChannelSO>();
            if (onCardDiscardRequestedChannel == null) onCardDiscardRequestedChannel = ScriptableObject.CreateInstance<CardSlotEventChannelSO>();
            if (onActionChoicePickedChannel == null) onActionChoicePickedChannel = ScriptableObject.CreateInstance<ActionSelectedEventChannelSO>();
            if (onActionChoiceCancelledChannel == null) onActionChoiceCancelledChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onResultPrimaryActionChannel == null) onResultPrimaryActionChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onResultMainMenuChannel == null) onResultMainMenuChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onToggleDebugRequestedChannel == null) onToggleDebugRequestedChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();

            if (onLevelUpReviewRequestedChannel == null) onLevelUpReviewRequestedChannel = ScriptableObject.CreateInstance<LevelUpReviewEventChannelSO>();
            if (onPaymentRequestedChannel == null) onPaymentRequestedChannel = ScriptableObject.CreateInstance<PaymentEventChannelSO>();
            if (onShopRequestedChannel == null) onShopRequestedChannel = ScriptableObject.CreateInstance<ShopEventChannelSO>();
            if (onLevelUpContinueChannel == null) onLevelUpContinueChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onPaymentCashOutChannel == null) onPaymentCashOutChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
            if (onShopPurchaseRequestedChannel == null) onShopPurchaseRequestedChannel = ScriptableObject.CreateInstance<UpgradeEventChannelSO>();
            if (onShopContinueChannel == null) onShopContinueChannel = ScriptableObject.CreateInstance<GameEventChannelSO>();
        }

        public static GameplayEventChannelBundle CreateRuntimeDefaults()
        {
            var bundle = new GameplayEventChannelBundle();
            bundle.EnsureRuntimeDefaults();
            return bundle;
        }
    }
}
