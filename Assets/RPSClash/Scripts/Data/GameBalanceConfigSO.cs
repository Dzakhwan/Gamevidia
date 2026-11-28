using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Data
{
    [CreateAssetMenu(fileName = "GameBalanceConfig", menuName = "RPS Clash/Game Balance Config")]
    public sealed class GameBalanceConfigSO : ScriptableObject
    {
        [Header("Clash Settings")]
        [Min(1f)] public float clashDuration = 5f;
        [Min(1)] public int baseMaxValidInputs = ClashModifiers.DefaultMaxValidInputs;
        [Min(0.02f)] public float baseMinInputInterval = ClashModifiers.DefaultMinInputInterval;

        [Header("Endurance Upgrade Tuning")]
        [Min(1)] public int enduranceBonusCap = 6;
        [Range(0f, 0.08f)] public float enduranceCooldownReduction = 0.03f;

        [Header("Flow Pacing (Seconds)")]
        [Min(0.2f)] public float preparingMatchDuration = 1.0f;
        [Min(0.3f)] public float revealDuration = 1.15f;
        [Min(0.3f)] public float roundResultDuration = 1.35f;
        [Min(0.5f)] public float stageResultDuration = 1.6f;

        public static GameBalanceConfigSO CreateRuntimeDefault()
        {
            return CreateInstance<GameBalanceConfigSO>();
        }
    }
}
