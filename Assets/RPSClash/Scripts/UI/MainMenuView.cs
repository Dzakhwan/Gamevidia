using RPSClash.Data;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class MainMenuView : MonoBehaviour
    {
        [Header("Events")]
        [SerializeField] private UnityEvent onStoryClicked = new UnityEvent();
        [SerializeField] private UnityEvent onEndlessClicked = new UnityEvent();
        [SerializeField] private UnityEvent onPlayClicked = new UnityEvent();
        [SerializeField] private UnityEvent onMuteToggled = new UnityEvent();
        [SerializeField] private UnityEvent onExitClicked = new UnityEvent();

        public UnityEvent OnStoryClicked => onStoryClicked;
        public UnityEvent OnEndlessClicked => onEndlessClicked;
        public UnityEvent OnPlayClicked => onPlayClicked;
        public UnityEvent OnMuteToggled => onMuteToggled;
        public UnityEvent OnExitClicked => onExitClicked;

        [Header("Visual Elements")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image titleLogoImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text taglineText;

        [Header("Buttons")]
        [SerializeField] private Button storyButton;
        [SerializeField] private Image storyButtonImage;
        [SerializeField] private Button endlessButton;
        [SerializeField] private Image endlessButtonImage;
        [SerializeField] private Button playButton;
        [SerializeField] private Image playButtonImage;
        [SerializeField] private Button muteButton;
        [SerializeField] private Image muteButtonImage;
        [SerializeField] private Text muteButtonText;
        [SerializeField] private Button exitButton;
        [SerializeField] private Image exitButtonImage;

        private void Awake()
        {
            WireButtons();
        }

        public void ApplyTheme(MainMenuThemeSO theme)
        {
            if (theme == null) return;

            if (backgroundImage != null)
            {
                if (theme.backgroundSprite != null)
                {
                    backgroundImage.sprite = theme.backgroundSprite;
                    backgroundImage.type = Image.Type.Simple;
                    backgroundImage.preserveAspect = false;
                    backgroundImage.color = Color.white;
                }
                else
                {
                    backgroundImage.color = theme.backgroundColor;
                }
            }

            if (titleLogoImage != null)
            {
                bool hasLogo = theme.titleLogoSprite != null;
                titleLogoImage.gameObject.SetActive(hasLogo);
                if (hasLogo)
                {
                    titleLogoImage.sprite = theme.titleLogoSprite;
                    titleLogoImage.preserveAspect = true;
                    titleLogoImage.color = Color.white;
                }
            }

            if (titleText != null)
            {
                bool showTextTitle = theme.titleLogoSprite == null;
                titleText.gameObject.SetActive(showTextTitle);
                titleText.text = theme.gameTitle;
                titleText.color = theme.titleColor;
            }

            if (taglineText != null)
            {
                taglineText.text = theme.tagline;
                taglineText.color = theme.taglineColor;
            }

            ApplyButtonStyle(storyButtonImage != null ? storyButtonImage : playButtonImage, theme.playButtonSprite, theme.playButtonColor);
            Color endlessColor = Color.Lerp(theme.playButtonColor, new Color(0.56f, 0.24f, 0.78f, 1f), 0.75f);
            ApplyButtonStyle(endlessButtonImage, theme.playButtonSprite, endlessColor);
            ApplyButtonStyle(muteButtonImage, theme.muteButtonSprite, theme.muteButtonColor);
            ApplyButtonStyle(exitButtonImage, theme.exitButtonSprite, theme.exitButtonColor);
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

        private static void ApplyButtonStyle(Image img, Sprite customSprite, Color fallbackColor)
        {
            if (img == null) return;
            if (customSprite != null)
            {
                img.sprite = customSprite;
                img.type = customSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            else
            {
                img.color = fallbackColor;
            }
        }

        private void WireButtons()
        {
            if (storyButton != null)
            {
                storyButton.onClick.RemoveAllListeners();
                storyButton.onClick.AddListener(() => onStoryClicked?.Invoke());
            }

            if (endlessButton != null)
            {
                endlessButton.onClick.RemoveAllListeners();
                endlessButton.onClick.AddListener(() => onEndlessClicked?.Invoke());
            }

            if (playButton != null && playButton != storyButton)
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
