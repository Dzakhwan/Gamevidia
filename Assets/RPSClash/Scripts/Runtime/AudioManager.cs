using UnityEngine;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Null-safe audio playback service for UI, RPS reveal, Clash taps, and tournament states.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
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

        [Header("Background Music")]
        public AudioClip menuBgm;
        public AudioClip battleBgm;

        private const string MutePrefKey = "RPSClash_Muted";

        [Range(0f, 1f)] public float masterVolume = 0.85f;
        public bool IsMuted { get; private set; }

        private void Awake()
        {
            EnsureAudioSources();
            IsMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
            if (sfxSource != null) sfxSource.mute = IsMuted;
            if (bgmSource != null) bgmSource.mute = IsMuted;
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            PlayerPrefs.SetInt(MutePrefKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            if (sfxSource != null) sfxSource.mute = muted;
            if (bgmSource != null) bgmSource.mute = muted;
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

        public void PlayActionSelected(RPSClash.Domain.Models.ActionType action)
        {
            AudioClip clip = action switch
            {
                RPSClash.Domain.Models.ActionType.Rock => actionRockClip,
                RPSClash.Domain.Models.ActionType.Paper => actionPaperClip,
                RPSClash.Domain.Models.ActionType.Scissors => actionScissorsClip,
                _ => uiSelectClip
            };
            PlayOneShot(clip != null ? clip : uiSelectClip, 0.85f, 1f);
        }

        public void PlayClashTap(float progress01)
        {
            float pitch = Mathf.Lerp(0.95f, 1.45f, Mathf.Clamp01(progress01));
            PlayOneShot(clashTapClip != null ? clashTapClip : uiSelectClip, 0.7f, pitch);
        }

        public void PlayMenuMusic() => PlayMusic(menuBgm);
        public void PlayBattleMusic() => PlayMusic(battleBgm);

        private void PlayMusic(AudioClip clip)
        {
            EnsureAudioSources();
            if (bgmSource == null || clip == null || bgmSource.clip == clip)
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
