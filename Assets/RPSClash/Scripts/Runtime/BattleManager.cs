using System.Threading;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.Events;

namespace RPSClash.Runtime
{
    /// <summary>The two committed attacks of a round, with their action levels.</summary>
    public readonly struct RoundAttack
    {
        public readonly ActionType PlayerAction;
        public readonly int PlayerLevel;
        public readonly ActionType AiAction;
        public readonly int AiLevel;
        public readonly bool IsReversed;

        public RoundAttack(ActionType playerAction, int playerLevel, ActionType aiAction, int aiLevel, bool isReversed)
        {
            PlayerAction = playerAction;
            PlayerLevel = playerLevel;
            AiAction = aiAction;
            AiLevel = aiLevel;
            IsReversed = isReversed;
        }
    }

    /// <summary>How a round ended once every reaction / Clash beat has played out.</summary>
    public readonly struct RoundResolution
    {
        public readonly MatchOutcome Outcome;
        public readonly MatchOutcome RawOutcome;
        public readonly bool WasFromClash;
        public readonly string Summary;

        public RoundResolution(MatchOutcome outcome, bool wasFromClash, string summary, MatchOutcome? rawOutcome = null)
        {
            Outcome = outcome;
            RawOutcome = rawOutcome ?? outcome;
            WasFromClash = wasFromClash;
            Summary = summary;
        }
    }

    /// <summary>What the battle sequence needs from the flow that owns it.</summary>
    public interface IBattleHost
    {
        void SetState(GameState state);
        void PublishIntelBanner();
        void NotifyAttackResolved(ActionType playerAction, ActionType aiAction, MatchOutcome outcome);
        void NotifyClashStarted();
    }

    /// <summary>
    /// Plays one round from locked-in attacks to its final outcome: reveal, semantic reactions, Guard,
    /// winner zoom, or the full Clash branch (HUD hide, VS cinematic, tap duel, winner laugh).
    /// Recording the outcome and stage progression stay with the flow.
    /// </summary>
    public sealed class BattleManager
    {
        private readonly IBattleHost _host;
        private readonly GameplayEventChannelBundle _channels;
        private readonly GameBalanceConfigSO _balance;
        private readonly ClashController _clash;
        private readonly CardManager _cards;
        private readonly StageManager _stage;
        private readonly TournamentStateSO _tournament;
        private readonly AIDecisionEngine _ai;
        private readonly IRandomProvider _rng;
        private readonly ActionVisualSetSO _actionVisualSet;

        private float _lastCountdownSecond = -1f;

        public BattleManager(
            IBattleHost host,
            GameplayEventChannelBundle channels,
            GameBalanceConfigSO balance,
            ClashController clash,
            CardManager cards,
            StageManager stage,
            TournamentStateSO tournament,
            AIDecisionEngine ai,
            IRandomProvider rng,
            ActionVisualSetSO actionVisualSet = null)
        {
            _host = host;
            _channels = channels;
            _balance = balance;
            _clash = clash;
            _cards = cards;
            _stage = stage;
            _tournament = tournament;
            _ai = ai;
            _rng = rng;
            _actionVisualSet = actionVisualSet;
        }

        public string LastResolutionLog { get; private set; } = "No rounds played yet.";

        public async Awaitable<RoundResolution> ResolveRoundAsync(RoundAttack attack, CancellationToken ct)
        {
            _host.SetState(GameState.ResolvingActions);
            MatchOutcome outcome = RPSResolver.Resolve(attack.PlayerAction, attack.PlayerLevel, attack.AiAction, attack.AiLevel, attack.IsReversed);

            _host.NotifyAttackResolved(attack.PlayerAction, attack.AiAction, outcome);
            _channels.onAttackResolvedChannel?.Raise(attack.PlayerAction, attack.AiAction, outcome);

            OpponentProfileSO opponent = _stage.CurrentOpponent;
            string opponentName = opponent != null ? opponent.opponentName : "Enemy";
            LastResolutionLog =
                $"R{_tournament.CurrentMatch.RoundNumber}: Player {attack.PlayerAction} Lv.{attack.PlayerLevel} vs {opponentName} {attack.AiAction} Lv.{attack.AiLevel} {(attack.IsReversed ? "[REV] " : string.Empty)}-> {outcome}";

            _channels.onAttackRevealChannel?.Raise(new AttackRevealPayload(
                attack.PlayerAction,
                attack.PlayerLevel,
                attack.AiAction,
                attack.AiLevel,
                outcome,
                opponentName,
                attack.IsReversed,
                _actionVisualSet,
                _cards.Effects.PlayerGuardActive,
                _cards.Effects.LockedEnemyAction,
                _cards.Effects.EnemyUsedPowerUpThisRound));

            RaiseReaction(ReactionCinematicPhase.SemanticAction, attack, outcome, false, _balance.semanticActionReactionDuration);
            await Awaitable.WaitForSecondsAsync(_balance.semanticActionReactionDuration, ct);

            _channels.onHideRevealOverlayChannel?.Raise();

            if (outcome == MatchOutcome.Clash)
            {
                return await PlayClashAsync(attack, ct);
            }

            // The exchange plays as a cinematic too: HUD and hand slide away like the Clash branch.
            await SetHudVisibleAsync(false, ct);

            MatchOutcome effectiveOutcome = outcome;
            bool guardTriggered = ApplyGuardIfTriggered(ref effectiveOutcome, fromClash: false);

            RaiseAudioCue(effectiveOutcome == MatchOutcome.PlayerWin
                ? AudioCueType.RoundWin
                : effectiveOutcome == MatchOutcome.AIWin
                    ? AudioCueType.RoundLose
                    : AudioCueType.RoundDraw);

            RaiseReaction(ReactionCinematicPhase.OutcomeReaction, attack, effectiveOutcome, guardTriggered, _balance.outcomeReactionDuration);
            await Awaitable.WaitForSecondsAsync(_balance.outcomeReactionDuration, ct);

            RaiseAudioCue(AudioCueType.WinnerZoom);
            RaiseReaction(ReactionCinematicPhase.WinnerZoom, attack, effectiveOutcome, guardTriggered, _balance.winnerZoomInDuration);
            await Awaitable.WaitForSecondsAsync(_balance.winnerZoomInDuration, ct);

            RaiseReaction(ReactionCinematicPhase.Reset, attack, effectiveOutcome, guardTriggered, 0.25f);
            await Awaitable.WaitForSecondsAsync(0.25f, ct);

            // Restore HP bars & command dock before the HP damage readout.
            await SetHudVisibleAsync(true, ct);

            return new RoundResolution(effectiveOutcome, wasFromClash: false, BuildRoundLogText(attack, effectiveOutcome), rawOutcome: outcome);
        }

        private async Awaitable<RoundResolution> PlayClashAsync(RoundAttack attack, CancellationToken ct)
        {
            _host.SetState(GameState.ClashIntro);
            await SetHudVisibleAsync(false, ct);

            RaiseAudioCue(AudioCueType.ClashIntro);
            _channels.onClashCinematicChannel?.Raise(new ClashCinematicPayload(
                _stage.CurrentOpponent,
                attack.PlayerAction,
                attack.PlayerLevel,
                attack.AiLevel,
                _balance.clashIntroCinematicDuration));
            await Awaitable.WaitForSecondsAsync(_balance.clashIntroCinematicDuration, ct);

            _channels.onHideClashCinematicChannel?.Raise();

            ClashFinishedPayload finished = await RunClashDuelAsync(attack, ct);
            LastResolutionLog += $" | Clash Final: {finished.PlayerFinalScore} vs {finished.AiFinalScore} -> {finished.Outcome}";

            string summary = finished.Outcome switch
            {
                MatchOutcome.PlayerWin => $"CLASH VICTORY! ({finished.PlayerFinalScore} vs {finished.AiFinalScore})",
                MatchOutcome.AIWin => $"CLASH DEFEAT! ({finished.PlayerFinalScore} vs {finished.AiFinalScore})",
                _ => $"CLASH DRAW! ({finished.PlayerFinalScore} vs {finished.AiFinalScore}) — No HP lost!"
            };

            await Awaitable.WaitForSecondsAsync(0.75f, ct);
            _channels.onHideClashOverlayChannel?.Raise();

            MatchOutcome effectiveOutcome = finished.Outcome;
            bool guardTriggered = ApplyGuardIfTriggered(ref effectiveOutcome, fromClash: true);

            bool reversed = _cards.Effects.IsReversed;
            if (effectiveOutcome == MatchOutcome.PlayerWin || effectiveOutcome == MatchOutcome.AIWin)
            {
                _host.SetState(GameState.ClashCelebration);
                if (effectiveOutcome == MatchOutcome.PlayerWin)
                {
                    RaiseAudioCue(AudioCueType.PlayerLaugh);
                }
                else
                {
                    OpponentProfileSO opponent = _stage.CurrentOpponent;
                    RaiseAudioCue(AudioCueType.EnemyLaugh, overrideClip: opponent != null ? opponent.laughAudioClip : null);
                }

                RaiseReaction(ReactionCinematicPhase.WinnerLaugh, attack, effectiveOutcome, false, _balance.clashWinnerLaughDuration, reversed);
                await Awaitable.WaitForSecondsAsync(_balance.clashWinnerLaughDuration, ct);

                RaiseReaction(ReactionCinematicPhase.Reset, attack, effectiveOutcome, false, 0.25f, reversed);
                await Awaitable.WaitForSecondsAsync(0.25f, ct);
            }
            else if (guardTriggered)
            {
                RaiseReaction(ReactionCinematicPhase.WinnerZoom, attack, effectiveOutcome, true, 0.75f, reversed);
                await Awaitable.WaitForSecondsAsync(0.75f, ct);

                RaiseReaction(ReactionCinematicPhase.Reset, attack, effectiveOutcome, true, 0.22f, reversed);
                await Awaitable.WaitForSecondsAsync(0.22f, ct);
            }

            // Restore HP bars & command dock before the HP damage readout.
            await SetHudVisibleAsync(true, ct);

            return new RoundResolution(effectiveOutcome, wasFromClash: true, summary, rawOutcome: finished.Outcome);
        }

        private async Awaitable SetHudVisibleAsync(bool visible, CancellationToken ct)
        {
            _channels.onHudVisibilityChannel?.Raise(new HudVisibilityPayload(visible, _balance.hudFadeDuration));
            await Awaitable.WaitForSecondsAsync(_balance.hudFadeDuration, ct);
        }

        private bool ApplyGuardIfTriggered(ref MatchOutcome outcome, bool fromClash)
        {
            if (outcome == MatchOutcome.AIWin && _cards.Effects.PlayerGuardActive)
            {
                _cards.Effects.PlayerGuardActive = false;
                outcome = MatchOutcome.Draw;
                _cards.Effects.LastStatusNote = fromClash
                    ? "GUARD SAVED YOU! Clash loss negated!"
                    : "GUARD SAVED YOU! Loss negated!";
                _host.PublishIntelBanner();
                return true;
            }

            if (outcome == MatchOutcome.PlayerWin && _cards.Effects.EnemyGuardActive)
            {
                _cards.Effects.EnemyGuardActive = false;
                outcome = MatchOutcome.Draw;
                _cards.Effects.LastStatusNote = fromClash
                    ? "ENEMY GUARD! Clash win blocked!"
                    : "ENEMY GUARD! Attack blocked!";
                _host.PublishIntelBanner();
                return true;
            }

            return false;
        }

        private async Awaitable<ClashFinishedPayload> RunClashDuelAsync(RoundAttack attack, CancellationToken ct)
        {
            _host.SetState(GameState.Clash);
            _lastCountdownSecond = Mathf.Ceil(_balance.clashDuration);

            ClashModifiers effectivePlayerMods = _tournament.PlayerClashModifiers.WithActionLevel(
                attack.PlayerLevel,
                _balance.actionLevelClashFlatBonus);
            ClashModifiers effectiveAiMods = _stage.CurrentEnemyModifiers.WithActionLevel(
                attack.AiLevel,
                _balance.actionLevelClashFlatBonus);

            _host.NotifyClashStarted();
            _channels.onClashStartedChannel?.Raise();
            _channels.onClashStartDataChannel?.Raise(new ClashStartPayload(
                attack.PlayerAction,
                attack.PlayerLevel,
                attack.AiLevel,
                effectivePlayerMods,
                effectiveAiMods));

            OpponentProfileSO opponent = _stage.CurrentOpponent;
            int minRaw = opponent != null ? opponent.rawClashInputsMin : 10;
            int maxRaw = opponent != null ? opponent.rawClashInputsMax : 16;
            int aiRaw = _ai.GenerateSimulatedRawInputs(minRaw, maxRaw, _rng);

            if (_channels.onClashFinishedChannel == null)
            {
                Debug.LogError("[RPS Clash] Missing onClashFinishedChannel; aborting Clash duel safely.");
                return default;
            }

            var finished = new AwaitableCompletionSource<ClashFinishedPayload>();
            UnityAction<ClashFinishedPayload> onFinished = payload => finished.TrySetResult(payload);
            UnityAction<ClashUpdateData> onTick = HandleCountdownTick;
            _channels.onClashFinishedChannel.OnEventRaised.AddListener(onFinished);
            _channels.onClashUpdatedChannel?.OnEventRaised.AddListener(onTick);

            try
            {
                using (ct.Register(() => finished.TrySetCanceled()))
                {
                    AIDifficulty aiDifficulty = opponent != null ? opponent.difficulty : AIDifficulty.Easy;
                    _clash.BeginClash(_balance.clashDuration, effectivePlayerMods, effectiveAiMods, aiRaw, _rng, aiDifficulty);
                    return await finished.Awaitable;
                }
            }
            finally
            {
                _channels.onClashFinishedChannel?.OnEventRaised.RemoveListener(onFinished);
                _channels.onClashUpdatedChannel?.OnEventRaised.RemoveListener(onTick);
                if (_clash != null && _clash.IsActive)
                {
                    _clash.StopAndReset();
                }
            }
        }

        private void HandleCountdownTick(ClashUpdateData data)
        {
            float ceilSec = Mathf.Ceil(data.TimeRemaining);
            if (ceilSec < _lastCountdownSecond && ceilSec > 0f)
            {
                _lastCountdownSecond = ceilSec;
                RaiseAudioCue(AudioCueType.ClashCountdownTick);
            }
        }

        private void RaiseReaction(ReactionCinematicPhase phase, RoundAttack attack, MatchOutcome outcome, bool guardTriggered, float duration)
        {
            RaiseReaction(phase, attack, outcome, guardTriggered, duration, attack.IsReversed);
        }

        private void RaiseReaction(ReactionCinematicPhase phase, RoundAttack attack, MatchOutcome outcome, bool guardTriggered, float duration, bool isReversed)
        {
            _channels.onReactionCinematicChannel?.Raise(new ReactionCinematicPayload(
                phase,
                attack.PlayerAction,
                attack.AiAction,
                outcome,
                isReversed,
                guardTriggered,
                duration));
        }

        private void RaiseAudioCue(AudioCueType cueType, ActionType actionType = ActionType.Rock, AudioClip overrideClip = null)
        {
            _channels.onAudioCueChannel?.Raise(new AudioCuePayload(cueType, actionType, 0f, overrideClip));
        }

        private string BuildRoundLogText(RoundAttack attack, MatchOutcome outcome)
        {
            string foe = _stage.CurrentOpponent != null ? _stage.CurrentOpponent.opponentName : "Enemy";
            return outcome switch
            {
                MatchOutcome.PlayerWin => $"{attack.PlayerAction} defeated {foe}'s {attack.AiAction}!",
                MatchOutcome.AIWin => $"{foe}'s {attack.AiAction} countered your {attack.PlayerAction}!",
                _ => $"DRAW! {attack.PlayerAction} neutralized {foe}'s {attack.AiAction}."
            };
        }
    }
}
