using System.Collections;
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

        private Coroutine _animRoutine;

        public void BindReferences(
            RectTransform pRect, Text pTitle, Image pBg,
            RectTransform aRect, Text aTitle, Image aBg,
            Text banner,
            GameObject rootVisual = null)
        {
            playerCardRect = pRect;
            playerCardTitleText = pTitle;
            playerCardBg = pBg;
            aiCardRect = aRect;
            aiCardTitleText = aTitle;
            aiCardBg = aBg;
            bannerText = banner;
            if (rootVisual != null) visualRoot = rootVisual;
        }

        public void BindEventChannels(
            AttackRevealEventChannelSO attackRevealChannel,
            GameEventChannelSO hideOverlaysChannel,
            GameEventChannelSO hideRevealOverlayChannel)
        {
            UnsubscribeChannels();

            if (attackRevealChannel != null) onAttackRevealChannel = attackRevealChannel;
            if (hideOverlaysChannel != null) onHideOverlaysChannel = hideOverlaysChannel;
            if (hideRevealOverlayChannel != null) onHideRevealOverlayChannel = hideRevealOverlayChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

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

            if (playerCardBg != null) playerCardBg.color = GetActionColor(playerAction);
            if (aiCardBg != null) aiCardBg.color = GetActionColor(aiAction);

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
            ShowReveal(
                payload.PlayerAction,
                payload.PlayerLevel,
                payload.AiAction,
                payload.AiLevel,
                payload.Outcome,
                payload.IsReversed);
        }

        private IEnumerator SlideInRoutine()
        {
            Vector2 pStart = new Vector2(-420f, -150f);
            Vector2 pEnd = new Vector2(-190f, -20f);
            Vector2 aStart = new Vector2(420f, 150f);
            Vector2 aEnd = new Vector2(190f, 20f);

            const float duration = 0.28f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                if (playerCardRect != null) playerCardRect.anchoredPosition = Vector2.Lerp(pStart, pEnd, t);
                if (aiCardRect != null) aiCardRect.anchoredPosition = Vector2.Lerp(aStart, aEnd, t);
                yield return null;
            }

            if (playerCardRect != null) playerCardRect.anchoredPosition = pEnd;
            if (aiCardRect != null) aiCardRect.anchoredPosition = aEnd;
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
