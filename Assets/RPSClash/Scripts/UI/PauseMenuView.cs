using RPSClash.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// JoJo-inspired Pause overlay ("TIME STOPPED!") toggled via Escape or the top-left pause button.
    /// Freezes Time.timeScale while open and animates using unscaled time so speedlines and glyphs stay alive.
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        [Header("Scene & Flow")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [SerializeField] private GameFlowController gameFlow;

        [Header("References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private RectTransform panelRect;
        [SerializeField] private Image speedlinesImage;
        [SerializeField] private Image panelBgImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text subtitleText;
        [SerializeField] private Text menacingText;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button hudPauseButton;

        public bool IsPaused { get; private set; }

        private float _animTimer;
        private float _stepTimer;

        private void Awake()
        {
            EnsureBuilt();
            WireButtons();
            SetPausedImmediate(false);
        }

        private void OnDisable()
        {
            if (IsPaused)
            {
                Time.timeScale = 1f;
                IsPaused = false;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                TogglePause();
            }

            if (!IsPaused) return;

            _animTimer += Time.unscaledDeltaTime;
            _stepTimer += Time.unscaledDeltaTime;

            if (speedlinesImage != null && _stepTimer >= 1f / 14f)
            {
                _stepTimer = 0f;
                speedlinesImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }

            if (menacingText != null)
            {
                float s = 1f + Mathf.Sin(_animTimer * 8f) * 0.06f;
                menacingText.rectTransform.localScale = new Vector3(s, s, 1f);
                menacingText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -8f + Mathf.Sin(_animTimer * 12f) * 2.5f);
            }
        }

        public void TogglePause()
        {
            SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            EnsureBuilt();
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;

            if (visualRoot != null)
            {
                visualRoot.SetActive(paused);
            }

            if (paused && panelRect != null)
            {
                _animTimer = 0f;
                panelRect.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
                panelRect.localScale = Vector3.one;
            }
        }

        private void SetPausedImmediate(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (visualRoot != null) visualRoot.SetActive(paused);
        }

        public void BindHudPauseButton(Button button)
        {
            hudPauseButton = button;
            if (hudPauseButton != null)
            {
                hudPauseButton.onClick.RemoveListener(TogglePause);
                hudPauseButton.onClick.AddListener(TogglePause);
            }
        }

        private void ResumeGame()
        {
            SetPaused(false);
        }

        private void RestartRun()
        {
            SetPaused(false);
            if (gameFlow != null)
            {
                gameFlow.StartTournament(gameFlow.TournamentState != null
                    ? gameFlow.TournamentState.ActiveGameMode
                    : GameModeSelection.SelectedMode);
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        private void ReturnToMainMenu()
        {
            SetPaused(false);
            if (gameFlow != null)
            {
                gameFlow.EnterMainMenu();
            }
            else
            {
                SceneManager.LoadScene(mainMenuSceneName);
            }
        }

        private void WireButtons()
        {
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveAllListeners();
                resumeButton.onClick.AddListener(ResumeGame);
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(RestartRun);
            }

            if (mainMenuButton != null)
            {
                mainMenuButton.onClick.RemoveAllListeners();
                mainMenuButton.onClick.AddListener(ReturnToMainMenu);
            }

            BindHudPauseButton(hudPauseButton);
        }

        private void EnsureBuilt()
        {
            if (visualRoot != null) return;

            var rootRt = transform as RectTransform;
            if (rootRt != null)
            {
                rootRt.anchorMin = Vector2.zero;
                rootRt.anchorMax = Vector2.one;
                rootRt.offsetMin = Vector2.zero;
                rootRt.offsetMax = Vector2.zero;
            }

            Font uiFont = UiFontHelper.GetCustomFont();
            Font jpFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 64) ?? uiFont;

            visualRoot = new GameObject("VisualRoot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            visualRoot.transform.SetParent(transform, false);
            var vrRt = visualRoot.GetComponent<RectTransform>();
            vrRt.anchorMin = Vector2.zero;
            vrRt.anchorMax = Vector2.one;
            vrRt.offsetMin = Vector2.zero;
            vrRt.offsetMax = Vector2.zero;
            var vrDim = visualRoot.GetComponent<Image>();
            vrDim.color = new Color(0.05f, 0.02f, 0.09f, 0.78f);

            var speedObj = new GameObject("PauseSpeedlines", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            speedObj.transform.SetParent(visualRoot.transform, false);
            var sRt = speedObj.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(2400f, 2400f);
            speedlinesImage = speedObj.GetComponent<Image>();
            speedlinesImage.sprite = UiFontHelper.GetRadialSpeedlinesSprite();
            speedlinesImage.color = new Color(0.66f, 0.28f, 1f, 0.24f);
            speedlinesImage.preserveAspect = true;
            speedlinesImage.raycastTarget = false;

            var panelObj = new GameObject("PausePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObj.transform.SetParent(visualRoot.transform, false);
            panelRect = panelObj.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.30f, 0.20f);
            panelRect.anchorMax = new Vector2(0.70f, 0.80f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panelBgImage = panelObj.GetComponent<Image>();
            Sprite royalBlue = UiFontHelper.GetRoyalBluePanelSprite();
            panelBgImage.sprite = royalBlue;
            panelBgImage.type = royalBlue != null && royalBlue.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            panelBgImage.color = Color.white;

            titleText = CreateText(panelObj.transform, "Title", "TIME STOPPED!!", uiFont, 48,
                new Color(1f, 0.86f, 0.18f, 1f), new Vector2(0.08f, 0.76f), new Vector2(0.92f, 0.92f));
            AddJojoTextFx(titleText, new Color(0.65f, 0.14f, 0.85f, 1f));

            subtitleText = CreateText(panelObj.transform, "Subtitle", "PAUSED  ·  [ESC TO RESUME]", uiFont, 22,
                new Color(0.76f, 0.94f, 1f, 1f), new Vector2(0.08f, 0.65f), new Vector2(0.92f, 0.76f));
            AddJojoTextFx(subtitleText, new Color(0.05f, 0.05f, 0.08f, 1f));

            menacingText = CreateText(panelObj.transform, "MenacingGlyph", "ゴ ゴ ゴ", jpFont, 54,
                new Color(1f, 0.22f, 0.78f, 1f), new Vector2(0.66f, 0.78f), new Vector2(1.04f, 1.02f));
            AddJojoTextFx(menacingText, new Color(1f, 0.90f, 0.25f, 1f));

            resumeButton = CreateJojoButton(panelObj.transform, "ResumeBtn", "RESUME", uiFont,
                new Color(0.14f, 0.72f, 0.43f, 1f), new Vector2(0.20f, 0.46f), new Vector2(0.80f, 0.60f));
            restartButton = CreateJojoButton(panelObj.transform, "RestartBtn", "RESTART RUN", uiFont,
                new Color(0.98f, 0.80f, 0.18f, 1f), new Vector2(0.20f, 0.28f), new Vector2(0.80f, 0.42f));
            mainMenuButton = CreateJojoButton(panelObj.transform, "MainMenuBtn", "MAIN MENU", uiFont,
                new Color(0.96f, 0.30f, 0.62f, 1f), new Vector2(0.20f, 0.10f), new Vector2(0.80f, 0.24f));
            UiFontHelper.StyleMainMenuButton(resumeButton, new Color(0.14f, 0.72f, 0.43f, 1f));
            UiFontHelper.StyleMainMenuButton(restartButton, new Color(0.98f, 0.80f, 0.18f, 1f));
            UiFontHelper.StyleMainMenuButton(mainMenuButton, new Color(0.96f, 0.30f, 0.62f, 1f));
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int size, Color color, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.BoldAndItalic;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.text = content;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateJojoButton(Transform parent, string name, string label, Font font, Color bgColor, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.sprite = UiFontHelper.GetJojoHudPlateSprite();
            img.color = bgColor;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            Text lbl = CreateText(go.transform, "Label", label, font, 26, Color.white, Vector2.zero, Vector2.one);
            AddJojoTextFx(lbl, new Color(0.05f, 0.04f, 0.08f, 1f));
            return btn;
        }

        private static void AddJojoTextFx(Text txt, Color shadowColor)
        {
            if (txt == null) return;
            var ol = txt.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.04f, 0.02f, 0.06f, 1f);
            ol.effectDistance = new Vector2(3f, -3f);
            var sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = shadowColor;
            sh.effectDistance = new Vector2(5f, -4f);
        }
    }
}
