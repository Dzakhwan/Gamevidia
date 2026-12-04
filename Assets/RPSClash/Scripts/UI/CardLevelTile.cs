using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>One card type on the level-up review: its frame colour, level, stars and a LEVEL UP / MAX badge.</summary>
    public sealed class CardLevelTile : MonoBehaviour
    {
        [SerializeField] private Image frameImage;
        [SerializeField] private Image faceImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text levelText;
        [SerializeField] private Text starsText;
        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private Image badgeImage;
        [SerializeField] private Text badgeText;
        [SerializeField] private CanvasGroup canvasGroup;

        private static readonly Color LevelUpBadge = new Color(0.30f, 0.80f, 0.36f, 1f);
        private static readonly Color MaxBadge = new Color(0.86f, 0.62f, 0.10f, 1f);

        public void Show(CardTypeKey card, int previousLevel, int level, bool playedThisStage)
        {
            CardInstance sample = card.CreateSample();
            Color frame = CardVisualStyle.GetFrameColor(sample, level);

            EnsureSprite(frameImage);
            EnsureSprite(faceImage);
            EnsureSprite(badgeImage);
            if (frameImage != null) frameImage.color = frame;
            if (faceImage != null) faceImage.color = new Color(0.99f, 0.99f, 0.98f, 1f);

            if (titleText != null)
            {
                titleText.text = sample.Title;
                titleText.color = frame;
            }

            bool leveledUp = level > previousLevel;
            if (levelText != null)
            {
                levelText.text = leveledUp ? $"Lv.{previousLevel} ▶ {level}" : CardVisualStyle.LevelLabel(level);
                levelText.color = CardVisualStyle.BodyText;
            }

            if (starsText != null)
            {
                starsText.text = CardVisualStyle.Stars(level);
                starsText.color = frame;
            }

            bool showMax = playedThisStage && !leveledUp && level >= Domain.Logic.CardProgression.MaxLevel;
            if (badgeRoot != null) badgeRoot.SetActive(leveledUp || showMax);
            if (badgeImage != null) badgeImage.color = showMax ? MaxBadge : LevelUpBadge;
            if (badgeText != null) badgeText.text = showMax ? "MAX" : "LEVEL UP!";

            // Cards that were not played this stage stay visible but recede.
            if (canvasGroup != null) canvasGroup.alpha = playedThisStage ? 1f : 0.45f;
        }

        private static void EnsureSprite(Image img)
        {
            if (img == null || img.sprite != null) return;
            Sprite rounded = UiFontHelper.GetRoundedRectSprite();
            img.sprite = rounded;
            img.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
    }
}
