using RPSClash.Data;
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

        public void BindReferences(
            MainMenuView view,
            AudioManager audio,
            MainMenuThemeSO theme = null,
            string targetGameplayScene = "Gameplay")
        {
            mainMenuView = view;
            audioManager = audio;
            if (theme != null) menuTheme = theme;
            if (!string.IsNullOrWhiteSpace(targetGameplayScene))
            {
                gameplaySceneName = targetGameplayScene;
            }
        }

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
                mainMenuView.OnPlayClicked.RemoveListener(HandlePlayClicked);
                mainMenuView.OnMuteToggled.RemoveListener(HandleMuteToggled);
                mainMenuView.OnExitClicked.RemoveListener(HandleExitClicked);

                mainMenuView.OnPlayClicked.AddListener(HandlePlayClicked);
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

        private void HandlePlayClicked()
        {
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
