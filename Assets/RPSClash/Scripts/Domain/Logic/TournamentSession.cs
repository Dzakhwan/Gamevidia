using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Holds persistent state across one 3-stage tournament run and publishes Pure C# domain events
    /// through <see cref="DomainEventBus"/> without any MonoBehaviour dependency.
    /// </summary>
    public sealed class TournamentSession
    {
        public DomainEventBus EventBus { get; }
        public int CurrentStageIndex { get; private set; }
        public ActionSet PlayerActions { get; private set; }
        public ClashModifiers PlayerClashModifiers { get; private set; }
        public MatchStateModel CurrentMatch { get; private set; }
        public IReadOnlyDictionary<string, int> OwnedUpgradeCounts => PlayerClashModifiers.OwnedUpgradeCounts;

        public TournamentSession(
            int baseMaxValidInputs = ClashModifiers.DefaultMaxValidInputs,
            float baseMinInputInterval = ClashModifiers.DefaultMinInputInterval,
            DomainEventBus eventBus = null)
        {
            EventBus = eventBus ?? new DomainEventBus();
            Reset(baseMaxValidInputs, baseMinInputInterval);
        }

        public void Reset(
            int baseMaxValidInputs = ClashModifiers.DefaultMaxValidInputs,
            float baseMinInputInterval = ClashModifiers.DefaultMinInputInterval)
        {
            CurrentStageIndex = 0;
            PlayerActions = new ActionSet();
            PlayerClashModifiers = new ClashModifiers(baseMaxValidInputs, baseMinInputInterval);
            CurrentMatch = null;
        }

        public MatchStateModel StartStage(int stageIndex, int targetWins, int eliminationLosses)
        {
            CurrentStageIndex = Math.Max(0, stageIndex);
            CurrentMatch = new MatchStateModel(targetWins, eliminationLosses);
            EventBus.Publish(new StageStartedEvent(CurrentStageIndex, targetWins, eliminationLosses));
            return CurrentMatch;
        }

        public void RecordRoundOutcome(MatchOutcome outcome, bool wasFromClash = false)
        {
            if (CurrentMatch == null)
            {
                throw new InvalidOperationException("Cannot record a round outcome before StartStage is called.");
            }

            int roundBefore = CurrentMatch.RoundNumber;
            CurrentMatch.RecordRoundOutcome(outcome, wasFromClash);

            EventBus.Publish(new RoundResolvedEvent(
                roundBefore,
                outcome,
                wasFromClash,
                CurrentMatch.PlayerRemainingHp,
                CurrentMatch.EnemyRemainingHp));

            if (CurrentMatch.IsStageFinished)
            {
                EventBus.Publish(new StageFinishedEvent(CurrentStageIndex, CurrentMatch.IsPlayerStageWinner));
            }
        }

        public bool ApplyPlayerUpgrade(UpgradeSpec upgrade)
        {
            if (upgrade == null)
            {
                throw new ArgumentNullException(nameof(upgrade));
            }

            bool applied = upgrade.EffectType switch
            {
                UpgradeEffectType.UpgradeRock => PlayerActions.Upgrade(ActionType.Rock),
                UpgradeEffectType.UpgradePaper => PlayerActions.Upgrade(ActionType.Paper),
                UpgradeEffectType.UpgradeScissors => PlayerActions.Upgrade(ActionType.Scissors),
                _ => PlayerClashModifiers.ApplyUpgrade(upgrade)
            };

            if (applied)
            {
                EventBus.Publish(new UpgradeAppliedEvent(upgrade));
            }

            return applied;
        }

        public bool ShouldOfferUpgradeAfterCurrentStage(int totalStages) =>
            CurrentMatch != null
            && CurrentMatch.IsPlayerStageWinner
            && CurrentStageIndex < totalStages - 1;
    }
}
