using System;

namespace RPSClash.Domain.Models
{
    /// <summary>
    /// Tracks Rock, Paper, and Scissors levels (clamped 1..3) for a combatant.
    /// </summary>
    public sealed class ActionSet
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 3;

        private int _rockLevel;
        private int _paperLevel;
        private int _scissorsLevel;

        public ActionSet(int rockLevel = MinLevel, int paperLevel = MinLevel, int scissorsLevel = MinLevel)
        {
            _rockLevel = ClampLevel(rockLevel);
            _paperLevel = ClampLevel(paperLevel);
            _scissorsLevel = ClampLevel(scissorsLevel);
        }

        public int RockLevel => _rockLevel;
        public int PaperLevel => _paperLevel;
        public int ScissorsLevel => _scissorsLevel;

        public int GetLevel(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => _rockLevel,
                ActionType.Paper => _paperLevel,
                ActionType.Scissors => _scissorsLevel,
                _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
            };
        }

        public bool CanUpgrade(ActionType action)
        {
            return GetLevel(action) < MaxLevel;
        }

        public bool Upgrade(ActionType action)
        {
            if (!CanUpgrade(action))
            {
                return false;
            }

            switch (action)
            {
                case ActionType.Rock:
                    _rockLevel++;
                    return true;
                case ActionType.Paper:
                    _paperLevel++;
                    return true;
                case ActionType.Scissors:
                    _scissorsLevel++;
                    return true;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }
        }

        public ActionSet Clone()
        {
            return new ActionSet(_rockLevel, _paperLevel, _scissorsLevel);
        }

        public string FormatCompact()
        {
            return $"R{_rockLevel} P{_paperLevel} S{_scissorsLevel}";
        }

        private static int ClampLevel(int level)
        {
            if (level < MinLevel) return MinLevel;
            if (level > MaxLevel) return MaxLevel;
            return level;
        }
    }
}
