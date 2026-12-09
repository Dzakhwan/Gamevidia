using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.UI
{
    /// <summary>Shared card colours and level formatting for every place a card is drawn.</summary>
    public static class CardVisualStyle
    {
        public static readonly Color MaxLevelGold = new Color(0.86f, 0.62f, 0.10f, 1f);
        public static readonly Color BodyText = new Color(0.16f, 0.19f, 0.24f, 1f);

        public static Color GetBasicActionTint(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => new Color(0.84f, 0.23f, 0.19f, 1f),
                ActionType.Paper => new Color(0.12f, 0.49f, 0.88f, 1f),
                ActionType.Scissors => new Color(0.88f, 0.56f, 0.08f, 1f),
                _ => new Color(0.4f, 0.4f, 0.45f, 1f)
            };
        }

        public static Color GetPowerUpAccentColor(CardCategory category, CardRarity rarity)
        {
            if (rarity == CardRarity.Rare)
            {
                return new Color(0.85f, 0.58f, 0.08f, 1f);
            }

            return category switch
            {
                CardCategory.Information => new Color(0.06f, 0.62f, 0.72f, 1f),
                CardCategory.Manipulation => new Color(0.82f, 0.15f, 0.47f, 1f),
                _ => new Color(0.13f, 0.66f, 0.35f, 1f)
            };
        }

        public static Color GetAccent(CardInstance card) =>
            card.IsBasic ? GetBasicActionTint(card.BasicAction) : GetPowerUpAccentColor(card.Category, card.Rarity);

        /// <summary>Accent, switching to gold once the card type is at max level.</summary>
        public static Color GetFrameColor(CardInstance card, int level) =>
            level >= CardProgression.MaxLevel ? MaxLevelGold : GetAccent(card);

        public static string Stars(int level) => new string('★', Mathf.Clamp(level, 1, CardProgression.MaxLevel));

        public static string LevelLabel(int level) =>
            level >= CardProgression.MaxLevel ? $"Lv.{level} MAX" : $"Lv.{level}";
    }
}
