using System;
using System.Collections.Generic;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace RPSClash.Runtime
{
    [Serializable]
    public struct ClashUpdateData
    {
        public float TimeRemaining;
        public int PlayerInputs;
        public int PlayerMaxInputs;
        public int PlayerScore;
        public int AiScore;
        public bool InputAccepted;
        public bool InputCapped;

        public ClashUpdateData(
            float timeRemaining,
            int playerInputs,
            int playerMaxInputs,
            int playerScore,
            int aiScore,
            bool inputAccepted,
            bool inputCapped)
        {
            TimeRemaining = timeRemaining;
            PlayerInputs = playerInputs;
            PlayerMaxInputs = playerMaxInputs;
            PlayerScore = playerScore;
            AiScore = aiScore;
            InputAccepted = inputAccepted;
            InputCapped = inputCapped;
        }
    }

    [Serializable]
    public sealed class ClashUpdatedEvent : UnityEvent<ClashUpdateData> { }

    [Serializable]
    public sealed class ClashCompletedEvent : UnityEvent<int, int, MatchOutcome> { }

    /// <summary>
    /// Runs the 5-second Clash duel using Unity New Input System (discrete Space presses only)
    /// and paces simulated AI inputs in real time so the Tug-of-War bar moves organically.
    /// </summary>
    public sealed class ClashController : MonoBehaviour
    {
        [Header("Events")]
        [SerializeField] private ClashUpdatedEvent onClashUpdated = new ClashUpdatedEvent();
        [SerializeField] private ClashCompletedEvent onClashCompleted = new ClashCompletedEvent();

        public ClashUpdatedEvent OnClashUpdated => onClashUpdated;
        public ClashCompletedEvent OnClashCompleted => onClashCompleted;

        private bool _isActive;
        private float _duration = 5f;
        private float _elapsed;
        private float _lastAcceptedInputTime = -10f;

        private int _playerValidInputs;
        private ClashModifiers _playerModifiers;

        private int _aiTargetRawInputs;
        private int _aiCurrentInputs;
        private ClashModifiers _aiModifiers;
        private readonly List<float> _aiTickTimes = new List<float>();
        private int _aiTickCursor;

        public bool IsActive => _isActive;

        public void BeginClash(
            float durationSeconds,
            ClashModifiers playerModifiers,
            ClashModifiers aiModifiers,
            int aiTargetRawInputs,
            IRandomProvider rng)
        {
            _duration = Mathf.Max(1f, durationSeconds);
            _elapsed = 0f;
            _lastAcceptedInputTime = -10f;
            _playerValidInputs = 0;
            _playerModifiers = playerModifiers ?? new ClashModifiers();

            _aiModifiers = aiModifiers ?? new ClashModifiers();
            _aiTargetRawInputs = ClashCalculator.ClampInputs(aiTargetRawInputs, _aiModifiers.MaxValidInputs);
            _aiCurrentInputs = 0;
            _aiTickCursor = 0;
            BuildAiTickSchedule(_aiTargetRawInputs, _duration, rng ?? new SystemRandomProvider());

            _isActive = true;
            NotifyUpdate(inputAccepted: false, inputCapped: false);
        }

        public void StopAndReset()
        {
            _isActive = false;
            _elapsed = 0f;
            _playerValidInputs = 0;
            _aiCurrentInputs = 0;
            _aiTickCursor = 0;
            _aiTickTimes.Clear();
        }

        private void Update()
        {
            if (!_isActive)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            bool stateChanged = false;
            bool inputAccepted = false;
            bool inputCapped = false;

            // Advance real-time AI ticks along the pre-generated schedule.
            while (_aiTickCursor < _aiTickTimes.Count && _elapsed >= _aiTickTimes[_aiTickCursor])
            {
                _aiCurrentInputs++;
                _aiTickCursor++;
                stateChanged = true;
            }

            // Count discrete Space key-down events only (never key hold).
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                if (_playerValidInputs >= _playerModifiers.MaxValidInputs)
                {
                    inputCapped = true;
                    stateChanged = true;
                }
                else if ((_elapsed - _lastAcceptedInputTime) >= _playerModifiers.MinInputInterval)
                {
                    _playerValidInputs++;
                    _lastAcceptedInputTime = _elapsed;
                    inputAccepted = true;
                    stateChanged = true;
                }
            }

            if (stateChanged || _elapsed < _duration)
            {
                NotifyUpdate(inputAccepted, inputCapped);
            }

            if (_elapsed >= _duration)
            {
                FinishClash();
            }
        }

        private void FinishClash()
        {
            _isActive = false;
            _aiCurrentInputs = _aiTargetRawInputs;

            int playerFinal = ClashCalculator.CalculateScore(_playerValidInputs, _playerModifiers);
            int aiFinal = ClashCalculator.CalculateScore(_aiCurrentInputs, _aiModifiers);
            MatchOutcome outcome = ClashCalculator.ResolveClash(playerFinal, aiFinal);

            NotifyUpdate(inputAccepted: false, inputCapped: false);
            onClashCompleted?.Invoke(playerFinal, aiFinal, outcome);
        }

        private void NotifyUpdate(bool inputAccepted, bool inputCapped)
        {
            float remaining = Mathf.Max(0f, _duration - _elapsed);
            int playerScore = ClashCalculator.CalculateScore(_playerValidInputs, _playerModifiers);
            int aiScore = ClashCalculator.CalculateScore(_aiCurrentInputs, _aiModifiers);

            onClashUpdated?.Invoke(new ClashUpdateData(
                remaining,
                _playerValidInputs,
                _playerModifiers.MaxValidInputs,
                playerScore,
                aiScore,
                inputAccepted,
                inputCapped));
        }

        private void BuildAiTickSchedule(int targetInputs, float duration, IRandomProvider rng)
        {
            _aiTickTimes.Clear();
            if (targetInputs <= 0)
            {
                return;
            }

            float slice = duration / (targetInputs + 1);
            for (int i = 0; i < targetInputs; i++)
            {
                float jitter = (float)(rng.NextDouble() - 0.5) * slice * 0.65f;
                float t = Mathf.Clamp(((i + 1) * slice) + jitter, 0.08f, duration - 0.06f);
                _aiTickTimes.Add(t);
            }

            _aiTickTimes.Sort();
        }
    }
}
