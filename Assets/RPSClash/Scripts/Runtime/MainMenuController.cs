using RPSClash.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RPSClash.Runtime
{
    /// <summary>
    /// Controls the standalone MainMenu scene and loads the Gameplay scene on Play.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private string gameplaySceneName = "Gameplay";
        [SerializeField] private MainMenuView mainMenuView;
        [SerializeField] private AudioManager audioManager;

        public void BindReferences(MainMenuView view, AudioManager audio, string targetGameplayScene = "Gameplay")
        {
            mainMenuView = view;
            audioManager = audio;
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
