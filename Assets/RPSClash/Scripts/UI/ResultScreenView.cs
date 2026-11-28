using System;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class ResultScreenView : MonoBehaviour
    {
        public event Action OnPrimaryActionClicked;
        public event Action OnMainMenuClicked;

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
                primaryButton.onClick.AddListener(() => OnPrimaryActionClicked?.Invoke());
            }

            if (mainMenuButton != null)
            {
                mainMenuButton.onClick.RemoveAllListeners();
                mainMenuButton.onClick.AddListener(() => OnMainMenuClicked?.Invoke());
            }
        }
    }
}
