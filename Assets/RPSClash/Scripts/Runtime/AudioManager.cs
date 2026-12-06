using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Null-safe audio playback service for UI, RPS reveal, Clash taps, and tournament states.
    /// Listens to UnityEvent Channels and Inspector UnityEvents without duplicating responses.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        [Header("Event Channels (Direct Subscription)")]
        [SerializeField] private ClashUpdateEventChannelSO onClashUpdatedChannel;
        [SerializeField] private ClashFinishedEventChannelSO onClashFinishedChannel;

        [Header("Audio Sources")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource bgmSource;

        [Header("UI & Selection Clips")]
        public AudioClip uiHoverClip;
        public AudioClip uiSelectClip;
        public AudioClip actionRockClip;
        public AudioClip actionPaperClip;
        public AudioClip actionScissorsClip;
        public AudioClip actionRevealClip;

        [Header("Outcome & Clash Clips")]
        public AudioClip roundWinClip;
        public AudioClip roundLoseClip;
        public AudioClip roundDrawClip;
        public AudioClip clashStartClip;
        public AudioClip clashTickClip;
        public AudioClip clashTapClip;
        public AudioClip clashWinClip;
        public AudioClip clashLoseClip;

        [Header("Progression Clips")]
        public AudioClip upgradeAcquiredClip;
        public AudioClip stageVictoryClip;
        public AudioClip stageDefeatClip;
        public AudioClip tournamentVictoryClip;

        [Header("Cinematic & Reaction Clips")]
        public AudioClip clashIntroClip;
        public AudioClip winnerZoomClip;
        public AudioClip playerLaughClip;
        public AudioClip enemyLaughClip;

        [Header("Background Music")]
        public AudioClip menuBgm;
        public AudioClip battleBgm;

        private const string MutePrefKey = "RPSClash_Muted";

        [Range(0f, 1f)] public float masterVolume = 0.85f;
        public bool IsMuted { get; private set; }

        public void BindEventChannels(
            ClashUpdateEventChannelSO clashUpdatedChannel,
            ClashFinishedEventChannelSO clashFinishedChannel)
        {
            UnsubscribeChannels();

            if (clashUpdatedChannel != null) onClashUpdatedChannel = clashUpdatedChannel;
            if (clashFinishedChannel != null) onClashFinishedChannel = clashFinishedChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            EnsureAudioSources();
            IsMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
            if (sfxSource != null) sfxSource.mute = IsMuted;
            if (bgmSource != null) bgmSource.mute = IsMuted;
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            PlayerPrefs.SetInt(MutePrefKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            if (sfxSource != null) sfxSource.mute = muted;
            if (bgmSource != null) bgmSource.mute = muted;
        }

        /// <summary>
        /// Target for GameFlowController.onAttackResolved Inspector UnityEvent.
        /// </summary>
        public void HandleAttackResolved(ActionType playerAction, ActionType aiAction, MatchOutcome outcome)
        {
            PlayReveal();
        }

        /// <summary>
        /// Target for UpgradeEventListener on OnUpgradeApplied.asset.
        /// </summary>
        public void HandleUpgradeApplied(UpgradeDefinitionSO upgrade)
        {
            PlayUpgradeAcquired();
        }

        /// <summary>
        /// Target for AudioCueEventListener on OnAudioCue.asset.
        /// </summary>
        public void HandleAudioCue(AudioCuePayload cue)
        {
            switch (cue.CueType)
            {
                case AudioCueType.UiSelect:
                    PlayUiSelect();
                    break;
                case AudioCueType.UiHover:
                    PlayUiHover();
                    break;
                case AudioCueType.ClashCountdownTick:
                    PlayClashCountdownTick();
                    break;
                case AudioCueType.StageVictory:
                    PlayStageVictory();
                    break;
                case AudioCueType.StageDefeat:
                    PlayStageDefeat();
                    break;
                case AudioCueType.TournamentVictory:
                    PlayTournamentVictory();
                    break;
                case AudioCueType.MenuMusic:
                    PlayMenuMusic();
                    break;
                case AudioCueType.BattleMusic:
                    PlayBattleMusic();
                    break;
                case AudioCueType.Reveal:
                    PlayReveal();
                    break;
                case AudioCueType.RoundWin:
                    PlayRoundWin();
                    break;
                case AudioCueType.RoundLose:
                    PlayRoundLose();
                    break;
                case AudioCueType.RoundDraw:
                    PlayRoundDraw();
                    break;
                case AudioCueType.ClashStart:
                    PlayClashStart();
                    break;
                case AudioCueType.ClashWin:
                    PlayClashWin();
                    break;
                case AudioCueType.ClashLose:
                    PlayClashLose();
                    break;
                case AudioCueType.UpgradeAcquired:
                    PlayUpgradeAcquired();
                    break;
                case AudioCueType.ClashIntro:
                    PlayClashIntro();
                    break;
                case AudioCueType.WinnerZoom:
                    PlayWinnerZoom();
                    break;
                case AudioCueType.PlayerLaugh:
                    PlayPlayerLaugh();
                    break;
                case AudioCueType.EnemyLaugh:
                    PlayEnemyLaugh(cue.OverrideClip);
                    break;
            }
        }

        public void PlayUiSelect() => PlayOneShot(uiSelectClip, 0.8f, 1f);
        public void PlayUiHover() => PlayOneShot(uiHoverClip, 0.5f, 1.05f);
        public void PlayReveal() => PlayOneShot(actionRevealClip, 0.85f, 1f);
        public void PlayRoundWin() => PlayOneShot(roundWinClip, 0.9f, 1f);
        public void PlayRoundLose() => PlayOneShot(roundLoseClip, 0.9f, 1f);
        public void PlayRoundDraw() => PlayOneShot(roundDrawClip, 0.85f, 1f);
        public void PlayClashStart() => PlayOneShot(clashStartClip, 1f, 1f);
        public void PlayClashCountdownTick() => PlayOneShot(clashTickClip, 0.7f, 1f);
        public void PlayClashWin() => PlayOneShot(clashWinClip, 1f, 1f);
        public void PlayClashLose() => PlayOneShot(clashLoseClip, 0.95f, 1f);
        public void PlayUpgradeAcquired() => PlayOneShot(upgradeAcquiredClip, 0.95f, 1f);
        public void PlayStageVictory() => PlayOneShot(stageVictoryClip, 1f, 1f);
        public void PlayStageDefeat() => PlayOneShot(stageDefeatClip, 1f, 1f);
        public void PlayTournamentVictory() => PlayOneShot(tournamentVictoryClip, 1f, 1f);
        public void PlayClashIntro() => PlayOneShot(clashIntroClip != null ? clashIntroClip : clashStartClip, 1f, 0.95f);
        public void PlayWinnerZoom() => PlayOneShot(winnerZoomClip != null ? winnerZoomClip : roundWinClip, 0.9f, 1.05f);
        public void PlayPlayerLaugh() => PlayOneShot(playerLaughClip != null ? playerLaughClip : clashWinClip, 1f, 1.06f);
        public void PlayEnemyLaugh(AudioClip overrideClip = null)
        {
            AudioClip clip = overrideClip != null ? overrideClip : (enemyLaughClip != null ? enemyLaughClip : clashLoseClip);
            PlayOneShot(clip, 1f, 0.96f);
        }

        public void PlayActionSelected(ActionType action)
        {
            AudioClip clip = action switch
            {
                ActionType.Rock => actionRockClip,
                ActionType.Paper => actionPaperClip,
                ActionType.Scissors => actionScissorsClip,
                _ => uiSelectClip
            };
            PlayOneShot(clip != null ? clip : uiSelectClip, 0.85f, 1f);
        }

        public void PlayClashTap(float progress01)
        {
            float pitch = Mathf.Lerp(0.95f, 1.45f, Mathf.Clamp01(progress01));
            PlayOneShot(clashTapClip != null ? clashTapClip : uiSelectClip, 0.7f, pitch);
        }

        private AudioClip _proceduralTickClip;

        public void PlaySpinWheelTick(float speed01)
        {
            AudioClip clip = clashTickClip != null
                ? clashTickClip
                : (uiHoverClip != null ? uiHoverClip : (uiSelectClip != null ? uiSelectClip : GetOrCreateProceduralTickClip()));
            float pitch = Mathf.Lerp(0.86f, 1.38f, Mathf.Clamp01(speed01));
            PlayOneShot(clip, 0.55f, pitch);
        }

        public void PlaySpinWheelStop()
        {
            AudioClip clip = uiSelectClip != null ? uiSelectClip : (clashTickClip != null ? clashTickClip : GetOrCreateProceduralTickClip());
            PlayOneShot(clip, 0.78f, 1.12f);
        }

        private AudioClip GetOrCreateProceduralTickClip()
        {
            if (_proceduralTickClip != null) return _proceduralTickClip;
            const int sampleRate = 22050;
            const int sampleCount = 660; // ~30ms crisp mechanical click
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                float env = Mathf.Pow(1f - t, 3f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * 1150f * (i / (float)sampleRate)) * env * 0.65f;
            }
            _proceduralTickClip = AudioClip.Create("SpinWheelTick", sampleCount, 1, sampleRate, false);
            _proceduralTickClip.SetData(samples, 0);
            return _proceduralTickClip;
        }

        public void PlayMenuMusic() => PlayMusic(menuBgm);
        public void PlayBattleMusic() => PlayMusic(battleBgm);

        private void SubscribeChannels()
        {
            if (onClashUpdatedChannel != null)
            {
                onClashUpdatedChannel.OnEventRaised.RemoveListener(HandleClashUpdated);
                onClashUpdatedChannel.OnEventRaised.AddListener(HandleClashUpdated);
            }

            if (onClashFinishedChannel != null)
            {
                onClashFinishedChannel.OnEventRaised.RemoveListener(HandleClashFinished);
                onClashFinishedChannel.OnEventRaised.AddListener(HandleClashFinished);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onClashUpdatedChannel != null)
            {
                onClashUpdatedChannel.OnEventRaised.RemoveListener(HandleClashUpdated);
            }

            if (onClashFinishedChannel != null)
            {
                onClashFinishedChannel.OnEventRaised.RemoveListener(HandleClashFinished);
            }
        }

        private void HandleClashUpdated(ClashUpdateData data)
        {
            if (!data.InputAccepted) return;
            float progress = data.PlayerMaxInputs > 0
                ? (float)data.PlayerInputs / data.PlayerMaxInputs
                : Mathf.Clamp01(data.PlayerInputs / 20f);
            PlayClashTap(progress);
        }

        private void HandleClashFinished(ClashFinishedPayload payload)
        {
            if (payload.Outcome == MatchOutcome.PlayerWin) PlayClashWin();
            else if (payload.Outcome == MatchOutcome.AIWin) PlayClashLose();
            else PlayRoundDraw();
        }

        private void PlayMusic(AudioClip clip)
        {
            EnsureAudioSources();
            if (bgmSource == null || clip == null || (bgmSource.clip == clip && bgmSource.isPlaying))
            {
                return;
            }

            bgmSource.clip = clip;
            bgmSource.loop = true;
            bgmSource.volume = masterVolume * 0.45f;
            bgmSource.Play();
        }

        private void PlayOneShot(AudioClip clip, float volumeScale, float pitch)
        {
            if (IsMuted || clip == null)
            {
                return;
            }

            EnsureAudioSources();
            if (sfxSource == null)
            {
                return;
            }

            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, masterVolume * volumeScale);
        }

        private void EnsureAudioSources()
        {
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
            }

            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.playOnAwake = false;
                bgmSource.loop = true;
            }
        }
    }
}
