using System;
using System.Collections.Generic;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;

namespace RPSClash.Data
{
    /// <summary>
    /// ScriptableObject Runtime State for one RPS Clash tournament run.
    /// Replaces hidden Pure C# session state with live Inspector-visible fields
    /// and raises ScriptableObject Event Channels on every state mutation.
    /// </summary>
    [CreateAssetMenu(fileName = "TournamentState", menuName = "RPS Clash/Runtime State/Tournament State")]
    public sealed class TournamentStateSO : ScriptableObject
    {
        [Header("Event Channels")]
        public GameEventChannelSO onStageStartedChannel;
        public RoundResolvedEventChannelSO onRoundResolvedChannel;
        public UpgradeEventChannelSO onUpgradeAppliedChannel;
        public GameEventChannelSO onStageFinishedChannel;

        [Header("Live Tournament State (Inspector Readout)")]
        [SerializeField] private GameMode activeGameMode = GameMode.Story;
        [SerializeField] private int currentStageIndex;
        [SerializeField] private int roundNumber = 1;
        [SerializeField] private int playerWins;
        [SerializeField] private int aiWins;
        [SerializeField] private int targetWins = 3;
        [SerializeField] private int eliminationLosses = 2;

        [Header("Live Player Loadout (Inspector Readout)")]
        [SerializeField] private int rockLevel = 1;
        [SerializeField] private int paperLevel = 1;
        [SerializeField] private int scissorsLevel = 1;
        [SerializeField] private int clashMultiplier = 1;
        [SerializeField] private int clashFlatBonus;
        [SerializeField] private int clashCritBonus;
        [SerializeField] private float clashMinInputInterval = ClashModifiers.DefaultMinInputInterval;
        [SerializeField] private List<string> ownedUpgradeLabels = new List<string>();

        [Header("Live Economy & Card Levels (Inspector Readout)")]
        [SerializeField] private int money;
        [SerializeField] private List<string> cardLevels = new List<string>();

        private ActionSet _playerActions = new ActionSet();
        private ClashModifiers _playerClashModifiers = new ClashModifiers();
        private MatchStateModel _currentMatch;
        private CardProgression _cardProgression;
        private Wallet _wallet = new Wallet();

        public GameMode ActiveGameMode => activeGameMode;
        public int CurrentStageIndex => currentStageIndex;
        public ActionSet PlayerActions => _playerActions;
        public CardProgression CardProgression => _cardProgression ??= new CardProgression(_playerActions);
        public Wallet Wallet => _wallet;
        public ClashModifiers PlayerClashModifiers => _playerClashModifiers;
        public MatchStateModel CurrentMatch => _currentMatch;
        public IReadOnlyDictionary<string, int> OwnedUpgradeCounts => _playerClashModifiers.OwnedUpgradeCounts;

        public void BindChannels(
            GameEventChannelSO stageStarted,
            RoundResolvedEventChannelSO roundResolved,
            UpgradeEventChannelSO upgradeApplied,
            GameEventChannelSO stageFinished)
        {
            if (stageStarted != null) onStageStartedChannel = stageStarted;
            if (roundResolved != null) onRoundResolvedChannel = roundResolved;
            if (upgradeApplied != null) onUpgradeAppliedChannel = upgradeApplied;
            if (stageFinished != null) onStageFinishedChannel = stageFinished;
        }

        public void SetGameMode(GameMode mode)
        {
            activeGameMode = mode;
        }

        public void ResetTournament(
            int baseMaxValidInputs = ClashModifiers.DefaultMaxValidInputs,
            float baseMinInputInterval = ClashModifiers.DefaultMinInputInterval)
        {
            currentStageIndex = 0;
            _playerActions = new ActionSet();
            _cardProgression = new CardProgression(_playerActions);
            _wallet = new Wallet();
            _playerClashModifiers = new ClashModifiers(baseMaxValidInputs, baseMinInputInterval);
            _currentMatch = null;
            SyncInspectorFields();
        }

        /// <summary>Levels up every card type played this stage. Call once, when the stage is won.</summary>
        public List<CardLevelChange> ApplyStageLevelUps(IEnumerable<CardTypeKey> playedThisStage)
        {
            List<CardLevelChange> changes = CardProgression.ApplyStageLevelUps(playedThisStage);
            SyncInspectorFields();
            return changes;
        }

        public void EarnMoney(int amount)
        {
            _wallet.Earn(amount);
            SyncInspectorFields();
        }

        public bool TrySpendMoney(int price)
        {
            bool spent = _wallet.TrySpend(price);
            if (spent) SyncInspectorFields();
            return spent;
        }

        public MatchStateModel StartStage(int stageIndex, int stageTargetWins, int stageEliminationLosses)
        {
            currentStageIndex = Math.Max(0, stageIndex);
            _currentMatch = new MatchStateModel(stageTargetWins, stageEliminationLosses);
            SyncInspectorFields();

            if (onStageStartedChannel != null)
            {
                onStageStartedChannel.Raise();
            }

            return _currentMatch;
        }

        public void RecordRoundOutcome(MatchOutcome outcome, bool wasFromClash = false)
        {
            if (_currentMatch == null)
            {
                throw new InvalidOperationException("StartStage must be called before RecordRoundOutcome.");
            }

            int resolvedRound = _currentMatch.RoundNumber;
            _currentMatch.RecordRoundOutcome(outcome, wasFromClash);
            SyncInspectorFields();

            if (onRoundResolvedChannel != null)
            {
                onRoundResolvedChannel.Raise(new RoundResolvedEvent(
                    resolvedRound,
                    outcome,
                    wasFromClash,
                    _currentMatch.PlayerRemainingHp,
                    _currentMatch.EnemyRemainingHp));
            }

            if (_currentMatch.IsStageFinished && onStageFinishedChannel != null)
            {
                onStageFinishedChannel.Raise();
            }
        }

        public bool ApplyPlayerUpgrade(UpgradeDefinitionSO upgradeAsset)
        {
            if (upgradeAsset == null) return false;
            UpgradeSpec spec = upgradeAsset.ToSpec();

            bool applied = spec.EffectType switch
            {
                UpgradeEffectType.UpgradeRock => _playerActions.Upgrade(ActionType.Rock),
                UpgradeEffectType.UpgradePaper => _playerActions.Upgrade(ActionType.Paper),
                UpgradeEffectType.UpgradeScissors => _playerActions.Upgrade(ActionType.Scissors),
                _ => _playerClashModifiers.ApplyUpgrade(spec)
            };

            if (applied)
            {
                SyncInspectorFields();
                if (onUpgradeAppliedChannel != null)
                {
                    onUpgradeAppliedChannel.Raise(upgradeAsset);
                }
            }

            return applied;
        }

        public bool ShouldOfferUpgradeAfterCurrentStage(int totalStages) =>
            _currentMatch != null
            && _currentMatch.IsPlayerStageWinner
            && (activeGameMode == GameMode.Endless || currentStageIndex < totalStages - 1);

        private void SyncInspectorFields()
        {
            rockLevel = _playerActions.RockLevel;
            paperLevel = _playerActions.PaperLevel;
            scissorsLevel = _playerActions.ScissorsLevel;

            clashMultiplier = _playerClashModifiers.InputMultiplier;
            clashFlatBonus = _playerClashModifiers.FlatBonus;
            clashCritBonus = _playerClashModifiers.CritBonus;
            clashMinInputInterval = _playerClashModifiers.MinInputInterval;

            ownedUpgradeLabels.Clear();
            ownedUpgradeLabels.AddRange(_playerClashModifiers.OwnedLabels);

            money = _wallet.Balance;
            cardLevels.Clear();
            foreach (CardTypeKey card in CardTypeKey.All)
            {
                cardLevels.Add($"{card} Lv.{CardProgression.GetLevel(card)}");
            }

            if (_currentMatch != null)
            {
                roundNumber = _currentMatch.RoundNumber;
                playerWins = _currentMatch.PlayerWins;
                aiWins = _currentMatch.AIWins;
                targetWins = _currentMatch.TargetWins;
                eliminationLosses = _currentMatch.EliminationLosses;
            }
            else
            {
                roundNumber = 1;
                playerWins = 0;
                aiWins = 0;
            }
        }
    }
}
