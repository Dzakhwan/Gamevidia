using UnityEngine;

namespace RPSClash.UI
{
    /// <summary>
    /// Safely provides a built-in Unity font without requiring TextMeshPro Essentials import,
    /// plus procedural sprites for Pokemon-style oval platforms and clean UI frames.
    /// </summary>
    public static class UiFontHelper
    {
        private static Font _cachedFont;
        private static Sprite _ovalSprite;
        private static Sprite _roundedRectSprite;
        private static Sprite _solidSprite;
        private static Sprite _circleSprite;
        private static Sprite _webtoonLeftFillSprite;
        private static Sprite _webtoonLeftBorderSprite;
        private static Sprite _webtoonRightFillSprite;
        private static Sprite _webtoonRightBorderSprite;

        public static Font GetDefaultFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_cachedFont == null)
            {
                _cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            return _cachedFont;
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

        public static Sprite GetOvalSprite()
        {
            if (_ovalSprite != null) return _ovalSprite;

            const int w = 128;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            float rx = w * 0.5f;
            float ry = h * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - rx) / (rx - 2f);
                    float dy = (y + 0.5f - ry) / (ry - 2f);
                    float dist = (dx * dx) + (dy * dy);

                    if (dist <= 1f)
                    {
                        float alpha = dist > 0.88f ? Mathf.InverseLerp(1f, 0.88f, dist) : 1f;
                        float shade = dist > 0.72f ? 0.72f : 1f;
                        tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }

            tex.Apply();
            _ovalSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _ovalSprite;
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
    }
}
