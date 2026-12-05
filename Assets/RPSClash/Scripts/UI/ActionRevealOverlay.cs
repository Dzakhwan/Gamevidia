using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Displays the diagonal action reveal: Player card slides from bottom-left and AI card slides from top-right.
    /// Keeps root GameObject active so event listeners remain subscribed, toggling <see cref="visualRoot"/> instead.
    /// </summary>
    public sealed class ActionRevealOverlay : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private AttackRevealEventChannelSO onAttackRevealChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;
        [SerializeField] private GameEventChannelSO onHideRevealOverlayChannel;

        [Header("Visual References")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private RectTransform playerCardRect;
        [SerializeField] private Text playerCardTitleText;
        [SerializeField] private Image playerCardBg;

        [SerializeField] private RectTransform aiCardRect;
        [SerializeField] private Text aiCardTitleText;
        [SerializeField] private Image aiCardBg;

        [SerializeField] private Text bannerText;

        [Header("Hand Visuals")]
        [SerializeField] private ActionVisualSetSO actionVisualSet;
        [SerializeField] private Image playerHandIconImage;
        [SerializeField] private Image aiHandIconImage;

        private Coroutine _animRoutine;

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        public void ShowReveal(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            MatchOutcome outcome,
            bool isReversed = false)
        {
            SetVisualActive(true);

            if (playerCardTitleText != null)
            {
                playerCardTitleText.text = $"PLAYER\n{playerAction.ToString().ToUpperInvariant()}\nLv.{playerLevel}";
            }

            if (aiCardTitleText != null)
            {
                aiCardTitleText.text = $"OPPONENT\n{aiAction.ToString().ToUpperInvariant()}\nLv.{aiLevel}";
            }

            if (playerCardBg != null)
            {
                playerCardBg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                playerCardBg.type = Image.Type.Simple;
                playerCardBg.color = GetActionColor(playerAction);
            }
            if (aiCardBg != null)
            {
                aiCardBg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                aiCardBg.type = Image.Type.Simple;
                aiCardBg.color = GetActionColor(aiAction);
            }
            EnsureTextFx(playerCardTitleText, new Color(0.04f, 0.02f, 0.06f, 1f));
            EnsureTextFx(aiCardTitleText, new Color(0.04f, 0.02f, 0.06f, 1f));
            EnsureTextFx(bannerText, new Color(0.24f, 0.06f, 0.36f, 0.95f));
            ApplyHandIcon(playerHandIconImage, playerAction, playerLevel);
            ApplyHandIcon(aiHandIconImage, aiAction, aiLevel);

            if (bannerText != null)
            {
                if (outcome == MatchOutcome.Clash)
                {
                    bannerText.text = playerLevel == aiLevel
                        ? "SAME LEVEL! CLASH!!"
                        : $"LEVEL CLASH! Lv.{playerLevel} vs Lv.{aiLevel}";
                    bannerText.color = new Color(1f, 0.85f, 0.25f, 1f);
                }
                else if (outcome == MatchOutcome.PlayerWin)
                {
                    bannerText.text = isReversed ? "REVERSED! YOU WIN!" : "COUNTER HIT! YOU WIN!";
                    bannerText.color = new Color(0.36f, 0.92f, 0.55f, 1f);
                }
                else
                {
                    bannerText.text = isReversed ? "REVERSED! AI WINS!" : "COUNTERED! AI WINS!";
                    bannerText.color = new Color(0.96f, 0.36f, 0.36f, 1f);
                }
            }

            if (_animRoutine != null) StopCoroutine(_animRoutine);
            if (gameObject.activeInHierarchy)
            {
                _animRoutine = StartCoroutine(SlideInRoutine());
            }
        }

        public void Hide()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            SetVisualActive(false);
        }

        private void SetVisualActive(bool active)
        {
            GameObject target = visualRoot != null ? visualRoot : gameObject;
            target.SetActive(active);
        }

        private void SubscribeChannels()
        {
            if (onAttackRevealChannel != null)
            {
                onAttackRevealChannel.OnEventRaised.RemoveListener(HandleAttackReveal);
                onAttackRevealChannel.OnEventRaised.AddListener(HandleAttackReveal);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
                onHideOverlaysChannel.OnEventRaised.AddListener(Hide);
            }

            if (onHideRevealOverlayChannel != null)
            {
                onHideRevealOverlayChannel.OnEventRaised.RemoveListener(Hide);
                onHideRevealOverlayChannel.OnEventRaised.AddListener(Hide);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onAttackRevealChannel != null)
            {
                onAttackRevealChannel.OnEventRaised.RemoveListener(HandleAttackReveal);
            }

            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(Hide);
            }

            if (onHideRevealOverlayChannel != null)
            {
                onHideRevealOverlayChannel.OnEventRaised.RemoveListener(Hide);
            }
        }

        private void HandleAttackReveal(AttackRevealPayload payload)
        {
            if (payload.ActionVisualSet != null)
            {
                actionVisualSet = payload.ActionVisualSet;
            }

            ShowReveal(
                payload.PlayerAction,
                payload.PlayerLevel,
                payload.AiAction,
                payload.AiLevel,
                payload.Outcome,
                payload.IsReversed);
        }

        private void ApplyHandIcon(Image iconImg, ActionType action, int level)
        {
            if (iconImg == null) return;
            Sprite sprite = actionVisualSet != null ? actionVisualSet.GetSprite(action, level) : null;
            iconImg.sprite = sprite;
            iconImg.type = Image.Type.Simple;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.gameObject.SetActive(sprite != null);
        }

        private IEnumerator SlideInRoutine()
        {
            Vector2 pStart = new Vector2(-640f, -240f);
            Vector2 pEnd = new Vector2(-200f, -24f);
            Vector2 aStart = new Vector2(640f, 240f);
            Vector2 aEnd = new Vector2(200f, 24f);
            RectTransform bannerRect = bannerText != null ? bannerText.rectTransform : null;

            const float slamDuration = 0.20f;
            float elapsed = 0f;
            while (elapsed < slamDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / slamDuration);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float scale = Mathf.Lerp(1.34f, 1f, ease);

                if (playerCardRect != null)
                {
                    playerCardRect.anchoredPosition = Vector2.Lerp(pStart, pEnd, ease);
                    playerCardRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-26f, -6f, ease));
                    playerCardRect.localScale = Vector3.one * scale;
                }
                if (aiCardRect != null)
                {
                    aiCardRect.anchoredPosition = Vector2.Lerp(aStart, aEnd, ease);
                    aiCardRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(26f, 6f, ease));
                    aiCardRect.localScale = Vector3.one * scale;
                }
                if (bannerRect != null)
                {
                    bannerRect.localScale = Vector3.one * Mathf.Lerp(1.65f, 1f, ease);
                }
                yield return null;
            }

            // Chaotic JoJo impact vibration while visible
            float hold = 0f;
            while (hold < 1.2f)
            {
                hold += Time.deltaTime;
                float damper = hold < 0.22f ? 14f : 4.5f;
                if (playerCardRect != null)
                {
                    playerCardRect.anchoredPosition = pEnd + Random.insideUnitCircle * damper;
                    playerCardRect.localRotation = Quaternion.Euler(0f, 0f, -6f + Mathf.Sin(hold * 26f) * 2f);
                    playerCardRect.localScale = Vector3.one * (1f + Mathf.Sin(hold * 18f) * 0.03f);
                }
                if (aiCardRect != null)
                {
                    aiCardRect.anchoredPosition = aEnd + Random.insideUnitCircle * damper;
                    aiCardRect.localRotation = Quaternion.Euler(0f, 0f, 6f - Mathf.Sin(hold * 26f) * 2f);
                    aiCardRect.localScale = Vector3.one * (1f + Mathf.Cos(hold * 18f) * 0.03f);
                }
                if (bannerRect != null)
                {
                    float bPulse = 1f + Mathf.Abs(Mathf.Sin(hold * 20f)) * 0.08f;
                    bannerRect.localScale = Vector3.one * bPulse;
                    bannerRect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-1.8f, 1.8f));
                }
                yield return null;
            }
        }

        private static void EnsureTextFx(Text txt, Color shadowColor)
        {
            if (txt == null) return;
            txt.fontStyle = FontStyle.BoldAndItalic;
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

        private static Color GetActionColor(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => new Color(0.68f, 0.26f, 0.22f, 0.96f),
                ActionType.Paper => new Color(0.20f, 0.48f, 0.78f, 0.96f),
                ActionType.Scissors => new Color(0.76f, 0.54f, 0.16f, 0.96f),
                _ => new Color(0.2f, 0.2f, 0.25f, 0.96f)
            };
        }
    }
}
