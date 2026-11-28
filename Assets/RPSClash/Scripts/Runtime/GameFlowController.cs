using System;
using System.Collections;
using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using RPSClash.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Top-level 10-state game flow orchestrator for RPS Clash.
    /// Enforces all brief safeguards: action input only in PlayerSelecting, Space only in Clash,
    /// draws do not affect win/loss counters, and no stage or upgrade screen can be skipped.
    /// </summary>
    public sealed class GameFlowController : MonoBehaviour
    {
        [Header("Data Config")]
        [SerializeField] private GameBalanceConfigSO balanceConfig;
        [SerializeField] private ActionVisualSetSO actionVisualSet;
        [SerializeField] private List<OpponentProfileSO> stageOpponents = new List<OpponentProfileSO>();
        [SerializeField] private List<UpgradeDefinitionSO> upgradePool = new List<UpgradeDefinitionSO>();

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

        private readonly AIDecisionEngine _aiDecisionEngine = new AIDecisionEngine();
        private readonly IRandomProvider _rng = new SystemRandomProvider();
        private TournamentSession _session;

        private OpponentProfileSO _currentOpponent;
        private ActionSet _currentEnemyActions;
        private ClashModifiers _currentEnemyModifiers;

        private bool _forceClashNextRound;
        private string _lastDebugResolutionLog = "No rounds played yet.";
        private float _lastCountdownSecond = -1f;
        private Coroutine _flowRoutine;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public TournamentSession Session => _session;
        public string LastDebugResolutionLog => _lastDebugResolutionLog;

        public void BindDependencies(
            GameBalanceConfigSO balance,
            ActionVisualSetSO visuals,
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
            _session = new TournamentSession(balanceConfig.baseMaxValidInputs, balanceConfig.baseMinInputInterval);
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

        public void EnterMainMenu()
        {
            StopActiveFlow();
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
            _session.Reset(balanceConfig.baseMaxValidInputs, balanceConfig.baseMinInputInterval);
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
            if (_session == null) return;
            List<UpgradeDefinitionSO> picks = PickUpgradeDefinitions(1);
            if (picks.Count > 0)
            {
                _session.ApplyPlayerUpgrade(picks[0].ToSpec());
                RefreshArenaAndDock();
            }
        }

        public void DebugResolveInstantRound(MatchOutcome forcedOutcome)
        {
            if (CurrentState != GameState.PlayerSelecting || _session?.CurrentMatch == null) return;
            StopActiveFlow();
            _flowRoutine = StartCoroutine(HandleRoundEndRoutine(forcedOutcome, wasFromClash: false,
                forcedOutcome == MatchOutcome.PlayerWin ? "Debug: Player awarded round win!" : "Debug: AI awarded round win!"));
        }

        public void DebugWinCurrentStage()
        {
            if (_session?.CurrentMatch == null) return;
            StopActiveFlow();
            while (!_session.CurrentMatch.IsPlayerStageWinner)
            {
                _session.CurrentMatch.RecordRoundOutcome(MatchOutcome.PlayerWin);
            }
            RefreshArenaAndDock();
            _flowRoutine = StartCoroutine(HandleStageEndRoutine());
        }

        private void StartStage(int stageIndex)
        {
            StopActiveFlow();
            CurrentState = GameState.PreparingMatch;
            clashController.StopAndReset();

            _currentOpponent = stageOpponents[Mathf.Clamp(stageIndex, 0, stageOpponents.Count - 1)];
            _currentEnemyActions = _currentOpponent.BuildActionSet();
            _currentEnemyModifiers = _currentOpponent.BuildClashModifiers(balanceConfig);
            _aiDecisionEngine.ResetHistory();

            MatchStateModel match = _session.StartStage(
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
                    _session.PlayerActions,
                    _session.PlayerClashModifiers,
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
                commandDock.RefreshActionCards(_session.PlayerActions, actionVisualSet);
                commandDock.SetDialogue(_currentOpponent.opponentName, _currentOpponent.introDialogue);
            }

            _flowRoutine = StartCoroutine(PrepareMatchRoutine());
        }

        private IEnumerator PrepareMatchRoutine()
        {
            yield return new WaitForSeconds(balanceConfig.preparingMatchDuration);
            EnterPlayerSelecting();
        }

        private void EnterPlayerSelecting()
        {
            CurrentState = GameState.PlayerSelecting;
            clashController.StopAndReset();
            HideAllOverlays();

            if (battleArenaView != null && _session.CurrentMatch != null)
            {
                battleArenaView.UpdateRoundHeader(
                    _session.CurrentStageIndex + 1,
                    stageOpponents.Count,
                    _session.CurrentMatch.RoundNumber);
                battleArenaView.SetEnemyExpression(NpcExpression.Idle);
                battleArenaView.SetPlayerPose("YOUR MOVE");
            }

            if (commandDock != null)
            {
                commandDock.RefreshActionCards(_session.PlayerActions, actionVisualSet);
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

            int playerLevel = _session.PlayerActions.GetLevel(playerAction);
            int aiLevel = _forceClashNextRound
                ? playerLevel
                : _currentEnemyActions.GetLevel(aiAction);
            _forceClashNextRound = false;

            _aiDecisionEngine.ObservePlayerAction(playerAction);

            _flowRoutine = StartCoroutine(ResolveActionsRoutine(playerAction, playerLevel, aiAction, aiLevel));
        }

        private IEnumerator ResolveActionsRoutine(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel)
        {
            CurrentState = GameState.ResolvingActions;
            MatchOutcome outcome = RPSResolver.Resolve(playerAction, playerLevel, aiAction, aiLevel);

            _lastDebugResolutionLog =
                $"R{_session.CurrentMatch.RoundNumber}: Player {playerAction} Lv.{playerLevel} vs {_currentOpponent.opponentName} {aiAction} Lv.{aiLevel} -> {outcome}";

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

            yield return new WaitForSeconds(balanceConfig.revealDuration);

            if (actionRevealOverlay != null) actionRevealOverlay.Hide();

            if (outcome == MatchOutcome.Clash)
            {
                StartClashPhase(playerAction, playerLevel);
                yield break;
            }

            string resultLine = BuildRoundLogText(playerAction, playerLevel, aiAction, aiLevel, outcome);
            yield return HandleRoundEndRoutine(outcome, wasFromClash: false, resultLine);
        }

        private void StartClashPhase(ActionType matchedAction, int level)
        {
            CurrentState = GameState.Clash;
            _lastCountdownSecond = Mathf.Ceil(balanceConfig.clashDuration);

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
                clashOverlayView.ShowClashStart(matchedAction, level, _session.PlayerClashModifiers);
            }

            int aiRaw = _aiDecisionEngine.GenerateSimulatedRawInputs(
                _currentOpponent.rawClashInputsMin,
                _currentOpponent.rawClashInputsMax,
                _rng);

            clashController.BeginClash(
                balanceConfig.clashDuration,
                _session.PlayerClashModifiers,
                _currentEnemyModifiers,
                aiRaw,
                _rng);
        }

        private void HandleClashUpdated(
            float timeRemaining,
            int playerInputs,
            int playerMaxInputs,
            int playerScore,
            int aiScore,
            bool inputAccepted,
            bool inputCapped)
        {
            if (CurrentState != GameState.Clash) return;

            if (clashOverlayView != null)
            {
                clashOverlayView.UpdateClashProgress(
                    timeRemaining,
                    playerInputs,
                    playerMaxInputs,
                    playerScore,
                    aiScore,
                    inputAccepted,
                    inputCapped);
            }

            if (inputAccepted && audioManager != null)
            {
                float progress = playerMaxInputs > 0 ? (float)playerInputs / playerMaxInputs : 0f;
                audioManager.PlayClashTap(progress);
            }

            float ceilSec = Mathf.Ceil(timeRemaining);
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

            _flowRoutine = StartCoroutine(DelayedClashToRoundResultRoutine(outcome, summary));
        }

        private IEnumerator DelayedClashToRoundResultRoutine(MatchOutcome outcome, string summary)
        {
            yield return new WaitForSeconds(0.95f);
            if (clashOverlayView != null) clashOverlayView.Hide();
            yield return HandleRoundEndRoutine(outcome, wasFromClash: true, summary);
        }

        private IEnumerator HandleRoundEndRoutine(MatchOutcome outcome, bool wasFromClash, string message)
        {
            CurrentState = GameState.RoundResult;
            _session.CurrentMatch.RecordRoundOutcome(outcome, wasFromClash);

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

            yield return new WaitForSeconds(balanceConfig.roundResultDuration);

            if (_session.CurrentMatch.IsStageFinished)
            {
                yield return HandleStageEndRoutine();
            }
            else
            {
                EnterPlayerSelecting();
            }
        }

        private IEnumerator HandleStageEndRoutine()
        {
            CurrentState = GameState.StageResult;
            bool wonStage = _session.CurrentMatch.IsPlayerStageWinner;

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

            yield return new WaitForSeconds(balanceConfig.stageResultDuration);

            if (!wonStage)
            {
                EnterGameOver();
                yield break;
            }

            if (_session.ShouldOfferUpgradeAfterCurrentStage(stageOpponents.Count))
            {
                EnterUpgradeSelection();
            }
            else
            {
                EnterTournamentVictory();
            }
        }

        private void EnterUpgradeSelection()
        {
            CurrentState = GameState.UpgradeSelection;
            if (commandDock != null) commandDock.SetInputEnabled(false);

            List<UpgradeDefinitionSO> choices = PickUpgradeDefinitions(3);
            if (choices.Count == 0)
            {
                // Fallback safety: if pool is completely exhausted, advance cleanly.
                StartStage(_session.CurrentStageIndex + 1);
                return;
            }

            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.ShowChoices(_session.CurrentStageIndex + 1, choices);
            }
        }

        private void HandleUpgradeChosen(UpgradeDefinitionSO chosen)
        {
            if (CurrentState != GameState.UpgradeSelection || chosen == null) return;

            _session.ApplyPlayerUpgrade(chosen.ToSpec());
            if (audioManager != null) audioManager.PlayUpgradeAcquired();
            if (upgradeSelectionView != null) upgradeSelectionView.Hide();

            StartStage(_session.CurrentStageIndex + 1);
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
                    $"Your Actions: {_session.PlayerActions.FormatCompact()}",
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
                string upgrades = _session.PlayerClashModifiers.OwnedLabels.Count > 0
                    ? string.Join(", ", _session.PlayerClashModifiers.OwnedLabels)
                    : "None";

                resultScreenView.ShowResult(
                    "TOURNAMENT CHAMPION!",
                    $"You defeated all {stageOpponents.Count} challengers!\n" +
                    $"Final Action Levels: {_session.PlayerActions.FormatCompact()}\n" +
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
                _session.PlayerActions,
                _session.OwnedUpgradeCounts,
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
            if (_session?.CurrentMatch == null) return;

            if (battleArenaView != null)
            {
                battleArenaView.RefreshHudState(
                    _session.CurrentMatch.PlayerRemainingHp,
                    _session.CurrentMatch.EnemyRemainingHp,
                    _session.PlayerActions,
                    _session.PlayerClashModifiers,
                    _currentEnemyActions,
                    _currentEnemyModifiers);
            }

            if (commandDock != null)
            {
                commandDock.RefreshActionCards(_session.PlayerActions, actionVisualSet);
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

        private void StopActiveFlow()
        {
            if (_flowRoutine != null)
            {
                StopCoroutine(_flowRoutine);
                _flowRoutine = null;
            }
        }

        private void EnsureDefaultData()
        {
            if (balanceConfig == null)
            {
                balanceConfig = GameBalanceConfigSO.CreateRuntimeDefault();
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
                clashController.OnClashUpdated -= HandleClashUpdated;
                clashController.OnClashCompleted -= HandleClashCompleted;
                clashController.OnClashUpdated += HandleClashUpdated;
                clashController.OnClashCompleted += HandleClashCompleted;
            }

            if (commandDock != null)
            {
                commandDock.OnActionChosen -= HandlePlayerActionSelected;
                commandDock.OnActionChosen += HandlePlayerActionSelected;
            }

            if (mainMenuView != null)
            {
                mainMenuView.OnPlayClicked -= StartTournament;
                mainMenuView.OnMuteToggled -= HandleMuteToggle;
                mainMenuView.OnExitClicked -= HandleExitGame;
                mainMenuView.OnPlayClicked += StartTournament;
                mainMenuView.OnMuteToggled += HandleMuteToggle;
                mainMenuView.OnExitClicked += HandleExitGame;
            }

            if (upgradeSelectionView != null)
            {
                upgradeSelectionView.OnUpgradeSelected -= HandleUpgradeChosen;
                upgradeSelectionView.OnUpgradeSelected += HandleUpgradeChosen;
            }

            if (resultScreenView != null)
            {
                resultScreenView.OnPrimaryActionClicked -= StartTournament;
                resultScreenView.OnMainMenuClicked -= EnterMainMenu;
                resultScreenView.OnPrimaryActionClicked += StartTournament;
                resultScreenView.OnMainMenuClicked += EnterMainMenu;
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
