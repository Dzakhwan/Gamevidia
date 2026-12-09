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

        [Header("Illustrated Card Art (@2x)")]
        [SerializeField] private Sprite rockSprite;
        [SerializeField] private Sprite paperSprite;
        [SerializeField] private Sprite scissorsSprite;
        [SerializeField] private Sprite peekSprite;
        [SerializeField] private Sprite exchangeSprite;
        [SerializeField] private Sprite guardSprite;
        [SerializeField] private Sprite lockdownSprite;

        private static readonly Color LevelUpBadge = new Color(0.30f, 0.80f, 0.36f, 1f);
        private static readonly Color MaxBadge = new Color(0.86f, 0.62f, 0.10f, 1f);

        public void Show(CardTypeKey card, int previousLevel, int level, bool playedThisStage)
        {
            CardInstance sample = card.CreateSample();
            Color frame = CardVisualStyle.GetFrameColor(sample, level);

            Sprite art = ResolveCardSprite(card);
            if (art != null && faceImage != null)
            {
                faceImage.sprite = art;
                faceImage.type = Image.Type.Simple;
                faceImage.preserveAspect = true;
                faceImage.color = Color.white;
                if (frameImage != null) frameImage.enabled = false;
                if (titleText != null) titleText.gameObject.SetActive(false);
                if (starsText != null) starsText.gameObject.SetActive(false);
            }
            else
            {
                EnsureSprite(frameImage);
                EnsureSprite(faceImage);
                if (frameImage != null) { frameImage.enabled = true; frameImage.color = frame; }
                if (faceImage != null) faceImage.color = new Color(0.99f, 0.99f, 0.98f, 1f);
                if (titleText != null)
                {
                    titleText.gameObject.SetActive(true);
                    titleText.text = sample.Title;
                    titleText.color = frame;
                }
                if (starsText != null)
                {
                    starsText.gameObject.SetActive(true);
                    starsText.text = CardVisualStyle.Stars(level);
                    starsText.color = frame;
                }
            }
            EnsureSprite(badgeImage);

            bool leveledUp = level > previousLevel;
            if (levelText != null)
            {
                levelText.text = leveledUp ? $"Lv.{previousLevel} ▶ {level}" : CardVisualStyle.LevelLabel(level);
                levelText.color = CardVisualStyle.BodyText;
            }

            bool showMax = playedThisStage && !leveledUp && level >= Domain.Logic.CardProgression.MaxLevel;
            if (badgeRoot != null) badgeRoot.SetActive(leveledUp || showMax);
            if (badgeImage != null) badgeImage.color = showMax ? MaxBadge : LevelUpBadge;
            if (badgeText != null) badgeText.text = showMax ? "MAX" : "LEVEL UP!";

            // Cards that were not played this stage stay visible but recede.
            if (canvasGroup != null) canvasGroup.alpha = playedThisStage ? 1f : 0.45f;
        }

        private Sprite ResolveCardSprite(CardTypeKey card)
        {
            if (card.IsBasic)
            {
                return card.BasicAction switch
                {
                    ActionType.Rock => rockSprite,
                    ActionType.Paper => paperSprite,
                    ActionType.Scissors => scissorsSprite,
                    _ => null
                };
            }

            return card.PowerUp switch
            {
                PowerUpType.Peek => peekSprite,
                PowerUpType.Exchange => exchangeSprite,
                PowerUpType.Guard => guardSprite,
                PowerUpType.Lockdown => lockdownSprite,
                _ => null
            };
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
