using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Screen-space cinematic framing: letterbox bars and the round winner callout text.
    /// Driven by the arena's zoom/reaction sequences.
    /// </summary>
    public sealed class CinematicLetterboxView : MonoBehaviour
    {
        [SerializeField] private RectTransform letterboxTopRect;
        [SerializeField] private RectTransform letterboxBottomRect;

        [SerializeField] private GameObject cinematicBannerRoot;
        [SerializeField] private Image cinematicBannerBg;
        [SerializeField] private Text cinematicBannerText;

        private Coroutine _calloutRoutine;

        public float LetterboxHeight => letterboxTopRect != null ? letterboxTopRect.sizeDelta.y : 0f;

        private void Awake()
        {
            ApplyJojoCalloutStyle();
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
            ApplyJojoCalloutStyle();
            if (cinematicBannerRoot != null) cinematicBannerRoot.SetActive(true);
            if (cinematicBannerBg != null)
            {
                cinematicBannerBg.enabled = false;
            }
            if (cinematicBannerText != null)
            {
                cinematicBannerText.text = label;
                cinematicBannerText.color = ResolveJojoTextColor(bgColor);
            }

            if (_calloutRoutine != null) StopCoroutine(_calloutRoutine);
            if (gameObject.activeInHierarchy && cinematicBannerRoot != null && cinematicBannerRoot.activeInHierarchy)
            {
                _calloutRoutine = StartCoroutine(PlayJojoCalloutPunch());
            }
        }

        public void HideBanner()
        {
            if (_calloutRoutine != null)
            {
                StopCoroutine(_calloutRoutine);
                _calloutRoutine = null;
            }
            if (cinematicBannerRoot != null) cinematicBannerRoot.SetActive(false);
        }

        private void ApplyJojoCalloutStyle()
        {
            if (cinematicBannerBg != null)
            {
                cinematicBannerBg.enabled = false;
            }

            if (cinematicBannerRoot != null && cinematicBannerRoot.transform is RectTransform rootRect)
            {
                rootRect.anchorMin = new Vector2(0.5f, 0.5f);
                rootRect.anchorMax = new Vector2(0.5f, 0.5f);
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.anchoredPosition = new Vector2(0f, 32f);
                rootRect.sizeDelta = new Vector2(1480f, 220f);
                rootRect.localRotation = Quaternion.Euler(0f, 0f, -3.5f);
            }

            if (cinematicBannerText != null)
            {
                RectTransform txtRect = cinematicBannerText.rectTransform;
                txtRect.anchorMin = Vector2.zero;
                txtRect.anchorMax = Vector2.one;
                txtRect.offsetMin = Vector2.zero;
                txtRect.offsetMax = Vector2.zero;

                cinematicBannerText.fontStyle = FontStyle.BoldAndItalic;
                cinematicBannerText.fontSize = 68;
                cinematicBannerText.resizeTextForBestFit = true;
                cinematicBannerText.resizeTextMinSize = 36;
                cinematicBannerText.resizeTextMaxSize = 74;
                cinematicBannerText.alignment = TextAnchor.MiddleCenter;
                cinematicBannerText.horizontalOverflow = HorizontalWrapMode.Wrap;
                cinematicBannerText.verticalOverflow = VerticalWrapMode.Overflow;
                cinematicBannerText.raycastTarget = false;

                var ol = cinematicBannerText.GetComponent<Outline>() ?? cinematicBannerText.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.04f, 0.02f, 0.06f, 1f);
                ol.effectDistance = new Vector2(4.5f, -4.5f);

                Shadow drop = null;
                foreach (Shadow s in cinematicBannerText.GetComponents<Shadow>())
                {
                    if (!(s is Outline)) { drop = s; break; }
                }
                if (drop == null) drop = cinematicBannerText.gameObject.AddComponent<Shadow>();
                drop.effectColor = new Color(0.28f, 0.04f, 0.40f, 0.96f);
                drop.effectDistance = new Vector2(8f, -7f);
            }
        }

        private static Color ResolveJojoTextColor(Color bgColor)
        {
            if (bgColor.r > bgColor.g + 0.25f)
            {
                return new Color(1f, 0.34f, 0.42f, 1f);
            }
            if (bgColor.b > bgColor.g + 0.08f)
            {
                return new Color(0.38f, 0.92f, 1f, 1f);
            }
            return new Color(1f, 0.88f, 0.20f, 1f);
        }

        private IEnumerator PlayJojoCalloutPunch()
        {
            if (cinematicBannerRoot == null) yield break;
            RectTransform rootRect = cinematicBannerRoot.transform as RectTransform;
            if (rootRect == null) yield break;

            const float punchDuration = 0.18f;
            float elapsed = 0f;
            while (elapsed < punchDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / punchDuration);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                rootRect.localScale = Vector3.one * Mathf.Lerp(1.55f, 1f, ease);
                rootRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, -3.5f, ease));
                yield return null;
            }

            rootRect.localScale = Vector3.one;
            rootRect.localRotation = Quaternion.Euler(0f, 0f, -3.5f);
            _calloutRoutine = null;
        }
    }
}
