using RPSClash.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.World
{
    /// <summary>
    /// Builds the 2D battle world: sky/ground backdrop, the two platforms, both characters with their
    /// overhead callout canvases, and the shared laugh-bubble canvas. Positions mirror the old 1920x1080
    /// canvas layout at 100 pixels per unit, so the screen-space HUD still lines up.
    /// </summary>
    public static class BattleWorldFactory
    {
        public const float CameraOrthographicSize = 5.4f;
        public const float PlayerArtHeight = 3.2f;
        public const float PlaceholderHeight = 2.1f;

        private const int SkyOrder = -100;
        private const int GroundOrder = -90;
        private const int PlatformOrder = -50;
        private const int EnemyOrder = 0;
        private const int PlayerOrder = 10;
        private const int EnemyOverheadOrder = 20;
        private const int PlayerOverheadOrder = 30;
        private const int CalloutOrder = 100;

        private static readonly Vector2 EnemySpot = new Vector2(4.99f, 1.73f);
        private static readonly Vector2 PlayerSpot = new Vector2(-5.38f, -0.76f);

        /// <summary>Sprites to build with. Shape sprites must be assets when building in the Editor so they serialize.</summary>
        public sealed class Art
        {
            public Sprite Square;
            public Sprite Circle;
            public Sprite[] PlayerIdle;
            public Sprite PlayerWin;
            public Sprite PlayerHit;
            public Sprite PlayerDefeated;

            public bool HasPlayerArt => PlayerIdle != null && PlayerIdle.Length > 0;

            /// <summary>Procedural shapes, no character art: for the runtime fallback build.</summary>
            public static Art RuntimeDefaults() => new Art
            {
                Square = UiFontHelper.GetSolidSprite(),
                Circle = UiFontHelper.GetOvalSprite()
            };
        }

        public static void ConfigureCamera(Camera camera)
        {
            if (camera == null) return;
            camera.orthographic = true;
            camera.orthographicSize = CameraOrthographicSize;
            Vector3 p = camera.transform.position;
            camera.transform.position = new Vector3(p.x, p.y, -10f);
        }

        public static BattleStageView Build(Transform environmentRoot, Transform arenaRoot, Transform charactersRoot, Camera camera, Art art)
        {
            art ??= Art.RuntimeDefaults();
            ConfigureCamera(camera);

            // Horizon at 60% of the screen height (y = 1.08), extended well past the view for zoom and wide aspects.
            CreateQuad("SkyBackdrop", environmentRoot, art.Square, new Vector2(0f, 5.04f), new Vector2(40f, 7.92f), new Color(0.56f, 0.76f, 0.90f, 1f), SkyOrder);
            CreateQuad("GroundBackdrop", environmentRoot, art.Square, new Vector2(0f, -3.96f), new Vector2(40f, 10.08f), new Color(0.28f, 0.54f, 0.36f, 1f), GroundOrder);

            SpriteRenderer enemyPlatform = CreateQuad("EnemyPlatform", arenaRoot, art.Circle, EnemySpot, new Vector2(3.5f, 0.98f), new Color(0.22f, 0.32f, 0.28f, 0.95f), PlatformOrder);
            SpriteRenderer playerPlatform = CreateQuad("PlayerPlatform", arenaRoot, art.Circle, PlayerSpot, new Vector2(4.0f, 1.1f), new Color(0.20f, 0.30f, 0.40f, 0.95f), PlatformOrder);

            CharacterView enemy = CreateCharacter(
                "EnemyCharacter", charactersRoot, EnemySpot, art.Square, PlaceholderHeight, EnemyOrder, EnemyOverheadOrder,
                new Color(0.84f, 0.23f, 0.19f, 0.96f), "ROCK!", "ROOKIE\n[READY]", badgeBesideHead: false);

            // The enemy HUD plate covers the space above the player's head, so the player's badge sits beside it.
            float playerHeight = art.HasPlayerArt ? PlayerArtHeight : PlaceholderHeight;
            CharacterView player = CreateCharacter(
                "PlayerCharacter", charactersRoot, PlayerSpot, art.Square, playerHeight, PlayerOrder, PlayerOverheadOrder,
                new Color(0.12f, 0.49f, 0.88f, 0.96f), "PAPER!", art.HasPlayerArt ? string.Empty : "PLAYER\n[READY]", badgeBesideHead: true);
            if (art.HasPlayerArt)
            {
                player.BindPoseSprites(art.PlayerIdle, art.PlayerWin, art.PlayerHit, art.PlayerDefeated);
            }

            Canvas callouts = CreateWorldCanvas("CalloutCanvas", arenaRoot, new Vector2(1920f, 1080f), new Vector2(0.5f, 0.5f), Vector3.zero, CalloutOrder);
            GameObject laugh = CreateImage("LaughBubble", callouts.transform, new Color(1f, 0.95f, 0.80f, 0.98f), new Vector2(190f, 78f));
            Text laughTxt = CreateText("Label", laugh.transform, "HA! HA! HA!", 22, new Color(0.14f, 0.14f, 0.18f, 1f), Vector2.zero);
            Stretch(laughTxt.rectTransform);
            laugh.SetActive(false);

            var stage = arenaRoot.gameObject.GetComponent<BattleStageView>();
            if (stage == null) stage = arenaRoot.gameObject.AddComponent<BattleStageView>();
            stage.BindWorld(
                camera,
                player,
                enemy,
                playerPlatform,
                enemyPlatform,
                laugh,
                laugh.GetComponent<RectTransform>(),
                laugh.GetComponent<Image>(),
                laughTxt);
            return stage;
        }

        private static CharacterView CreateCharacter(
            string name,
            Transform parent,
            Vector2 spot,
            Sprite placeholder,
            float height,
            int bodyOrder,
            int overheadOrder,
            Color badgeColor,
            string badgeLabel,
            string nameLabel,
            bool badgeBesideHead)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(spot.x, spot.y, 0f);

            var bodyObj = new GameObject("Body", typeof(SpriteRenderer));
            bodyObj.transform.SetParent(root.transform, false);
            var body = bodyObj.GetComponent<SpriteRenderer>();
            body.sprite = placeholder;
            body.sortingOrder = bodyOrder;

            // Overhead canvas: pivot at the feet, 100 canvas pixels per world unit.
            float heightPx = height * 100f;
            Canvas overhead = CreateWorldCanvas("Overhead", root.transform, new Vector2(400f, heightPx + 140f), new Vector2(0.5f, 0f), Vector3.zero, overheadOrder);

            Text label = CreateText("NameLabel", overhead.transform, nameLabel, 26, Color.white, new Vector2(260f, 120f));
            Anchor(label.rectTransform, new Vector2(0f, heightPx * 0.5f));

            GameObject badge = CreateImage("ReactionBadge", overhead.transform, badgeColor, new Vector2(170f, 44f));
            Anchor(badge.GetComponent<RectTransform>(), badgeBesideHead ? PlayerBadgeOffset(heightPx) : new Vector2(0f, heightPx + 40f));
            Text badgeTxt = CreateText("Label", badge.transform, badgeLabel, 20, Color.white, Vector2.zero);
            Stretch(badgeTxt.rectTransform);
            badge.SetActive(false);

            var view = root.AddComponent<CharacterView>();
            view.BindReferences(body, height, placeholder, label, badge, badge.GetComponent<Image>(), badgeTxt);
            view.SetLabel(nameLabel);
            return view;
        }

        public static Vector2 PlayerBadgeOffset(float heightPx) => new Vector2(140f, heightPx * 0.72f);

        private static SpriteRenderer CreateQuad(string name, Transform parent, Sprite sprite, Vector2 center, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            if (sprite != null)
            {
                Vector3 bounds = sprite.bounds.size;
                go.transform.localScale = new Vector3(size.x / Mathf.Max(0.0001f, bounds.x), size.y / Mathf.Max(0.0001f, bounds.y), 1f);
            }
            return sr;
        }

        private static Canvas CreateWorldCanvas(string name, Transform parent, Vector2 sizePx, Vector2 pivot, Vector3 localPosition, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = sortingOrder;
            var rect = go.GetComponent<RectTransform>();
            rect.pivot = pivot;
            rect.sizeDelta = sizePx;
            rect.localPosition = localPosition;
            rect.localScale = Vector3.one * 0.01f;
            return canvas;
        }

        private static GameObject CreateImage(string name, Transform parent, Color color, Vector2 sizePx)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            go.GetComponent<RectTransform>().sizeDelta = sizePx;
            return go;
        }

        private static Text CreateText(string name, Transform parent, string content, int size, Color color, Vector2 sizePx)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = UiFontHelper.GetDefaultFont();
            txt.text = content;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            go.GetComponent<RectTransform>().sizeDelta = sizePx;
            return txt;
        }

        private static void Anchor(RectTransform rect, Vector2 fromBottomCenter)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = fromBottomCenter;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
