using System;
using RPSClash.Domain.Models;

namespace RPSClash.Domain.Logic
{
    /// <summary>
    /// Simulates reactive 4-tier AI Clash tapping across Easy, Medium, Hard, and Boss.
    /// Tiers escalate from relaxed steady tapping (Easy) to opening flurries (Medium),
    /// deficit-triggered counter-surges (Hard), and 3-phase Final Rush overdrive (Boss).
    /// </summary>
    public sealed class ClashAiSimulator
    {
        private AIDifficulty _difficulty;
        private float _duration;
        private int _baseTargetInputs;
        private int _maxValidInputs;
        private int _baseEmitted;
        private int _bonusEmitted;
        private int _surgeBudget;
        private int _surgeTapsLeftInBurst;
        private float _recoveryUntil;
        private float _nextTickTime;

        public int EmittedInputs => _baseEmitted + _bonusEmitted;
        public int BaseTargetInputs => _baseTargetInputs;
        public bool IsCounterBursting { get; private set; }

        public void Begin(
            AIDifficulty difficulty,
            float durationSeconds,
            int baseTargetInputs,
            int maxValidInputs,
            IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            _difficulty = difficulty;
            _duration = Math.Max(1f, durationSeconds);
            _maxValidInputs = Math.Max(0, maxValidInputs);
            _baseTargetInputs = _maxValidInputs > 0
                ? Math.Min(Math.Max(0, baseTargetInputs), _maxValidInputs)
                : Math.Max(0, baseTargetInputs);

            _baseEmitted = 0;
            _bonusEmitted = 0;
            _surgeTapsLeftInBurst = 0;
            _recoveryUntil = 0f;
            IsCounterBursting = false;

            _surgeBudget = difficulty switch
            {
                AIDifficulty.Medium => 2,
                AIDifficulty.Hard => 5,
                AIDifficulty.Boss => 7,
                _ => 0
            };

            _nextTickTime = (_baseTargetInputs + _surgeBudget) > 0
                ? ComputeInitialDelay(difficulty, rng)
                : _duration + 1f;
        }

        public int Advance(float elapsedSeconds, int currentPlayerScore, int currentAiScore, IRandomProvider rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            int added = 0;
            float clampedElapsed = Math.Min(elapsedSeconds, _duration);

            while (clampedElapsed >= _nextTickTime && CanEmitMore())
            {
                bool inBossFinalRush = _difficulty == AIDifficulty.Boss && clampedElapsed >= (_duration - 1.4f);
                TryTriggerCounterSurge(clampedElapsed, currentPlayerScore - currentAiScore, inBossFinalRush);
                IsCounterBursting = _surgeTapsLeftInBurst > 0 || inBossFinalRush;

                if (!TryConsumeNextTap(clampedElapsed, inBossFinalRush))
                {
                    _nextTickTime = _duration + 1f;
                    break;
                }

                added++;
                if (!CanEmitMore())
                {
                    _nextTickTime = _duration + 1f;
                    break;
                }

                _nextTickTime += ComputeNextInterval(clampedElapsed, inBossFinalRush, rng);
                if (_nextTickTime >= _duration)
                {
                    // Stop emitting right past the round bell so FinishClash handles any residual base ticks.
                    _nextTickTime = _duration + 1f;
                    break;
                }
            }

            return added;
        }

        private bool CanEmitMore()
        {
            if (_maxValidInputs > 0 && EmittedInputs >= _maxValidInputs) return false;
            return _baseEmitted < _baseTargetInputs || _bonusEmitted < _surgeBudget;
        }

        private void TryTriggerCounterSurge(float elapsed, int deficit, bool inBossFinalRush)
        {
            if (_difficulty == AIDifficulty.Easy || _surgeTapsLeftInBurst > 0 || _bonusEmitted >= _surgeBudget)
            {
                return;
            }

            if (inBossFinalRush)
            {
                _surgeTapsLeftInBurst = _surgeBudget - _bonusEmitted;
                return;
            }

            if (elapsed < _recoveryUntil) return;

            int threshold = _difficulty switch
            {
                AIDifficulty.Medium => 4,
                AIDifficulty.Hard => 3,
                AIDifficulty.Boss => 2,
                _ => int.MaxValue
            };

            if (deficit >= threshold)
            {
                int burstSize = _difficulty == AIDifficulty.Medium ? 2 : 4;
                _surgeTapsLeftInBurst = Math.Min(burstSize, _surgeBudget - _bonusEmitted);
            }
        }

        private bool TryConsumeNextTap(float elapsed, bool inBossFinalRush)
        {
            if (_surgeTapsLeftInBurst > 0 && _bonusEmitted < _surgeBudget)
            {
                _bonusEmitted++;
                _surgeTapsLeftInBurst--;
                if (_surgeTapsLeftInBurst == 0)
                {
                    float recovery = _difficulty switch
                    {
                        AIDifficulty.Medium => 1.0f,
                        AIDifficulty.Hard => 0.45f,
                        AIDifficulty.Boss => 0.35f,
                        _ => 0f
                    };
                    _recoveryUntil = elapsed + recovery;
                }
                return true;
            }

            if (_baseEmitted < _baseTargetInputs)
            {
                _baseEmitted++;
                return true;
            }

            if (inBossFinalRush && _bonusEmitted < _surgeBudget)
            {
                _bonusEmitted++;
                return true;
            }

            return false;
        }

        private static float ComputeInitialDelay(AIDifficulty difficulty, IRandomProvider rng)
        {
            float t = (float)rng.NextDouble();
            return difficulty switch
            {
                AIDifficulty.Boss => 0.10f + t * 0.05f,
                AIDifficulty.Medium => 0.12f + t * 0.06f,
                AIDifficulty.Hard => 0.16f + t * 0.07f,
                _ => 0.24f + t * 0.14f
            };
        }

        private float ComputeNextInterval(float elapsed, bool inBossFinalRush, IRandomProvider rng)
        {
            float roll = (float)rng.NextDouble();
            float timeLeft = Math.Max(0.08f, _duration - elapsed);
            int remainingBase = Math.Max(1, _baseTargetInputs - _baseEmitted);
            float cruise = Math.Clamp((timeLeft * 0.92f) / remainingBase, 0.115f, 0.58f);

            if (_difficulty == AIDifficulty.Easy)
            {
                return Math.Max(0.24f, cruise * (0.72f + roll * 0.68f));
            }

            if (_surgeTapsLeftInBurst > 0 || inBossFinalRush)
            {
                return _difficulty switch
                {
                    AIDifficulty.Boss => 0.105f + roll * 0.030f,
                    AIDifficulty.Hard => 0.125f + roll * 0.030f,
                    _ => 0.155f + roll * 0.040f
                };
            }

            if (_difficulty == AIDifficulty.Medium && elapsed < 1.35f)
            {
                return 0.15f + roll * 0.05f;
            }

            if (_difficulty == AIDifficulty.Boss && elapsed < 1.15f)
            {
                return 0.12f + roll * 0.04f;
            }

            if (elapsed < _recoveryUntil)
            {
                return Math.Max(cruise * 1.22f, 0.24f);
            }

            return cruise * (0.82f + roll * 0.36f);
        }
    }
}
