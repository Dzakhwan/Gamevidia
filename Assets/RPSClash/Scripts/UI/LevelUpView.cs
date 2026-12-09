using System.Collections.Generic;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Between-stage screen 1/3: every card type with its level; the ones played this stage show LEVEL UP.
    /// </summary>
    public sealed class LevelUpView : MonoBehaviour
    {
        [SerializeField] private UnityEvent onContinueClicked = new UnityEvent();
        [SerializeField] private Text headerText;
        [SerializeField] private Text summaryText;
        [SerializeField] private List<CardLevelTile> tiles = new List<CardLevelTile>();
        [SerializeField] private Button continueButton;

        public UnityEvent OnContinueClicked => onContinueClicked;

        private void Awake()
        {
            if (continueButton != null)
            {
                continueButton.onClick.RemoveAllListeners();
                continueButton.onClick.AddListener(() => onContinueClicked?.Invoke());
            }
        }

        public void Show(LevelUpReviewPayload payload)
        {
            gameObject.SetActive(true);
            UiFontHelper.StyleMainMenuButton(continueButton, new Color(0.14f, 0.72f, 0.43f, 1f));
            Image bg = GetComponent<Image>();
            if (bg != null) bg.color = new Color(0.04f, 0.14f, 0.40f, 0.92f);

            int leveled = 0;
            int count = payload.Cards != null ? payload.Cards.Count : 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                CardLevelTile tile = tiles[i];
                if (tile == null) continue;

                bool hasCard = i < count;
                tile.gameObject.SetActive(hasCard);
                if (!hasCard) continue;

                LevelUpEntry entry = payload.Cards[i];
                tile.Show(entry.Card, entry.PreviousLevel, entry.Level, entry.PlayedThisStage);
                if (entry.LeveledUp) leveled++;
            }

            if (headerText != null) headerText.text = $"STAGE {payload.CompletedStageNumber} CLEARED!";
            if (summaryText != null)
            {
                summaryText.text = leveled > 0
                    ? $"{leveled} card type{(leveled == 1 ? string.Empty : "s")} levelled up from being played"
                    : "Play more card types next stage to level them up";
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
