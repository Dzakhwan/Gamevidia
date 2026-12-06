using System;
using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    [Serializable]
    public sealed class AbilityPurchaseEvent : UnityEvent<UpgradeDefinitionSO> { }

    /// <summary>
    /// Between-stage screen 3/3: spend money on Clash abilities, then continue to the next stage.
    /// </summary>
    public sealed class ShopView : MonoBehaviour
    {
        [Serializable]
        public sealed class OfferSlot
        {
            public Button button;
            public Image borderImage;
            public Text rarityText;
            public Text categoryText;
            public Text titleText;
            public Text descriptionText;
            public Text priceText;
        }

        [SerializeField] private AbilityPurchaseEvent onPurchaseClicked = new AbilityPurchaseEvent();
        [SerializeField] private UnityEvent onContinueClicked = new UnityEvent();
        [SerializeField] private Text headerText;
        [SerializeField] private Text balanceText;
        [SerializeField] private Text emptyText;
        [SerializeField] private List<OfferSlot> offerSlots = new List<OfferSlot>();
        [SerializeField] private Button continueButton;
        [SerializeField] private Text continueLabel;

        private static readonly Color SoldTint = new Color(0.20f, 0.22f, 0.28f, 1f);

        public AbilityPurchaseEvent OnPurchaseClicked => onPurchaseClicked;
        public UnityEvent OnContinueClicked => onContinueClicked;

        private void Awake()
        {
            if (continueButton != null)
            {
                continueButton.onClick.RemoveAllListeners();
                continueButton.onClick.AddListener(() => onContinueClicked?.Invoke());
            }
        }

        public void Show(ShopPayload payload)
        {
            gameObject.SetActive(true);
            UiFontHelper.StyleMainMenuButton(continueButton, new Color(0.14f, 0.72f, 0.43f, 1f));
            Image bg = GetComponent<Image>();
            if (bg != null) bg.color = new Color(0.04f, 0.14f, 0.40f, 0.92f);

            if (headerText != null) headerText.text = "ABILITY SHOP";
            if (balanceText != null) balanceText.text = $"$ {payload.Balance}";
            if (continueLabel != null) continueLabel.text = $"NEXT: STAGE {payload.NextStageNumber}  ▶";

            int count = payload.Offers != null ? payload.Offers.Count : 0;
            if (emptyText != null) emptyText.gameObject.SetActive(count == 0);

            for (int i = 0; i < offerSlots.Count; i++)
            {
                OfferSlot slot = offerSlots[i];
                if (slot?.button == null) continue;

                bool hasOffer = i < count && payload.Offers[i].Ability != null;
                slot.button.gameObject.SetActive(hasOffer);
                if (!hasOffer) continue;

                ShopOfferEntry offer = payload.Offers[i];
                UpgradeDefinitionSO ability = offer.Ability;
                Color rarityColor = GetRarityColor(ability.rarity);

                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(() => onPurchaseClicked?.Invoke(ability));
                slot.button.interactable = offer.Affordable && !offer.Purchased;

                // The default disabled tint is half transparent; keep unaffordable cards solid and readable.
                ColorBlock colors = slot.button.colors;
                colors.disabledColor = new Color(0.62f, 0.62f, 0.66f, 1f);
                slot.button.colors = colors;

                if (slot.borderImage != null)
                {
                    Sprite gradCard = UiFontHelper.GetUpgradeCardGradientFrameSprite();
                    slot.borderImage.sprite = gradCard;
                    slot.borderImage.type = gradCard != null && gradCard.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    slot.borderImage.color = offer.Purchased ? SoldTint : Color.white;
                }
                if (slot.titleText != null) slot.titleText.color = offer.Purchased ? Color.gray : new Color(0.10f, 0.12f, 0.22f, 1f);
                if (slot.descriptionText != null) slot.descriptionText.color = offer.Purchased ? Color.gray : new Color(0.18f, 0.22f, 0.30f, 1f);
                if (slot.priceText != null) slot.priceText.color = offer.Purchased ? Color.gray : new Color(0.08f, 0.56f, 0.36f, 1f);
                if (slot.rarityText != null)
                {
                    slot.rarityText.text = ability.rarity.ToString().ToUpperInvariant();
                    slot.rarityText.color = rarityColor;
                }
                if (slot.categoryText != null) slot.categoryText.text = "ABILITY";
                if (slot.titleText != null) slot.titleText.text = ability.displayName;
                if (slot.descriptionText != null) slot.descriptionText.text = ability.description;
                if (slot.priceText != null)
                {
                    slot.priceText.text = offer.Purchased ? "OWNED" : $"${offer.Price}";
                    slot.priceText.color = offer.Purchased
                        ? new Color(0.55f, 0.60f, 0.68f, 1f)
                        : offer.Affordable ? new Color(1f, 0.86f, 0.30f, 1f) : new Color(0.92f, 0.36f, 0.36f, 1f);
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
