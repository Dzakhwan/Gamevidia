using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class ResultScreenView : MonoBehaviour
    {
        [Header("Events")]
        [SerializeField] private UnityEvent onPrimaryActionClicked = new UnityEvent();
        [SerializeField] private UnityEvent onMainMenuClicked = new UnityEvent();

        public UnityEvent OnPrimaryActionClicked => onPrimaryActionClicked;
        public UnityEvent OnMainMenuClicked => onMainMenuClicked;

        [SerializeField] private Text titleText;
        [SerializeField] private Text summaryText;
        [SerializeField] private Button primaryButton;
        [SerializeField] private Text primaryButtonText;
        [SerializeField] private Button mainMenuButton;

        public void BindReferences(
            Text title,
            Text summary,
            Button primaryBtn,
            Text primaryBtnText,
            Button menuBtn)
        {
            titleText = title;
            summaryText = summary;
            primaryButton = primaryBtn;
            primaryButtonText = primaryBtnText;
            mainMenuButton = menuBtn;
            WireButtons();
        }

        private void Awake()
        {
            WireButtons();
        }

        public void ShowResult(
            string title,
            string summary,
            Color titleColor,
            string primaryLabel,
            bool showMainMenuButton = true)
        {
            gameObject.SetActive(true);
            if (titleText != null)
            {
                titleText.text = title;
                titleText.color = titleColor;
            }
            if (summaryText != null) summaryText.text = summary;
            if (primaryButtonText != null) primaryButtonText.text = primaryLabel;
            if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(showMainMenuButton);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void WireButtons()
        {
            if (primaryButton != null)
            {
                primaryButton.onClick.RemoveAllListeners();
                primaryButton.onClick.AddListener(() => onPrimaryActionClicked?.Invoke());
            }

            if (mainMenuButton != null)
            {
                mainMenuButton.onClick.RemoveAllListeners();
                mainMenuButton.onClick.AddListener(() => onMainMenuClicked?.Invoke());
            }
        }
    }
}
