using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Toggleable dev overlay (F1, routed through the InputRouter's toggle-debug intent) for inspecting
    /// live state, forcing Clashes, and testing upgrades.
    /// </summary>
    public sealed class DebugPanelController : MonoBehaviour
    {
        [SerializeField] private GameEventChannelSO onToggleDebugRequestedChannel;
        [SerializeField] private GameFlowController flowController;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text debugInfoText;
        [SerializeField] private Button forceClashButton;
        [SerializeField] private Button winRoundButton;
        [SerializeField] private Button loseRoundButton;
        [SerializeField] private Button winStageButton;
        [SerializeField] private Button addUpgradeButton;

        public void BindReferences(
            GameFlowController flow,
            GameObject root,
            Text infoText,
            Button forceClashBtn,
            Button winRoundBtn,
            Button loseRoundBtn,
            Button winStageBtn,
            Button addUpgradeBtn)
        {
            flowController = flow;
            panelRoot = root;
            debugInfoText = infoText;
            forceClashButton = forceClashBtn;
            winRoundButton = winRoundBtn;
            loseRoundButton = loseRoundBtn;
            winStageButton = winStageBtn;
            addUpgradeButton = addUpgradeBtn;
            WireButtons();
        }

        public void BindEventChannels(GameEventChannelSO toggleDebugRequestedChannel)
        {
            UnsubscribeChannels();
            if (toggleDebugRequestedChannel != null) onToggleDebugRequestedChannel = toggleDebugRequestedChannel;
            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            WireButtons();
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void TogglePanel()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(!panelRoot.activeSelf);
            }
        }

        private void SubscribeChannels()
        {
            if (onToggleDebugRequestedChannel == null) return;
            onToggleDebugRequestedChannel.OnEventRaised.RemoveListener(TogglePanel);
            onToggleDebugRequestedChannel.OnEventRaised.AddListener(TogglePanel);
        }

        private void UnsubscribeChannels()
        {
            if (onToggleDebugRequestedChannel != null)
            {
                onToggleDebugRequestedChannel.OnEventRaised.RemoveListener(TogglePanel);
            }
        }

        private void Update()
        {
            if (panelRoot != null && panelRoot.activeSelf && debugInfoText != null && flowController != null)
            {
                TournamentStateSO s = flowController.TournamentState;
                string actions = s != null ? s.PlayerActions.FormatCompact() : "-";
                string mods = s != null
                    ? $"x{s.PlayerClashModifiers.InputMultiplier} +{s.PlayerClashModifiers.FlatBonus} +{s.PlayerClashModifiers.CritBonus}c cd:{s.PlayerClashModifiers.MinInputInterval:0.00}s"
                    : "-";
                string ml = flowController.LastAITelemetry.FormatCompact();

                debugInfoText.text =
                    $"State: {flowController.CurrentState}\n" +
                    $"Stage: {(s != null ? s.CurrentStageIndex + 1 : 0)} | Actions: {actions}\n" +
                    $"Clash Mods: {mods}\n" +
                    $"{ml}\n" +
                    $"Log: {flowController.LastDebugResolutionLog}";
            }
        }

        private void WireButtons()
        {
            if (forceClashButton != null)
            {
                forceClashButton.onClick.RemoveAllListeners();
                forceClashButton.onClick.AddListener(() => flowController?.ForceClashNextRound());
            }

            if (winRoundButton != null)
            {
                winRoundButton.onClick.RemoveAllListeners();
                winRoundButton.onClick.AddListener(() => flowController?.DebugResolveInstantRound(MatchOutcome.PlayerWin));
            }

            if (loseRoundButton != null)
            {
                loseRoundButton.onClick.RemoveAllListeners();
                loseRoundButton.onClick.AddListener(() => flowController?.DebugResolveInstantRound(MatchOutcome.AIWin));
            }

            if (winStageButton != null)
            {
                winStageButton.onClick.RemoveAllListeners();
                winStageButton.onClick.AddListener(() => flowController?.DebugWinCurrentStage());
            }

            if (addUpgradeButton != null)
            {
                addUpgradeButton.onClick.RemoveAllListeners();
                addUpgradeButton.onClick.AddListener(() => flowController?.DebugGrantRandomUpgrade());
            }
        }
    }
}
