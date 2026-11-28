using System;
using System.Collections.Generic;
using System.Threading;
using RPSClash.Data;
using RPSClash.Domain.Logic;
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

        private readonly AIDecisionEngine _aiDecisionEngine = new AIDecisionEngine();
        private readonly IRandomProvider _rng = new SystemRandomProvider();

        private OpponentProfileSO _currentOpponent;
        private ActionSet _currentEnemyActions;
        private ClashModifiers _currentEnemyModifiers;

        private bool _forceClashNextRound;
        private string _lastDebugResolutionLog = "No rounds played yet.";
        private float _lastCountdownSecond = -1f;
        private CancellationTokenSource _flowCts;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public TournamentStateSO TournamentState => tournamentState;
        public string LastDebugResolutionLog => _lastDebugResolutionLog;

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
            ResultScreenView resultView)
        {
            if (balance != null) balanceConfig = balance;
            if (visuals != null) actionVisualSet = visuals;
            if (stateAsset != null) tournamentState = stateAsset;
            if (attackChannel != null) onAttackResolvedChannel = attackChannel;
            if (clashChannel != null) onClashStartedChannel = clashChannel;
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

            HookViewEvents();
        }

        private void Awake()
        {
            if (clashController == null) clashController = GetComponent<ClashController>() ?? gameObject.AddComponent<ClashController>();
            if (audioManager == null) audioManager = GetComponent<AudioManager>() ?? gameObject.AddComponent<AudioManager>();

            EnsureDefaultData();
            tournamentState.ResetTournament(balanceConfig.baseMaxValidInputs, balanceConfig.baseMinInputInterval);
            HookViewEvents();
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
            if (audioManager != null) audioManager.PlayMenuMusic();
        }

        public void StartTournament()
        {
            EnsureDefaultData();
            tournamentState.ResetTournament(balanceConfig.baseMaxValidInputs, balanceConfig.baseMinInputInterval);
            _aiDecisionEngine.ResetHistory();

            if (mainMenuView != null) mainMenuView.Hide();
            if (audioManager != null)
            {
                audioManager.PlayUiSelect();
                audioManager.PlayBattleMusic();
            }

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

            MatchStateModel match = tournamentState.StartStage(
                stageIndex,
                _currentOpponent.targetWins,
                _currentOpponent.eliminationLosses);

            HideAllOverlays();
            if (battleArenaView != null)
            {
                battleArenaView.gameObject.SetActive(true);
                battleArenaView.SetupStage(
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
                    match.TargetWins);
            }

            if (commandDock != null)
            {
                commandDock.gameObject.SetActive(true);
                commandDock.SetInputEnabled(false);
                commandDock.RefreshActionCards(tournamentState.PlayerActions, actionVisualSet);
                commandDock.SetDialogue(_currentOpponent.opponentName, _currentOpponent.introDialogue);
            }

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

            if (battleArenaView != null && tournamentState.CurrentMatch != null)
            {
                battleArenaView.UpdateRoundHeader(
                    tournamentState.CurrentStageIndex + 1,
                    stageOpponents.Count,
                    tournamentState.CurrentMatch.RoundNumber);
                battleArenaView.SetEnemyExpression(NpcExpression.Idle);
                battleArenaView.SetPlayerPose("YOUR MOVE");
            }

            if (commandDock != null)
            {
                commandDock.RefreshActionCards(tournamentState.PlayerActions, actionVisualSet);
                commandDock.SetInputEnabled(true);
                commandDock.SetDialogue("YOUR TURN", "Choose ROCK [1], PAPER [2], or SCISSORS [3]!", typewriter: false);
            }
        }

        private void HandlePlayerActionSelected(ActionType playerAction)
        {
            if (CurrentState != GameState.PlayerSelecting)
            {
                return;
            }

            if (commandDock != null) commandDock.SetInputEnabled(false);
            if (audioManager != null) audioManager.PlayActionSelected(playerAction);

            ActionType aiAction = _forceClashNextRound
                ? playerAction
                : _aiDecisionEngine.ChooseAction(_currentOpponent.difficulty, _rng);

            int playerLevel = tournamentState.PlayerActions.GetLevel(playerAction);
            int aiLevel = _forceClashNextRound
                ? playerLevel
                : _currentEnemyActions.GetLevel(aiAction);
            _forceClashNextRound = false;

            _aiDecisionEngine.ObservePlayerAction(playerAction);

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
                if (onAttackResolvedChannel != null)
                {
                    onAttackResolvedChannel.Raise(playerAction, aiAction, outcome);
                }

                _lastDebugResolutionLog =
                    $"R{tournamentState.CurrentMatch.RoundNumber}: Player {playerAction} Lv.{playerLevel} vs {_currentOpponent.opponentName} {aiAction} Lv.{aiLevel} -> {outcome}";

                if (audioManager != null) audioManager.PlayReveal();
                if (actionRevealOverlay != null)
                {
                    actionRevealOverlay.ShowReveal(playerAction, playerLevel, aiAction, aiLevel, outcome);
                }

                if (commandDock != null)
                {
                    commandDock.SetDialogue(
                        "REVEAL",
                        $"You chose {playerAction} Lv.{playerLevel} vs {_currentOpponent.opponentName}'s {aiAction} Lv.{aiLevel}!",
                        typewriter: false);
                }

                await Awaitable.WaitForSecondsAsync(balanceConfig.revealDuration, ct);

                if (actionRevealOverlay != null) actionRevealOverlay.Hide();

                if (outcome == MatchOutcome.Clash)
                {
                    StartClashPhase(playerAction, playerLevel);
                    return;
                }

                string resultLine = BuildRoundLogText(playerAction, playerLevel, aiAction, aiLevel, outcome);
                await HandleRoundEndAsync(outcome, wasFromClash: false, resultLine, ct);
            }
            catch (OperationCanceledException) { }
        }

        private void StartClashPhase(ActionType matchedAction, int level)
        {
            CurrentState = GameState.Clash;
            _lastCountdownSecond = Mathf.Ceil(balanceConfig.clashDuration);

            onClashStarted?.Invoke();
            if (onClashStartedChannel != null) onClashStartedChannel.Raise();

            if (audioManager != null) audioManager.PlayClashStart();
            if (battleArenaView != null)
            {
                battleArenaView.SetEnemyExpression(NpcExpression.Surprised);
                battleArenaView.PlayOutcomeFeedback(MatchOutcome.Clash);
            }

            if (commandDock != null)
            {
                commandDock.SetDialogue(_currentOpponent.opponentName, _currentOpponent.clashStartDialogue, typewriter: false);
            }

            if (clashOverlayView != null)
            {
                clashOverlayView.ShowClashStart(matchedAction, level, tournamentState.PlayerClashModifiers);
            }

            int aiRaw = _aiDecisionEngine.GenerateSimulatedRawInputs(
                _currentOpponent.rawClashInputsMin,
                _currentOpponent.rawClashInputsMax,
                _rng);

            clashController.BeginClash(
                balanceConfig.clashDuration,
                tournamentState.PlayerClashModifiers,
                _currentEnemyModifiers,
                aiRaw,
                _rng);
        }

        private void HandleClashUpdated(ClashUpdateData data)
        {
            if (CurrentState != GameState.Clash) return;

            if (clashOverlayView != null)
            {
                clashOverlayView.UpdateClashProgress(
                    data.TimeRemaining,
                    data.PlayerInputs,
                    data.PlayerMaxInputs,
                    data.PlayerScore,
                    data.AiScore,
                    data.InputAccepted,
                    data.InputCapped);
            }

            if (data.InputAccepted && audioManager != null)
            {
                float progress = data.PlayerMaxInputs > 0 ? (float)data.PlayerInputs / data.PlayerMaxInputs : 0f;
                audioManager.PlayClashTap(progress);
            }

            float ceilSec = Mathf.Ceil(data.TimeRemaining);
            if (ceilSec < _lastCountdownSecond && ceilSec > 0f)
            {
                _lastCountdownSecond = ceilSec;
                if (audioManager != null) audioManager.PlayClashCountdownTick();
            }
        }

        private void HandleClashCompleted(int playerFinalScore, int aiFinalScore, MatchOutcome outcome)
        {
            if (CurrentState != GameState.Clash) return;

            _lastDebugResolutionLog += $" | Clash Final: {playerFinalScore} vs {aiFinalScore} -> {outcome}";

            if (clashOverlayView != null)
            {
                clashOverlayView.ShowClashFinished(playerFinalScore, aiFinalScore, outcome);
            }

            if (audioManager != null)
            {
                if (outcome == MatchOutcome.PlayerWin) audioManager.PlayClashWin();
                else if (outcome == MatchOutcome.AIWin) audioManager.PlayClashLose();
                else audioManager.PlayRoundDraw();
            }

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
                if (clashOverlayView != null) clashOverlayView.Hide();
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
                tournamentState.RecordRoundOutcome(outcome, wasFromClash);

                if (outcome == MatchOutcome.PlayerWin) onPlayerWinRound?.Invoke();
                else if (outcome == MatchOutcome.AIWin) onAIWinRound?.Invoke();
                else if (outcome == MatchOutcome.Draw) onRoundDraw?.Invoke();

                RefreshArenaAndDock();

                if (battleArenaView != null)
                {
                    battleArenaView.PlayOutcomeFeedback(outcome);
                    if (outcome == MatchOutcome.PlayerWin)
                    {
                        battleArenaView.SetEnemyExpression(NpcExpression.Angry);
                        if (audioManager != null) audioManager.PlayRoundWin();
                    }
                    else if (outcome == MatchOutcome.AIWin)
                    {
                        battleArenaView.SetEnemyExpression(NpcExpression.Happy);
                        if (audioManager != null) audioManager.PlayRoundLose();
                    }
                    else
                    {
                        battleArenaView.SetEnemyExpression(NpcExpression.Confident);
                        if (audioManager != null) audioManager.PlayRoundDraw();
                    }
                }

                if (commandDock != null)
                {
                    string reaction = outcome == MatchOutcome.PlayerWin
                        ? _currentOpponent.loseRoundDialogue
                        : outcome == MatchOutcome.AIWin
                            ? _currentOpponent.winRoundDialogue
                            : "Tie round — stalemate continues!";
                    commandDock.SetDialogue("ROUND RESULT", $"{message}\n\"{_currentOpponent.opponentName}: {reaction}\"");
                }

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

                if (battleArenaView != null)
                {
                    battleArenaView.SetEnemyExpression(wonStage ? NpcExpression.Defeated : NpcExpression.Happy);
                }

                if (commandDock != null)
                {
                    commandDock.SetDialogue(
                        _currentOpponent.opponentName,
                        wonStage ? _currentOpponent.defeatDialogue : _currentOpponent.winRoundDialogue);
                }

                if (audioManager != null)
                {
                    if (wonStage) audioManager.PlayStageVictory();
                    else audioManager.PlayStageDefeat();
                }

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
            if (audioManager != null) audioManager.PlayUpgradeAcquired();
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
            if (audioManager != null) audioManager.PlayTournamentVictory();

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

            if (battleArenaView != null)
            {
                battleArenaView.RefreshHudState(
                    tournamentState.CurrentMatch.PlayerRemainingHp,
                    tournamentState.CurrentMatch.EnemyRemainingHp,
                    tournamentState.PlayerActions,
                    tournamentState.PlayerClashModifiers,
                    _currentEnemyActions,
                    _currentEnemyModifiers);
            }

            if (commandDock != null)
            {
                commandDock.RefreshActionCards(tournamentState.PlayerActions, actionVisualSet);
            }
        }

        private string BuildRoundLogText(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            MatchOutcome outcome)
        {
            if (outcome == MatchOutcome.PlayerWin)
            {
                return playerAction == aiAction
                    ? $"{playerAction} Lv.{playerLevel} overpowered {_currentOpponent.opponentName}'s Lv.{aiLevel}!"
                    : $"{playerAction} defeated {_currentOpponent.opponentName}'s {aiAction}!";
            }

            return playerAction == aiAction
                ? $"{_currentOpponent.opponentName}'s {aiAction} Lv.{aiLevel} outleveled your Lv.{playerLevel}!"
                : $"{_currentOpponent.opponentName}'s {aiAction} countered your {playerAction}!";
        }

        private void HideAllOverlays()
        {
            if (actionRevealOverlay != null) actionRevealOverlay.Hide();
            if (clashOverlayView != null) clashOverlayView.Hide();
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
        }

        private void HookViewEvents()
        {
            if (clashController != null)
            {
                clashController.OnClashUpdated.RemoveListener(HandleClashUpdated);
                clashController.OnClashCompleted.RemoveListener(HandleClashCompleted);
                clashController.OnClashUpdated.AddListener(HandleClashUpdated);
                clashController.OnClashCompleted.AddListener(HandleClashCompleted);
            }

            if (commandDock != null)
            {
                commandDock.OnActionChosen.RemoveListener(HandlePlayerActionSelected);
                commandDock.OnActionChosen.AddListener(HandlePlayerActionSelected);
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
            audioManager.PlayUiSelect();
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
