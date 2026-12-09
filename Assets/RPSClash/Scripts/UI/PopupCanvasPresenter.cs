using RPSClash.Data;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.Serialization;

namespace RPSClash.UI
{
    /// <summary>
    /// Always-active host on the popup canvas. The popup views deactivate their own root while hidden, so
    /// they cannot listen for show requests themselves; this presenter does it for them and turns their
    /// button events into player-intent channels. Between stages it walks Level Up -> Payment -> Shop.
    /// </summary>
    public sealed class PopupCanvasPresenter : MonoBehaviour
    {
        [Header("Views")]
        [SerializeField] private LevelUpView levelUpView;
        [SerializeField] private PaymentView paymentView;
        [SerializeField] private ShopView shopView;
        [SerializeField] private ResultScreenView resultScreenView;

        [Header("Requests")]
        [SerializeField] private LevelUpReviewEventChannelSO onLevelUpReviewRequestedChannel;
        [SerializeField] private PaymentEventChannelSO onPaymentRequestedChannel;
        [SerializeField] private ShopEventChannelSO onShopRequestedChannel;
        [SerializeField] private ResultScreenEventChannelSO onResultScreenRequestedChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;

        [Header("Intents")]
        [SerializeField] private GameEventChannelSO onLevelUpContinueChannel;
        [SerializeField] private GameEventChannelSO onPaymentCashOutChannel;
        [FormerlySerializedAs("onUpgradeChosenChannel")]
        [SerializeField] private UpgradeEventChannelSO onShopPurchaseRequestedChannel;
        [SerializeField] private GameEventChannelSO onShopContinueChannel;
        [SerializeField] private GameEventChannelSO onResultPrimaryActionChannel;
        [SerializeField] private GameEventChannelSO onResultMainMenuChannel;

        private void OnEnable()
        {
            HookViews();
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnhookViews();
            UnsubscribeChannels();
        }

        private void HookViews()
        {
            UnhookViews();
            if (levelUpView != null) levelUpView.OnContinueClicked.AddListener(RaiseLevelUpContinue);
            if (paymentView != null) paymentView.OnCashOutClicked.AddListener(RaisePaymentCashOut);
            if (shopView != null)
            {
                shopView.OnPurchaseClicked.AddListener(RaiseShopPurchase);
                shopView.OnContinueClicked.AddListener(RaiseShopContinue);
            }
            if (resultScreenView != null)
            {
                resultScreenView.OnPrimaryActionClicked.AddListener(RaiseResultPrimary);
                resultScreenView.OnMainMenuClicked.AddListener(RaiseResultMainMenu);
            }
        }

        private void UnhookViews()
        {
            if (levelUpView != null) levelUpView.OnContinueClicked.RemoveListener(RaiseLevelUpContinue);
            if (paymentView != null) paymentView.OnCashOutClicked.RemoveListener(RaisePaymentCashOut);
            if (shopView != null)
            {
                shopView.OnPurchaseClicked.RemoveListener(RaiseShopPurchase);
                shopView.OnContinueClicked.RemoveListener(RaiseShopContinue);
            }
            if (resultScreenView != null)
            {
                resultScreenView.OnPrimaryActionClicked.RemoveListener(RaiseResultPrimary);
                resultScreenView.OnMainMenuClicked.RemoveListener(RaiseResultMainMenu);
            }
        }

        private void SubscribeChannels()
        {
            UnsubscribeChannels();
            if (onLevelUpReviewRequestedChannel != null) onLevelUpReviewRequestedChannel.OnEventRaised.AddListener(HandleLevelUpReview);
            if (onPaymentRequestedChannel != null) onPaymentRequestedChannel.OnEventRaised.AddListener(HandlePayment);
            if (onShopRequestedChannel != null) onShopRequestedChannel.OnEventRaised.AddListener(HandleShop);
            if (onResultScreenRequestedChannel != null) onResultScreenRequestedChannel.OnEventRaised.AddListener(HandleResultScreenRequested);
            if (onHideOverlaysChannel != null) onHideOverlaysChannel.OnEventRaised.AddListener(HideAll);
        }

        private void UnsubscribeChannels()
        {
            if (onLevelUpReviewRequestedChannel != null) onLevelUpReviewRequestedChannel.OnEventRaised.RemoveListener(HandleLevelUpReview);
            if (onPaymentRequestedChannel != null) onPaymentRequestedChannel.OnEventRaised.RemoveListener(HandlePayment);
            if (onShopRequestedChannel != null) onShopRequestedChannel.OnEventRaised.RemoveListener(HandleShop);
            if (onResultScreenRequestedChannel != null) onResultScreenRequestedChannel.OnEventRaised.RemoveListener(HandleResultScreenRequested);
            if (onHideOverlaysChannel != null) onHideOverlaysChannel.OnEventRaised.RemoveListener(HideAll);
        }

        private void HandleLevelUpReview(LevelUpReviewPayload payload)
        {
            HideAll();
            if (levelUpView != null) levelUpView.Show(payload);
        }

        private void HandlePayment(PaymentPayload payload)
        {
            HideAll();
            if (paymentView != null) paymentView.Show(payload);
        }

        private void HandleShop(ShopPayload payload)
        {
            if (levelUpView != null) levelUpView.Hide();
            if (paymentView != null) paymentView.Hide();
            if (shopView != null) shopView.Show(payload);
        }

        private void HandleResultScreenRequested(ResultScreenPayload payload)
        {
            if (resultScreenView != null)
            {
                resultScreenView.ShowResult(payload.Title, payload.Summary, payload.TitleColor, payload.PrimaryLabel, payload.ShowMainMenuButton);
            }
        }

        private void HideAll()
        {
            if (levelUpView != null) levelUpView.Hide();
            if (paymentView != null) paymentView.Hide();
            if (shopView != null) shopView.Hide();
            if (resultScreenView != null) resultScreenView.Hide();
        }

        private void RaiseLevelUpContinue() => onLevelUpContinueChannel?.Raise();
        private void RaisePaymentCashOut() => onPaymentCashOutChannel?.Raise();
        private void RaiseShopPurchase(UpgradeDefinitionSO ability) => onShopPurchaseRequestedChannel?.Raise(ability);
        private void RaiseShopContinue() => onShopContinueChannel?.Raise();
        private void RaiseResultPrimary() => onResultPrimaryActionChannel?.Raise();
        private void RaiseResultMainMenu() => onResultMainMenuChannel?.Raise();
    }
}
