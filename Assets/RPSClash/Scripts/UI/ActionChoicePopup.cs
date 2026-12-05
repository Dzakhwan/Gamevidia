using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Rock/Paper/Scissors picker for Wildcard &amp; Lockdown. Opens on an action-choice request and
    /// answers with a picked / cancelled intent. Keeps its root active and toggles <see cref="visualRoot"/>
    /// so channel subscriptions survive while hidden.
    /// </summary>
    public sealed class ActionChoicePopup : MonoBehaviour
    {
        private const string DefaultTitle = "CHOOSE AN ACTION";

        [Header("Requests")]
        [SerializeField] private ActionChoiceRequestEventChannelSO onActionChoiceRequestedChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private HudVisibilityEventChannelSO onHudVisibilityChannel;

        [Header("Intents")]
        [SerializeField] private ActionSelectedEventChannelSO onActionChoicePickedChannel;
        [SerializeField] private GameEventChannelSO onActionChoiceCancelledChannel;

        [Header("Visual References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private Text titleText;
        [SerializeField] private Button rockButton;
        [SerializeField] private Button paperButton;
        [SerializeField] private Button scissorsButton;
        [SerializeField] private Button cancelButton;

        [Header("Hand Visuals")]
        [SerializeField] private ActionVisualSetSO actionVisualSet;
        [SerializeField] private Image rockIconImage;
        [SerializeField] private Image paperIconImage;
        [SerializeField] private Image scissorsIconImage;

        private Coroutine _popRoutine;
        private bool _jojoStyled;

        public bool IsOpen => visualRoot != null && visualRoot.activeSelf;

        private void Awake()
        {
            WireButtons();
            ApplyActionIcons();
            ApplyJojoStyle();
            Hide();
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void Show(string title)
        {
            ApplyActionIcons();
            ApplyJojoStyle();
            if (titleText != null)
            {
                titleText.text = string.IsNullOrEmpty(title) ? DefaultTitle : title;
            }

            if (visualRoot != null)
            {
                visualRoot.SetActive(true);
            }

            if (_popRoutine != null) StopCoroutine(_popRoutine);
            if (gameObject.activeInHierarchy)
            {
                _popRoutine = StartCoroutine(PopInRoutine());
            }
        }

        public void Hide()
        {
            if (_popRoutine != null)
            {
                StopCoroutine(_popRoutine);
                _popRoutine = null;
            }
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
            }
        }

        private void SubscribeChannels()
        {
            if (onActionChoiceRequestedChannel != null)
            {
                onActionChoiceRequestedChannel.OnEventRaised.RemoveListener(HandleChoiceRequested);
                onActionChoiceRequestedChannel.OnEventRaised.AddListener(HandleChoiceRequested);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
                onHideOverlaysChannel.OnEventRaised.AddListener(Hide);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
                onHudVisibilityChannel.OnEventRaised.AddListener(HandleHudVisibility);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onActionChoiceRequestedChannel != null) onActionChoiceRequestedChannel.OnEventRaised.RemoveListener(HandleChoiceRequested);
            if (onHideOverlaysChannel != null) onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
            if (onHudVisibilityChannel != null) onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
        }

        private void HandleChoiceRequested(ActionChoiceRequestPayload payload)
        {
            Show(payload.Title);
        }

        private void HandleHudVisibility(HudVisibilityPayload payload)
        {
            if (!payload.Visible)
            {
                Hide();
            }
        }

        private void WireButtons()
        {
            Wire(rockButton, () => Pick(ActionType.Rock));
            Wire(paperButton, () => Pick(ActionType.Paper));
            Wire(scissorsButton, () => Pick(ActionType.Scissors));
            Wire(cancelButton, Cancel);
        }

        private static void Wire(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        private void Pick(ActionType action)
        {
            Hide();
            onActionChoicePickedChannel?.Raise(action);
        }

        private void Cancel()
        {
            Hide();
            onActionChoiceCancelledChannel?.Raise();
        }

        private void ApplyActionIcons()
        {
            ApplyActionIcon(rockIconImage, ActionType.Rock);
            ApplyActionIcon(paperIconImage, ActionType.Paper);
            ApplyActionIcon(scissorsIconImage, ActionType.Scissors);
        }

        private void ApplyActionIcon(Image iconImg, ActionType action)
        {
            if (iconImg == null) return;
            Sprite sprite = actionVisualSet != null ? actionVisualSet.GetSprite(action, 1) : null;
            iconImg.sprite = sprite;
            iconImg.type = Image.Type.Simple;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.gameObject.SetActive(sprite != null);
        }

        private void ApplyJojoStyle()
        {
            if (_jojoStyled) return;
            _jojoStyled = true;

            Transform panelTr = visualRoot != null ? visualRoot.transform.Find("ChoicePanel") : null;
            if (panelTr != null)
            {
                Image panelBg = panelTr.GetComponent<Image>();
                if (panelBg != null)
                {
                    panelBg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                    panelBg.type = Image.Type.Simple;
                    panelBg.color = new Color(0.11f, 0.08f, 0.18f, 0.96f);
                }
                panelTr.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            }

            if (titleText != null)
            {
                titleText.fontStyle = FontStyle.BoldAndItalic;
                titleText.color = new Color(1f, 0.88f, 0.22f, 1f);
                EnsureTextFx(titleText, new Color(0.55f, 0.14f, 0.88f, 0.95f));
            }

            StyleButton(rockButton, new Color(0.86f, 0.22f, 0.20f, 1f));
            StyleButton(paperButton, new Color(0.14f, 0.50f, 0.90f, 1f));
            StyleButton(scissorsButton, new Color(0.92f, 0.58f, 0.10f, 1f));
            StyleButton(cancelButton, new Color(0.28f, 0.26f, 0.36f, 1f));
        }

        private static void StyleButton(Button btn, Color bgColor)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = UiFontHelper.GetJojoHudPlateSprite();
                img.type = Image.Type.Simple;
                img.color = bgColor;
            }
            Text lbl = btn.GetComponentInChildren<Text>(true);
            if (lbl != null)
            {
                lbl.fontStyle = FontStyle.BoldAndItalic;
                EnsureTextFx(lbl, new Color(0.04f, 0.02f, 0.06f, 1f));
            }
        }

        private static void EnsureTextFx(Text txt, Color shadowColor)
        {
            if (txt == null) return;
            var ol = txt.GetComponent<Outline>() ?? txt.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.04f, 0.02f, 0.06f, 1f);
            ol.effectDistance = new Vector2(2.5f, -2.5f);
            Shadow sh = null;
            foreach (Shadow s in txt.GetComponents<Shadow>())
            {
                if (!(s is Outline)) { sh = s; break; }
            }
            if (sh == null) sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = shadowColor;
            sh.effectDistance = new Vector2(4f, -3f);
        }

        private IEnumerator PopInRoutine()
        {
            Transform panelTr = visualRoot != null ? visualRoot.transform.Find("ChoicePanel") : null;
            if (panelTr == null) yield break;

            const float dur = 0.16f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float s = Mathf.Lerp(1.24f, 1f, ease);
                panelTr.localScale = new Vector3(s, s, 1f);
                panelTr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-6f, -1.5f, ease));
                yield return null;
            }

            panelTr.localScale = Vector3.one;
            panelTr.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            _popRoutine = null;
        }
    }
}
