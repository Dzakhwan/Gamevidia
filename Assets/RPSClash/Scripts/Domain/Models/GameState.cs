namespace RPSClash.Domain.Models
{
    public enum GameState
    {
        MainMenu = 0,
        PreparingMatch = 1,
        PlayerSelecting = 2,
        ResolvingActions = 3,
        Clash = 4,
        RoundResult = 5,
        StageResult = 6,
        UpgradeSelection = 7,
        GameOver = 8,
        TournamentVictory = 9,
        ClashIntro = 10,
        ClashCelebration = 11
    }
}
