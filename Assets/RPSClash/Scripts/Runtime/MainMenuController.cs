using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Controls the standalone MainMenu scene, applies <see cref="MainMenuThemeSO"/> assets,
    /// and loads the Gameplay scene on Play.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [Header("Scene & Assets")]
        [SerializeField] private string gameplaySceneName = "Gameplay";
        [SerializeField] private MainMenuThemeSO menuTheme;

        [Header("References")]
        [SerializeField] private MainMenuView mainMenuView;
        [SerializeField] private AudioManager audioManager;

        private void Awake()
        {
            if (audioManager == null)
            {
                audioManager = GetComponent<AudioManager>() ?? gameObject.AddComponent<AudioManager>();
            }
        }

        private void Start()
        {
            ApplyMenuAssets();

            if (mainMenuView != null)
            {
                mainMenuView.OnStoryClicked.RemoveListener(HandleStoryClicked);
                mainMenuView.OnEndlessClicked.RemoveListener(HandleEndlessClicked);
                mainMenuView.OnPlayClicked.RemoveListener(HandleStoryClicked);
                mainMenuView.OnMuteToggled.RemoveListener(HandleMuteToggled);
                mainMenuView.OnExitClicked.RemoveListener(HandleExitClicked);

                mainMenuView.OnStoryClicked.AddListener(HandleStoryClicked);
                mainMenuView.OnEndlessClicked.AddListener(HandleEndlessClicked);
                mainMenuView.OnPlayClicked.AddListener(HandleStoryClicked);
                mainMenuView.OnMuteToggled.AddListener(HandleMuteToggled);
                mainMenuView.OnExitClicked.AddListener(HandleExitClicked);

                mainMenuView.Show(audioManager != null && audioManager.IsMuted);
            }

            if (audioManager != null)
            {
                audioManager.PlayMenuMusic();
            }
        }

        private void ApplyMenuAssets()
        {
            if (menuTheme == null) return;

            if (mainMenuView != null)
            {
                mainMenuView.ApplyTheme(menuTheme);
            }

            if (audioManager != null)
            {
                if (menuTheme.menuBgm != null) audioManager.menuBgm = menuTheme.menuBgm;
                if (menuTheme.uiSelectClip != null) audioManager.uiSelectClip = menuTheme.uiSelectClip;
                if (menuTheme.uiHoverClip != null) audioManager.uiHoverClip = menuTheme.uiHoverClip;
            }
        }

        private void HandleStoryClicked()
        {
            StartGameWithMode(GameMode.Story);
        }

        private void HandleEndlessClicked()
        {
            StartGameWithMode(GameMode.Endless);
        }

        private void StartGameWithMode(GameMode mode)
        {
            GameModeSelection.SelectedMode = mode;

            if (audioManager != null)
            {
                audioManager.PlayUiSelect();
            }

            SceneManager.LoadScene(gameplaySceneName);
        }

        private void HandleMuteToggled()
        {
            if (audioManager == null) return;

            audioManager.SetMuted(!audioManager.IsMuted);
            audioManager.PlayUiSelect();
            if (mainMenuView != null)
            {
                mainMenuView.UpdateMuteLabel(audioManager.IsMuted);
            }
        }

        private static void HandleExitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
