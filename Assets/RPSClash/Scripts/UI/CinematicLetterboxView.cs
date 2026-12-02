using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Screen-space cinematic framing: letterbox bars and the round winner callout banner.
    /// Driven by the arena's zoom/reaction sequences.
    /// </summary>
    public sealed class CinematicLetterboxView : MonoBehaviour
    {
        [SerializeField] private RectTransform letterboxTopRect;
        [SerializeField] private RectTransform letterboxBottomRect;

        [SerializeField] private GameObject cinematicBannerRoot;
        [SerializeField] private Image cinematicBannerBg;
        [SerializeField] private Text cinematicBannerText;

        public float LetterboxHeight => letterboxTopRect != null ? letterboxTopRect.sizeDelta.y : 0f;

        public void BindReferences(
            RectTransform topLetterbox,
            RectTransform bottomLetterbox,
            GameObject bannerRoot,
            Image bannerBg,
            Text bannerTxt)
        {
            letterboxTopRect = topLetterbox;
            letterboxBottomRect = bottomLetterbox;
            cinematicBannerRoot = bannerRoot;
            cinematicBannerBg = bannerBg;
            cinematicBannerText = bannerTxt;
            EnsureBannerSprite();
            ResetImmediate();
        }

        private void Awake()
        {
            EnsureBannerSprite();
        }

        public void SetLetterboxHeight(float height)
        {
            if (letterboxTopRect != null)
            {
                letterboxTopRect.sizeDelta = new Vector2(letterboxTopRect.sizeDelta.x, height);
            }
            if (letterboxBottomRect != null)
            {
                letterboxBottomRect.sizeDelta = new Vector2(letterboxBottomRect.sizeDelta.x, height);
            }
        }

        public void ShowBanner(string label, Color bgColor)
        {
            if (cinematicBannerRoot != null) cinematicBannerRoot.SetActive(true);
            if (cinematicBannerBg != null)
            {
                EnsureBannerSprite();
                cinematicBannerBg.color = bgColor;
            }
            if (cinematicBannerText != null)
            {
                cinematicBannerText.text = label;
            }
        }

        public void HideBanner()
        {
            if (cinematicBannerRoot != null) cinematicBannerRoot.SetActive(false);
        }

        public void ResetImmediate()
        {
            SetLetterboxHeight(0f);
            HideBanner();
        }

        private void EnsureBannerSprite()
        {
            if (cinematicBannerBg == null || cinematicBannerBg.sprite != null) return;
            Sprite rounded = UiFontHelper.GetRoundedRectSprite();
            cinematicBannerBg.sprite = rounded;
            cinematicBannerBg.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
    }
}
