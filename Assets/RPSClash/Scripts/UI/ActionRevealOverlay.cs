using System.Collections;
using System.Collections.Generic;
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

        [Header("Reveal Card Art (@2x)")]
        [SerializeField] private Sprite revealRockSprite;
        [SerializeField] private Sprite revealPaperSprite;
        [SerializeField] private Sprite revealScissorsSprite;
        [SerializeField] private Sprite skillGuardSprite;
        [SerializeField] private Sprite skillLockdownSprite;
        [SerializeField] private Sprite skillPeekSprite;
        [SerializeField] private Sprite skillExchangeSprite;

        private Coroutine _animRoutine;
        private Coroutine _peekRoutine;
        private GameObject _skillBadgePanel;
        private Text _skillBadgeText;
        private GameObject _enemySkillBadgePanel;
        private Text _enemySkillBadgeText;
        private GameObject _peekPanel;
        private Text _peekHeaderText;
        private readonly List<(GameObject root, Image bg, Image icon, Text label)> _peekSlots = new List<(GameObject, Image, Image, Text)>();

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
            bool isReversed = false,
            bool guardActive = false,
            ActionType? lockedEnemyAction = null,
            PowerUpType? enemySkillUsed = null)
        {
            HidePeekPreviewImmediate();
            SetVisualActive(true);
            UpdateSkillBadges(guardActive, lockedEnemyAction, isReversed, enemySkillUsed);

            Sprite playerRevealArt = ResolveRevealCardSprite(playerAction);
            Sprite aiRevealArt = ResolveRevealCardSprite(aiAction);

            if (playerCardTitleText != null)
            {
                playerCardTitleText.gameObject.SetActive(playerRevealArt == null);
                playerCardTitleText.text = $"PLAYER\n{playerAction.ToString().ToUpperInvariant()}\nLv.{playerLevel}";
            }

            if (aiCardTitleText != null)
            {
                aiCardTitleText.gameObject.SetActive(aiRevealArt == null);
                aiCardTitleText.text = $"OPPONENT\n{aiAction.ToString().ToUpperInvariant()}\nLv.{aiLevel}";
            }

            if (playerCardBg != null)
            {
                if (playerRevealArt != null)
                {
                    playerCardBg.sprite = playerRevealArt;
                    playerCardBg.type = Image.Type.Simple;
                    playerCardBg.preserveAspect = true;
                    playerCardBg.color = Color.white;
                }
                else
                {
                    playerCardBg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                    playerCardBg.type = Image.Type.Simple;
                    playerCardBg.color = GetActionColor(playerAction);
                }
            }
            if (aiCardBg != null)
            {
                if (aiRevealArt != null)
                {
                    aiCardBg.sprite = aiRevealArt;
                    aiCardBg.type = Image.Type.Simple;
                    aiCardBg.preserveAspect = true;
                    aiCardBg.color = Color.white;
                }
                else
                {
                    aiCardBg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                    aiCardBg.type = Image.Type.Simple;
                    aiCardBg.color = GetActionColor(aiAction);
                }
            }
            EnsureTextFx(playerCardTitleText, new Color(0.04f, 0.02f, 0.06f, 1f));
            EnsureTextFx(aiCardTitleText, new Color(0.04f, 0.02f, 0.06f, 1f));
            EnsureTextFx(bannerText, new Color(0.24f, 0.06f, 0.36f, 0.95f));
            if (playerRevealArt != null && playerHandIconImage != null) playerHandIconImage.gameObject.SetActive(false);
            else ApplyHandIcon(playerHandIconImage, playerAction, playerLevel);
            if (aiRevealArt != null && aiHandIconImage != null) aiHandIconImage.gameObject.SetActive(false);
            else ApplyHandIcon(aiHandIconImage, aiAction, aiLevel);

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
            HidePeekPreviewImmediate();
            if (_skillBadgePanel != null) _skillBadgePanel.SetActive(false);
            if (_enemySkillBadgePanel != null) _enemySkillBadgePanel.SetActive(false);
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

            PeekPreviewNotifier.OnPeekPreviewRequested -= HandlePeekPreviewRequested;
            PeekPreviewNotifier.OnPeekPreviewRequested += HandlePeekPreviewRequested;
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

            PeekPreviewNotifier.OnPeekPreviewRequested -= HandlePeekPreviewRequested;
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
                payload.IsReversed,
                payload.GuardActive,
                payload.LockedEnemyAction,
                payload.EnemySkillUsed);
        }

        private void HandlePeekPreviewRequested(PeekPreviewPayload payload)
        {
            if (payload.ActionVisualSet != null)
            {
                actionVisualSet = payload.ActionVisualSet;
            }

            ShowPeekPreview(payload.EnemyHand, payload.OpponentName, payload.DurationSeconds);
        }

        public void ShowPeekPreview(IReadOnlyList<CardInstance> enemyHand, string opponentName, float durationSeconds = 2.8f)
        {
            EnsurePeekPanel();
            if (_peekPanel == null) return;

            HidePeekPreviewImmediate();
            _peekPanel.SetActive(true);

            string foe = string.IsNullOrWhiteSpace(opponentName) ? "OPPONENT" : opponentName.ToUpperInvariant();
            if (_peekHeaderText != null)
            {
                _peekHeaderText.text = $"PEEK! {foe}'S HAND";
            }

            int count = enemyHand != null ? enemyHand.Count : 0;
            for (int i = 0; i < _peekSlots.Count; i++)
            {
                var slot = _peekSlots[i];
                bool active = i < count && enemyHand[i] != null;
                slot.root.SetActive(active);
                if (!active) continue;

                CardInstance card = enemyHand[i];
                if (slot.bg != null)
                {
                    slot.bg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                    slot.bg.type = Image.Type.Simple;
                    slot.bg.color = GetActionColor(card.BasicAction);
                }
                if (slot.label != null)
                {
                    slot.label.text = card.Title;
                }
                ApplyHandIcon(slot.icon, card.BasicAction, 1);
            }

            if (gameObject.activeInHierarchy)
            {
                _peekRoutine = StartCoroutine(AutoHidePeekRoutine(Mathf.Max(0.5f, durationSeconds)));
            }
        }

        private IEnumerator AutoHidePeekRoutine(float durationSeconds)
        {
            yield return new WaitForSeconds(durationSeconds);
            if (_peekPanel != null) _peekPanel.SetActive(false);
            _peekRoutine = null;
        }

        private void HidePeekPreviewImmediate()
        {
            if (_peekRoutine != null)
            {
                StopCoroutine(_peekRoutine);
                _peekRoutine = null;
            }
            if (_peekPanel != null) _peekPanel.SetActive(false);
        }

        private Sprite ResolveRevealCardSprite(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => revealRockSprite,
                ActionType.Paper => revealPaperSprite,
                ActionType.Scissors => revealScissorsSprite,
                _ => null
            };
        }

        private void UpdateSkillBadges(
            bool guardActive,
            ActionType? lockedEnemyAction,
            bool isReversed,
            PowerUpType? enemySkillUsed)
        {
            var activeSkills = new List<string>(3);
            if (guardActive) activeSkills.Add("GUARD\nNegate Loss");
            if (lockedEnemyAction.HasValue) activeSkills.Add($"LOCKDOWN\nBan {lockedEnemyAction.Value.ToString().ToUpperInvariant()}");
            if (isReversed) activeSkills.Add("REVERSE\nRules Flipped");

            Sprite playerSkillArt = guardActive ? skillGuardSprite : (lockedEnemyAction.HasValue ? skillLockdownSprite : null);
            Transform playerParent = playerCardRect != null
                ? playerCardRect.transform
                : (visualRoot != null ? visualRoot.transform : transform);
            Vector2 playerOffset = playerCardRect != null ? new Vector2(-230f, 0f) : new Vector2(-430f, -24f);
            UpdateSideSkillBadge(
                ref _skillBadgePanel,
                ref _skillBadgeText,
                playerParent,
                playerOffset,
                "PlayerSkillBadge",
                activeSkills.Count > 0 ? $"SKILL\n{string.Join("\n", activeSkills)}" : null,
                playerSkillArt,
                new Color(0.98f, 0.84f, 0.24f, 1f));

            string enemySkillText = enemySkillUsed switch
            {
                PowerUpType.Guard => "ENEMY\nGUARD ON",
                PowerUpType.Lockdown => "ENEMY\nLOCKDOWN",
                PowerUpType.Exchange => "ENEMY\nEXCHANGE",
                PowerUpType.Peek => "ENEMY\nPEEK",
                _ => null
            };
            Sprite enemySkillArt = enemySkillUsed switch
            {
                PowerUpType.Guard => skillGuardSprite,
                PowerUpType.Lockdown => skillLockdownSprite,
                PowerUpType.Peek => skillPeekSprite,
                PowerUpType.Exchange => skillExchangeSprite,
                _ => null
            };
            Transform enemyParent = aiCardRect != null
                ? aiCardRect.transform
                : (visualRoot != null ? visualRoot.transform : transform);
            Vector2 enemyOffset = aiCardRect != null ? new Vector2(230f, 0f) : new Vector2(430f, 24f);
            UpdateSideSkillBadge(
                ref _enemySkillBadgePanel,
                ref _enemySkillBadgeText,
                enemyParent,
                enemyOffset,
                "EnemySkillBadge",
                enemySkillText,
                enemySkillArt,
                new Color(0.96f, 0.34f, 0.56f, 1f));
        }

        private void UpdateSideSkillBadge(
            ref GameObject panel,
            ref Text label,
            Transform parent,
            Vector2 offset,
            string badgeName,
            string fallbackText,
            Sprite skillArt,
            Color accentColor)
        {
            if (string.IsNullOrEmpty(fallbackText))
            {
                if (panel != null) panel.SetActive(false);
                return;
            }

            if (panel == null)
            {
                var panelObj = new GameObject(badgeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                panelObj.transform.SetParent(parent, false);

                var rect = panelObj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = offset;
                rect.sizeDelta = new Vector2(180f, 150f);

                var createdBg = panelObj.GetComponent<Image>();
                createdBg.raycastTarget = false;

                var createdOl = panelObj.AddComponent<Outline>();
                createdOl.effectColor = accentColor;
                createdOl.effectDistance = new Vector2(3f, -3f);

                var txtObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                txtObj.transform.SetParent(panelObj.transform, false);
                var txtRect = txtObj.GetComponent<RectTransform>();
                txtRect.anchorMin = Vector2.zero;
                txtRect.anchorMax = Vector2.one;
                txtRect.offsetMin = new Vector2(12f, 10f);
                txtRect.offsetMax = new Vector2(-12f, -10f);

                var txt = txtObj.GetComponent<Text>();
                txt.font = ResolveOverlayFont();
                txt.fontSize = 22;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = accentColor;
                txt.raycastTarget = false;
                EnsureTextFx(txt, new Color(0.04f, 0.02f, 0.06f, 1f));

                panel = panelObj;
                label = txt;
            }

            panel.SetActive(true);
            var bg = panel.GetComponent<Image>();
            var ol = panel.GetComponent<Outline>();
            if (skillArt != null && bg != null)
            {
                bg.sprite = skillArt;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.color = Color.white;
                if (ol != null) ol.enabled = false;
                if (label != null) label.gameObject.SetActive(false);
            }
            else
            {
                if (bg != null)
                {
                    bg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                    bg.type = Image.Type.Simple;
                    bg.color = new Color(0.14f, 0.06f, 0.24f, 0.96f);
                }
                if (ol != null) ol.enabled = true;
                if (label != null)
                {
                    label.gameObject.SetActive(true);
                    label.text = fallbackText;
                }
            }
        }

        private void EnsurePeekPanel()
        {
            if (_peekPanel != null) return;

            var panelObj = new GameObject("PeekPreviewPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObj.transform.SetParent(transform, false);

            var rect = panelObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 36f);
            rect.sizeDelta = new Vector2(760f, 236f);

            var bg = panelObj.GetComponent<Image>();
            bg.sprite = UiFontHelper.GetJojoHudPlateSprite();
            bg.type = Image.Type.Simple;
            bg.color = new Color(0.08f, 0.07f, 0.16f, 0.95f);
            bg.raycastTarget = false;

            var ol = panelObj.AddComponent<Outline>();
            ol.effectColor = new Color(0.32f, 0.86f, 1f, 1f);
            ol.effectDistance = new Vector2(3f, -3f);

            var headerObj = new GameObject("Header", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            headerObj.transform.SetParent(panelObj.transform, false);
            var hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -12f);
            hRect.sizeDelta = new Vector2(0f, 40f);

            var hTxt = headerObj.GetComponent<Text>();
            hTxt.font = ResolveOverlayFont();
            hTxt.fontSize = 26;
            hTxt.alignment = TextAnchor.MiddleCenter;
            hTxt.color = new Color(0.42f, 0.92f, 1f, 1f);
            hTxt.raycastTarget = false;
            EnsureTextFx(hTxt, new Color(0.04f, 0.02f, 0.06f, 1f));

            var rowObj = new GameObject("CardsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowObj.transform.SetParent(panelObj.transform, false);
            var rowRect = rowObj.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 0f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.offsetMin = new Vector2(24f, 18f);
            rowRect.offsetMax = new Vector2(-24f, -58f);

            var hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _peekSlots.Clear();
            for (int i = 0; i < 5; i++)
            {
                var cardObj = new GameObject($"PeekCard_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                cardObj.transform.SetParent(rowObj.transform, false);
                var cRect = cardObj.GetComponent<RectTransform>();
                cRect.sizeDelta = new Vector2(124f, 146f);

                var cBg = cardObj.GetComponent<Image>();
                cBg.raycastTarget = false;
                var cOl = cardObj.AddComponent<Outline>();
                cOl.effectColor = new Color(0.05f, 0.03f, 0.08f, 1f);
                cOl.effectDistance = new Vector2(2f, -2f);

                var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(cardObj.transform, false);
                var iRect = iconObj.GetComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0.5f, 0.62f);
                iRect.anchorMax = new Vector2(0.5f, 0.62f);
                iRect.sizeDelta = new Vector2(72f, 72f);
                var iImg = iconObj.GetComponent<Image>();
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;

                var lblObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                lblObj.transform.SetParent(cardObj.transform, false);
                var lRect = lblObj.GetComponent<RectTransform>();
                lRect.anchorMin = new Vector2(0f, 0f);
                lRect.anchorMax = new Vector2(1f, 0.32f);
                lRect.offsetMin = new Vector2(6f, 6f);
                lRect.offsetMax = new Vector2(-6f, -2f);
                var lTxt = lblObj.GetComponent<Text>();
                lTxt.font = ResolveOverlayFont();
                lTxt.fontSize = 18;
                lTxt.alignment = TextAnchor.MiddleCenter;
                lTxt.color = Color.white;
                lTxt.raycastTarget = false;
                EnsureTextFx(lTxt, new Color(0.04f, 0.02f, 0.06f, 1f));

                _peekSlots.Add((cardObj, cBg, iImg, lTxt));
            }

            _peekPanel = panelObj;
            _peekHeaderText = hTxt;
            _peekPanel.SetActive(false);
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

        private Font ResolveOverlayFont()
        {
            if (bannerText != null && bannerText.font != null) return bannerText.font;
            if (playerCardTitleText != null && playerCardTitleText.font != null) return playerCardTitleText.font;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
