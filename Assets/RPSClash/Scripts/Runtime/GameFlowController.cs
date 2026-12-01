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
    /// Top-level game flow orchestrator powered by ScriptableObject Architecture
    /// (<see cref="TournamentStateSO"/> + SO Event Channels) and Unity 6 native <see cref="Awaitable"/>.
    /// Manages the 5-card randomized hand/deck system, 9 Power-Up cards, Discard &amp; Redraw,
    /// and communicates with arena, overlays, command dock, and audio strictly via UnityEvents and Event Channels.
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
        [SerializeField] private WebtoonReactionPanelView webtoonReactionPanelView;
        [SerializeField] private ClashCinematicOverlay clashCinematicOverlay;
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
        private readonly RoundCardEffects _roundEffects = new RoundCardEffects();

        private CardDeckModel _playerDeck;
        private CardDeckModel _enemyDeck;
        private ActionType _committedAiAction = ActionType.Rock;

        private int _discardsUsedThisRound;
        private int _powerUpsUsedThisRound;
        private int _pendingChoiceHandIndex = -1;
        private PowerUpType _pendingChoicePowerUp = PowerUpType.None;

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
            GameplayEventChannelBundle channels = null,
            ClashCinematicOverlay clashCinematic = null,
            WebtoonReactionPanelView webtoonPanels = null)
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
            if (clashCinematic != null) clashCinematicOverlay = clashCinematic;
            if (webtoonPanels != null) webtoonReactionPanelView = webtoonPanels;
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
            PublishHandState(inputEnabled: false);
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
            PublishHandState(inputEnabled: false);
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
            _hasPendingRoundForAI = false;

            _playerDeck = CardDeckModel.CreateDeck(
                balanceConfig.basicCopiesPerType,
                includePowerUps: true,
                balanceConfig.commonPowerUpCopies,
                balanceConfig.uncommonPowerUpCopies,
                balanceConfig.rarePowerUpCopies,
                _rng);
            _playerDeck.DrawToHandSize(balanceConfig.handSize, _rng, ensurePlayableAttackCard: true);

            _enemyDeck = CardDeckModel.CreateDeck(
                balanceConfig.basicCopiesPerType,
                includePowerUps: false,
                0, 0, 0,
                _rng);
            _enemyDeck.DrawToHandSize(balanceConfig.handSize, _rng, ensurePlayableAttackCard: true);

            _roundEffects.Reset();
            _discardsUsedThisRound = 0;
            _powerUpsUsedThisRound = 0;
            _pendingChoiceHandIndex = -1;
            _pendingChoicePowerUp = PowerUpType.None;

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

            PublishHandState(inputEnabled: false);
            PublishIntelBanner();
            eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                ReactionCinematicPhase.Reset,
                ActionType.Rock,
                ActionType.Rock,
                MatchOutcome.Draw,
                false,
                false,
                0f));
            eventChannels.onHudVisibilityChannel?.Raise(new HudVisibilityPayload(true, 0f));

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

            _roundEffects.Reset();
            _discardsUsedThisRound = 0;
            _powerUpsUsedThisRound = 0;
            _pendingChoiceHandIndex = -1;
            _pendingChoicePowerUp = PowerUpType.None;

            _playerDeck?.DrawToHandSize(balanceConfig.handSize, _rng, ensurePlayableAttackCard: true);
            _enemyDeck?.DrawToHandSize(balanceConfig.handSize, _rng, ensurePlayableAttackCard: true);
            CommitEnemyActionForRound();

            RefreshArenaAndDock();
            eventChannels.onPlayerSelectingChannel?.Raise();
            PublishHandState(inputEnabled: true);
            PublishIntelBanner();
        }

        private void CommitEnemyActionForRound()
        {
            int allowedMask = _enemyDeck != null
                ? _enemyDeck.GetAvailableBasicActionsMask(_roundEffects.LockedEnemyAction)
                : AIDecisionContext.AllActionsMask;

            var aiContext = new AIDecisionContext(
                _currentOpponent.difficulty,
                tournamentState.PlayerActions,
                _currentEnemyActions,
                allowedMask,
                _roundEffects.IsReversed);

            _committedAiAction = _aiDecisionEngine.ChooseAction(in aiContext, _rng);
        }

        private void RevalidateCommittedEnemyActionIfNeeded()
        {
            if (_enemyDeck == null) return;

            int allowedMask = _enemyDeck.GetAvailableBasicActionsMask(_roundEffects.LockedEnemyAction);
            if ((allowedMask & (1 << (int)_committedAiAction)) == 0)
            {
                CommitEnemyActionForRound();
            }

            if (_roundEffects.MindReadEnemyAction.HasValue)
            {
                _roundEffects.MindReadEnemyAction = _committedAiAction;
            }
        }

        private void HandleCardSlotClicked(int slotIndex)
        {
            if (CurrentState != GameState.PlayerSelecting || _playerDeck == null)
            {
                return;
            }

            if (slotIndex < 0 || slotIndex >= _playerDeck.Hand.Count)
            {
                return;
            }

            CardInstance card = _playerDeck.Hand[slotIndex];
            if (card == null) return;

            if (card.IsBasic)
            {
                _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                eventChannels.onActionSelectedChannel?.Raise(card.BasicAction);
                LockInPlayerAttack(card.BasicAction);
                return;
            }

            if (card.IsWildcard)
            {
                _pendingChoiceHandIndex = slotIndex;
                _pendingChoicePowerUp = PowerUpType.Wildcard;
                if (commandDock != null)
                {
                    commandDock.ShowChoiceModal("WILDCARD — CHOOSE YOUR RPS ACTION");
                }
                return;
            }

            if (balanceConfig.maxPowerUpsPerRound > 0 && _powerUpsUsedThisRound >= balanceConfig.maxPowerUpsPerRound)
            {
                return;
            }

            if (card.PowerUp == PowerUpType.Lockdown)
            {
                _pendingChoiceHandIndex = slotIndex;
                _pendingChoicePowerUp = PowerUpType.Lockdown;
                if (commandDock != null)
                {
                    commandDock.ShowChoiceModal("LOCKDOWN — BAN 1 ENEMY ACTION");
                }
                return;
            }

            ExecuteImmediatePowerUp(slotIndex, card.PowerUp);
        }

        private void ExecuteImmediatePowerUp(int slotIndex, PowerUpType powerUp)
        {
            switch (powerUp)
            {
                case PowerUpType.Peek:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, balanceConfig.handSize, ensurePlayableAttackCard: true);
                    _roundEffects.PeekedEnemyCard = _enemyDeck != null ? _enemyDeck.PeekRandomCard(_rng) : null;
                    break;

                case PowerUpType.MindReader:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, balanceConfig.handSize, ensurePlayableAttackCard: true);
                    _roundEffects.MindReadEnemyAction = _committedAiAction;
                    break;

                case PowerUpType.Tracker:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, balanceConfig.handSize, ensurePlayableAttackCard: true);
                    if (_enemyDeck != null)
                    {
                        (int rock, int paper, int scissors) = _enemyDeck.CountRemainingBasicCards();
                        _roundEffects.HasTrackedEnemyDeck = true;
                        _roundEffects.TrackedRockCount = rock;
                        _roundEffects.TrackedPaperCount = paper;
                        _roundEffects.TrackedScissorsCount = scissors;
                    }
                    break;

                case PowerUpType.Pickpocket:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                    CardInstance stolen = _enemyDeck != null ? _enemyDeck.StealRandomBasicCard(_rng, balanceConfig.handSize) : null;
                    if (stolen != null)
                    {
                        _playerDeck.InsertCardIntoHandAt(slotIndex, stolen);
                        _roundEffects.LastStatusNote = $"STOLE {stolen.Title}!";
                    }
                    else
                    {
                        _playerDeck.DrawToHandSize(balanceConfig.handSize, _rng, ensurePlayableAttackCard: true);
                        _roundEffects.LastStatusNote = "NO BASIC TO STEAL";
                    }
                    RevalidateCommittedEnemyActionIfNeeded();
                    break;

                case PowerUpType.Exchange:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                    if (_enemyDeck != null)
                    {
                        (CardInstance given, CardInstance received) = _playerDeck.SwapRandomCardWith(_enemyDeck, _rng);
                        _roundEffects.LastStatusNote = (given != null && received != null)
                            ? $"SWAPPED {given.Title} ↔ {received.Title}"
                            : "EXCHANGE FAILED";
                    }
                    _playerDeck.DrawToHandSize(balanceConfig.handSize, _rng, ensurePlayableAttackCard: true);
                    RevalidateCommittedEnemyActionIfNeeded();
                    break;

                case PowerUpType.Reverse:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, balanceConfig.handSize, ensurePlayableAttackCard: true);
                    _roundEffects.IsReversed = true;
                    break;

                case PowerUpType.Guard:
                    _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, balanceConfig.handSize, ensurePlayableAttackCard: true);
                    _roundEffects.PlayerGuardActive = true;
                    break;

                default:
                    return;
            }

            _powerUpsUsedThisRound++;
            RaiseAudioCue(AudioCueType.UiSelect);
            PublishHandState(inputEnabled: true);
            PublishIntelBanner();
        }

        private void HandleModalActionPicked(ActionType chosenAction)
        {
            if (CurrentState != GameState.PlayerSelecting || _playerDeck == null || _pendingChoiceHandIndex < 0)
            {
                _pendingChoiceHandIndex = -1;
                _pendingChoicePowerUp = PowerUpType.None;
                return;
            }

            int slotIndex = _pendingChoiceHandIndex;
            PowerUpType powerUp = _pendingChoicePowerUp;
            _pendingChoiceHandIndex = -1;
            _pendingChoicePowerUp = PowerUpType.None;

            if (powerUp == PowerUpType.Wildcard)
            {
                _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: false);
                eventChannels.onActionSelectedChannel?.Raise(chosenAction);
                LockInPlayerAttack(chosenAction);
                return;
            }

            if (powerUp == PowerUpType.Lockdown)
            {
                _playerDeck.PlayCardAt(slotIndex, _rng, refillSlotImmediately: true, balanceConfig.handSize, ensurePlayableAttackCard: true);
                _roundEffects.LockedEnemyAction = chosenAction;
                _enemyDeck?.ForceReplaceLockedHandIfNeeded(chosenAction, _rng);
                RevalidateCommittedEnemyActionIfNeeded();

                _powerUpsUsedThisRound++;
                RaiseAudioCue(AudioCueType.UiSelect);
                PublishHandState(inputEnabled: true);
                PublishIntelBanner();
            }
        }

        private void HandleModalCancelled()
        {
            _pendingChoiceHandIndex = -1;
            _pendingChoicePowerUp = PowerUpType.None;
        }

        private void HandleCardDiscardClicked(int slotIndex)
        {
            if (CurrentState != GameState.PlayerSelecting || _playerDeck == null)
            {
                return;
            }

            if (slotIndex < 0 || slotIndex >= _playerDeck.Hand.Count)
            {
                return;
            }

            if (balanceConfig.maxDiscardsPerRound > 0 && _discardsUsedThisRound >= balanceConfig.maxDiscardsPerRound)
            {
                return;
            }

            _playerDeck.DiscardAndRedraw(slotIndex, _rng, balanceConfig.handSize, ensurePlayableAttackCard: true);
            _discardsUsedThisRound++;
            RaiseAudioCue(AudioCueType.UiSelect);
            PublishHandState(inputEnabled: true);
            PublishIntelBanner();
        }

        private void LockInPlayerAttack(ActionType playerAction)
        {
            PublishHandState(inputEnabled: false);

            ActionType aiAction = _forceClashNextRound ? playerAction : _committedAiAction;
            _forceClashNextRound = false;

            _enemyDeck?.ConsumeBasicCard(aiAction, _rng, balanceConfig.handSize);

            int playerLevel = tournamentState.PlayerActions.GetLevel(playerAction);
            int aiLevel = _currentEnemyActions.GetLevel(aiAction);

            _lastPlayerAction = playerAction;
            _lastAiAction = aiAction;
            _lastPlayerLevel = playerLevel;
            _lastAiLevel = aiLevel;
            _hasPendingRoundForAI = true;

            CancellationToken ct = ResetFlowCancellationToken();
            _ = ResolveActionsAsync(playerAction, playerLevel, aiAction, aiLevel, _roundEffects.IsReversed, ct);
        }

        private async Awaitable ResolveActionsAsync(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            bool isReversed,
            CancellationToken ct)
        {
            try
            {
                CurrentState = GameState.ResolvingActions;
                MatchOutcome outcome = RPSResolver.Resolve(playerAction, playerLevel, aiAction, aiLevel, isReversed);

                onAttackResolved?.Invoke(playerAction, aiAction, outcome);
                eventChannels.onAttackResolvedChannel?.Raise(playerAction, aiAction, outcome);

                _lastDebugResolutionLog =
                    $"R{tournamentState.CurrentMatch.RoundNumber}: Player {playerAction} Lv.{playerLevel} vs {_currentOpponent.opponentName} {aiAction} Lv.{aiLevel} {(isReversed ? "[REV] " : string.Empty)}-> {outcome}";

                eventChannels.onAttackRevealChannel?.Raise(new AttackRevealPayload(
                    playerAction,
                    playerLevel,
                    aiAction,
                    aiLevel,
                    outcome,
                    _currentOpponent.opponentName,
                    isReversed));

                // Phase 1: Semantic Action Reaction (both characters react with Rock/Paper/Scissors animation)
                eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                    ReactionCinematicPhase.SemanticAction,
                    playerAction,
                    aiAction,
                    outcome,
                    isReversed,
                    false,
                    balanceConfig.semanticActionReactionDuration));

                await Awaitable.WaitForSecondsAsync(balanceConfig.semanticActionReactionDuration, ct);

                eventChannels.onHideRevealOverlayChannel?.Raise();

                if (outcome == MatchOutcome.Clash)
                {
                    // Phase 2a: Animate HP bars & command dock sliding/fading away
                    CurrentState = GameState.ClashIntro;
                    eventChannels.onHudVisibilityChannel?.Raise(new HudVisibilityPayload(false, balanceConfig.hudFadeDuration));
                    await Awaitable.WaitForSecondsAsync(balanceConfig.hudFadeDuration, ct);

                    // Phase 2b: Pre-Clash 2-character VS face-off cinematic
                    RaiseAudioCue(AudioCueType.ClashIntro);
                    eventChannels.onClashCinematicChannel?.Raise(new ClashCinematicPayload(
                        _currentOpponent,
                        playerAction,
                        playerLevel,
                        aiLevel,
                        balanceConfig.clashIntroCinematicDuration));
                    await Awaitable.WaitForSecondsAsync(balanceConfig.clashIntroCinematicDuration, ct);

                    if (clashCinematicOverlay != null) clashCinematicOverlay.Hide();
                    StartClashPhase(playerAction, playerLevel, aiLevel);
                    return;
                }

                // Non-Clash RPS Branch: evaluate Guard -> Win/Lose Reaction -> Winner Zoom-In -> Zoom Reset
                bool guardTriggered = outcome == MatchOutcome.AIWin && _roundEffects.PlayerGuardActive;
                MatchOutcome effectiveOutcome = guardTriggered ? MatchOutcome.Draw : outcome;
                if (guardTriggered)
                {
                    _roundEffects.PlayerGuardActive = false;
                    _roundEffects.LastStatusNote = "GUARD SAVED YOU! Loss negated!";
                    PublishIntelBanner();
                }

                RaiseAudioCue(effectiveOutcome == MatchOutcome.PlayerWin
                    ? AudioCueType.RoundWin
                    : effectiveOutcome == MatchOutcome.AIWin
                        ? AudioCueType.RoundLose
                        : AudioCueType.RoundDraw);

                eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                    ReactionCinematicPhase.OutcomeReaction,
                    playerAction,
                    aiAction,
                    effectiveOutcome,
                    isReversed,
                    guardTriggered,
                    balanceConfig.outcomeReactionDuration));
                await Awaitable.WaitForSecondsAsync(balanceConfig.outcomeReactionDuration, ct);

                RaiseAudioCue(AudioCueType.WinnerZoom);
                eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                    ReactionCinematicPhase.WinnerZoom,
                    playerAction,
                    aiAction,
                    effectiveOutcome,
                    isReversed,
                    guardTriggered,
                    balanceConfig.winnerZoomInDuration));
                await Awaitable.WaitForSecondsAsync(balanceConfig.winnerZoomInDuration, ct);

                eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                    ReactionCinematicPhase.Reset,
                    playerAction,
                    aiAction,
                    effectiveOutcome,
                    isReversed,
                    guardTriggered,
                    0.25f));
                await Awaitable.WaitForSecondsAsync(0.25f, ct);

                string resultLine = BuildRoundLogText(playerAction, aiAction, effectiveOutcome);
                await HandleRoundEndAsync(effectiveOutcome, wasFromClash: false, resultLine, ct);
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
                await Awaitable.WaitForSecondsAsync(0.75f, ct);
                eventChannels.onHideClashOverlayChannel?.Raise();

                bool guardTriggered = outcome == MatchOutcome.AIWin && _roundEffects.PlayerGuardActive;
                MatchOutcome effectiveOutcome = guardTriggered ? MatchOutcome.Draw : outcome;
                if (guardTriggered)
                {
                    _roundEffects.PlayerGuardActive = false;
                    _roundEffects.LastStatusNote = "GUARD SAVED YOU! Clash loss negated!";
                }

                // Post-Clash Winner Laugh Cinematic when someone wins the Clash
                if (effectiveOutcome == MatchOutcome.PlayerWin || effectiveOutcome == MatchOutcome.AIWin)
                {
                    CurrentState = GameState.ClashCelebration;
                    if (effectiveOutcome == MatchOutcome.PlayerWin)
                    {
                        RaiseAudioCue(AudioCueType.PlayerLaugh);
                    }
                    else
                    {
                        RaiseAudioCue(
                            AudioCueType.EnemyLaugh,
                            overrideClip: _currentOpponent != null ? _currentOpponent.laughAudioClip : null);
                    }

                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.WinnerLaugh,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _roundEffects.IsReversed,
                        false,
                        balanceConfig.clashWinnerLaughDuration));
                    await Awaitable.WaitForSecondsAsync(balanceConfig.clashWinnerLaughDuration, ct);

                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.Reset,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _roundEffects.IsReversed,
                        false,
                        0.25f));
                    await Awaitable.WaitForSecondsAsync(0.25f, ct);
                }
                else if (guardTriggered)
                {
                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.WinnerZoom,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _roundEffects.IsReversed,
                        true,
                        0.75f));
                    await Awaitable.WaitForSecondsAsync(0.75f, ct);

                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.Reset,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _roundEffects.IsReversed,
                        true,
                        0.22f));
                    await Awaitable.WaitForSecondsAsync(0.22f, ct);
                }

                // Restore HP Bars & CommandDock before applying HP damage readout
                eventChannels.onHudVisibilityChannel?.Raise(new HudVisibilityPayload(true, balanceConfig.hudFadeDuration));
                await Awaitable.WaitForSecondsAsync(balanceConfig.hudFadeDuration, ct);

                await HandleRoundEndAsync(effectiveOutcome, wasFromClash: true, summary, ct);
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

                if (outcome == MatchOutcome.AIWin && _roundEffects.PlayerGuardActive)
                {
                    outcome = MatchOutcome.Draw;
                    _roundEffects.LastStatusNote = "GUARD SAVED YOU! Loss negated!";
                    PublishIntelBanner();
                }

                tournamentState.RecordRoundOutcome(outcome, wasFromClash);

                if (outcome == MatchOutcome.PlayerWin) onPlayerWinRound?.Invoke();
                else if (outcome == MatchOutcome.AIWin) onAIWinRound?.Invoke();
                else if (outcome == MatchOutcome.Draw) onRoundDraw?.Invoke();

                RefreshArenaAndDock();

                float resultWait = Mathf.Min(balanceConfig.roundResultDuration, 0.75f);
                await Awaitable.WaitForSecondsAsync(resultWait, ct);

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
            if (commandDock != null) commandDock.DisableInput();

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

            if (_playerDeck != null)
            {
                PublishHandState(CurrentState == GameState.PlayerSelecting);
            }
        }

        private void PublishHandState(bool inputEnabled)
        {
            if (_playerDeck == null || balanceConfig == null) return;

            int discardsRem = balanceConfig.maxDiscardsPerRound > 0
                ? Mathf.Max(0, balanceConfig.maxDiscardsPerRound - _discardsUsedThisRound)
                : 99;
            int powerUpsRem = balanceConfig.maxPowerUpsPerRound > 0
                ? Mathf.Max(0, balanceConfig.maxPowerUpsPerRound - _powerUpsUsedThisRound)
                : 99;

            eventChannels.onHandUpdatedChannel?.Raise(new HandUpdatedPayload(
                _playerDeck.Hand,
                tournamentState.PlayerActions,
                actionVisualSet,
                discardsRem,
                balanceConfig.maxDiscardsPerRound,
                powerUpsRem,
                balanceConfig.maxPowerUpsPerRound,
                _playerDeck.DrawPileCount,
                _playerDeck.DiscardPileCount,
                inputEnabled));
        }

        private void PublishIntelBanner()
        {
            if (_roundEffects.HasAnyActiveInfo)
            {
                eventChannels.onIntelBannerChannel?.Raise(new IntelBannerPayload(
                    _roundEffects.FormatIntelSummary(),
                    hasActiveAlert: true));
                return;
            }

            if (_playerDeck == null || balanceConfig == null) return;

            string discardLabel = balanceConfig.maxDiscardsPerRound > 0
                ? $"{Mathf.Max(0, balanceConfig.maxDiscardsPerRound - _discardsUsedThisRound)}/{balanceConfig.maxDiscardsPerRound}"
                : "∞";
            string powerUpLabel = balanceConfig.maxPowerUpsPerRound > 0
                ? $"{Mathf.Max(0, balanceConfig.maxPowerUpsPerRound - _powerUpsUsedThisRound)}/{balanceConfig.maxPowerUpsPerRound}"
                : "∞";

            string status = $"DECK: {_playerDeck.DrawPileCount}  |  DISCARD: {discardLabel}  |  POWER-UPS: {powerUpLabel}  |  PLAY A CARD [1-5]";
            eventChannels.onIntelBannerChannel?.Raise(new IntelBannerPayload(status, hasActiveAlert: false));
        }

        private void RaiseAudioCue(
            AudioCueType cueType,
            ActionType actionType = ActionType.Rock,
            float progress01 = 0f,
            AudioClip overrideClip = null)
        {
            eventChannels.onAudioCueChannel?.Raise(new AudioCuePayload(cueType, actionType, progress01, overrideClip));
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
                    eventChannels.onPlayerSelectingChannel,
                    eventChannels.onHudVisibilityChannel,
                    eventChannels.onReactionCinematicChannel);
            }

            if (commandDock != null)
            {
                commandDock.BindEventChannels(
                    eventChannels.onHandUpdatedChannel,
                    eventChannels.onIntelBannerChannel,
                    eventChannels.onPlayerSelectingChannel,
                    eventChannels.onHideOverlaysChannel,
                    eventChannels.onHudVisibilityChannel);
            }

            if (actionRevealOverlay != null)
            {
                actionRevealOverlay.BindEventChannels(
                    eventChannels.onAttackRevealChannel,
                    eventChannels.onHideOverlaysChannel,
                    eventChannels.onHideRevealOverlayChannel);
            }

            if (clashCinematicOverlay != null)
            {
                clashCinematicOverlay.BindEventChannels(
                    eventChannels.onClashCinematicChannel,
                    eventChannels.onHideOverlaysChannel);
            }

            if (webtoonReactionPanelView != null)
            {
                webtoonReactionPanelView.BindEventChannels(
                    eventChannels.onReactionCinematicChannel,
                    eventChannels.onStageSetupChannel,
                    eventChannels.onHideOverlaysChannel);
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
                commandDock.OnCardSlotClicked.RemoveListener(HandleCardSlotClicked);
                commandDock.OnCardDiscardClicked.RemoveListener(HandleCardDiscardClicked);
                commandDock.OnModalActionPicked.RemoveListener(HandleModalActionPicked);
                commandDock.OnModalCancelled.RemoveListener(HandleModalCancelled);

                commandDock.OnCardSlotClicked.AddListener(HandleCardSlotClicked);
                commandDock.OnCardDiscardClicked.AddListener(HandleCardDiscardClicked);
                commandDock.OnModalActionPicked.AddListener(HandleModalActionPicked);
                commandDock.OnModalCancelled.AddListener(HandleModalCancelled);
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
