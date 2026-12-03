using System;
using System.Collections.Generic;
using System.Threading;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Logic.AI;
using RPSClash.Domain.Models;
using RPSClash.Events;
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
    /// Manages the 5-card randomized hand/deck system, 9 Power-Up cards, Discard &amp; Redraw.
    /// Holds no UI references: it raises presentation/request channels and reacts to player-intent channels.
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
        private readonly StageManager _stage = new StageManager();
        private CardManager _cards;
        private UpgradeManager _upgrades;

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

            EnsureEventChannels();
            BindChannelsToSubsystems();
            if (isActiveAndEnabled)
            {
                SubscribeChannelEvents();
            }
            WireFallbackInspectorEventsIfEmpty();
            HookClashControllerEvents();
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
            HookClashControllerEvents();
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
            if (startTournamentOnStart)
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
            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void StartTournament()
        {
            EnsureDefaultData();
            _aiDecisionEngine.Configure(balanceConfig.BuildAIMLConfig());
            tournamentState.ResetTournament(ClashModifiers.DefaultMaxValidInputs, balanceConfig.baseMinInputInterval);
            _aiDecisionEngine.ResetHistory();
            _hasPendingRoundForAI = false;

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
            List<UpgradeDefinitionSO> picks = _upgrades.PickChoices(1, tournamentState);
            if (picks.Count > 0)
            {
                _upgrades.Apply(tournamentState, picks[0]);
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

            OpponentProfileSO opponent = _stage.BeginStage(stageIndex, balanceConfig);
            _aiDecisionEngine.ResetHistory();
            _hasPendingRoundForAI = false;

            _cards.StartStage(BuildCardRules());

            HideAllOverlays();

            MatchStateModel match = tournamentState.StartStage(
                stageIndex,
                opponent.targetWins,
                opponent.eliminationLosses);

            eventChannels.onStageSetupChannel?.Raise(new StageSetupPayload(
                opponent,
                stageIndex + 1,
                _stage.StageCount,
                match.RoundNumber,
                tournamentState.PlayerActions,
                tournamentState.PlayerClashModifiers,
                match.PlayerRemainingHp,
                match.EliminationLosses,
                _stage.CurrentEnemyActions,
                _stage.CurrentEnemyModifiers,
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

            _cards.BeginRound();

            RefreshArenaAndDock();
            eventChannels.onPlayerSelectingChannel?.Raise();
            PublishHandState(inputEnabled: true);
            PublishIntelBanner();
        }

        private CardRules BuildCardRules()
        {
            return new CardRules(
                balanceConfig.handSize,
                balanceConfig.basicCopiesPerType,
                balanceConfig.commonPowerUpCopies,
                balanceConfig.uncommonPowerUpCopies,
                balanceConfig.rarePowerUpCopies,
                balanceConfig.maxDiscardsPerRound,
                balanceConfig.maxPowerUpsPerRound);
        }

        private ActionType ChooseEnemyAction(int allowedActionsMask, bool isReversed)
        {
            var aiContext = new AIDecisionContext(
                _stage.CurrentOpponent.difficulty,
                tournamentState.PlayerActions,
                _stage.CurrentEnemyActions,
                allowedActionsMask,
                isReversed);

            return _aiDecisionEngine.ChooseAction(in aiContext, _rng);
        }

        private void HandleCardSlotClicked(int slotIndex)
        {
            if (!CanAcceptHandIntent()) return;

            CardPlayResult result = _cards.TryPlayCard(slotIndex);
            switch (result.Kind)
            {
                case CardPlayResultKind.AttackLocked:
                    eventChannels.onActionSelectedChannel?.Raise(result.Action);
                    LockInPlayerAttack(result.Action);
                    break;

                case CardPlayResultKind.ChoiceRequested:
                    eventChannels.onActionChoiceRequestedChannel?.Raise(new ActionChoiceRequestPayload(
                        result.PowerUp == PowerUpType.Wildcard
                            ? "WILDCARD — CHOOSE YOUR RPS ACTION"
                            : "LOCKDOWN — BAN 1 ENEMY ACTION"));
                    break;

                case CardPlayResultKind.PowerUpApplied:
                    PublishPlayerHandChange();
                    break;
            }
        }

        private void HandleModalActionPicked(ActionType chosenAction)
        {
            if (CurrentState != GameState.PlayerSelecting)
            {
                _cards.CancelChoice();
                return;
            }

            CardPlayResult result = _cards.ResolveChoice(chosenAction);
            if (result.Kind == CardPlayResultKind.AttackLocked)
            {
                eventChannels.onActionSelectedChannel?.Raise(result.Action);
                LockInPlayerAttack(result.Action);
            }
            else if (result.Kind == CardPlayResultKind.PowerUpApplied)
            {
                PublishPlayerHandChange();
            }
        }

        private void HandleModalCancelled()
        {
            _cards.CancelChoice();
        }

        private void HandleCardDiscardClicked(int slotIndex)
        {
            if (!CanAcceptHandIntent()) return;

            if (_cards.TryDiscard(slotIndex))
            {
                PublishPlayerHandChange();
            }
        }

        private void PublishPlayerHandChange()
        {
            RaiseAudioCue(AudioCueType.UiSelect);
            PublishHandState(inputEnabled: true);
            PublishIntelBanner();
        }

        // Hotkeys reach the flow without passing the dock's button gating, so the flow mirrors it here.
        private bool CanAcceptHandIntent()
        {
            return CurrentState == GameState.PlayerSelecting && _cards.CanAcceptHandIntent;
        }

        private void LockInPlayerAttack(ActionType playerAction)
        {
            PublishHandState(inputEnabled: false);

            ActionType aiAction = _forceClashNextRound ? playerAction : _cards.CommittedEnemyAction;
            _forceClashNextRound = false;

            _cards.ConsumeEnemyAttack(aiAction);

            int playerLevel = tournamentState.PlayerActions.GetLevel(playerAction);
            int aiLevel = _stage.CurrentEnemyActions.GetLevel(aiAction);

            _lastPlayerAction = playerAction;
            _lastAiAction = aiAction;
            _lastPlayerLevel = playerLevel;
            _lastAiLevel = aiLevel;
            _hasPendingRoundForAI = true;

            CancellationToken ct = ResetFlowCancellationToken();
            _ = ResolveActionsAsync(playerAction, playerLevel, aiAction, aiLevel, _cards.Effects.IsReversed, ct);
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
                    $"R{tournamentState.CurrentMatch.RoundNumber}: Player {playerAction} Lv.{playerLevel} vs {_stage.CurrentOpponent.opponentName} {aiAction} Lv.{aiLevel} {(isReversed ? "[REV] " : string.Empty)}-> {outcome}";

                eventChannels.onAttackRevealChannel?.Raise(new AttackRevealPayload(
                    playerAction,
                    playerLevel,
                    aiAction,
                    aiLevel,
                    outcome,
                    _stage.CurrentOpponent.opponentName,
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
                        _stage.CurrentOpponent,
                        playerAction,
                        playerLevel,
                        aiLevel,
                        balanceConfig.clashIntroCinematicDuration));
                    await Awaitable.WaitForSecondsAsync(balanceConfig.clashIntroCinematicDuration, ct);

                    eventChannels.onHideClashCinematicChannel?.Raise();
                    StartClashPhase(playerAction, playerLevel, aiLevel);
                    return;
                }

                // Non-Clash RPS Branch: evaluate Guard -> Win/Lose Reaction -> Winner Zoom-In -> Zoom Reset
                bool guardTriggered = outcome == MatchOutcome.AIWin && _cards.Effects.PlayerGuardActive;
                MatchOutcome effectiveOutcome = guardTriggered ? MatchOutcome.Draw : outcome;
                if (guardTriggered)
                {
                    _cards.Effects.PlayerGuardActive = false;
                    _cards.Effects.LastStatusNote = "GUARD SAVED YOU! Loss negated!";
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
            ClashModifiers effectiveAiMods = _stage.CurrentEnemyModifiers.WithActionLevel(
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
                _stage.CurrentOpponent.rawClashInputsMin,
                _stage.CurrentOpponent.rawClashInputsMax,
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

                bool guardTriggered = outcome == MatchOutcome.AIWin && _cards.Effects.PlayerGuardActive;
                MatchOutcome effectiveOutcome = guardTriggered ? MatchOutcome.Draw : outcome;
                if (guardTriggered)
                {
                    _cards.Effects.PlayerGuardActive = false;
                    _cards.Effects.LastStatusNote = "GUARD SAVED YOU! Clash loss negated!";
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
                            overrideClip: _stage.CurrentOpponent != null ? _stage.CurrentOpponent.laughAudioClip : null);
                    }

                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.WinnerLaugh,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _cards.Effects.IsReversed,
                        false,
                        balanceConfig.clashWinnerLaughDuration));
                    await Awaitable.WaitForSecondsAsync(balanceConfig.clashWinnerLaughDuration, ct);

                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.Reset,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _cards.Effects.IsReversed,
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
                        _cards.Effects.IsReversed,
                        true,
                        0.75f));
                    await Awaitable.WaitForSecondsAsync(0.75f, ct);

                    eventChannels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                        ReactionCinematicPhase.Reset,
                        _lastPlayerAction,
                        _lastAiAction,
                        effectiveOutcome,
                        _cards.Effects.IsReversed,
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

                if (outcome == MatchOutcome.AIWin && _cards.Effects.PlayerGuardActive)
                {
                    outcome = MatchOutcome.Draw;
                    _cards.Effects.LastStatusNote = "GUARD SAVED YOU! Loss negated!";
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
                string stageDialogue = wonStage ? _stage.CurrentOpponent.defeatDialogue : _stage.CurrentOpponent.winRoundDialogue;

                eventChannels.onStageResultChannel?.Raise(new StageResultPayload(
                    wonStage,
                    _stage.CurrentOpponent.opponentName,
                    stageDialogue));
                RaiseAudioCue(wonStage ? AudioCueType.StageVictory : AudioCueType.StageDefeat);

                await Awaitable.WaitForSecondsAsync(balanceConfig.stageResultDuration, ct);

                if (!wonStage)
                {
                    EnterGameOver();
                    return;
                }

                if (tournamentState.ShouldOfferUpgradeAfterCurrentStage(_stage.StageCount))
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
            PublishHandState(inputEnabled: false);

            List<UpgradeDefinitionSO> choices = _upgrades.PickChoices(3, tournamentState);
            if (choices.Count == 0)
            {
                StartStage(tournamentState.CurrentStageIndex + 1);
                return;
            }

            eventChannels.onUpgradeChoicesOfferedChannel?.Raise(
                new UpgradeChoicesPayload(tournamentState.CurrentStageIndex + 1, choices));
        }

        private void HandleUpgradeChosen(UpgradeDefinitionSO chosen)
        {
            if (CurrentState != GameState.UpgradeSelection || chosen == null) return;

            _upgrades.Apply(tournamentState, chosen);

            // StartStage hides every popup through the hide-overlays channel.
            StartStage(tournamentState.CurrentStageIndex + 1);
        }

        private void HandleResultPrimaryAction()
        {
            if (CurrentState != GameState.GameOver && CurrentState != GameState.TournamentVictory) return;
            StartTournament();
        }

        private void HandleResultMainMenu()
        {
            if (CurrentState != GameState.GameOver && CurrentState != GameState.TournamentVictory) return;
            EnterMainMenu();
        }

        private void EnterGameOver()
        {
            CurrentState = GameState.GameOver;
            HideAllOverlays();

            eventChannels.onResultScreenRequestedChannel?.Raise(new ResultScreenPayload(
                "DEFEAT",
                $"Eliminated by {_stage.CurrentOpponent.opponentName} on {_stage.CurrentOpponent.stageTitle}.\n" +
                $"Your Actions: {tournamentState.PlayerActions.FormatCompact()}",
                new Color(0.96f, 0.34f, 0.34f, 1f),
                "TRY AGAIN"));
        }

        private void EnterTournamentVictory()
        {
            CurrentState = GameState.TournamentVictory;
            HideAllOverlays();
            RaiseAudioCue(AudioCueType.TournamentVictory);

            string upgrades = tournamentState.PlayerClashModifiers.OwnedLabels.Count > 0
                ? string.Join(", ", tournamentState.PlayerClashModifiers.OwnedLabels)
                : "None";

            eventChannels.onResultScreenRequestedChannel?.Raise(new ResultScreenPayload(
                "TOURNAMENT CHAMPION!",
                $"You defeated all {_stage.StageCount} challengers!\n" +
                $"Final Action Levels: {tournamentState.PlayerActions.FormatCompact()}\n" +
                $"Clash Upgrades: {upgrades}",
                new Color(0.98f, 0.80f, 0.24f, 1f),
                "PLAY AGAIN"));
        }

        private void RefreshArenaAndDock()
        {
            if (tournamentState?.CurrentMatch == null) return;

            eventChannels.onArenaHudRefreshChannel?.Raise(new ArenaHudRefreshPayload(
                tournamentState.CurrentStageIndex + 1,
                _stage.StageCount,
                tournamentState.CurrentMatch.RoundNumber,
                tournamentState.CurrentMatch.PlayerRemainingHp,
                tournamentState.CurrentMatch.EnemyRemainingHp,
                tournamentState.PlayerActions,
                tournamentState.PlayerClashModifiers,
                _stage.CurrentEnemyActions,
                _stage.CurrentEnemyModifiers,
                actionVisualSet));

            if (_cards.PlayerDeck != null)
            {
                PublishHandState(CurrentState == GameState.PlayerSelecting);
            }
        }

        private void PublishHandState(bool inputEnabled)
        {
            _cards.InputEnabled = inputEnabled;
            if (_cards.PlayerDeck == null || balanceConfig == null) return;

            int discardsRem = _cards.DiscardsRemaining;
            int powerUpsRem = _cards.PowerUpsRemaining;

            eventChannels.onHandUpdatedChannel?.Raise(new HandUpdatedPayload(
                _cards.PlayerDeck.Hand,
                tournamentState.PlayerActions,
                actionVisualSet,
                discardsRem,
                balanceConfig.maxDiscardsPerRound,
                powerUpsRem,
                balanceConfig.maxPowerUpsPerRound,
                _cards.PlayerDeck.DrawPileCount,
                _cards.PlayerDeck.DiscardPileCount,
                inputEnabled));
        }

        private void PublishIntelBanner()
        {
            if (_cards.Effects.HasAnyActiveInfo)
            {
                eventChannels.onIntelBannerChannel?.Raise(new IntelBannerPayload(
                    _cards.Effects.FormatIntelSummary(),
                    hasActiveAlert: true));
                return;
            }

            if (_cards.PlayerDeck == null || balanceConfig == null) return;

            string discardLabel = balanceConfig.maxDiscardsPerRound > 0
                ? $"{Mathf.Max(0, balanceConfig.maxDiscardsPerRound - _cards.DiscardsUsed)}/{balanceConfig.maxDiscardsPerRound}"
                : "∞";
            string powerUpLabel = balanceConfig.maxPowerUpsPerRound > 0
                ? $"{Mathf.Max(0, balanceConfig.maxPowerUpsPerRound - _cards.PowerUpsUsed)}/{balanceConfig.maxPowerUpsPerRound}"
                : "∞";

            string status = $"DECK: {_cards.PlayerDeck.DrawPileCount}  |  DISCARD: {discardLabel}  |  POWER-UPS: {powerUpLabel}  |  PLAY A CARD [1-5]";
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
                return $"{playerAction} defeated {_stage.CurrentOpponent.opponentName}'s {aiAction}!";
            }

            return $"{_stage.CurrentOpponent.opponentName}'s {aiAction} countered your {playerAction}!";
        }

        private void HideAllOverlays()
        {
            eventChannels.onHideOverlaysChannel?.Raise();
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

            _cards ??= new CardManager(_rng, ChooseEnemyAction);
            _upgrades ??= new UpgradeManager(_rng);
            _upgrades.SetPool(upgradePool);
            _stage.SetOpponents(stageOpponents);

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

            Subscribe(eventChannels.onCardPlayRequestedChannel, HandleCardSlotClicked);
            Subscribe(eventChannels.onCardDiscardRequestedChannel, HandleCardDiscardClicked);
            if (eventChannels.onActionChoicePickedChannel != null)
            {
                eventChannels.onActionChoicePickedChannel.OnEventRaised.RemoveListener(HandleModalActionPicked);
                eventChannels.onActionChoicePickedChannel.OnEventRaised.AddListener(HandleModalActionPicked);
            }
            if (eventChannels.onUpgradeChosenChannel != null)
            {
                eventChannels.onUpgradeChosenChannel.OnEventRaised.RemoveListener(HandleUpgradeChosen);
                eventChannels.onUpgradeChosenChannel.OnEventRaised.AddListener(HandleUpgradeChosen);
            }
            Subscribe(eventChannels.onActionChoiceCancelledChannel, HandleModalCancelled);
            Subscribe(eventChannels.onResultPrimaryActionChannel, HandleResultPrimaryAction);
            Subscribe(eventChannels.onResultMainMenuChannel, HandleResultMainMenu);
        }

        private static void Subscribe(CardSlotEventChannelSO channel, UnityAction<int> handler)
        {
            if (channel == null) return;
            channel.OnEventRaised.RemoveListener(handler);
            channel.OnEventRaised.AddListener(handler);
        }

        private static void Subscribe(GameEventChannelSO channel, UnityAction handler)
        {
            if (channel == null) return;
            channel.OnEventRaised.RemoveListener(handler);
            channel.OnEventRaised.AddListener(handler);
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

            eventChannels.onCardPlayRequestedChannel?.OnEventRaised.RemoveListener(HandleCardSlotClicked);
            eventChannels.onCardDiscardRequestedChannel?.OnEventRaised.RemoveListener(HandleCardDiscardClicked);
            eventChannels.onActionChoicePickedChannel?.OnEventRaised.RemoveListener(HandleModalActionPicked);
            eventChannels.onActionChoiceCancelledChannel?.OnEventRaised.RemoveListener(HandleModalCancelled);
            eventChannels.onUpgradeChosenChannel?.OnEventRaised.RemoveListener(HandleUpgradeChosen);
            eventChannels.onResultPrimaryActionChannel?.OnEventRaised.RemoveListener(HandleResultPrimaryAction);
            eventChannels.onResultMainMenuChannel?.OnEventRaised.RemoveListener(HandleResultMainMenu);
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

        private void HookClashControllerEvents()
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
        }
    }
}
