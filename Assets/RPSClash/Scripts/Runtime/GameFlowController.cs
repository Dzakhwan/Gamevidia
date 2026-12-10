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
    /// Manages the 5-card randomized hand/deck system, 9 Power-Up cards, Discard &amp; Redraw.
    /// Holds no UI references: it raises presentation/request channels and reacts to player-intent channels.
    /// </summary>
    public sealed class GameFlowController : MonoBehaviour, IBattleHost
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

        [Header("Story Cutscenes & Matchup Intro")]
        [SerializeField] private StoryCutsceneSO storyCutscenes;
        [SerializeField] private StoryCutsceneView storyCutsceneView;
        [SerializeField] private StageMatchupIntroOverlay stageMatchupIntroOverlay;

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
        private ShopManager _shop;
        private readonly List<UpgradeDefinitionSO> _shopOffers = new List<UpgradeDefinitionSO>();
        private readonly HashSet<UpgradeDefinitionSO> _shopPurchased = new HashSet<UpgradeDefinitionSO>();
        private StagePayout _pendingPayout;
        private BattleManager _battle;

        private bool _forceClashNextRound;
        private ActionType _lastPlayerAction;
        private ActionType _lastAiAction;
        private int _lastPlayerLevel = 1;
        private int _lastAiLevel = 1;
        private bool _hasPendingRoundForAI;
        private CancellationTokenSource _flowCts;
        private bool _fallbackInspectorEventsWired;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public TournamentStateSO TournamentState => tournamentState;
        public string LastDebugResolutionLog => _battle != null ? _battle.LastResolutionLog : "No rounds played yet.";
        public AIMLTelemetry LastAITelemetry => _aiDecisionEngine.LastTelemetry;

        private void Awake()
        {
            if (clashController == null) clashController = GetComponent<ClashController>() ?? gameObject.AddComponent<ClashController>();
            if (audioManager == null) audioManager = GetComponent<AudioManager>() ?? gameObject.AddComponent<AudioManager>();

            EnsureDefaultData();
            BindChannelsToSubsystems();
            _aiDecisionEngine.Configure(balanceConfig.BuildAIMLConfig());
            tournamentState.ResetTournament(ClashModifiers.DefaultMaxValidInputs, balanceConfig.baseMinInputInterval);
            WireFallbackInspectorEventsIfEmpty();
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
                StartTournament(GameModeSelection.SelectedMode);
            }
            else
            {
                EnterMainMenu();
            }
        }

        private void OnDestroy()
        {
            CancelActiveFlow();
            _stage.Cleanup();
        }

        public void EnterMainMenu()
        {
            CancelActiveFlow();
            _stage.Cleanup();
            CurrentState = GameState.MainMenu;
            clashController?.StopAndReset();
            _forceClashNextRound = false;
            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void StartTournament()
        {
            StartTournament(GameModeSelection.SelectedMode);
        }

        public void StartTournament(GameMode mode)
        {
            EnsureDefaultData();
            GameModeSelection.SelectedMode = mode;
            tournamentState.SetGameMode(mode);
            _aiDecisionEngine.Configure(balanceConfig.BuildAIMLConfig());
            tournamentState.ResetTournament(ClashModifiers.DefaultMaxValidInputs, balanceConfig.baseMinInputInterval);
            _aiDecisionEngine.ResetHistory();
            _hasPendingRoundForAI = false;

            RaiseAudioCue(AudioCueType.UiSelect);

            if (mode == GameMode.Endless)
            {
                _stage.ShuffleEndlessRoster(_rng);
            }

            StartStage(0);
        }

        public void ForceClashNextRound()
        {
            _forceClashNextRound = true;
        }

        public void DebugGrantRandomUpgrade()
        {
            if (tournamentState == null ||
                CurrentState == GameState.MainMenu ||
                CurrentState == GameState.GameOver ||
                CurrentState == GameState.TournamentVictory)
            {
                return;
            }
            List<UpgradeDefinitionSO> picks = _shop.PickOffers(1, tournamentState);
            if (picks.Count > 0)
            {
                tournamentState.ApplyPlayerUpgrade(picks[0]);
                RefreshArenaAndDock();
            }
        }

        public void DebugResolveInstantRound(MatchOutcome forcedOutcome)
        {
            if (CurrentState != GameState.PlayerSelecting || tournamentState?.CurrentMatch == null) return;
            _cards?.CancelChoice();
            clashController?.StopAndReset();
            HideAllOverlays();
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
            if (CurrentState != GameState.PreparingMatch &&
                CurrentState != GameState.PlayerSelecting &&
                CurrentState != GameState.ResolvingActions &&
                CurrentState != GameState.ClashIntro &&
                CurrentState != GameState.Clash &&
                CurrentState != GameState.ClashCelebration &&
                CurrentState != GameState.RoundResult)
            {
                return;
            }

            _cards?.CancelChoice();
            clashController?.StopAndReset();
            HideAllOverlays();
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

            OpponentProfileSO opponent = _stage.BeginStage(stageIndex, balanceConfig, tournamentState.ActiveGameMode, _rng);
            if (opponent == null)
            {
                Debug.LogError($"[RPS Clash] No opponent available for stage {stageIndex}; returning to MainMenu.");
                EnterMainMenu();
                return;
            }
            if (tournamentState.ActiveGameMode != GameMode.Endless || stageIndex == 0)
            {
                _aiDecisionEngine.ResetHistory();
            }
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

            float introDuration = Mathf.Max(3.4f, balanceConfig != null ? balanceConfig.preparingMatchDuration : 3.4f);
            StorySequenceData cutscene = tournamentState.ActiveGameMode == GameMode.Story && storyCutscenes != null
                ? storyCutscenes.GetSequenceForStage(stageIndex)
                : null;

            _ = PrepareMatchAsync(cutscene, opponent, stageIndex + 1, introDuration, ct);
        }

        private async Awaitable PrepareMatchAsync(
            StorySequenceData cutscene,
            OpponentProfileSO opponent,
            int stageNumber,
            float durationSeconds,
            CancellationToken ct)
        {
            try
            {
                if (cutscene != null)
                {
                    if (storyCutsceneView == null)
                    {
                        storyCutsceneView = FindFirstObjectByType<StoryCutsceneView>(FindObjectsInactive.Include);
                    }
                    if (storyCutsceneView != null)
                    {
                        await storyCutsceneView.PlaySequenceAsync(cutscene, ct);
                    }
                }

                if (stageMatchupIntroOverlay == null)
                {
                    stageMatchupIntroOverlay = FindFirstObjectByType<StageMatchupIntroOverlay>(FindObjectsInactive.Include);
                }
                if (stageMatchupIntroOverlay != null && opponent != null)
                {
                    await stageMatchupIntroOverlay.PlayIntroAsync(
                        opponent,
                        tournamentState.PlayerActions,
                        stageNumber,
                        tournamentState.ActiveGameMode,
                        ct);
                }

                DeckSpinWheelNotifier.Raise(durationSeconds);
                await Awaitable.WaitForSecondsAsync(durationSeconds, ct);
                EnterPlayerSelecting();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                LogAndRecoverAsyncFailure(ex, GameState.PreparingMatch);
            }
        }

        private void EnterPlayerSelecting()
        {
            CurrentState = GameState.PlayerSelecting;
            clashController.StopAndReset();
            HideAllOverlays();

            _cards.BeginRound();

            OpponentProfileSO opponent = _stage.CurrentOpponent;
            MatchStateModel match = tournamentState != null ? tournamentState.CurrentMatch : null;
            if (opponent != null && match != null && opponent.skillCardUseChance > 0f)
            {
                _cards.TryExecuteEnemySkillCard(
                    opponent.skillCardUseChance,
                    _aiDecisionEngine.LastTelemetry.PredictedPlayerAction,
                    match.EnemyRemainingHp,
                    match.TargetWins);
            }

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
                balanceConfig.maxPowerUpsPerRound,
                tournamentState.CardProgression.GetBonusCopies);
        }

        private ActionType ChooseEnemyAction(int allowedActionsMask, bool isReversed)
        {
            OpponentProfileSO opponent = _stage.CurrentOpponent;
            AIDifficulty difficulty = opponent != null ? opponent.difficulty : AIDifficulty.Easy;
            float endlessIntensity = tournamentState != null
                && tournamentState.ActiveGameMode == GameMode.Endless
                && opponent != null
                && opponent.endlessStageNumber > 1
                ? Mathf.Clamp01((opponent.endlessStageNumber - 1) / 7f)
                : 0f;

            var aiContext = new AIDecisionContext(
                difficulty,
                tournamentState.PlayerActions,
                _stage.CurrentEnemyActions,
                allowedActionsMask,
                isReversed,
                endlessIntensity);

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
                        "LOCKDOWN — BAN 1 ENEMY ACTION"));
                    break;

                case CardPlayResultKind.PowerUpApplied:
                    if (result.PowerUp == PowerUpType.Peek)
                    {
                        string foeName = _stage.CurrentOpponent != null ? _stage.CurrentOpponent.opponentName : "OPPONENT";
                        PeekPreviewNotifier.Raise(new PeekPreviewPayload(
                            _cards.Effects.PeekedEnemyHand,
                            foeName,
                            actionVisualSet,
                            2.8f));
                    }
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
            _ = RunRoundAsync(new RoundAttack(playerAction, playerLevel, aiAction, aiLevel, _cards.Effects.IsReversed), ct);
        }

        private async Awaitable RunRoundAsync(RoundAttack attack, CancellationToken ct)
        {
            try
            {
                RoundResolution resolution = await _battle.ResolveRoundAsync(attack, ct);
                await HandleRoundEndAsync(resolution.Outcome, resolution.WasFromClash, resolution.Summary, ct, resolution.RawOutcome);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                LogAndRecoverAsyncFailure(ex, GameState.ResolvingActions);
            }
        }

        private async Awaitable HandleRoundEndAsync(
            MatchOutcome outcome,
            bool wasFromClash,
            string message,
            CancellationToken ct,
            MatchOutcome? rawOutcomeForAI = null)
        {
            try
            {
                CurrentState = GameState.RoundResult;

                if (_hasPendingRoundForAI)
                {
                    _hasPendingRoundForAI = false;
                    // Feed pre-Guard outcome to AI so Guard negation does not skew pattern learning.
                    _aiDecisionEngine.ObserveRoundResult(
                        _lastPlayerAction,
                        _lastAiAction,
                        rawOutcomeForAI ?? outcome,
                        _lastAiLevel - _lastPlayerLevel);
                }

                if (outcome == MatchOutcome.AIWin && _cards.Effects.PlayerGuardActive)
                {
                    _cards.Effects.PlayerGuardActive = false;
                    outcome = MatchOutcome.Draw;
                    _cards.Effects.LastStatusNote = "GUARD SAVED YOU! Loss negated!";
                    PublishIntelBanner();
                }

                tournamentState.RecordRoundOutcome(outcome, wasFromClash);

                if (outcome == MatchOutcome.PlayerWin) onPlayerWinRound?.Invoke();
                else if (outcome == MatchOutcome.AIWin) onAIWinRound?.Invoke();
                else if (outcome == MatchOutcome.Draw) onRoundDraw?.Invoke();

                RefreshArenaAndDock();

                float resultWait = balanceConfig != null ? balanceConfig.roundResultDuration : 0.75f;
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
            catch (Exception ex)
            {
                LogAndRecoverAsyncFailure(ex, GameState.RoundResult);
            }
        }

        private async Awaitable HandleStageEndAsync(CancellationToken ct)
        {
            try
            {
                CurrentState = GameState.StageResult;
                bool wonStage = tournamentState.CurrentMatch.IsPlayerStageWinner;
                OpponentProfileSO opponent = _stage.CurrentOpponent;
                string opponentName = opponent != null ? opponent.opponentName : "Challenger";
                string stageDialogue = opponent != null
                    ? (wonStage ? opponent.defeatDialogue : opponent.winRoundDialogue)
                    : string.Empty;

                eventChannels.onStageResultChannel?.Raise(new StageResultPayload(
                    wonStage,
                    opponentName,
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
                    EnterLevelUpReview();
                }
                else
                {
                    if (tournamentState.ActiveGameMode == GameMode.Story && storyCutscenes != null)
                    {
                        StorySequenceData epilogue = storyCutscenes.GetSequence("epilogue");
                        if (epilogue != null)
                        {
                            if (storyCutsceneView == null)
                            {
                                storyCutsceneView = FindFirstObjectByType<StoryCutsceneView>(FindObjectsInactive.Include);
                            }
                            if (storyCutsceneView != null)
                            {
                                await storyCutsceneView.PlaySequenceAsync(epilogue, ct);
                            }
                        }
                    }
                    EnterTournamentVictory();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                LogAndRecoverAsyncFailure(ex, GameState.StageResult);
            }
        }

        private void LogAndRecoverAsyncFailure(Exception ex, GameState failedState)
        {
            Debug.LogException(ex);
            if (this == null || !isActiveAndEnabled || CurrentState == GameState.MainMenu) return;

            _cards?.CancelChoice();
            clashController?.StopAndReset();
            HideAllOverlays();

            if (tournamentState?.CurrentMatch == null)
            {
                EnterMainMenu();
                return;
            }

            if (failedState == GameState.StageResult || tournamentState.CurrentMatch.IsStageFinished)
            {
                if (!tournamentState.CurrentMatch.IsPlayerStageWinner) EnterGameOver();
                else if (tournamentState.ShouldOfferUpgradeAfterCurrentStage(_stage.StageCount)) EnterLevelUpReview();
                else EnterTournamentVictory();
                return;
            }

            EnterPlayerSelecting();
        }

        // Between stages: level up played cards -> cash out the payout -> spend it in the shop -> next stage.
        private void EnterLevelUpReview()
        {
            CurrentState = GameState.LevelUpReview;
            PublishHandState(inputEnabled: false);

            var played = new HashSet<CardTypeKey>(_cards.PlayedThisStage);
            var previousLevels = new Dictionary<CardTypeKey, int>();
            foreach (CardLevelChange change in tournamentState.ApplyStageLevelUps(played))
            {
                previousLevels[change.Card] = change.PreviousLevel;
            }

            var entries = new List<LevelUpEntry>(CardTypeKey.All.Count);
            foreach (CardTypeKey card in CardTypeKey.All)
            {
                int level = tournamentState.CardProgression.GetLevel(card);
                int previous = previousLevels.TryGetValue(card, out int before) ? before : level;
                entries.Add(new LevelUpEntry(card, previous, level, played.Contains(card)));
            }

            eventChannels.onLevelUpReviewRequestedChannel?.Raise(
                new LevelUpReviewPayload(tournamentState.CurrentStageIndex + 1, entries));
        }

        private void HandleLevelUpContinue()
        {
            if (CurrentState != GameState.LevelUpReview) return;
            RaiseAudioCue(AudioCueType.UiSelect);
            EnterPayment();
        }

        private void EnterPayment()
        {
            CurrentState = GameState.Payment;
            int remainingHp = tournamentState.CurrentMatch.PlayerRemainingHp;
            int saved = tournamentState.Wallet.Balance;
            _pendingPayout = StagePayout.Calculate(balanceConfig.BuildPayoutRules(), saved, remainingHp);

            eventChannels.onPaymentRequestedChannel?.Raise(
                new PaymentPayload(tournamentState.CurrentStageIndex + 1, remainingHp, saved, balanceConfig.interestStep, _pendingPayout));
        }

        private void HandlePaymentCashOut()
        {
            if (CurrentState != GameState.Payment) return;
            tournamentState.EarnMoney(_pendingPayout.Total);
            RaiseAudioCue(AudioCueType.UiSelect);
            EnterShop();
        }

        private void EnterShop()
        {
            CurrentState = GameState.Shop;
            _shopOffers.Clear();
            _shopOffers.AddRange(_shop.PickOffers(balanceConfig.shopOfferCount, tournamentState));
            _shopPurchased.Clear();
            PublishShop();
        }

        private void PublishShop()
        {
            ShopPrices prices = balanceConfig.BuildShopPrices();
            var entries = new List<ShopOfferEntry>(_shopOffers.Count);
            foreach (UpgradeDefinitionSO ability in _shopOffers)
            {
                int price = ShopManager.PriceOf(ability, prices);
                entries.Add(new ShopOfferEntry(
                    ability,
                    price,
                    tournamentState.Wallet.CanAfford(price),
                    _shopPurchased.Contains(ability)));
            }

            eventChannels.onShopRequestedChannel?.Raise(
                new ShopPayload(tournamentState.CurrentStageIndex + 2, tournamentState.Wallet.Balance, entries));
        }

        private void HandleShopPurchase(UpgradeDefinitionSO ability)
        {
            if (CurrentState != GameState.Shop || ability == null) return;
            if (!_shopOffers.Contains(ability) || _shopPurchased.Contains(ability)) return;

            int price = ShopManager.PriceOf(ability, balanceConfig.BuildShopPrices());
            if (!tournamentState.TrySpendMoney(price)) return;

            if (!tournamentState.ApplyPlayerUpgrade(ability))
            {
                tournamentState.EarnMoney(price);
                return;
            }

            _shopPurchased.Add(ability);
            PublishShop();
        }

        private void HandleShopContinue()
        {
            if (CurrentState != GameState.Shop) return;
            RaiseAudioCue(AudioCueType.UiSelect);

            // StartStage hides every popup through the hide-overlays channel.
            StartStage(tournamentState.CurrentStageIndex + 1);
        }

        private void HandleResultPrimaryAction()
        {
            if (CurrentState != GameState.GameOver && CurrentState != GameState.TournamentVictory) return;
            StartTournament(tournamentState != null ? tournamentState.ActiveGameMode : GameModeSelection.SelectedMode);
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

            OpponentProfileSO opponent = _stage.CurrentOpponent;
            string foeName = opponent != null ? opponent.opponentName : "Challenger";
            string stageName = opponent != null ? opponent.stageTitle : $"Stage {tournamentState.CurrentStageIndex + 1}";
            bool isEndless = tournamentState != null && tournamentState.ActiveGameMode == GameMode.Endless;
            string summary = isEndless
                ? $"ENDLESS MODE — Reached Stage {tournamentState.CurrentStageIndex + 1} (Cleared: {tournamentState.CurrentStageIndex})\n" +
                  $"Eliminated by {foeName}.\n" +
                  $"Your Actions: {tournamentState.PlayerActions.FormatCompact()}"
                : $"Eliminated by {foeName} on {stageName}.\n" +
                  $"Your Actions: {tournamentState.PlayerActions.FormatCompact()}";

            eventChannels.onResultScreenRequestedChannel?.Raise(new ResultScreenPayload(
                isEndless ? $"STAGE {tournamentState.CurrentStageIndex + 1} DEFEAT" : "DEFEAT",
                summary,
                new Color(0.96f, 0.34f, 0.34f, 1f),
                isEndless ? "RETRY ENDLESS" : "TRY AGAIN"));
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
                inputEnabled,
                tournamentState.CardProgression,
                _cards.Effects.LockedPlayerAction));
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

        private void HideAllOverlays()
        {
            eventChannels.onHideOverlaysChannel?.Raise();
            storyCutsceneView?.HideImmediate();
            stageMatchupIntroOverlay?.HideImmediate();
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
            _shop ??= new ShopManager(_rng);
            _shop.SetPool(upgradePool);
            _stage.SetOpponents(stageOpponents);

            EnsureEventChannels();
            _battle ??= new BattleManager(this, eventChannels, balanceConfig, clashController, _cards, _stage, tournamentState, _aiDecisionEngine, _rng, actionVisualSet);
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

            if (tournamentState != null)
            {
                if (eventChannels.onStageStartedChannel == null) eventChannels.onStageStartedChannel = tournamentState.onStageStartedChannel;
                if (eventChannels.onRoundResolvedChannel == null) eventChannels.onRoundResolvedChannel = tournamentState.onRoundResolvedChannel;
                if (eventChannels.onUpgradeAppliedChannel == null) eventChannels.onUpgradeAppliedChannel = tournamentState.onUpgradeAppliedChannel;
                if (eventChannels.onStageFinishedChannel == null) eventChannels.onStageFinishedChannel = tournamentState.onStageFinishedChannel;
            }

            eventChannels.EnsureRuntimeDefaults();

            onAttackResolvedChannel = eventChannels.onAttackResolvedChannel;
            onClashStartedChannel = eventChannels.onClashStartedChannel;

            if (tournamentState != null)
            {
                // Keep TournamentStateSO bound to the scene's eventChannels so scene listeners stay connected.
                tournamentState.BindChannels(
                    eventChannels.onStageStartedChannel,
                    eventChannels.onRoundResolvedChannel,
                    eventChannels.onUpgradeAppliedChannel,
                    eventChannels.onStageFinishedChannel);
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

            Subscribe(eventChannels.onCardPlayRequestedChannel, HandleCardSlotClicked);
            Subscribe(eventChannels.onCardDiscardRequestedChannel, HandleCardDiscardClicked);
            if (eventChannels.onActionChoicePickedChannel != null)
            {
                eventChannels.onActionChoicePickedChannel.OnEventRaised.RemoveListener(HandleModalActionPicked);
                eventChannels.onActionChoicePickedChannel.OnEventRaised.AddListener(HandleModalActionPicked);
            }
            if (eventChannels.onShopPurchaseRequestedChannel != null)
            {
                eventChannels.onShopPurchaseRequestedChannel.OnEventRaised.RemoveListener(HandleShopPurchase);
                eventChannels.onShopPurchaseRequestedChannel.OnEventRaised.AddListener(HandleShopPurchase);
            }
            Subscribe(eventChannels.onActionChoiceCancelledChannel, HandleModalCancelled);
            Subscribe(eventChannels.onResultPrimaryActionChannel, HandleResultPrimaryAction);
            Subscribe(eventChannels.onResultMainMenuChannel, HandleResultMainMenu);
            Subscribe(eventChannels.onLevelUpContinueChannel, HandleLevelUpContinue);
            Subscribe(eventChannels.onPaymentCashOutChannel, HandlePaymentCashOut);
            Subscribe(eventChannels.onShopContinueChannel, HandleShopContinue);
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

            eventChannels.onCardPlayRequestedChannel?.OnEventRaised.RemoveListener(HandleCardSlotClicked);
            eventChannels.onCardDiscardRequestedChannel?.OnEventRaised.RemoveListener(HandleCardDiscardClicked);
            eventChannels.onActionChoicePickedChannel?.OnEventRaised.RemoveListener(HandleModalActionPicked);
            eventChannels.onActionChoiceCancelledChannel?.OnEventRaised.RemoveListener(HandleModalCancelled);
            eventChannels.onShopPurchaseRequestedChannel?.OnEventRaised.RemoveListener(HandleShopPurchase);
            eventChannels.onResultPrimaryActionChannel?.OnEventRaised.RemoveListener(HandleResultPrimaryAction);
            eventChannels.onResultMainMenuChannel?.OnEventRaised.RemoveListener(HandleResultMainMenu);
            eventChannels.onLevelUpContinueChannel?.OnEventRaised.RemoveListener(HandleLevelUpContinue);
            eventChannels.onPaymentCashOutChannel?.OnEventRaised.RemoveListener(HandlePaymentCashOut);
            eventChannels.onShopContinueChannel?.OnEventRaised.RemoveListener(HandleShopContinue);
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

            // Round Win/Lose/Draw SFX are already emitted by BattleManager and AudioManager.HandleClashFinished.
            _fallbackInspectorEventsWired = true;
        }

        void IBattleHost.SetState(GameState state) => CurrentState = state;

        void IBattleHost.PublishIntelBanner() => PublishIntelBanner();

        void IBattleHost.NotifyAttackResolved(ActionType playerAction, ActionType aiAction, MatchOutcome outcome)
        {
            onAttackResolved?.Invoke(playerAction, aiAction, outcome);
        }

        void IBattleHost.NotifyClashStarted()
        {
            onClashStarted?.Invoke();
        }
    }
}
