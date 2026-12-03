using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.World
{
    public enum CharacterPose
    {
        Idle,
        Win,
        Hit,
        Defeated
    }

    /// <summary>
    /// A battle combatant in 2D world space. The root carries position and motion (lunge, shake, laugh);
    /// the body child carries the sprite, so its scale and pivot offset never fight the animations.
    /// With pose sprites assigned it plays the idle loop and swaps poses; without them it is a tinted
    /// placeholder with a name label.
    /// </summary>
    public sealed class CharacterView : MonoBehaviour
    {
        [Header("Body")]
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private float targetHeight = 3f;

        [Header("Pose Sprites (optional)")]
        [SerializeField] private Sprite[] idleFrames = new Sprite[0];
        [SerializeField] private float idleFramesPerSecond = 6f;
        [SerializeField] private Sprite winSprite;
        [SerializeField] private Sprite hitSprite;
        [SerializeField] private Sprite defeatedSprite;

        [Header("Placeholder")]
        [SerializeField] private Sprite placeholderSprite;
        [SerializeField] private Text label;

        [Header("Reaction Badge (world-space canvas)")]
        [SerializeField] private GameObject reactionBadgeRoot;
        [SerializeField] private Image reactionBadgeBackground;
        [SerializeField] private Text reactionBadgeText;

        private CharacterPose _pose = CharacterPose.Idle;
        private Sprite _overrideSprite;
        private float _idleTimer;
        private float _bodyScale = -1f;
        private Vector3 _basePosition;
        private bool _baseCaptured;

        public bool HasPoseSprites => idleFrames != null && idleFrames.Length > 0;
        public Transform Root => transform;
        public SpriteRenderer Body => body;
        public GameObject ReactionBadgeRoot => reactionBadgeRoot;
        public Image ReactionBadgeBackground => reactionBadgeBackground;
        public Text ReactionBadgeText => reactionBadgeText;
        public Text Label => label;

        public Vector3 BasePosition
        {
            get
            {
                CaptureBase();
                return _basePosition;
            }
        }

        public Color Tint
        {
            get => body != null ? body.color : Color.white;
            set { if (body != null) body.color = value; }
        }

        /// <summary>Top of the body in world space, for placing callouts.</summary>
        public Vector3 HeadPosition => body != null
            ? new Vector3(transform.position.x, body.bounds.max.y, transform.position.z)
            : transform.position;

        public void BindReferences(
            SpriteRenderer bodyRenderer,
            float height,
            Sprite placeholder,
            Text nameLabel,
            GameObject badgeRoot,
            Image badgeBackground,
            Text badgeText)
        {
            body = bodyRenderer;
            targetHeight = height;
            placeholderSprite = placeholder;
            label = nameLabel;
            reactionBadgeRoot = badgeRoot;
            reactionBadgeBackground = badgeBackground;
            reactionBadgeText = badgeText;
            _bodyScale = -1f;
            ApplyPose();
        }

        public void BindPoseSprites(Sprite[] idle, Sprite win, Sprite hit, Sprite defeated)
        {
            idleFrames = idle ?? new Sprite[0];
            winSprite = win;
            hitSprite = hit;
            defeatedSprite = defeated;
            _bodyScale = -1f;
            ApplyPose();
        }

        private void Awake()
        {
            CaptureBase();
            ApplyPose();
        }

        private void Update()
        {
            if (_overrideSprite != null || _pose != CharacterPose.Idle || !HasPoseSprites || idleFrames.Length < 2) return;

            _idleTimer += Time.deltaTime;
            int frame = (int)(_idleTimer * idleFramesPerSecond) % idleFrames.Length;
            SetBodySprite(idleFrames[frame]);
        }

        public void CaptureBase()
        {
            if (_baseCaptured) return;
            _basePosition = transform.localPosition;
            _baseCaptured = true;
        }

        public void ResetMotion()
        {
            CaptureBase();
            transform.localPosition = _basePosition;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        public void SetPose(CharacterPose pose)
        {
            _pose = pose;
            _overrideSprite = null;
            ApplyPose();
        }

        /// <summary>Shows a specific sprite (e.g. an opponent expression) until the next <see cref="SetPose"/>.</summary>
        public void ShowSprite(Sprite sprite)
        {
            _overrideSprite = sprite;
            ApplyPose();
        }

        public void SetLabel(string text)
        {
            if (label == null) return;
            label.text = text ?? string.Empty;
            label.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        private void ApplyPose()
        {
            if (body == null) return;

            Sprite sprite = _overrideSprite;
            if (sprite == null && HasPoseSprites)
            {
                sprite = _pose switch
                {
                    CharacterPose.Win => winSprite != null ? winSprite : idleFrames[0],
                    CharacterPose.Hit => hitSprite != null ? hitSprite : idleFrames[0],
                    CharacterPose.Defeated => defeatedSprite != null ? defeatedSprite : (hitSprite != null ? hitSprite : idleFrames[0]),
                    _ => idleFrames[0]
                };
            }

            SetBodySprite(sprite != null ? sprite : placeholderSprite);
        }

        private void SetBodySprite(Sprite sprite)
        {
            if (body == null || sprite == null) return;
            body.sprite = sprite;

            // Pose art shares one pixel scale; the placeholder is fitted on its own.
            float scale = sprite == placeholderSprite || !HasPoseSprites
                ? targetHeight / Mathf.Max(0.01f, sprite.bounds.size.y)
                : ReferenceScale();
            body.transform.localScale = new Vector3(scale, scale, 1f);
            body.transform.localPosition = new Vector3(0f, -sprite.bounds.min.y * scale, 0f);
        }

        private float ReferenceScale()
        {
            if (_bodyScale > 0f) return _bodyScale;
            Sprite reference = idleFrames[0];
            _bodyScale = targetHeight / Mathf.Max(0.01f, reference.bounds.size.y);
            return _bodyScale;
        }
    }
}
