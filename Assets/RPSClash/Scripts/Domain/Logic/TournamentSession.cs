using System;
using System.Collections.Generic;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Holds persistent state across one 3-stage tournament run.
    /// </summary>
    public sealed class TournamentSession
    {
        public int CurrentStageIndex { get; private set; }
        public ActionSet PlayerActions { get; private set; }
        public ClashModifiers PlayerClashModifiers { get; private set; }
        public MatchStateModel CurrentMatch { get; private set; }
        public IReadOnlyDictionary<string, int> OwnedUpgradeCounts => PlayerClashModifiers.OwnedUpgradeCounts;

        public TournamentSession(
            int baseMaxValidInputs = ClashModifiers.DefaultMaxValidInputs,
            float baseMinInputInterval = ClashModifiers.DefaultMinInputInterval)
        {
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
            return CurrentMatch;
        }

        public bool ApplyPlayerUpgrade(UpgradeSpec upgrade)
        {
            if (upgrade == null)
            {
                throw new ArgumentNullException(nameof(upgrade));
            }

            switch (upgrade.EffectType)
            {
                case UpgradeEffectType.UpgradeRock:
                    return PlayerActions.Upgrade(ActionType.Rock);
                case UpgradeEffectType.UpgradePaper:
                    return PlayerActions.Upgrade(ActionType.Paper);
                case UpgradeEffectType.UpgradeScissors:
                    return PlayerActions.Upgrade(ActionType.Scissors);
                default:
                    return PlayerClashModifiers.ApplyUpgrade(upgrade);
            }
        }

        public bool ShouldOfferUpgradeAfterCurrentStage(int totalStages)
        {
            return CurrentMatch != null
                && CurrentMatch.IsPlayerStageWinner
                && CurrentStageIndex < totalStages - 1;
        }
    }
}
