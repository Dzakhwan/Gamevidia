namespace RPSClash.Domain.Models
{
    /// <summary>
    /// Marker interface for strongly-typed, allocation-free Pure C# domain events.
    /// </summary>
    public interface IDomainEvent { }

    public enum ResolutionReason
    {
        StandardCounter = 0,
        ActionLevelDominance = 1,
        EqualActionLevelClash = 2
    }

    public readonly struct RoundResolution
    {
        public ActionType PlayerAction { get; }
        public int PlayerLevel { get; }
        public ActionType AIAction { get; }
        public int AILevel { get; }
        public MatchOutcome Outcome { get; }
        public ResolutionReason Reason { get; }

        public RoundResolution(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            MatchOutcome outcome,
            ResolutionReason reason)
        {
            PlayerAction = playerAction;
            PlayerLevel = playerLevel;
            AIAction = aiAction;
            AILevel = aiLevel;
            Outcome = outcome;
            Reason = reason;
        }
    }

    public readonly struct ClashResult
    {
        public int PlayerValidInputs { get; }
        public int PlayerFinalScore { get; }
        public int AIValidInputs { get; }
        public int AIFinalScore { get; }
        public MatchOutcome Outcome { get; }

        public ClashResult(
            int playerValidInputs,
            int playerFinalScore,
            int aiValidInputs,
            int aiFinalScore,
            MatchOutcome outcome)
        {
            PlayerValidInputs = playerValidInputs;
            PlayerFinalScore = playerFinalScore;
            AIValidInputs = aiValidInputs;
            AIFinalScore = aiFinalScore;
            Outcome = outcome;
        }
    }

    public readonly struct StageStartedEvent : IDomainEvent
    {
        public int StageIndex { get; }
        public int TargetWins { get; }
        public int EliminationLosses { get; }

        public StageStartedEvent(int stageIndex, int targetWins, int eliminationLosses)
        {
            StageIndex = stageIndex;
            TargetWins = targetWins;
            EliminationLosses = eliminationLosses;
        }
    }

    public readonly struct RoundResolvedEvent : IDomainEvent
    {
        public int RoundNumber { get; }
        public MatchOutcome Outcome { get; }
        public bool WasFromClash { get; }
        public int PlayerRemainingHp { get; }
        public int EnemyRemainingHp { get; }

        public RoundResolvedEvent(
            int roundNumber,
            MatchOutcome outcome,
            bool wasFromClash,
            int playerRemainingHp,
            int enemyRemainingHp)
        {
            RoundNumber = roundNumber;
            Outcome = outcome;
            WasFromClash = wasFromClash;
            PlayerRemainingHp = playerRemainingHp;
            EnemyRemainingHp = enemyRemainingHp;
        }
    }

    public readonly struct UpgradeAppliedEvent : IDomainEvent
    {
        public UpgradeSpec Upgrade { get; }

        public UpgradeAppliedEvent(UpgradeSpec upgrade)
        {
            Upgrade = upgrade;
        }
    }

    public readonly struct StageFinishedEvent : IDomainEvent
    {
        public int StageIndex { get; }
        public bool PlayerWon { get; }

        public StageFinishedEvent(int stageIndex, bool playerWon)
        {
            StageIndex = stageIndex;
            PlayerWon = playerWon;
        }
    }
}
