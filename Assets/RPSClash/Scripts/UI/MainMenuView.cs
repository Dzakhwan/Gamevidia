using System;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class MainMenuView : MonoBehaviour
    {
        public event Action OnPlayClicked;
        public event Action OnMuteToggled;
        public event Action OnExitClicked;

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
                playButton.onClick.AddListener(() => OnPlayClicked?.Invoke());
            }

            if (muteButton != null)
            {
                muteButton.onClick.RemoveAllListeners();
                muteButton.onClick.AddListener(() => OnMuteToggled?.Invoke());
            }

            if (exitButton != null)
            {
                exitButton.onClick.RemoveAllListeners();
                exitButton.onClick.AddListener(() => OnExitClicked?.Invoke());
            }
        }
    }
}
