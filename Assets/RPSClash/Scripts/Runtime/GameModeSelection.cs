using RPSClash.Domain.Models;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Lightweight cross-scene handoff carrying the selected game mode from MainMenu to Gameplay.
    /// </summary>
    public static class GameModeSelection
    {
        public static GameMode SelectedMode { get; set; } = GameMode.Story;
    }
}
