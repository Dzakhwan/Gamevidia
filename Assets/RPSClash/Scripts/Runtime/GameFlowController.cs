using System;
using System.Collections.Generic;
using System.Threading;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Logic.AI;
using RPSClash.Domain.Models;
using RPSClash.Events;
using RPSClash.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace RPSClash.Runtime
{
    [Serializable]
    public sealed class AttackResolvedEvent : UnityEvent<ActionType, ActionType, MatchOutcome> { }

    /// <summary>
    /// Top-level 10-state game flow orchestrator powered by ScriptableObject Architecture
    /// (<see cref="TournamentStateSO"/> + SO Event Channels) and Unity 6 native <see cref="Awaitable"/>.
    /// Communicates with arena, overlays, command dock, and audio strictly via UnityEvents and Event Channels.
    /// </summary>
    public sealed class GameFlowController : MonoBehaviour
    {
        [Header("ScriptableObject Data & Runtime State")]
        [SerializeField] private GameBalanceConfigSO balanceConfig;
        [SerializeField] private ActionVisualSetSO actionVisualSet;
        [SerializeField] private TournamentStateSO tournamentState;
        [SerializeField] private List<OpponentProfileSO> stageOpponents = new List<OpponentProfileSO>();
        [SerializeField] private List<UpgradeDefinitionSO> upgradePool = new List<UpgradeDefinitionSO>();

        [Header("ScriptableObject Event Channels")]
        [SerializeField] private AttackResolvedEventChannelSO onAttackResolvedChannel;
        [SerializeField] private GameEventChannelSO onClashStartedChannel;
        [SerializeField] private GameplayEventChannelBundle eventChannels = new GameplayEventChannelBundle();

        [Header("Runtime Systems")]
        [SerializeField] private ClashController clashController;
        [SerializeField] private AudioManager audioManager;

        [Header("Scene Flow")]
        [SerializeField] private bool startTournamentOnStart = true;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("UI Views")]
        [SerializeField] private MainMenuView mainMenuView;
        [SerializeField] private BattleArenaView battleArenaView;
        [SerializeField] private ActionCommandDock commandDock;
        [SerializeField] private ActionRevealOverlay actionRevealOverlay;
        [SerializeField] private ClashOverlayView clashOverlayView;
        [SerializeField] private UpgradeSelectionView upgradeSelectionView;
        [SerializeField] private ResultScreenView resultScreenView;

        [Header("Local Inspector UnityEvents")]
        [SerializeField] private AttackResolvedEvent onAttackResolved = new AttackResolvedEvent();
        [SerializeField] private UnityEvent onClashStarted = new UnityEvent();
        [SerializeField] private UnityEvent onPlayerWinRound = new UnityEvent();
        [SerializeField] private UnityEvent onAIWinRound = new UnityEvent();
        [SerializeField] private UnityEvent onRoundDraw = new UnityEvent();

        public AttackResolvedEvent OnAttackResolved => onAttackResolved;
        public UnityEvent OnClashStarted => onClashStarted;
        public UnityEvent OnPlayerWinRound => onPlayerWinRound;
        public UnityEvent OnAIWinRound => onAIWinRound;
        public UnityEvent OnRoundDraw => onRoundDraw;
        public GameplayEventChannelBundle EventChannels => eventChannels;

        private readonly AIDecisionEngine _aiDecisionEngine = new AIDecisionEngine();
        private readonly IRandomProvider _rng = new SystemRandomProvider();

        private OpponentProfileSO _currentOpponent;
        private ActionSet _currentEnemyActions;
        private ClashModifiers _currentEnemyModifiers;

        private bool _forceClashNextRound;
        private ActionType _lastPlayerAction;
        private ActionType _lastAiAction;
        private int _lastPlayerLevel = 1;
        private int _lastAiLevel = 1;
        private bool _hasPendingRoundForAI;
        private string _lastDebugResolutionLog = "No rounds played yet.";
        private float _lastCountdownSecond = -1f;
        private CancellationTokenSource _flowCts;
        private bool _fallbackInspectorEventsWired;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public TournamentStateSO TournamentState => tournamentState;
        public string LastDebugResolutionLog => _lastDebugResolutionLog;
        public AIMLTelemetry LastAITelemetry => _aiDecisionEngine.LastTelemetry;

        public void BindDependencies(
            GameBalanceConfigSO balance,
            ActionVisualSetSO visuals,
            TournamentStateSO stateAsset,
            AttackResolvedEventChannelSO attackChannel,
            GameEventChannelSO clashChannel,
            List<OpponentProfileSO> opponents,
            List<UpgradeDefinitionSO> upgrades,
            ClashController clash,
            AudioManager audio,
            MainMenuView mainMenu,
            BattleArenaView arena,
            ActionCommandDock dock,
            ActionRevealOverlay reveal,
            ClashOverlayView clashView,
            UpgradeSelectionView upgradeView,
            ResultScreenView resultView,
            GameplayEventChannelBundle channels = null)
        {
            UnsubscribeChannelEvents();

            if (balance != null) balanceConfig = balance;
            if (visuals != null) actionVisualSet = visuals;
            if (stateAsset != null) tournamentState = stateAsset;
            if (attackChannel != null) onAttackResolvedChannel = attackChannel;
            if (clashChannel != null) onClashStartedChannel = clashChannel;
            if (channels != null) eventChannels = channels;
            if (opponents != null && opponents.Count > 0) stageOpponents = opponents;
            if (upgrades != null && upgrades.Count > 0) upgradePool = upgrades;

            clashController = clash;
            audioManager = audio;
            mainMenuView = mainMenu;
            battleArenaView = arena;
            commandDock = dock;
            actionRevealOverlay = reveal;
            clashOverlayView = clashView;
            upgradeSelectionView = upgradeView;
            resultScreenView = resultView;

            EnsureEventChannels();
            BindChannelsToSubsystems();
            if (isActiveAndEnabled)
            {
                SubscribeChannelEvents();
            }
            WireFallbackInspectorEventsIfEmpty();
            HookViewEvents();
        }

        private void Awake()
        {
            if (clashController == null) clashController = GetComponent<ClashController>() ?? gameObject.AddComponent<ClashController>();
            if (audioManager == null) audioManager = GetComponent<AudioManager>() ?? gameObject.AddComponent<AudioManager>();

            EnsureDefaultData();
            BindChannelsToSubsystems();
            _aiDecisionEngine.Configure(balanceConfig.BuildAIMLConfig());
            tournamentState.ResetTournament(ClashModifiers.DefaultMaxValidInputs, balanceConfig.baseMinInputInterval);
            WireFallbackInspectorEventsIfEmpty();
            HookViewEvents();
        }

        private void OnEnable()
        {
            SubscribeChannelEvents();
        }

        private void OnDisable()
        {
            UnsubscribeChannelEvents();
        }

        private void Start()
        {
            if (startTournamentOnStart && mainMenuView == null)
            {
                StartTournament();
            }
            else
            {
                EnterMainMenu();
            }
        }

        private void OnDestroy()
        {
            CancelActiveFlow();
        }

        public void EnterMainMenu()
        {
            CancelActiveFlow();
            CurrentState = GameState.MainMenu;
            clashController.StopAndReset();
            _forceClashNextRound = false;

            if (mainMenuView == null)
            {
                SceneManager.LoadScene(mainMenuSceneName);
                return;
            }

            HideAllOverlays();
            if (battleArenaView != null) battleArenaView.gameObject.SetActive(false);
            if (commandDock != null) commandDock.gameObject.SetActive(false);
            mainMenuView.Show(audioManager != null && audioManager.IsMuted);
            RaiseAudioCue(AudioCueType.MenuMusic);
        }

        public void StartTournament()
        {
            EnsureDefaultData();
            _aiDecisionEngine.Configure(balanceConfig.BuildAIMLConfig());
            tournamentState.ResetTournament(ClashModifiers.DefaultMaxValidInputs, balanceConfig.baseMinInputInterval);
            _aiDecisionEngine.ResetHistory();
            _hasPendingRoundForAI = false;

            if (mainMenuView != null) mainMenuView.Hide();
            RaiseAudioCue(AudioCueType.UiSelect);

            StartStage(0);
        }

        public void ForceClashNextRound()
        {
            _forceClashNextRound = true;
        }

        public void DebugGrantRandomUpgrade()
        {
            if (tournamentState == null) return;
            List<UpgradeDefinitionSO> picks = PickUpgradeDefinitions(1);
            if (picks.Count > 0)
            {
                tournamentState.ApplyPlayerUpgrade(picks[0]);
                RefreshArenaAndDock();
            }
        }

        public void DebugResolveInstantRound(MatchOutcome forcedOutcome)
        {
            if (CurrentState != GameState.PlayerSelecting || tournamentState?.CurrentMatch == null) return;
            CancellationToken ct = ResetFlowCancellationToken();
            _ = HandleRoundEndAsync(
                forcedOutcome,
                wasFromClash: false,
                forcedOutcome == MatchOutcome.PlayerWin ? "Debug: Player awarded round win!" : "Debug: AI awarded round win!",
                ct);
        }

        public void DebugWinCurrentStage()
        {
            if (tournamentState?.CurrentMatch == null) return;
            CancellationToken ct = ResetFlowCancellationToken();
            while (!tournamentState.CurrentMatch.IsPlayerStageWinner)
            {
                tournamentState.RecordRoundOutcome(MatchOutcome.PlayerWin);
            }
            RefreshArenaAndDock();
            _ = HandleStageEndAsync(ct);
        }

        private void StartStage(int stageIndex)
        {
            CancellationToken ct = ResetFlowCancellationToken();
            CurrentState = GameState.PreparingMatch;
            clashController.StopAndReset();

            _currentOpponent = stageOpponents[Mathf.Clamp(stageIndex, 0, stageOpponents.Count - 1)];
            _currentEnemyActions = _currentOpponent.BuildActionSet();
            _currentEnemyModifiers = _currentOpponent.BuildClashModifiers(balanceConfig);
            _aiDecisionEngine.ResetHistory();

            HideAllOverlays();
            if (battleArenaView != null && !battleArenaView.gameObject.activeSelf)
            {
                battleArenaView.gameObject.SetActive(true);
            }
            if (commandDock != null && !commandDock.gameObject.activeSelf)
            {
                commandDock.gameObject.SetActive(true);
            }

            MatchStateModel match = tournamentState.StartStage(
                stageIndex,
                _currentOpponent.targetWins,
                _currentOpponent.eliminationLosses);

            eventChannels.onStageSetupChannel?.Raise(new StageSetupPayload(
                _currentOpponent,
                stageIndex + 1,
                stageOpponents.Count,
                match.RoundNumber,
                tournamentState.PlayerActions,
                tournamentState.PlayerClashModifiers,
                match.PlayerRemainingHp,
                match.EliminationLosses,
                _currentEnemyActions,
                _currentEnemyModifiers,
                match.EnemyRemainingHp,
                match.TargetWins,
                actionVisualSet));

            _ = PrepareMatchAsync(ct);
        }

        private async Awaitable PrepareMatchAsync(CancellationToken ct)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(balanceConfig.preparingMatchDuration, ct);
                EnterPlayerSelecting();
            }
            catch (OperationCanceledException) { }
        }

        private void EnterPlayerSelecting()
        {
            CurrentState = GameState.PlayerSelecting;
            clashController.StopAndReset();
            HideAllOverlays();

            RefreshArenaAndDock();
            eventChannels.onPlayerSelectingChannel?.Raise();
            RaiseDialogue("YOUR TURN", "Choose ROCK [1], PAPER [2], or SCISSORS [3]!", typewriter: false);
        }

        private void HandlePlayerActionSelected(ActionType playerAction)
        {
            if (CurrentState != GameState.PlayerSelecting)
            {
                return;
            }

            var aiContext = new AIDecisionContext(
                _currentOpponent.difficulty,
                tournamentState.PlayerActions,
                _currentEnemyActions);

            ActionType aiAction = _forceClashNextRound
                ? playerAction
                : _aiDecisionEngine.ChooseAction(in aiContext, _rng);

            int playerLevel = tournamentState.PlayerActions.GetLevel(playerAction);
            int aiLevel = _currentEnemyActions.GetLevel(aiAction);
            _forceClashNextRound = false;

            _lastPlayerAction = playerAction;
            _lastAiAction = aiAction;
            _lastPlayerLevel = playerLevel;
            _lastAiLevel = aiLevel;
            _hasPendingRoundForAI = true;

            CancellationToken ct = ResetFlowCancellationToken();
            _ = ResolveActionsAsync(playerAction, playerLevel, aiAction, aiLevel, ct);
        }

        private async Awaitable ResolveActionsAsync(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            CancellationToken ct)
        {
            try
            {
                CurrentState = GameState.ResolvingActions;
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, playerLevel, aiAction, aiLevel);

                onAttackResolved?.Invoke(playerAction, aiAction, outcome);
                eventChannels.onAttackResolvedChannel?.Raise(playerAction, aiAction, outcome);

                _lastDebugResolutionLog =
                    $"R{tournamentState.CurrentMatch.RoundNumber}: Player {playerAction} Lv.{playerLevel} vs {_currentOpponent.opponentName} {aiAction} Lv.{aiLevel} -> {outcome}";

                eventChannels.onAttackRevealChannel?.Raise(new AttackRevealPayload(
                    playerAction,
                    playerLevel,
                    aiAction,
                    aiLevel,
                    outcome,
                    _currentOpponent.opponentName));

                RaiseDialogue(
                    "REVEAL",
                    $"You chose {playerAction} Lv.{playerLevel} vs {_currentOpponent.opponentName}'s {aiAction} Lv.{aiLevel}!",
                    typewriter: false);

                await Awaitable.WaitForSecondsAsync(balanceConfig.revealDuration, ct);

                eventChannels.onHideRevealOverlayChannel?.Raise();

                if (outcome == MatchOutcome.Clash)
                {
                    StartClashPhase(playerAction, playerLevel, aiLevel);
                    return;
                }

                string resultLine = BuildRoundLogText(playerAction, aiAction, outcome);
                await HandleRoundEndAsync(outcome, wasFromClash: false, resultLine, ct);
            }
            catch (OperationCanceledException) { }
        }

        private void StartClashPhase(ActionType matchedAction, int playerLevel, int aiLevel)
        {
            CurrentState = GameState.Clash;
            _lastCountdownSecond = Mathf.Ceil(balanceConfig.clashDuration);

            ClashModifiers effectivePlayerMods = tournamentState.PlayerClashModifiers.WithActionLevel(
                playerLevel,
                balanceConfig.actionLevelClashFlatBonus);
            ClashModifiers effectiveAiMods = _currentEnemyModifiers.WithActionLevel(
                aiLevel,
                balanceConfig.actionLevelClashFlatBonus);

            onClashStarted?.Invoke();
            eventChannels.onClashStartedChannel?.Raise();

            RaiseDialogue(_currentOpponent.opponentName, _currentOpponent.clashStartDialogue, typewriter: false);
            eventChannels.onClashStartDataChannel?.Raise(new ClashStartPayload(
                matchedAction,
                playerLevel,
                aiLevel,
                effectivePlayerMods,
                effectiveAiMods));

            int aiRaw = _aiDecisionEngine.GenerateSimulatedRawInputs(
                _currentOpponent.rawClashInputsMin,
                _currentOpponent.rawClashInputsMax,
                _rng);

            clashController.BeginClash(
                balanceConfig.clashDuration,
                effectivePlayerMods,
                effectiveAiMods,
                aiRaw,
                _rng);
        }

        private void HandleClashCountdownTick(ClashUpdateData data)
        {
            if (CurrentState != GameState.Clash) return;

            float ceilSec = Mathf.Ceil(data.TimeRemaining);
            if (ceilSec < _lastCountdownSecond && ceilSec > 0f)
            {
                _lastCountdownSecond = ceilSec;
                RaiseAudioCue(AudioCueType.ClashCountdownTick);
            }
        }

        private void HandleClashCompleted(ClashFinishedPayload payload)
        {
            HandleClashCompleted(payload.PlayerFinalScore, payload.AiFinalScore, payload.Outcome);
        }

        private void HandleClashCompleted(int playerFinalScore, int aiFinalScore, MatchOutcome outcome)
        {
            if (CurrentState != GameState.Clash) return;

            _lastDebugResolutionLog += $" | Clash Final: {playerFinalScore} vs {aiFinalScore} -> {outcome}";

            string summary = outcome switch
            {
                MatchOutcome.PlayerWin => $"CLASH VICTORY! ({playerFinalScore} vs {aiFinalScore})",
                MatchOutcome.AIWin => $"CLASH DEFEAT! ({playerFinalScore} vs {aiFinalScore})",
                _ => $"CLASH DRAW! ({playerFinalScore} vs {aiFinalScore}) — No HP lost!"
            };

            CancellationToken ct = ResetFlowCancellationToken();
            _ = DelayedClashToRoundResultAsync(outcome, summary, ct);
        }

        private async Awaitable DelayedClashToRoundResultAsync(MatchOutcome outcome, string summary, CancellationToken ct)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(0.95f, ct);
                eventChannels.onHideClashOverlayChannel?.Raise();
                await HandleRoundEndAsync(outcome, wasFromClash: true, summary, ct);
            }
            catch (OperationCanceledException) { }
        }

        private async Awaitable HandleRoundEndAsync(
            MatchOutcome outcome,
            bool wasFromClash,
            string message,
            CancellationToken ct)
        {
            try
            {
                CurrentState = GameState.RoundResult;
                if (_hasPendingRoundForAI)
                {
                    _hasPendingRoundForAI = false;
                    _aiDecisionEngine.ObserveRoundResult(
                        _lastPlayerAction,
                        _lastAiAction,
                        outcome,
                        _lastAiLevel - _lastPlayerLevel);
                }

                tournamentState.RecordRoundOutcome(outcome, wasFromClash);

                if (outcome == MatchOutcome.PlayerWin) onPlayerWinRound?.Invoke();
                else if (outcome == MatchOutcome.AIWin) onAIWinRound?.Invoke();
                else if (outcome == MatchOutcome.Draw) onRoundDraw?.Invoke();

                RefreshArenaAndDock();

                string reaction = outcome == MatchOutcome.PlayerWin
                    ? _currentOpponent.loseRoundDialogue
                    : outcome == MatchOutcome.AIWin
                        ? _currentOpponent.winRoundDialogue
                        : "Tie round — stalemate continues!";
                RaiseDialogue("ROUND RESULT", $"{message}\n\"{_currentOpponent.opponentName}: {reaction}\"");

                await Awaitable.WaitForSecondsAsync(balanceConfig.roundResultDuration, ct);

                if (tournamentState.CurrentMatch.IsStageFinished)
                {
                    await HandleStageEndAsync(ct);
                }
                else
                {
                    EnterPlayerSelecting();
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Awaitable HandleStageEndAsync(CancellationToken ct)
        {
            try
            {
                CurrentState = GameState.StageResult;
                bool wonStage = tournamentState.CurrentMatch.IsPlayerStageWinner;
                string stageDialogue = wonStage ? _currentOpponent.defeatDialogue : _currentOpponent.winRoundDialogue;

                eventChannels.onStageResultChannel?.Raise(new StageResultPayload(
                    wonStage,
                    _currentOpponent.opponentName,
                    stageDialogue));
                RaiseDialogue(_currentOpponent.opponentName, stageDialogue);
                RaiseAudioCue(wonStage ? AudioCueType.StageVictory : AudioCueType.StageDefeat);

                await Awaitable.WaitForSecondsAsync(balanceConfig.stageResultDuration, ct);

                if (!wonStage)
                {
                    EnterGameOver();
                    return;
                }

                if (tournamentState.ShouldOfferUpgradeAfterCurrentStage(stageOpponents.Count))
                {
                    EnterUpgradeSelection();
                }
                else
                {
                    EnterTournamentVictory();
                }
            }
            catch (OperationCanceledException) { }
        }

        private void EnterUpgradeSelection()
        {
            CurrentState = GameState.UpgradeSelection;
            if (commandDock != null) commandDock.SetInputEnabled(false);

            List<UpgradeDefinitionSO> choices = PickUpgradeDefinitions(3);
            if (choices.Count == 0)
            {
                StartStage(tournamentState.CurrentStageIndex + 1);
                return;
            }

            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.ShowChoices(tournamentState.CurrentStageIndex + 1, choices);
            }
        }

        private void HandleUpgradeChosen(UpgradeDefinitionSO chosen)
        {
            if (CurrentState != GameState.UpgradeSelection || chosen == null) return;

            tournamentState.ApplyPlayerUpgrade(chosen);
            if (upgradeSelectionView != null) upgradeSelectionView.Hide();

            StartStage(tournamentState.CurrentStageIndex + 1);
        }

        private void EnterGameOver()
        {
            CurrentState = GameState.GameOver;
            HideAllOverlays();

            if (resultScreenView != null)
            {
                resultScreenView.ShowResult(
                    "DEFEAT",
                    $"Eliminated by {_currentOpponent.opponentName} on {_currentOpponent.stageTitle}.\n" +
                    $"Your Actions: {tournamentState.PlayerActions.FormatCompact()}",
                    new Color(0.96f, 0.34f, 0.34f, 1f),
                    "TRY AGAIN");
            }
        }

        private void EnterTournamentVictory()
        {
            CurrentState = GameState.TournamentVictory;
            HideAllOverlays();
            RaiseAudioCue(AudioCueType.TournamentVictory);

            if (resultScreenView != null)
            {
                string upgrades = tournamentState.PlayerClashModifiers.OwnedLabels.Count > 0
                    ? string.Join(", ", tournamentState.PlayerClashModifiers.OwnedLabels)
                    : "None";

                resultScreenView.ShowResult(
                    "TOURNAMENT CHAMPION!",
                    $"You defeated all {stageOpponents.Count} challengers!\n" +
                    $"Final Action Levels: {tournamentState.PlayerActions.FormatCompact()}\n" +
                    $"Clash Upgrades: {upgrades}",
                    new Color(0.98f, 0.80f, 0.24f, 1f),
                    "PLAY AGAIN");
            }
        }

        private List<UpgradeDefinitionSO> PickUpgradeDefinitions(int count)
        {
            var specs = new List<UpgradeSpec>();
            var lookup = new Dictionary<string, UpgradeDefinitionSO>();
            foreach (UpgradeDefinitionSO def in upgradePool)
            {
                if (def == null) continue;
                UpgradeSpec spec = def.ToSpec();
                specs.Add(spec);
                lookup[spec.Id] = def;
            }

            List<UpgradeSpec> pickedSpecs = UpgradePoolService.GenerateChoices(
                specs,
                tournamentState.PlayerActions,
                tournamentState.OwnedUpgradeCounts,
                count,
                _rng);

            var result = new List<UpgradeDefinitionSO>();
            foreach (UpgradeSpec spec in pickedSpecs)
            {
                if (lookup.TryGetValue(spec.Id, out UpgradeDefinitionSO def))
                {
                    result.Add(def);
                }
            }
            return result;
        }

        private void RefreshArenaAndDock()
        {
            if (tournamentState?.CurrentMatch == null) return;

            eventChannels.onArenaHudRefreshChannel?.Raise(new ArenaHudRefreshPayload(
                tournamentState.CurrentStageIndex + 1,
                stageOpponents.Count,
                tournamentState.CurrentMatch.RoundNumber,
                tournamentState.CurrentMatch.PlayerRemainingHp,
                tournamentState.CurrentMatch.EnemyRemainingHp,
                tournamentState.PlayerActions,
                tournamentState.PlayerClashModifiers,
                _currentEnemyActions,
                _currentEnemyModifiers,
                actionVisualSet));
        }

        private void RaiseDialogue(string speaker, string message, bool typewriter = true)
        {
            eventChannels.onDialogueChannel?.Raise(new DialoguePayload(speaker, message, typewriter));
        }

        private void RaiseAudioCue(AudioCueType cueType, ActionType actionType = ActionType.Rock, float progress01 = 0f)
        {
            eventChannels.onAudioCueChannel?.Raise(new AudioCuePayload(cueType, actionType, progress01));
        }

        private string BuildRoundLogText(
            ActionType playerAction,
            ActionType aiAction,
            MatchOutcome outcome)
        {
            if (outcome == MatchOutcome.PlayerWin)
            {
                return $"{playerAction} defeated {_currentOpponent.opponentName}'s {aiAction}!";
            }

            return $"{_currentOpponent.opponentName}'s {aiAction} countered your {playerAction}!";
        }

        private void HideAllOverlays()
        {
            eventChannels.onHideOverlaysChannel?.Raise();
            if (upgradeSelectionView != null) upgradeSelectionView.Hide();
            if (resultScreenView != null) resultScreenView.Hide();
        }

        private CancellationToken ResetFlowCancellationToken()
        {
            CancelActiveFlow();
            _flowCts = new CancellationTokenSource();
            return _flowCts.Token;
        }

        private void CancelActiveFlow()
        {
            if (_flowCts != null)
            {
                _flowCts.Cancel();
                _flowCts.Dispose();
                _flowCts = null;
            }
        }

        private void EnsureDefaultData()
        {
            if (balanceConfig == null)
            {
                balanceConfig = GameBalanceConfigSO.CreateRuntimeDefault();
            }

            if (tournamentState == null)
            {
                tournamentState = ScriptableObject.CreateInstance<TournamentStateSO>();
            }

            if (upgradePool == null || upgradePool.Count == 0)
            {
                upgradePool = DefaultDataFactory.CreateDefaultUpgrades();
            }

            if (stageOpponents == null || stageOpponents.Count == 0)
            {
                stageOpponents = DefaultDataFactory.CreateDefaultOpponents(upgradePool);
            }

            EnsureEventChannels();
        }

        private void EnsureEventChannels()
        {
            if (eventChannels == null)
            {
                eventChannels = new GameplayEventChannelBundle();
            }

            if (eventChannels.onAttackResolvedChannel == null && onAttackResolvedChannel != null)
            {
                eventChannels.onAttackResolvedChannel = onAttackResolvedChannel;
            }
            if (eventChannels.onClashStartedChannel == null && onClashStartedChannel != null)
            {
                eventChannels.onClashStartedChannel = onClashStartedChannel;
            }

            eventChannels.EnsureRuntimeDefaults();

            onAttackResolvedChannel = eventChannels.onAttackResolvedChannel;
            onClashStartedChannel = eventChannels.onClashStartedChannel;

            if (tournamentState != null)
            {
                tournamentState.BindChannels(
                    tournamentState.onStageStartedChannel != null ? tournamentState.onStageStartedChannel : eventChannels.onStageStartedChannel,
                    tournamentState.onRoundResolvedChannel != null ? tournamentState.onRoundResolvedChannel : eventChannels.onRoundResolvedChannel,
                    tournamentState.onUpgradeAppliedChannel != null ? tournamentState.onUpgradeAppliedChannel : eventChannels.onUpgradeAppliedChannel,
                    tournamentState.onStageFinishedChannel != null ? tournamentState.onStageFinishedChannel : eventChannels.onStageFinishedChannel);
            }
        }

        private void BindChannelsToSubsystems()
        {
            if (eventChannels == null) return;

            if (clashController != null)
            {
                clashController.BindEventChannels(eventChannels.onClashUpdatedChannel, eventChannels.onClashFinishedChannel);
            }

            if (audioManager != null)
            {
                audioManager.BindEventChannels(eventChannels.onClashUpdatedChannel, eventChannels.onClashFinishedChannel);
            }

            if (battleArenaView != null)
            {
                battleArenaView.BindEventChannels(
                    eventChannels.onStageSetupChannel,
                    eventChannels.onArenaHudRefreshChannel,
                    eventChannels.onStageResultChannel,
                    eventChannels.onPlayerSelectingChannel);
            }

            if (commandDock != null)
            {
                commandDock.BindEventChannels(
                    eventChannels.onActionSelectedChannel,
                    eventChannels.onDialogueChannel,
                    eventChannels.onStageSetupChannel,
                    eventChannels.onArenaHudRefreshChannel,
                    eventChannels.onPlayerSelectingChannel);
            }

            if (actionRevealOverlay != null)
            {
                actionRevealOverlay.BindEventChannels(
                    eventChannels.onAttackRevealChannel,
                    eventChannels.onHideOverlaysChannel,
                    eventChannels.onHideRevealOverlayChannel);
            }

            if (clashOverlayView != null)
            {
                clashOverlayView.BindEventChannels(
                    eventChannels.onClashStartDataChannel,
                    eventChannels.onClashUpdatedChannel,
                    eventChannels.onClashFinishedChannel,
                    eventChannels.onHideOverlaysChannel,
                    eventChannels.onHideClashOverlayChannel);
            }
        }

        private void SubscribeChannelEvents()
        {
            if (eventChannels == null) return;

            if (eventChannels.onActionSelectedChannel != null)
            {
                eventChannels.onActionSelectedChannel.OnEventRaised.RemoveListener(HandlePlayerActionSelected);
                eventChannels.onActionSelectedChannel.OnEventRaised.AddListener(HandlePlayerActionSelected);
            }

            if (eventChannels.onClashUpdatedChannel != null)
            {
                eventChannels.onClashUpdatedChannel.OnEventRaised.RemoveListener(HandleClashCountdownTick);
                eventChannels.onClashUpdatedChannel.OnEventRaised.AddListener(HandleClashCountdownTick);
            }

            if (eventChannels.onClashFinishedChannel != null)
            {
                eventChannels.onClashFinishedChannel.OnEventRaised.RemoveListener(HandleClashCompleted);
                eventChannels.onClashFinishedChannel.OnEventRaised.AddListener(HandleClashCompleted);
            }
        }

        private void UnsubscribeChannelEvents()
        {
            if (eventChannels == null) return;

            if (eventChannels.onActionSelectedChannel != null)
            {
                eventChannels.onActionSelectedChannel.OnEventRaised.RemoveListener(HandlePlayerActionSelected);
            }

            if (eventChannels.onClashUpdatedChannel != null)
            {
                eventChannels.onClashUpdatedChannel.OnEventRaised.RemoveListener(HandleClashCountdownTick);
            }

            if (eventChannels.onClashFinishedChannel != null)
            {
                eventChannels.onClashFinishedChannel.OnEventRaised.RemoveListener(HandleClashCompleted);
            }
        }

        private void WireFallbackInspectorEventsIfEmpty()
        {
            if (_fallbackInspectorEventsWired || audioManager == null)
            {
                return;
            }

            if (onAttackResolved.GetPersistentEventCount() == 0)
            {
                onAttackResolved.AddListener(audioManager.HandleAttackResolved);
            }

            if (onClashStarted.GetPersistentEventCount() == 0)
            {
                onClashStarted.AddListener(audioManager.PlayClashStart);
            }

            if (onPlayerWinRound.GetPersistentEventCount() == 0)
            {
                onPlayerWinRound.AddListener(audioManager.PlayRoundWin);
            }

            if (onAIWinRound.GetPersistentEventCount() == 0)
            {
                onAIWinRound.AddListener(audioManager.PlayRoundLose);
            }

            if (onRoundDraw.GetPersistentEventCount() == 0)
            {
                onRoundDraw.AddListener(audioManager.PlayRoundDraw);
            }

            _fallbackInspectorEventsWired = true;
        }

        private void HookViewEvents()
        {
            if (clashController != null)
            {
                clashController.OnClashUpdated.RemoveListener(HandleClashCountdownTick);
                clashController.OnClashCompleted.RemoveListener(HandleClashCompleted);
                if (eventChannels?.onClashUpdatedChannel == null)
                {
                    clashController.OnClashUpdated.AddListener(HandleClashCountdownTick);
                }
                if (eventChannels?.onClashFinishedChannel == null)
                {
                    clashController.OnClashCompleted.AddListener(HandleClashCompleted);
                }
            }

            if (commandDock != null)
            {
                commandDock.OnActionChosen.RemoveListener(HandlePlayerActionSelected);
                if (eventChannels?.onActionSelectedChannel == null)
                {
                    commandDock.OnActionChosen.AddListener(HandlePlayerActionSelected);
                }
            }

            if (mainMenuView != null)
            {
                mainMenuView.OnPlayClicked.RemoveListener(StartTournament);
                mainMenuView.OnMuteToggled.RemoveListener(HandleMuteToggle);
                mainMenuView.OnExitClicked.RemoveListener(HandleExitGame);
                mainMenuView.OnPlayClicked.AddListener(StartTournament);
                mainMenuView.OnMuteToggled.AddListener(HandleMuteToggle);
                mainMenuView.OnExitClicked.AddListener(HandleExitGame);
            }

            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.OnUpgradeSelected.RemoveListener(HandleUpgradeChosen);
                upgradeSelectionView.OnUpgradeSelected.AddListener(HandleUpgradeChosen);
            }

            if (resultScreenView != null)
            {
                resultScreenView.OnPrimaryActionClicked.RemoveListener(StartTournament);
                resultScreenView.OnMainMenuClicked.RemoveListener(EnterMainMenu);
                resultScreenView.OnPrimaryActionClicked.AddListener(StartTournament);
                resultScreenView.OnMainMenuClicked.AddListener(EnterMainMenu);
            }
        }

        private void HandleMuteToggle()
        {
            if (audioManager == null) return;
            audioManager.SetMuted(!audioManager.IsMuted);
            RaiseAudioCue(AudioCueType.UiSelect);
            if (mainMenuView != null) mainMenuView.UpdateMuteLabel(audioManager.IsMuted);
        }

        private static void HandleExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
