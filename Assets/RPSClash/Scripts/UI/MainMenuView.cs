using RPSClash.Data;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class MainMenuView : MonoBehaviour
    {
        [Header("Events")]
        [SerializeField] private UnityEvent onStoryClicked = new UnityEvent();
        [SerializeField] private UnityEvent onEndlessClicked = new UnityEvent();
        [SerializeField] private UnityEvent onPlayClicked = new UnityEvent();
        [SerializeField] private UnityEvent onMuteToggled = new UnityEvent();
        [SerializeField] private UnityEvent onExitClicked = new UnityEvent();

        public UnityEvent OnStoryClicked => onStoryClicked;
        public UnityEvent OnEndlessClicked => onEndlessClicked;
        public UnityEvent OnPlayClicked => onPlayClicked;
        public UnityEvent OnMuteToggled => onMuteToggled;
        public UnityEvent OnExitClicked => onExitClicked;

        [Header("Visual Elements")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image titleLogoImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text taglineText;

        [Header("Buttons")]
        [SerializeField] private Button storyButton;
        [SerializeField] private Image storyButtonImage;
        [SerializeField] private Button endlessButton;
        [SerializeField] private Image endlessButtonImage;
        [SerializeField] private Button playButton;
        [SerializeField] private Image playButtonImage;
        [SerializeField] private Button muteButton;
        [SerializeField] private Image muteButtonImage;
        [SerializeField] private Text muteButtonText;
        [SerializeField] private Button exitButton;
        [SerializeField] private Image exitButtonImage;

        [Header("Layered Main Menu Art (@2x)")]
        [SerializeField] private Sprite bgBackSprite;
        [SerializeField] private Sprite bgMidSprite;
        [SerializeField] private Sprite bgFrontSprite;
        [SerializeField] private Sprite mcSprite;
        [SerializeField] private Sprite storyBackSprite;
        [SerializeField] private Sprite storyMidSprite;
        [SerializeField] private Sprite storyFrontSprite;
        [SerializeField] private Sprite storyTextSprite;
        [SerializeField] private Sprite endlessBackSprite;
        [SerializeField] private Sprite endlessMidSprite;
        [SerializeField] private Sprite endlessFrontSprite;
        [SerializeField] private Sprite endlessTextSprite;
        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;
        [SerializeField] private Sprite exitArtSprite;
        [SerializeField] private Sprite starHoverSprite;

        private bool _layeredBuilt;

        private void Awake()
        {
            WireButtons();
        }

        public void ApplyTheme(MainMenuThemeSO theme)
        {
            if (bgBackSprite != null)
            {
                BuildLayeredMenu();
                return;
            }

            if (theme == null) return;

            if (backgroundImage != null)
            {
                if (theme.backgroundSprite != null)
                {
                    backgroundImage.sprite = theme.backgroundSprite;
                    backgroundImage.type = Image.Type.Simple;
                    backgroundImage.preserveAspect = false;
                    backgroundImage.color = Color.white;
                }
                else
                {
                    backgroundImage.color = theme.backgroundColor;
                }
            }

            if (titleLogoImage != null)
            {
                bool hasLogo = theme.titleLogoSprite != null;
                titleLogoImage.gameObject.SetActive(hasLogo);
                if (hasLogo)
                {
                    titleLogoImage.sprite = theme.titleLogoSprite;
                    titleLogoImage.preserveAspect = true;
                    titleLogoImage.color = Color.white;
                }
            }

            if (titleText != null)
            {
                bool showTextTitle = theme.titleLogoSprite == null;
                titleText.gameObject.SetActive(showTextTitle);
                titleText.text = theme.gameTitle;
                titleText.color = theme.titleColor;
            }

            if (taglineText != null)
            {
                taglineText.text = theme.tagline;
                taglineText.color = theme.taglineColor;
            }

            ApplyButtonStyle(storyButtonImage != null ? storyButtonImage : playButtonImage, theme.playButtonSprite, theme.playButtonColor);
            Color endlessColor = Color.Lerp(theme.playButtonColor, new Color(0.56f, 0.24f, 0.78f, 1f), 0.75f);
            ApplyButtonStyle(endlessButtonImage, theme.playButtonSprite, endlessColor);
            ApplyButtonStyle(muteButtonImage, theme.muteButtonSprite, theme.muteButtonColor);
            ApplyButtonStyle(exitButtonImage, theme.exitButtonSprite, theme.exitButtonColor);
        }

        public void Show(bool isMuted)
        {
            gameObject.SetActive(true);
            UpdateMuteLabel(isMuted);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void UpdateMuteLabel(bool isMuted)
        {
            if (_layeredBuilt && muteButtonImage != null)
            {
                Sprite s = isMuted ? soundOffSprite : soundOnSprite;
                if (s != null)
                {
                    muteButtonImage.sprite = s;
                    muteButtonImage.preserveAspect = true;
                    muteButtonImage.color = Color.white;
                }
                if (muteButtonText != null) muteButtonText.gameObject.SetActive(false);
                return;
            }

            if (muteButtonText != null)
            {
                muteButtonText.text = isMuted ? "AUDIO: MUTED" : "AUDIO: ON";
            }
        }

        private void BuildLayeredMenu()
        {
            if (_layeredBuilt) return;
            _layeredBuilt = true;

            if (backgroundImage != null && backgroundImage.transform.Find("BG_Mid") != null)
            {
                return;
            }

            if (titleLogoImage != null) titleLogoImage.gameObject.SetActive(false);
            if (titleText != null) titleText.gameObject.SetActive(false);
            if (taglineText != null) taglineText.gameObject.SetActive(false);
            if (playButton != null && playButton != storyButton) playButton.gameObject.SetActive(false);

            Transform bgParent = backgroundImage != null ? backgroundImage.transform : transform;
            if (backgroundImage != null)
            {
                backgroundImage.transform.SetAsFirstSibling();
                backgroundImage.sprite = bgBackSprite;
                backgroundImage.type = Image.Type.Simple;
                backgroundImage.preserveAspect = false;
                backgroundImage.color = Color.white;
            }

            CreateFullScreenLayer("BG_Mid", bgParent, 0, bgMidSprite, preserveAspect: false);
            CreateFullScreenLayer("BG_Front", bgParent, 1, bgFrontSprite, preserveAspect: false);

            if (mcSprite != null)
            {
                var mcObj = new GameObject("MC_Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                mcObj.transform.SetParent(bgParent, false);
                mcObj.transform.SetSiblingIndex(2);
                var mcRect = mcObj.GetComponent<RectTransform>();
                mcRect.anchorMin = new Vector2(0f, 0f);
                mcRect.anchorMax = new Vector2(0.46f, 0.96f);
                mcRect.offsetMin = new Vector2(20f, 0f);
                mcRect.offsetMax = Vector2.zero;
                var mcImg = mcObj.GetComponent<Image>();
                mcImg.sprite = mcSprite;
                mcImg.preserveAspect = true;
                mcImg.raycastTarget = false;
            }

            SetupLayeredModeButton(
                storyButton,
                storyButtonImage,
                new Vector2(340f, 132f),
                new Vector2(680f, 260f),
                storyBackSprite,
                storyMidSprite,
                storyFrontSprite,
                storyTextSprite);

            SetupLayeredModeButton(
                endlessButton,
                endlessButtonImage,
                new Vector2(340f, -132f),
                new Vector2(680f, 260f),
                endlessBackSprite,
                endlessMidSprite,
                endlessFrontSprite,
                endlessTextSprite);

            if (muteButton != null)
            {
                muteButton.transform.SetAsLastSibling();
                var mRect = muteButton.GetComponent<RectTransform>();
                mRect.anchorMin = new Vector2(1f, 1f);
                mRect.anchorMax = new Vector2(1f, 1f);
                mRect.pivot = new Vector2(0.5f, 0.5f);
                mRect.anchoredPosition = new Vector2(-72f, -72f);
                mRect.sizeDelta = new Vector2(96f, 96f);
                if (muteButtonText != null) muteButtonText.gameObject.SetActive(false);
                if (muteButtonImage != null && soundOnSprite != null)
                {
                    muteButtonImage.sprite = soundOnSprite;
                    muteButtonImage.preserveAspect = true;
                    muteButtonImage.color = Color.white;
                }
                EnsureHoverScale(muteButton.gameObject, 1.12f);
            }

            if (exitButton != null)
            {
                exitButton.transform.SetAsLastSibling();
                var eRect = exitButton.GetComponent<RectTransform>();
                eRect.anchorMin = new Vector2(1f, 0f);
                eRect.anchorMax = new Vector2(1f, 0f);
                eRect.pivot = new Vector2(0.5f, 0.5f);
                eRect.anchoredPosition = new Vector2(-106f, 42f);
                eRect.sizeDelta = new Vector2(196f, 76f);
                var eTxt = exitButton.GetComponentInChildren<Text>(true);
                if (eTxt != null) eTxt.gameObject.SetActive(false);
                if (exitButtonImage != null && exitArtSprite != null)
                {
                    exitButtonImage.sprite = exitArtSprite;
                    exitButtonImage.preserveAspect = true;
                    exitButtonImage.color = Color.white;
                }
                EnsureHoverScale(exitButton.gameObject, 1.10f);
            }
        }

        private static void CreateFullScreenLayer(string name, Transform parent, int siblingIndex, Sprite sprite, bool preserveAspect)
        {
            if (sprite == null || parent == null) return;
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            obj.transform.SetSiblingIndex(siblingIndex);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var img = obj.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
        }

        private static void SetupLayeredModeButton(
            Button btn,
            Image baseImg,
            Vector2 anchoredPos,
            Vector2 size,
            Sprite backSprite,
            Sprite midSprite,
            Sprite frontSprite,
            Sprite textSprite)
        {
            if (btn == null) return;
            btn.transform.SetAsLastSibling();

            var rect = btn.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var legacyTxt = btn.GetComponentInChildren<Text>(true);
            if (legacyTxt != null) legacyTxt.gameObject.SetActive(false);

            if (baseImg != null)
            {
                baseImg.sprite = backSprite != null ? backSprite : frontSprite;
                baseImg.type = Image.Type.Simple;
                baseImg.preserveAspect = true;
                baseImg.color = Color.white;
            }

            AddButtonChildLayer(btn.transform, "MidLayer", midSprite, Vector2.zero, Vector2.zero);
            AddButtonChildLayer(btn.transform, "FrontLayer", frontSprite, Vector2.zero, Vector2.zero);
            AddButtonChildLayer(btn.transform, "TextLayer", textSprite, new Vector2(90f, 38f), new Vector2(-60f, -38f));

            EnsureHoverScale(btn.gameObject, 1.09f);
        }

        private static void AddButtonChildLayer(Transform parent, string name, Sprite sprite, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (sprite == null || parent == null) return;
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var img = obj.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static void EnsureHoverScale(GameObject target, float hoverScale, Sprite starSprite = null)
        {
            var scaler = target.GetComponent<MainMenuButtonHoverScale>() ?? target.AddComponent<MainMenuButtonHoverScale>();
            scaler.SetHoverScale(hoverScale);
            if (starSprite != null) scaler.SetStarSprite(starSprite);
        }

        private static void ApplyButtonStyle(Image img, Sprite customSprite, Color fallbackColor)
        {
            if (img == null) return;
            if (customSprite != null)
            {
                img.sprite = customSprite;
                img.type = customSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            else
            {
                img.color = fallbackColor;
            }
        }

        private void WireButtons()
        {
            if (storyButton != null)
            {
                storyButton.onClick.RemoveAllListeners();
                storyButton.onClick.AddListener(() => onStoryClicked?.Invoke());
            }

            if (endlessButton != null)
            {
                endlessButton.onClick.RemoveAllListeners();
                endlessButton.onClick.AddListener(() => onEndlessClicked?.Invoke());
            }

            if (playButton != null && playButton != storyButton)
            {
                playButton.onClick.RemoveAllListeners();
                playButton.onClick.AddListener(() => onPlayClicked?.Invoke());
            }

            if (muteButton != null)
            {
                muteButton.onClick.RemoveAllListeners();
                muteButton.onClick.AddListener(() => onMuteToggled?.Invoke());
            }

            if (exitButton != null)
            {
                exitButton.onClick.RemoveAllListeners();
                exitButton.onClick.AddListener(() => onExitClicked?.Invoke());
            }
        }
    }

    public sealed class MainMenuButtonHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private float hoverScale = 1.09f;
        [SerializeField] private Sprite starSprite;
        private bool _isHovered;
        private GameObject _hoverStarObj;

        public void SetHoverScale(float scale) => hoverScale = scale;
        public void SetStarSprite(Sprite sprite) => starSprite = sprite;

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            SetStarVisible(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            SetStarVisible(false);
        }

        private void OnDisable()
        {
            _isHovered = false;
            transform.localScale = Vector3.one;
            SetStarVisible(false);
        }

        private void SetStarVisible(bool visible)
        {
            if (starSprite == null) return;
            if (_hoverStarObj == null && visible)
            {
                _hoverStarObj = new GameObject("HoverStar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _hoverStarObj.transform.SetParent(transform, false);
                var rect = _hoverStarObj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(28f, -24f);
                rect.sizeDelta = new Vector2(56f, 56f);
                var img = _hoverStarObj.GetComponent<Image>();
                img.sprite = starSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            if (_hoverStarObj != null) _hoverStarObj.SetActive(visible);
        }

        private void Update()
        {
            Vector3 target = _isHovered ? Vector3.one * hoverScale : Vector3.one;
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        }
    }
}
