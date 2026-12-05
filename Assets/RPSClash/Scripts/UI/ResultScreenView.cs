using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// JoJo-styled Win / Lose result screen: radial speedlines, slanted comic card slam-in,
    /// spiky "VICTORY!! ORA!!" or "RETIRED!!" stamp, and pulsing menacing katakana glyphs.
    /// </summary>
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

        private Image _rootBg;
        private Image _speedlines;
        private Image _stampBg;
        private Text _stampText;
        private Text _menacingText;
        private Text _toBeContinuedText;
        private Coroutine _fxRoutine;
        private bool _chromeBuilt;

        private void Awake()
        {
            WireButtons();
            EnsureJojoChrome();
        }

        private void OnDisable()
        {
            if (_fxRoutine != null)
            {
                StopCoroutine(_fxRoutine);
                _fxRoutine = null;
            }
        }

        public void ShowResult(
            string title,
            string summary,
            Color titleColor,
            string primaryLabel,
            bool showMainMenuButton = true)
        {
            gameObject.SetActive(true);
            EnsureJojoChrome();

            string upper = (title ?? string.Empty).ToUpperInvariant();
            bool isWin = upper.Contains("CHAMPION") || upper.Contains("VICTORY") || upper.Contains("WIN");

            if (titleText != null)
            {
                titleText.text = upper;
                titleText.color = isWin ? new Color(1f, 0.88f, 0.22f, 1f) : new Color(1f, 0.26f, 0.44f, 1f);
                titleText.fontStyle = FontStyle.BoldAndItalic;
                EnsureTextFx(titleText, isWin ? new Color(0.20f, 0.88f, 1f, 0.9f) : new Color(0.55f, 0.08f, 0.24f, 0.95f));
            }

            if (summaryText != null)
            {
                summaryText.text = summary;
                summaryText.color = new Color(0.94f, 0.96f, 1f, 1f);
                EnsureTextFx(summaryText, new Color(0.04f, 0.03f, 0.07f, 0.9f));
            }

            if (primaryButtonText != null)
            {
                primaryButtonText.text = primaryLabel;
                primaryButtonText.fontStyle = FontStyle.BoldAndItalic;
                EnsureTextFx(primaryButtonText, new Color(0.04f, 0.03f, 0.07f, 1f));
            }

            if (mainMenuButton != null)
            {
                mainMenuButton.gameObject.SetActive(showMainMenuButton);
                Text menuLbl = mainMenuButton.GetComponentInChildren<Text>(true);
                if (menuLbl != null)
                {
                    menuLbl.fontStyle = FontStyle.BoldAndItalic;
                    EnsureTextFx(menuLbl, new Color(0.04f, 0.03f, 0.07f, 1f));
                }
            }

            ApplyThemePalette(isWin);

            if (_fxRoutine != null) StopCoroutine(_fxRoutine);
            if (gameObject.activeInHierarchy)
            {
                _fxRoutine = StartCoroutine(AnimateJojoResultRoutine(isWin));
            }
        }

        public void Hide()
        {
            if (_fxRoutine != null)
            {
                StopCoroutine(_fxRoutine);
                _fxRoutine = null;
            }
            gameObject.SetActive(false);
        }

        private void ApplyThemePalette(bool isWin)
        {
            if (_rootBg != null)
            {
                _rootBg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                _rootBg.color = isWin
                    ? new Color(0.11f, 0.09f, 0.20f, 0.96f)
                    : new Color(0.14f, 0.05f, 0.12f, 0.96f);
            }

            if (_speedlines != null)
            {
                _speedlines.color = isWin
                    ? new Color(1f, 0.86f, 0.22f, 0.34f)
                    : new Color(0.86f, 0.14f, 0.48f, 0.28f);
            }

            if (_stampBg != null)
            {
                _stampBg.color = isWin
                    ? new Color(1f, 0.86f, 0.18f, 1f)
                    : new Color(0.92f, 0.16f, 0.38f, 1f);
            }

            if (_stampText != null)
            {
                _stampText.text = isWin ? "ORA ORA!!" : "RETIRED!!";
                _stampText.color = isWin ? new Color(0.08f, 0.06f, 0.12f, 1f) : Color.white;
            }

            if (_menacingText != null)
            {
                _menacingText.color = isWin
                    ? new Color(0.24f, 0.95f, 1f, 1f)
                    : new Color(1f, 0.20f, 0.72f, 1f);
            }

            if (_toBeContinuedText != null)
            {
                _toBeContinuedText.text = isWin ? "VICTORY STAND!! ->" : "<- TO BE CONTINUED...";
                _toBeContinuedText.color = isWin
                    ? new Color(1f, 0.90f, 0.25f, 1f)
                    : new Color(0.96f, 0.84f, 0.42f, 1f);
            }

            StyleButton(primaryButton, isWin ? new Color(0.16f, 0.68f, 0.42f, 1f) : new Color(0.82f, 0.24f, 0.34f, 1f));
            StyleButton(mainMenuButton, new Color(0.24f, 0.30f, 0.48f, 1f));
        }

        private static void StyleButton(Button btn, Color color)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = UiFontHelper.GetJojoHudPlateSprite();
                img.type = Image.Type.Simple;
                img.color = color;
            }
        }

        private void EnsureJojoChrome()
        {
            if (_chromeBuilt) return;
            _chromeBuilt = true;

            _rootBg = GetComponent<Image>();
            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font jpFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 64) ?? uiFont;

            var speedObj = new GameObject("ResultSpeedlines", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            speedObj.transform.SetParent(transform, false);
            speedObj.transform.SetAsFirstSibling();
            var sRt = speedObj.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(2400f, 2400f);
            _speedlines = speedObj.GetComponent<Image>();
            _speedlines.sprite = UiFontHelper.GetRadialSpeedlinesSprite();
            _speedlines.preserveAspect = true;
            _speedlines.raycastTarget = false;

            var stampObj = new GameObject("JojoResultStamp", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            stampObj.transform.SetParent(transform, false);
            var stRt = stampObj.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.70f, 0.72f);
            stRt.anchorMax = new Vector2(0.98f, 0.98f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            stRt.localRotation = Quaternion.Euler(0f, 0f, -9f);
            _stampBg = stampObj.GetComponent<Image>();
            _stampBg.sprite = UiFontHelper.GetSpikyBurstSprite();
            _stampBg.raycastTarget = false;

            var stLblObj = new GameObject("StampLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            stLblObj.transform.SetParent(stampObj.transform, false);
            var stLblRt = stLblObj.GetComponent<RectTransform>();
            stLblRt.anchorMin = Vector2.zero;
            stLblRt.anchorMax = Vector2.one;
            stLblRt.offsetMin = Vector2.zero;
            stLblRt.offsetMax = Vector2.zero;
            _stampText = stLblObj.GetComponent<Text>();
            _stampText.font = uiFont;
            _stampText.fontSize = 30;
            _stampText.fontStyle = FontStyle.BoldAndItalic;
            _stampText.alignment = TextAnchor.MiddleCenter;
            _stampText.raycastTarget = false;

            var menObj = new GameObject("MenacingGlyphs", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            menObj.transform.SetParent(transform, false);
            var menRt = menObj.GetComponent<RectTransform>();
            menRt.anchorMin = new Vector2(0.02f, 0.74f);
            menRt.anchorMax = new Vector2(0.32f, 0.98f);
            menRt.offsetMin = Vector2.zero;
            menRt.offsetMax = Vector2.zero;
            menRt.localRotation = Quaternion.Euler(0f, 0f, 8f);
            _menacingText = menObj.GetComponent<Text>();
            _menacingText.font = jpFont;
            _menacingText.fontSize = 54;
            _menacingText.fontStyle = FontStyle.BoldAndItalic;
            _menacingText.alignment = TextAnchor.MiddleCenter;
            _menacingText.text = "ゴ ゴ ゴ";
            _menacingText.raycastTarget = false;
            EnsureTextFx(_menacingText, new Color(1f, 0.90f, 0.25f, 0.95f));

            var tbcObj = new GameObject("ToBeContinuedTag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            tbcObj.transform.SetParent(transform, false);
            var tbcRt = tbcObj.GetComponent<RectTransform>();
            tbcRt.anchorMin = new Vector2(0.30f, 0.02f);
            tbcRt.anchorMax = new Vector2(0.70f, 0.12f);
            tbcRt.offsetMin = Vector2.zero;
            tbcRt.offsetMax = Vector2.zero;
            _toBeContinuedText = tbcObj.GetComponent<Text>();
            _toBeContinuedText.font = uiFont;
            _toBeContinuedText.fontSize = 22;
            _toBeContinuedText.fontStyle = FontStyle.BoldAndItalic;
            _toBeContinuedText.alignment = TextAnchor.MiddleCenter;
            _toBeContinuedText.raycastTarget = false;
            EnsureTextFx(_toBeContinuedText, new Color(0.04f, 0.02f, 0.08f, 1f));
        }

        private IEnumerator AnimateJojoResultRoutine(bool isWin)
        {
            var rt = transform as RectTransform;
            float elapsed = 0f;
            float stepTimer = 0f;
            const float slamDur = 0.20f;

            while (true)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                stepTimer += dt;

                if (rt != null)
                {
                    if (elapsed < slamDur)
                    {
                        float u = Mathf.Clamp01(elapsed / slamDur);
                        float ease = 1f - Mathf.Pow(1f - u, 3f);
                        float s = Mathf.Lerp(1.26f, 1f, ease);
                        rt.localScale = new Vector3(s, s, 1f);
                        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(isWin ? -7f : 7f, -1.5f, ease));
                    }
                    else
                    {
                        rt.localScale = Vector3.one;
                        rt.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
                    }
                }

                if (_speedlines != null && stepTimer >= 1f / 15f)
                {
                    stepTimer = 0f;
                    _speedlines.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                }

                if (_stampBg != null)
                {
                    float pulse = 1f + Mathf.Sin(elapsed * 9f) * 0.06f;
                    _stampBg.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                }

                if (_menacingText != null)
                {
                    float mp = 1f + Mathf.Sin(elapsed * 7f) * 0.07f;
                    _menacingText.rectTransform.localScale = new Vector3(mp, mp, 1f);
                    _menacingText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f + Mathf.Sin(elapsed * 11f) * 2.5f);
                }

                yield return null;
            }
        }

        private static void EnsureTextFx(Text txt, Color shadowColor)
        {
            if (txt == null) return;
            var ol = txt.GetComponent<Outline>() ?? txt.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.04f, 0.02f, 0.06f, 1f);
            ol.effectDistance = new Vector2(3f, -3f);

            Shadow sh = null;
            foreach (Shadow s in txt.GetComponents<Shadow>())
            {
                if (!(s is Outline)) { sh = s; break; }
            }
            if (sh == null) sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = shadowColor;
            sh.effectDistance = new Vector2(5f, -4f);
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
