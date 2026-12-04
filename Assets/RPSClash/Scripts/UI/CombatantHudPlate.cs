using System.Collections;
using System.Collections.Generic;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Minimalist JoJo-style status plate used for Enemy (top-left) and Player (right).
    /// Shows only the character name and a segmented HP bar; plays a chaotic shake/flash when HP drops.
    /// Legacy text fields (subtitle, HP value, action levels, upgrades) stay serialized but are hidden.
    /// </summary>
    public sealed class CombatantHudPlate : MonoBehaviour
    {
        [Header("Text Elements")]
        [SerializeField] private Text nameText;
        [SerializeField] private Text subtitleText;
        [SerializeField] private Text hpValueText;
        [SerializeField] private Text actionLevelsText;
        [SerializeField] private Text upgradesText;

        [Header("HP Bar")]
        [SerializeField] private Transform hpSegmentsContainer;
        [SerializeField] private Image plateBackground;

        private static readonly Color EmptySegmentColor = new Color(0.10f, 0.08f, 0.14f, 1f);

        private readonly List<Image> _hpSegments = new List<Image>();
        private int _maxHp;
        private int _currentHp = -1;
        private Color _accentColor = Color.white;
        private Coroutine _damageRoutine;
        private RectTransform _rect;
        private Vector2 _restPos;
        private bool _restCaptured;

        public int CurrentHp => _currentHp;

        private void Awake()
        {
            HideLegacyElements();
            CaptureRest();
        }

        public void SetupCombatant(
            string displayName,
            string subtitle,
            int maxHp,
            int currentHp,
            ActionSet actions,
            ClashModifiers modifiers,
            Color accentColor)
        {
            _maxHp = Mathf.Max(1, maxHp);
            _accentColor = accentColor;
            HideLegacyElements();
            CaptureRest();
            StopDamageRoutine();

            if (nameText != null)
            {
                nameText.text = (displayName ?? string.Empty).ToUpperInvariant();
                nameText.fontStyle = FontStyle.BoldAndItalic;
                nameText.color = Color.white;
                EnsureTextEffects(nameText, accentColor);
            }

            if (plateBackground != null)
            {
                Sprite plate = UiFontHelper.GetJojoHudPlateSprite();
                if (plate != null)
                {
                    plateBackground.sprite = plate;
                    plateBackground.type = Image.Type.Simple;
                    plateBackground.preserveAspect = false;
                }
                plateBackground.color = Color.Lerp(new Color(0.09f, 0.07f, 0.13f, 0.95f), accentColor, 0.18f);
            }

            RebuildHpSegments(_maxHp);
            _currentHp = -1;
            UpdateHp(currentHp);
        }

        public void UpdateHp(int currentHp)
        {
            int clamped = Mathf.Clamp(currentHp, 0, _maxHp);
            bool tookDamage = _currentHp >= 0 && clamped < _currentHp;
            _currentHp = clamped;

            ApplySegmentColors(clamped, null);

            if (tookDamage && isActiveAndEnabled)
            {
                StopDamageRoutine();
                _damageRoutine = StartCoroutine(DamageShakeRoutine(clamped));
            }
        }

        /// <summary>Kept for API compatibility; action levels and upgrades are no longer displayed.</summary>
        public void UpdateActionAndUpgrades(ActionSet actions, ClashModifiers modifiers)
        {
            HideLegacyElements();
        }

        private void HideLegacyElements()
        {
            SetHidden(subtitleText);
            SetHidden(hpValueText);
            SetHidden(actionLevelsText);
            SetHidden(upgradesText);
        }

        private static void SetHidden(Text t)
        {
            if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }

        private void CaptureRest()
        {
            if (_restCaptured) return;
            _rect = transform as RectTransform;
            if (_rect == null) return;
            _restPos = _rect.anchoredPosition;
            _restCaptured = true;
        }

        private void StopDamageRoutine()
        {
            if (_damageRoutine != null)
            {
                StopCoroutine(_damageRoutine);
                _damageRoutine = null;
            }
            if (_rect != null && _restCaptured)
            {
                _rect.anchoredPosition = _restPos;
                _rect.localRotation = Quaternion.identity;
                _rect.localScale = Vector3.one;
            }
        }

        private Color ActiveSegmentColor(int hp)
        {
            float ratio = _maxHp > 0 ? (float)hp / _maxHp : 0f;
            if (ratio > 0.55f) return new Color(0.26f, 0.92f, 0.52f, 1f);
            if (ratio > 0.28f) return new Color(1f, 0.80f, 0.16f, 1f);
            return new Color(1f, 0.24f, 0.36f, 1f);
        }

        private void ApplySegmentColors(int hp, Color? flashOverride)
        {
            Color active = flashOverride ?? ActiveSegmentColor(hp);
            for (int i = 0; i < _hpSegments.Count; i++)
            {
                if (_hpSegments[i] == null) continue;
                _hpSegments[i].color = i < hp ? active : EmptySegmentColor;
            }
        }

        private IEnumerator DamageShakeRoutine(int hp)
        {
            const float duration = 0.55f;
            float elapsed = 0f;
            Color[] strobe =
            {
                Color.white,
                new Color(1f, 0.20f, 0.70f, 1f),
                new Color(0.30f, 0.95f, 1f, 1f),
                new Color(1f, 0.25f, 0.25f, 1f)
            };

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float damper = 1f - Mathf.Clamp01(elapsed / duration);

                if (_rect != null && _restCaptured)
                {
                    _rect.anchoredPosition = _restPos + Random.insideUnitCircle * (22f * damper);
                    _rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-5f, 5f) * damper);
                    float s = 1f + 0.08f * damper;
                    _rect.localScale = new Vector3(s, s, 1f);
                }

                int strobeIndex = (int)(elapsed * 24f) % strobe.Length;
                ApplySegmentColors(hp, damper > 0.25f ? strobe[strobeIndex] : (Color?)null);
                if (plateBackground != null && damper > 0.4f)
                {
                    plateBackground.color = Color.Lerp(new Color(0.09f, 0.07f, 0.13f, 0.95f), strobe[strobeIndex], 0.35f * damper);
                }

                if (hp < _hpSegments.Count && _hpSegments[hp] != null)
                {
                    _hpSegments[hp].color = Color.Lerp(EmptySegmentColor, Color.white, damper);
                }

                yield return null;
            }

            if (plateBackground != null)
            {
                plateBackground.color = Color.Lerp(new Color(0.09f, 0.07f, 0.13f, 0.95f), _accentColor, 0.18f);
            }
            ApplySegmentColors(hp, null);
            if (_rect != null && _restCaptured)
            {
                _rect.anchoredPosition = _restPos;
                _rect.localRotation = Quaternion.identity;
                _rect.localScale = Vector3.one;
            }
            _damageRoutine = null;
        }

        private static void EnsureTextEffects(Text text, Color accent)
        {
            var outline = text.GetComponent<Outline>();
            if (outline == null) outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.03f, 0.06f, 1f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            Shadow shadow = null;
            foreach (Shadow s in text.GetComponents<Shadow>())
            {
                if (!(s is Outline)) { shadow = s; break; }
            }
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(accent.r, accent.g, accent.b, 0.85f);
            shadow.effectDistance = new Vector2(5f, -4f);
        }

        private void RebuildHpSegments(int count)
        {
            if (hpSegmentsContainer == null)
            {
                return;
            }

            for (int i = hpSegmentsContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = hpSegmentsContainer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            _hpSegments.Clear();

            for (int i = 0; i < count; i++)
            {
                var segObj = new GameObject($"HpSeg_{i}", typeof(RectTransform), typeof(Image));
                segObj.transform.SetParent(hpSegmentsContainer, false);
                var img = segObj.GetComponent<Image>();
                img.sprite = UiFontHelper.GetSolidSprite();
                img.raycastTarget = false;
                img.color = new Color(0.26f, 0.92f, 0.52f, 1f);
                _hpSegments.Add(img);
            }
        }
    }
}
