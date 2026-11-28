using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class MainMenuView : MonoBehaviour
    {
        [Header("Events")]
        [SerializeField] private UnityEvent onPlayClicked = new UnityEvent();
        [SerializeField] private UnityEvent onMuteToggled = new UnityEvent();
        [SerializeField] private UnityEvent onExitClicked = new UnityEvent();

        public UnityEvent OnPlayClicked => onPlayClicked;
        public UnityEvent OnMuteToggled => onMuteToggled;
        public UnityEvent OnExitClicked => onExitClicked;

        [SerializeField] private Button playButton;
        [SerializeField] private Button muteButton;
        [SerializeField] private Text muteButtonText;
        [SerializeField] private Button exitButton;

        public void BindReferences(Button playBtn, Button muteBtn, Text muteTxt, Button exitBtn)
        {
            playButton = playBtn;
            muteButton = muteBtn;
            muteButtonText = muteTxt;
            exitButton = exitBtn;
            WireButtons();
        }

        private void Awake()
        {
            WireButtons();
        }

        public void Show(bool isMuted)
        {
            gameObject.SetActive(true);
            UpdateMuteLabel(isMuted);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void UpdateMuteLabel(bool isMuted)
        {
            if (muteButtonText != null)
            {
                muteButtonText.text = isMuted ? "AUDIO: MUTED" : "AUDIO: ON";
            }
        }

        private void WireButtons()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveAllListeners();
                playButton.onClick.AddListener(() => onPlayClicked?.Invoke());
            }

            if (muteButton != null)
            {
                muteButton.onClick.RemoveAllListeners();
                muteButton.onClick.AddListener(() => onMuteToggled?.Invoke());
            }

            if (exitButton != null)
            {
                exitButton.onClick.RemoveAllListeners();
                exitButton.onClick.AddListener(() => onExitClicked?.Invoke());
            }
        }
    }
}
