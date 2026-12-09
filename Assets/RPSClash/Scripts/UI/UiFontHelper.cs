using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Procedural sprites for clean UI frames (rounded rects, circles, webtoon panels) used by the views at runtime.
    /// </summary>
    public static class UiFontHelper
    {
        private static Sprite _roundedRectSprite;
        private static Sprite _solidSprite;
        private static Sprite _circleSprite;
        private static Sprite _webtoonLeftFillSprite;
        private static Sprite _webtoonLeftBorderSprite;
        private static Sprite _webtoonRightFillSprite;
        private static Sprite _webtoonRightBorderSprite;
        private static Sprite _radialSpeedlinesSprite;
        private static Sprite _spikyBurstSprite;
        private static Sprite _jojoHudPlateSprite;
        private static Sprite _mintCyanGradientSprite;
        private static Sprite _upgradeGradientCardSprite;
        private static Sprite _royalBluePanelSprite;
        private static Font _customFont;

        public static void SetCustomFont(Font font)
        {
            if (font != null) _customFont = font;
        }

        public static Font GetCustomFont(Font fallback = null)
        {
            if (_customFont != null) return _customFont;
            if (fallback != null) return fallback;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Manga radial speedlines with an open center; white so it can be tinted.</summary>
        public static Sprite GetRadialSpeedlinesSprite()
        {
            if (_radialSpeedlinesSprite != null) return _radialSpeedlinesSprite;

            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(1987);
            const int lineCount = 120;
            float[] widths = new float[lineCount];
            float[] innerRadii = new float[lineCount];
            for (int i = 0; i < lineCount; i++)
            {
                widths[i] = 0.25f + (float)rng.NextDouble() * 0.75f;
                innerRadii[i] = 0.30f + (float)rng.NextDouble() * 0.30f;
            }

            float c = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle01 = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f;
                    float slot = angle01 * lineCount;
                    int idx = Mathf.FloorToInt(slot) % lineCount;
                    float local = Mathf.Abs(slot - Mathf.Floor(slot) - 0.5f) * 2f;

                    float halfWidthAtR = widths[idx] * Mathf.Clamp01((r - innerRadii[idx]) / 0.9f);
                    float lineAlpha = Mathf.Clamp01((halfWidthAtR - local) * 6f);
                    float radialFade = Mathf.Clamp01((r - innerRadii[idx]) * 3.5f);
                    float a = lineAlpha * radialFade;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            _radialSpeedlinesSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _radialSpeedlinesSprite;
        }

        /// <summary>Spiky comic starburst (white fill) for shout / SFX badges.</summary>
        public static Sprite GetSpikyBurstSprite()
        {
            if (_spikyBurstSprite != null) return _spikyBurstSprite;

            const int size = 256;
            const int spikes = 14;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(777);
            float[] spikeOuter = new float[spikes * 2];
            for (int i = 0; i < spikes * 2; i++)
            {
                spikeOuter[i] = i % 2 == 0
                    ? 0.88f + (float)rng.NextDouble() * 0.10f
                    : 0.56f + (float)rng.NextDouble() * 0.10f;
            }

            float c = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle01 = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f;
                    float slot = angle01 * spikes * 2f;
                    int i0 = Mathf.FloorToInt(slot) % (spikes * 2);
                    int i1 = (i0 + 1) % (spikes * 2);
                    float t = slot - Mathf.Floor(slot);
                    float edge = Mathf.Lerp(spikeOuter[i0], spikeOuter[i1], t);

                    float a = Mathf.Clamp01((edge - r) * c * 0.6f);
                    float ink = Mathf.Clamp01((edge - r) * c * 0.6f - 7f);
                    byte shade = (byte)(Mathf.Lerp(20f, 255f, ink));
                    pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            _spikyBurstSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _spikyBurstSprite;
        }

        /// <summary>Slanted parallelogram HUD plate with a thick ink outline (white interior, tintable).</summary>
        public static Sprite GetJojoHudPlateSprite()
        {
            if (_jojoHudPlateSprite != null) return _jojoHudPlateSprite;

            Sprite fill;
            Sprite border;
            CreateComicQuadSprites(
                new Vector2(0.02f, 0.06f),
                new Vector2(0.90f, 0.06f),
                new Vector2(0.98f, 0.94f),
                new Vector2(0.10f, 0.94f),
                inkThickness: 10f,
                gutterThickness: 0f,
                out fill,
                out border);

            Texture2D fillTex = fill.texture;
            Texture2D borderTex = border.texture;
            var composed = new Texture2D(fillTex.width, fillTex.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color[] f = fillTex.GetPixels();
            Color[] b = borderTex.GetPixels();
            var outPixels = new Color[f.Length];
            for (int i = 0; i < f.Length; i++)
            {
                Color fc = f[i];
                Color bc = b[i];
                float a = Mathf.Max(fc.a, bc.a);
                Color rgb = Color.Lerp(Color.white, new Color(bc.r * 0.25f, bc.g * 0.25f, bc.b * 0.25f), bc.a);
                outPixels[i] = new Color(rgb.r, rgb.g, rgb.b, a);
            }
            composed.SetPixels(outPixels);
            composed.Apply();
            _jojoHudPlateSprite = Sprite.Create(composed, new Rect(0, 0, composed.width, composed.height), new Vector2(0.5f, 0.5f));
            return _jojoHudPlateSprite;
        }

        public static Sprite GetSolidSprite()
        {
            if (_solidSprite != null) return _solidSprite;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var pixels = new Color32[] { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels32(pixels);
            tex.Apply();
            _solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            return _solidSprite;
        }

        public static Sprite GetRoundedRectSprite()
        {
            if (_roundedRectSprite != null) return _roundedRectSprite;

            const int size = 64;
            const int radius = 10;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int cx = Mathf.Clamp(x, radius, size - 1 - radius);
                    int cy = Mathf.Clamp(y, radius, size - 1 - radius);
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    float alpha = Mathf.Clamp01(radius + 0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            _roundedRectSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            return _roundedRectSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((radius - dist) / 1.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _circleSprite;
        }

        public static Sprite GetWebtoonPanelLeftFillSprite()
        {
            EnsureWebtoonLeftSprites();
            return _webtoonLeftFillSprite;
        }

        public static Sprite GetWebtoonPanelLeftBorderSprite()
        {
            EnsureWebtoonLeftSprites();
            return _webtoonLeftBorderSprite;
        }

        public static Sprite GetWebtoonPanelRightFillSprite()
        {
            EnsureWebtoonRightSprites();
            return _webtoonRightFillSprite;
        }

        public static Sprite GetWebtoonPanelRightBorderSprite()
        {
            EnsureWebtoonRightSprites();
            return _webtoonRightBorderSprite;
        }

        private static void EnsureWebtoonLeftSprites()
        {
            if (_webtoonLeftFillSprite != null && _webtoonLeftBorderSprite != null) return;
            CreateComicQuadSprites(
                new Vector2(0.04f, 0.06f),
                new Vector2(0.94f, 0.17f),
                new Vector2(0.96f, 0.96f),
                new Vector2(0.04f, 0.86f),
                inkThickness: 9f,
                gutterThickness: 6f,
                out _webtoonLeftFillSprite,
                out _webtoonLeftBorderSprite);
        }

        private static void EnsureWebtoonRightSprites()
        {
            if (_webtoonRightFillSprite != null && _webtoonRightBorderSprite != null) return;
            CreateComicQuadSprites(
                new Vector2(0.05f, 0.14f),
                new Vector2(0.96f, 0.04f),
                new Vector2(0.96f, 0.89f),
                new Vector2(0.04f, 0.96f),
                inkThickness: 9f,
                gutterThickness: 6f,
                out _webtoonRightFillSprite,
                out _webtoonRightBorderSprite);
        }

        private static void CreateComicQuadSprites(
            Vector2 blNorm,
            Vector2 brNorm,
            Vector2 trNorm,
            Vector2 tlNorm,
            float inkThickness,
            float gutterThickness,
            out Sprite fillSprite,
            out Sprite borderSprite)
        {
            const int w = 256;
            const int h = 320;

            Vector2[] pts =
            {
                new Vector2(blNorm.x * w, blNorm.y * h),
                new Vector2(brNorm.x * w, brNorm.y * h),
                new Vector2(trNorm.x * w, trNorm.y * h),
                new Vector2(tlNorm.x * w, tlNorm.y * h)
            };

            Vector2[] normals = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                Vector2 edge = pts[(i + 1) % 4] - pts[i];
                normals[i] = new Vector2(-edge.y, edge.x).normalized;
            }

            var fillTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var borderTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color inkColor = new Color(0.05f, 0.06f, 0.09f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float minDist = float.MaxValue;
                    for (int i = 0; i < 4; i++)
                    {
                        float d = Vector2.Dot(p - pts[i], normals[i]);
                        if (d < minDist) minDist = d;
                    }

                    if (minDist <= 0f)
                    {
                        fillTex.SetPixel(x, y, Color.clear);
                        borderTex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float outerAlpha = Mathf.Clamp01(minDist / 1.5f);
                    float fillAlpha = Mathf.Clamp01((minDist - (inkThickness + gutterThickness - 1f)) / 1.5f);
                    fillTex.SetPixel(x, y, new Color(1f, 1f, 1f, fillAlpha));

                    float innerCut = 1f - Mathf.Clamp01((minDist - (inkThickness + gutterThickness)) / 1.5f);
                    float borderAlpha = Mathf.Min(outerAlpha, innerCut);
                    float inkToGutter = Mathf.Clamp01((minDist - inkThickness) / 1.2f);
                    Color borderCol = Color.Lerp(inkColor, Color.white, inkToGutter);
                    borderCol.a *= borderAlpha;
                    borderTex.SetPixel(x, y, borderCol);
                }
            }

            fillTex.Apply();
            borderTex.Apply();
            fillSprite = Sprite.Create(fillTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            borderSprite = Sprite.Create(borderTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        public static Sprite GetMintCyanGradientSprite()
        {
            if (_mintCyanGradientSprite != null) return _mintCyanGradientSprite;

            const int w = 256;
            const int h = 96;
            const float radius = 18f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color leftCol = new Color(0.42f, 0.94f, 0.64f, 1f);
            Color rightCol = new Color(0.10f, 0.78f, 0.88f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (w - 1 - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (h - 1 - radius)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > radius)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    float alpha = Mathf.Clamp01((radius - dist) * 1.4f);
                    Color c = Color.Lerp(leftCol, rightCol, x / (float)(w - 1));
                    c.a = alpha;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            _mintCyanGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24f, 24f, 24f, 24f));
            return _mintCyanGradientSprite;
        }

        public static Sprite GetUpgradeCardGradientFrameSprite()
        {
            if (_upgradeGradientCardSprite != null) return _upgradeGradientCardSprite;

            const int w = 240;
            const int h = 320;
            const float radius = 22f;
            const float inkThick = 5f;
            const float borderThick = 16f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

            Color yellow = new Color(0.98f, 0.88f, 0.30f, 1f);
            Color mint = new Color(0.18f, 0.88f, 0.68f, 1f);
            Color ink = new Color(0.08f, 0.08f, 0.12f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (w - 1 - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (h - 1 - radius)));
                    float distFromEdge = radius - Mathf.Sqrt(dx * dx + dy * dy);
                    if (distFromEdge <= 0f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = Mathf.Clamp01(distFromEdge * 1.3f);
                    Color col;
                    if (distFromEdge < inkThick)
                    {
                        col = ink;
                    }
                    else if (distFromEdge < inkThick + borderThick)
                    {
                        float gradT = Mathf.Clamp01((x / (float)(w - 1) + y / (float)(h - 1)) * 0.5f);
                        col = Color.Lerp(yellow, mint, gradT);
                    }
                    else
                    {
                        col = new Color(0.99f, 0.99f, 0.98f, 1f);
                    }
                    col.a *= alpha;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            _upgradeGradientCardSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(36f, 36f, 36f, 36f));
            return _upgradeGradientCardSprite;
        }

        public static Sprite GetRoyalBluePanelSprite()
        {
            if (_royalBluePanelSprite != null) return _royalBluePanelSprite;

            const int w = 256;
            const int h = 256;
            const float radius = 26f;
            const float inkThick = 5f;
            const float whiteThick = 7f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

            Color ink = new Color(0.05f, 0.04f, 0.08f, 1f);
            Color white = new Color(0.98f, 0.99f, 1f, 1f);
            Color royalBlue = new Color(0.04f, 0.24f, 0.62f, 0.98f);
            Color brightBlue = new Color(0.07f, 0.36f, 0.78f, 0.98f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (w - 1 - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (h - 1 - radius)));
                    float distFromEdge = radius - Mathf.Sqrt(dx * dx + dy * dy);
                    if (distFromEdge <= 0f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = Mathf.Clamp01(distFromEdge * 1.3f);
                    Color col;
                    if (distFromEdge < inkThick)
                    {
                        col = ink;
                    }
                    else if (distFromEdge < inkThick + whiteThick)
                    {
                        col = white;
                    }
                    else
                    {
                        float diag = (x + y) / (float)(w + h - 2);
                        col = diag > 0.52f ? brightBlue : royalBlue;
                    }
                    col.a *= alpha;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            _royalBluePanelSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(44f, 44f, 44f, 44f));
            return _royalBluePanelSprite;
        }

        public static void StyleMainMenuButton(Button btn, Color fillColor, float hoverScale = 1.07f)
        {
            if (btn == null) return;

            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                Sprite rounded = GetRoundedRectSprite();
                img.sprite = rounded;
                img.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.color = fillColor;
            }

            Outline ol = btn.GetComponent<Outline>() ?? btn.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.05f, 0.04f, 0.08f, 1f);
            ol.effectDistance = new Vector2(3f, -3f);

            Text lbl = btn.GetComponentInChildren<Text>(true);
            if (lbl != null)
            {
                lbl.font = GetCustomFont(lbl.font);
                lbl.fontStyle = FontStyle.BoldAndItalic;
                lbl.color = Color.white;
                Outline txtOl = lbl.GetComponent<Outline>() ?? lbl.gameObject.AddComponent<Outline>();
                txtOl.effectColor = new Color(0.05f, 0.04f, 0.08f, 1f);
                txtOl.effectDistance = new Vector2(2.5f, -2.5f);
            }

            var scaler = btn.GetComponent<MainMenuButtonHoverScale>() ?? btn.gameObject.AddComponent<MainMenuButtonHoverScale>();
            scaler.SetHoverScale(hoverScale);
        }
    }
}
