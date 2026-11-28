using System.Collections;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Displays the diagonal action reveal: Player card slides from bottom-left and AI card slides from top-right.
    /// </summary>
    public sealed class ActionRevealOverlay : MonoBehaviour
    {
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
            Text banner)
        {
            playerCardRect = pRect;
            playerCardTitleText = pTitle;
            playerCardBg = pBg;
            aiCardRect = aRect;
            aiCardTitleText = aTitle;
            aiCardBg = aBg;
            bannerText = banner;
        }

        public void ShowReveal(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            MatchOutcome outcome)
        {
            gameObject.SetActive(true);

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
                    bannerText.text = "SAME LEVEL! CLASH!!";
                    bannerText.color = new Color(1f, 0.85f, 0.25f, 1f);
                }
                else if (outcome == MatchOutcome.PlayerWin)
                {
                    bannerText.text = playerAction == aiAction ? "LEVEL DOMINANCE! YOU WIN!" : "COUNTER HIT! YOU WIN!";
                    bannerText.color = new Color(0.36f, 0.92f, 0.55f, 1f);
                }
                else
                {
                    bannerText.text = playerAction == aiAction ? "OUTLEVELED! AI WINS!" : "COUNTERED! AI WINS!";
                    bannerText.color = new Color(0.96f, 0.36f, 0.36f, 1f);
                }
            }

            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(SlideInRoutine());
        }

        public void Hide()
        {
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            gameObject.SetActive(false);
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
