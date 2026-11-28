using System;
using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    [Serializable]
    public sealed class UpgradeSelectedEvent : UnityEvent<UpgradeDefinitionSO> { }

    /// <summary>
    /// Presents 3 randomized upgrade cards after Stage 1 and Stage 2.
    /// </summary>
    public sealed class UpgradeSelectionView : MonoBehaviour
    {
        [Serializable]
        public sealed class UpgradeCardSlot
        {
            public Button button;
            public Image borderImage;
            public Text rarityText;
            public Text categoryText;
            public Text titleText;
            public Text descriptionText;
        }

        [Header("Events")]
        [SerializeField] private UpgradeSelectedEvent onUpgradeSelected = new UpgradeSelectedEvent();

        public UpgradeSelectedEvent OnUpgradeSelected => onUpgradeSelected;

        [SerializeField] private Text headerText;
        [SerializeField] private List<UpgradeCardSlot> cardSlots = new List<UpgradeCardSlot>();

        public void BindReferences(Text header, List<UpgradeCardSlot> slots)
        {
            headerText = header;
            cardSlots = slots ?? new List<UpgradeCardSlot>();
        }

        public void ShowChoices(int completedStageNumber, IReadOnlyList<UpgradeDefinitionSO> choices)
        {
            gameObject.SetActive(true);
            if (headerText != null)
            {
                headerText.text = $"STAGE {completedStageNumber} CLEARED! CHOOSE 1 UPGRADE";
            }

            for (int i = 0; i < cardSlots.Count; i++)
            {
                UpgradeCardSlot slot = cardSlots[i];
                if (slot == null || slot.button == null) continue;

                if (choices != null && i < choices.Count && choices[i] != null)
                {
                    UpgradeDefinitionSO choice = choices[i];
                    slot.button.gameObject.SetActive(true);
                    slot.button.onClick.RemoveAllListeners();
                    slot.button.onClick.AddListener(() => onUpgradeSelected?.Invoke(choice));

                    if (slot.titleText != null) slot.titleText.text = choice.displayName;
                    if (slot.descriptionText != null) slot.descriptionText.text = choice.description;
                    if (slot.categoryText != null) slot.categoryText.text = choice.category.ToString().ToUpperInvariant();
                    if (slot.rarityText != null)
                    {
                        slot.rarityText.text = choice.rarity.ToString().ToUpperInvariant();
                        slot.rarityText.color = GetRarityColor(choice.rarity);
                    }
                    if (slot.borderImage != null)
                    {
                        slot.borderImage.color = GetRarityColor(choice.rarity);
                    }
                }
                else
                {
                    slot.button.gameObject.SetActive(false);
                }
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private static Color GetRarityColor(UpgradeRarity rarity)
        {
            return rarity switch
            {
                UpgradeRarity.Common => new Color(0.55f, 0.72f, 0.88f, 1f),
                UpgradeRarity.Uncommon => new Color(0.30f, 0.86f, 0.64f, 1f),
                UpgradeRarity.Rare => new Color(0.98f, 0.74f, 0.20f, 1f),
                _ => Color.white
            };
        }
    }
}
