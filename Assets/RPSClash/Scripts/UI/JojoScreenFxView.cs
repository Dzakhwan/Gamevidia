using System.Collections;
using System.Collections.Generic;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Non-interactive JoJo-style screen FX layer: manga radial speedlines, bizarre color-shift impact flashes
    /// and floating menacing glyphs (ゴゴゴ / ドドド). Builds its own child graphics at runtime and only reacts
    /// to battle event channels, so it never blocks input or touches gameplay state.
    /// </summary>
    public sealed class JojoScreenFxView : MonoBehaviour
    {
        private const int GlyphPoolSize = 8;
        private const float SteppedFps = 18f;

        private static readonly string MenacingText = "ゴ ゴ ゴ";
        private static readonly string DododoText = "ド ド ド";
        private static readonly string ZukyuunText = "ズキュウゥン!!";

        private static readonly Color[] BizarrePalette =
        {
            new Color(1f, 0.16f, 0.78f, 1f),   // electric magenta
            new Color(0.20f, 0.95f, 1f, 1f),   // sharp cyan
            new Color(0.62f, 0.26f, 1f, 1f),   // violet
            new Color(1f, 0.86f, 0.18f, 1f)    // gold
        };

        private static readonly Vector2[] GlyphZones =
        {
            new Vector2(-760f, 300f), new Vector2(-640f, -40f), new Vector2(-820f, -300f),
            new Vector2(760f, 320f), new Vector2(660f, 40f), new Vector2(820f, -280f),
            new Vector2(-260f, 400f), new Vector2(300f, 410f), new Vector2(0f, -360f),
            new Vector2(-420f, 180f), new Vector2(440f, -160f)
        };

        [Header("Event Channels")]
        [SerializeField] private ReactionCinematicEventChannelSO onReactionCinematicChannel;
        [SerializeField] private AttackRevealEventChannelSO onAttackRevealChannel;
        [SerializeField] private ClashCinematicEventChannelSO onClashCinematicChannel;
        [SerializeField] private GameEventChannelSO onHideOverlaysChannel;

        [Header("Glyph Font (optional)")]
        [SerializeField] private Font glyphFont;

        private Image _speedlines;
        private Image _flash;
        private readonly List<Text> _glyphs = new List<Text>();
        private readonly List<Coroutine> _glyphRoutines = new List<Coroutine>();
        private Coroutine _speedlineRoutine;
        private Coroutine _flashRoutine;
        private bool _built;

        private void Awake()
        {
            EnsureBuilt();
            ClearAll();
        }

        private void OnEnable()
        {
            if (onReactionCinematicChannel != null)
            {
                onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReaction);
                onReactionCinematicChannel.OnEventRaised.AddListener(HandleReaction);
            }
            if (onAttackRevealChannel != null)
            {
                onAttackRevealChannel.OnEventRaised.RemoveListener(HandleReveal);
                onAttackRevealChannel.OnEventRaised.AddListener(HandleReveal);
            }
            if (onClashCinematicChannel != null)
            {
                onClashCinematicChannel.OnEventRaised.RemoveListener(HandleClashCinematic);
                onClashCinematicChannel.OnEventRaised.AddListener(HandleClashCinematic);
            }
            if (onHideOverlaysChannel != null)
            {
                onHideOverlaysChannel.OnEventRaised.RemoveListener(ClearAll);
                onHideOverlaysChannel.OnEventRaised.AddListener(ClearAll);
            }
        }

        private void OnDisable()
        {
            if (onReactionCinematicChannel != null) onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReaction);
            if (onAttackRevealChannel != null) onAttackRevealChannel.OnEventRaised.RemoveListener(HandleReveal);
            if (onClashCinematicChannel != null) onClashCinematicChannel.OnEventRaised.RemoveListener(HandleClashCinematic);
            if (onHideOverlaysChannel != null) onHideOverlaysChannel.OnEventRaised.RemoveListener(ClearAll);
        }

        private void HandleReaction(ReactionCinematicPayload payload)
        {
            float dur = Mathf.Max(0.3f, payload.Duration);
            switch (payload.Phase)
            {
                case ReactionCinematicPhase.SemanticAction:
                    PlaySpeedlines(dur, new Color(1f, 1f, 1f, 0.55f), 1.15f);
                    PlayFlash(new[] { new Color(1f, 1f, 1f, 0.35f) }, 0.10f);
                    PlayGlyphs(DododoText, 4, dur + 0.2f);
                    break;

                case ReactionCinematicPhase.OutcomeReaction:
                    if (payload.Outcome == MatchOutcome.PlayerWin || payload.Outcome == MatchOutcome.AIWin || payload.GuardTriggered)
                    {
                        PlaySpeedlines(dur, new Color(0.10f, 0.04f, 0.14f, 0.70f), 1.05f);
                        PlayFlash(new[]
                        {
                            new Color(1f, 1f, 1f, 0.85f),
                            WithAlpha(BizarrePalette[0], 0.60f),
                            WithAlpha(BizarrePalette[1], 0.45f)
                        }, 0.16f);
                        PlayGlyphs(payload.GuardTriggered ? MenacingText : ZukyuunText, 2, dur);
                        PlayGlyphs(DododoText, 4, dur);
                    }
                    else
                    {
                        PlaySpeedlines(dur * 0.7f, new Color(1f, 1f, 1f, 0.40f), 1.1f);
                        PlayFlash(new[] { WithAlpha(BizarrePalette[3], 0.40f) }, 0.12f);
                        PlayGlyphs(MenacingText, 4, dur);
                    }
                    break;

                case ReactionCinematicPhase.WinnerZoom:
                    PlaySpeedlines(dur, new Color(1f, 1f, 1f, 0.50f), 0.95f);
                    PlayGlyphs(MenacingText, 5, dur + 0.3f);
                    break;

                case ReactionCinematicPhase.WinnerLaugh:
                    PlayFlash(new[] { WithAlpha(BizarrePalette[2], 0.40f) }, 0.12f);
                    PlayGlyphs(MenacingText, 6, dur);
                    break;

                case ReactionCinematicPhase.Reset:
                    ClearAll();
                    break;
            }
        }

        private void HandleReveal(AttackRevealPayload payload)
        {
            PlaySpeedlines(0.45f, new Color(1f, 1f, 1f, 0.45f), 1.2f);
            Color accent = payload.Outcome == MatchOutcome.Clash ? BizarrePalette[3]
                : payload.Outcome == MatchOutcome.PlayerWin ? BizarrePalette[1]
                : BizarrePalette[0];
            PlayFlash(new[] { new Color(1f, 1f, 1f, 0.55f), WithAlpha(accent, 0.40f) }, 0.12f);
        }

        private void HandleClashCinematic(ClashCinematicPayload payload)
        {
            float dur = Mathf.Max(0.6f, payload.Duration);
            PlaySpeedlines(dur, new Color(1f, 1f, 1f, 0.35f), 1.0f);
            PlayGlyphs(MenacingText, 6, dur);
        }

        public void ClearAll()
        {
            EnsureBuilt();
            if (_speedlineRoutine != null) { StopCoroutine(_speedlineRoutine); _speedlineRoutine = null; }
            if (_flashRoutine != null) { StopCoroutine(_flashRoutine); _flashRoutine = null; }
            for (int i = 0; i < _glyphRoutines.Count; i++)
            {
                if (_glyphRoutines[i] != null) StopCoroutine(_glyphRoutines[i]);
            }
            _glyphRoutines.Clear();

            if (_speedlines != null) _speedlines.gameObject.SetActive(false);
            if (_flash != null) _flash.gameObject.SetActive(false);
            foreach (Text g in _glyphs)
            {
                if (g != null) g.gameObject.SetActive(false);
            }
        }

        public void PlaySpeedlines(float duration, Color tint, float baseScale)
        {
            EnsureBuilt();
            if (!isActiveAndEnabled || _speedlines == null) return;
            if (_speedlineRoutine != null) StopCoroutine(_speedlineRoutine);
            _speedlineRoutine = StartCoroutine(SpeedlineRoutine(duration, tint, baseScale));
        }

        public void PlayFlash(Color[] sequence, float stepDuration)
        {
            EnsureBuilt();
            if (!isActiveAndEnabled || _flash == null || sequence == null || sequence.Length == 0) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashRoutine(sequence, stepDuration));
        }

        public void PlayGlyphs(string text, int count, float duration)
        {
            EnsureBuilt();
            if (!isActiveAndEnabled) return;
            _glyphRoutines.RemoveAll(r => r == null);

            int spawned = 0;
            int zoneOffset = Random.Range(0, GlyphZones.Length);
            for (int i = 0; i < _glyphs.Count && spawned < count; i++)
            {
                Text glyph = _glyphs[i];
                if (glyph == null || glyph.gameObject.activeSelf) continue;
                Vector2 zone = GlyphZones[(zoneOffset + spawned * 3) % GlyphZones.Length];
                float delay = spawned * 0.06f;
                _glyphRoutines.Add(StartCoroutine(GlyphRoutine(glyph, text, zone, delay, duration)));
                spawned++;
            }
        }

        private IEnumerator SpeedlineRoutine(float duration, Color tint, float baseScale)
        {
            _speedlines.gameObject.SetActive(true);
            RectTransform rt = _speedlines.rectTransform;
            float elapsed = 0f;
            float stepTimer = 0f;
            float fadeIn = 0.06f;
            float fadeOut = Mathf.Min(0.18f, duration * 0.4f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                stepTimer += Time.deltaTime;

                if (stepTimer >= 1f / SteppedFps)
                {
                    stepTimer = 0f;
                    rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                    float s = baseScale * Random.Range(0.96f, 1.08f);
                    rt.localScale = new Vector3(s, s, 1f);
                }

                float a = tint.a;
                if (elapsed < fadeIn) a *= elapsed / fadeIn;
                else if (elapsed > duration - fadeOut) a *= Mathf.Clamp01((duration - elapsed) / fadeOut);
                _speedlines.color = new Color(tint.r, tint.g, tint.b, a);
                yield return null;
            }

            _speedlines.gameObject.SetActive(false);
            _speedlineRoutine = null;
        }

        private IEnumerator FlashRoutine(Color[] sequence, float stepDuration)
        {
            _flash.gameObject.SetActive(true);
            for (int i = 0; i < sequence.Length; i++)
            {
                Color c = sequence[i];
                float elapsed = 0f;
                while (elapsed < stepDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / stepDuration);
                    float a = i == sequence.Length - 1 ? Mathf.Lerp(c.a, 0f, t) : c.a;
                    _flash.color = new Color(c.r, c.g, c.b, a);
                    yield return null;
                }
            }

            _flash.color = new Color(1f, 1f, 1f, 0f);
            _flash.gameObject.SetActive(false);
            _flashRoutine = null;
        }

        private IEnumerator GlyphRoutine(Text glyph, string text, Vector2 zone, float delay, float duration)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            RectTransform rt = glyph.rectTransform;
            glyph.text = text;
            Color baseColor = Random.value > 0.5f ? BizarrePalette[0] : BizarrePalette[2];
            glyph.color = baseColor;
            glyph.gameObject.SetActive(true);

            Vector2 start = zone + Random.insideUnitCircle * 60f;
            float tilt = Random.Range(-14f, 14f);
            float targetScale = Random.Range(0.85f, 1.25f);
            float elapsed = 0f;
            float total = Mathf.Max(0.35f, duration);

            while (elapsed < total)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / total);

                float pop = elapsed < 0.12f
                    ? Mathf.Lerp(0f, targetScale * 1.35f, elapsed / 0.12f)
                    : Mathf.Lerp(targetScale * 1.35f, targetScale, Mathf.Clamp01((elapsed - 0.12f) / 0.12f));
                float throb = 1f + Mathf.Sin(elapsed * 22f) * 0.05f;
                rt.localScale = new Vector3(pop * throb, pop * throb, 1f);

                Vector2 jitter = Random.insideUnitCircle * 6f;
                rt.anchoredPosition = start + new Vector2(0f, t * 40f) + jitter;
                rt.localRotation = Quaternion.Euler(0f, 0f, tilt + Random.Range(-2.5f, 2.5f));

                float alpha = t > 0.75f ? Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f) : 1f;
                glyph.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
                yield return null;
            }

            glyph.gameObject.SetActive(false);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            RectTransform root = transform as RectTransform;
            if (root != null)
            {
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.offsetMin = Vector2.zero;
                root.offsetMax = Vector2.zero;
            }

            _speedlines = CreateImage("JojoSpeedlines", UiFontHelper.GetRadialSpeedlinesSprite());
            RectTransform sRt = _speedlines.rectTransform;
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(2400f, 2400f);
            _speedlines.preserveAspect = true;

            _flash = CreateImage("JojoImpactFlash", UiFontHelper.GetSolidSprite());
            RectTransform fRt = _flash.rectTransform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            Font font = glyphFont;
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 92);
            }
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            for (int i = 0; i < GlyphPoolSize; i++)
            {
                var go = new GameObject($"JojoGlyph_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                go.transform.SetParent(transform, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(560f, 150f);

                var txt = go.GetComponent<Text>();
                txt.font = font;
                txt.fontSize = 92;
                txt.fontStyle = FontStyle.BoldAndItalic;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;

                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0.04f, 0.02f, 0.06f, 1f);
                outline.effectDistance = new Vector2(4f, -4f);
                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = new Color(1f, 0.92f, 0.30f, 0.9f);
                shadow.effectDistance = new Vector2(7f, -6f);

                go.SetActive(false);
                _glyphs.Add(txt);
            }
        }

        private Image CreateImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(transform, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            go.SetActive(false);
            return img;
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
