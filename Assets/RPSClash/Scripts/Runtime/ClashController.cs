using System;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace RPSClash.Runtime
{
    [Serializable]
    public sealed class ClashUpdatedEvent : UnityEvent<ClashUpdateData> { }

    [Serializable]
    public sealed class ClashCompletedEvent : UnityEvent<int, int, MatchOutcome> { }

    /// <summary>
    /// Runs the 5-second Clash duel using PlayerInput (Invoke Unity Events) for discrete Space taps
    /// and paces simulated AI inputs in real time so the Tug-of-War bar moves organically.
    /// </summary>
    public sealed class ClashController : MonoBehaviour
    {
        [Header("Local Events")]
        [SerializeField] private ClashUpdatedEvent onClashUpdated = new ClashUpdatedEvent();
        [SerializeField] private ClashCompletedEvent onClashCompleted = new ClashCompletedEvent();

        [Header("Event Channels")]
        [SerializeField] private ClashUpdateEventChannelSO onClashUpdatedChannel;
        [SerializeField] private ClashFinishedEventChannelSO onClashFinishedChannel;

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
        private readonly ClashAiSimulator _aiSimulator = new ClashAiSimulator();
        private IRandomProvider _aiRng;

        public bool IsActive => _isActive;

        public void BindEventChannels(
            ClashUpdateEventChannelSO clashUpdatedChannel,
            ClashFinishedEventChannelSO clashFinishedChannel)
        {
            if (clashUpdatedChannel != null) onClashUpdatedChannel = clashUpdatedChannel;
            if (clashFinishedChannel != null) onClashFinishedChannel = clashFinishedChannel;
        }

        public void BeginClash(
            float durationSeconds,
            ClashModifiers playerModifiers,
            ClashModifiers aiModifiers,
            int aiTargetRawInputs,
            IRandomProvider rng,
            AIDifficulty aiDifficulty = AIDifficulty.Easy)
        {
            _duration = Mathf.Max(1f, durationSeconds);
            _elapsed = 0f;
            _lastAcceptedInputTime = -10f;
            _playerValidInputs = 0;
            _playerModifiers = playerModifiers ?? new ClashModifiers();

            _aiModifiers = aiModifiers ?? new ClashModifiers();
            _aiTargetRawInputs = ClashCalculator.ClampInputs(aiTargetRawInputs, _aiModifiers.MaxValidInputs);
            _aiCurrentInputs = 0;
            _aiRng = rng ?? new SystemRandomProvider();
            _aiSimulator.Begin(aiDifficulty, _duration, _aiTargetRawInputs, _aiModifiers.MaxValidInputs, _aiRng);

            _isActive = true;
            NotifyUpdate(inputAccepted: false, inputCapped: false);
        }

        public void StopAndReset()
        {
            _isActive = false;
            _elapsed = 0f;
            _playerValidInputs = 0;
            _aiCurrentInputs = 0;
            _aiRng = null;
        }

        /// <summary>
        /// Target for PlayerInput (Invoke Unity Events) on the ClashTap action.
        /// </summary>
        public void OnClashTapInput(InputAction.CallbackContext context)
        {
            if (!_isActive || !context.performed)
            {
                return;
            }

            bool inputAccepted = false;
            bool inputCapped = false;

            if (_playerModifiers.HasInputCap && _playerValidInputs >= _playerModifiers.MaxValidInputs)
            {
                inputCapped = true;
            }
            else if ((_elapsed - _lastAcceptedInputTime) >= _playerModifiers.MinInputInterval)
            {
                _playerValidInputs++;
                _lastAcceptedInputTime = _elapsed;
                inputAccepted = true;
            }

            if (inputAccepted || inputCapped)
            {
                NotifyUpdate(inputAccepted, inputCapped);
            }
        }

        private void Update()
        {
            if (!_isActive)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            bool stateChanged = false;

            int currentPlayerScore = ClashCalculator.CalculateScore(_playerValidInputs, _playerModifiers);
            int currentAiScore = ClashCalculator.CalculateScore(_aiCurrentInputs, _aiModifiers);
            int addedAiTaps = _aiRng != null ? _aiSimulator.Advance(_elapsed, currentPlayerScore, currentAiScore, _aiRng) : 0;
            if (addedAiTaps > 0)
            {
                _aiCurrentInputs += addedAiTaps;
                stateChanged = true;
            }

            if (_elapsed >= _duration)
            {
                FinishClash();
                return;
            }

            if (stateChanged || _elapsed < _duration)
            {
                NotifyUpdate(inputAccepted: false, inputCapped: false);
            }
        }

        private void FinishClash()
        {
            _isActive = false;
            // Preserve earned counter-surge taps while guaranteeing the rolled base target completes.
            _aiCurrentInputs = Mathf.Max(_aiCurrentInputs, _aiTargetRawInputs);

            int playerFinal = ClashCalculator.CalculateScore(_playerValidInputs, _playerModifiers);
            int aiFinal = ClashCalculator.CalculateScore(_aiCurrentInputs, _aiModifiers);
            MatchOutcome outcome = ClashCalculator.ResolveClash(playerFinal, aiFinal);

            NotifyUpdate(inputAccepted: false, inputCapped: false);
            onClashCompleted?.Invoke(playerFinal, aiFinal, outcome);
            if (onClashFinishedChannel != null)
            {
                onClashFinishedChannel.Raise(new ClashFinishedPayload(playerFinal, aiFinal, outcome));
            }
        }

        private void NotifyUpdate(bool inputAccepted, bool inputCapped)
        {
            float remaining = Mathf.Max(0f, _duration - _elapsed);
            int playerScore = ClashCalculator.CalculateScore(_playerValidInputs, _playerModifiers);
            int aiScore = ClashCalculator.CalculateScore(_aiCurrentInputs, _aiModifiers);

            var data = new ClashUpdateData(
                remaining,
                _playerValidInputs,
                _playerModifiers.MaxValidInputs,
                playerScore,
                aiScore,
                inputAccepted,
                inputCapped);

            onClashUpdated?.Invoke(data);
            if (onClashUpdatedChannel != null)
            {
                onClashUpdatedChannel.Raise(data);
            }
        }
    }
}
