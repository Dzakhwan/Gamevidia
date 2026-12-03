using RPSClash.Data;
using RPSClash.Events;
using UnityEngine;

namespace RPSClash.UI
{
    /// <summary>
    /// Always-active host on the popup canvas. Upgrade and result views deactivate their own root while
    /// hidden, so they cannot listen for show requests themselves; this presenter does it for them and
    /// turns their button events into player-intent channels.
    /// </summary>
    public sealed class PopupCanvasPresenter : MonoBehaviour
    {
        [Header("Views")]
        [SerializeField] private UpgradeSelectionView upgradeSelectionView;
        [SerializeField] private ResultScreenView resultScreenView;

        [Header("Requests")]
        [SerializeField] private UpgradeChoicesEventChannelSO onUpgradeChoicesOfferedChannel;
        [SerializeField] private ResultScreenEventChannelSO onResultScreenRequestedChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;

        [Header("Intents")]
        [SerializeField] private UpgradeEventChannelSO onUpgradeChosenChannel;
        [SerializeField] private GameEventChannelSO onResultPrimaryActionChannel;
        [SerializeField] private GameEventChannelSO onResultMainMenuChannel;

        public void BindViews(UpgradeSelectionView upgradeView, ResultScreenView resultView)
        {
            UnhookViews();
            upgradeSelectionView = upgradeView;
            resultScreenView = resultView;
            HookViews();
        }

        public void BindEventChannels(
            UpgradeChoicesEventChannelSO upgradeChoicesOfferedChannel,
            ResultScreenEventChannelSO resultScreenRequestedChannel,
            GameEventChannelSO hideOverlaysChannel,
            UpgradeEventChannelSO upgradeChosenChannel,
            GameEventChannelSO resultPrimaryActionChannel,
            GameEventChannelSO resultMainMenuChannel)
        {
            UnsubscribeChannels();

            if (upgradeChoicesOfferedChannel != null) onUpgradeChoicesOfferedChannel = upgradeChoicesOfferedChannel;
            if (resultScreenRequestedChannel != null) onResultScreenRequestedChannel = resultScreenRequestedChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;
            if (upgradeChosenChannel != null) onUpgradeChosenChannel = upgradeChosenChannel;
            if (resultPrimaryActionChannel != null) onResultPrimaryActionChannel = resultPrimaryActionChannel;
            if (resultMainMenuChannel != null) onResultMainMenuChannel = resultMainMenuChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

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
            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.OnUpgradeSelected.RemoveListener(RaiseUpgradeChosen);
                upgradeSelectionView.OnUpgradeSelected.AddListener(RaiseUpgradeChosen);
            }

            if (resultScreenView != null)
            {
                resultScreenView.OnPrimaryActionClicked.RemoveListener(RaiseResultPrimary);
                resultScreenView.OnMainMenuClicked.RemoveListener(RaiseResultMainMenu);
                resultScreenView.OnPrimaryActionClicked.AddListener(RaiseResultPrimary);
                resultScreenView.OnMainMenuClicked.AddListener(RaiseResultMainMenu);
            }
        }

        private void UnhookViews()
        {
            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.OnUpgradeSelected.RemoveListener(RaiseUpgradeChosen);
            }

            if (resultScreenView != null)
            {
                resultScreenView.OnPrimaryActionClicked.RemoveListener(RaiseResultPrimary);
                resultScreenView.OnMainMenuClicked.RemoveListener(RaiseResultMainMenu);
            }
        }

        private void SubscribeChannels()
        {
            if (onUpgradeChoicesOfferedChannel != null)
            {
                onUpgradeChoicesOfferedChannel.OnEventRaised.RemoveListener(HandleUpgradeChoicesOffered);
                onUpgradeChoicesOfferedChannel.OnEventRaised.AddListener(HandleUpgradeChoicesOffered);
            }

            if (onResultScreenRequestedChannel != null)
            {
                onResultScreenRequestedChannel.OnEventRaised.RemoveListener(HandleResultScreenRequested);
                onResultScreenRequestedChannel.OnEventRaised.AddListener(HandleResultScreenRequested);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(HideAll);
                onHideOverlaysChannel.OnEventRaised.AddListener(HideAll);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onUpgradeChoicesOfferedChannel != null) onUpgradeChoicesOfferedChannel.OnEventRaised.RemoveListener(HandleUpgradeChoicesOffered);
            if (onResultScreenRequestedChannel != null) onResultScreenRequestedChannel.OnEventRaised.RemoveListener(HandleResultScreenRequested);
            if (onHideOverlaysChannel != null) onHideOverlaysChannel.OnEventRaised.RemoveListener(HideAll);
        }

        private void HandleUpgradeChoicesOffered(UpgradeChoicesPayload payload)
        {
            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.ShowChoices(payload.CompletedStageNumber, payload.Choices);
            }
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
            if (upgradeSelectionView != null) upgradeSelectionView.Hide();
            if (resultScreenView != null) resultScreenView.Hide();
        }

        private void RaiseUpgradeChosen(UpgradeDefinitionSO upgrade)
        {
            onUpgradeChosenChannel?.Raise(upgrade);
        }

        private void RaiseResultPrimary()
        {
            onResultPrimaryActionChannel?.Raise();
        }

        private void RaiseResultMainMenu()
        {
            onResultMainMenuChannel?.Raise();
        }
    }
}
