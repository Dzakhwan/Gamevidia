using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.UI;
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
        [SerializeField] private Animator bodyAnimator;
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
        [SerializeField] private Image reactionBadgeIcon;

        [Header("Emot Bubble (world-space canvas)")]
        [SerializeField] private GameObject emotBubbleRoot;
        [SerializeField] private Image emotBubbleBackground;
        [SerializeField] private Image emotBubbleIcon;

        private static readonly int PoseHash = Animator.StringToHash("Pose");
        private static readonly int ActionStateHash = Animator.StringToHash("ActionState");

        private CharacterPose _pose = CharacterPose.Idle;
        private int _actionState; // 0=None, 1=Rock, 2=Paper, 3=Scissors
        private Sprite _overrideSprite;
        private Sprite[] _overrideFrames;
        private float _overrideFps = 8f;
        private float _overrideTimer;
        private float _idleTimer;
        private float _bodyScale = -1f;
        private Sprite _lastSyncedSprite;
        private Vector3 _basePosition;
        private bool _baseCaptured;

        // Stand / Afterimage ghost trail state
        private readonly SpriteRenderer[] _ghosts = new SpriteRenderer[2];
        private readonly Vector3[] _historyPos = new Vector3[6];
        private readonly Quaternion[] _historyRot = new Quaternion[6];
        private readonly Vector3[] _historyScale = new Vector3[6];
        private readonly Sprite[] _historySprite = new Sprite[6];
        private int _historyHead;
        private float _trailSampleTimer;
        private bool _trailActive;
        private Color _trailColor = new Color(0.20f, 0.95f, 1f, 1f);

        public Animator BodyAnimator => bodyAnimator;
        public bool HasAnimatorController => bodyAnimator != null && bodyAnimator.runtimeAnimatorController != null;
        public bool HasPoseSprites => HasAnimatorController || (idleFrames != null && idleFrames.Length > 0);
        public Transform Root => transform;
        public SpriteRenderer Body => body;
        public GameObject ReactionBadgeRoot => reactionBadgeRoot;
        public Image ReactionBadgeBackground => reactionBadgeBackground;
        public Text ReactionBadgeText => reactionBadgeText;
        public Image ReactionBadgeIcon => reactionBadgeIcon;
        public GameObject EmotBubbleRoot => emotBubbleRoot;
        public Image EmotBubbleBackground => emotBubbleBackground;
        public Image EmotBubbleIcon => emotBubbleIcon;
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

        private void Awake()
        {
            if (bodyAnimator == null && body != null)
            {
                bodyAnimator = body.GetComponent<Animator>();
            }

            CaptureBase();
            ApplyPose();
            HideEmot();
        }

        private void Update()
        {
            if (HasAnimatorController && bodyAnimator.enabled && _overrideSprite == null && _overrideFrames == null)
            {
                return;
            }

            if (_overrideFrames != null && _overrideFrames.Length > 0)
            {
                _overrideTimer += Time.deltaTime;
                int actionFrame = (int)(_overrideTimer * _overrideFps) % _overrideFrames.Length;
                SetBodySprite(_overrideFrames[actionFrame]);
                return;
            }

            if (_overrideSprite != null || _pose != CharacterPose.Idle || !HasPoseSprites || idleFrames == null || idleFrames.Length < 2) return;

            _idleTimer += Time.deltaTime;
            int frame = (int)(_idleTimer * idleFramesPerSecond) % idleFrames.Length;
            SetBodySprite(idleFrames[frame]);
        }

        private void LateUpdate()
        {
            if (body != null && body.sprite != null && body.sprite != _lastSyncedSprite)
            {
                SyncBodyTransformToSprite(body.sprite);
            }

            UpdateAfterimageTrail();
        }

        private void OnDisable()
        {
            SetTrailActive(false, Color.clear);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ghosts.Length; i++)
            {
                if (_ghosts[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ghosts[i].gameObject);
                    else DestroyImmediate(_ghosts[i].gameObject);
                }
            }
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
            SetTrailActive(false, Color.clear);
        }

        /// <summary>Enables or disables the JoJo Stand/afterimage ghost trail behind the character body.</summary>
        public void SetTrailActive(bool active, Color auraColor)
        {
            _trailActive = active;
            if (!active || body == null)
            {
                for (int i = 0; i < _ghosts.Length; i++)
                {
                    if (_ghosts[i] != null && _ghosts[i].gameObject.activeSelf)
                    {
                        _ghosts[i].gameObject.SetActive(false);
                    }
                }
                return;
            }

            _trailColor = auraColor;
            EnsureGhostsCreated();
            _trailSampleTimer = 0f;
            _historyHead = 0;

            Vector3 p = body.transform.position;
            Quaternion r = body.transform.rotation;
            Vector3 s = body.transform.lossyScale;
            Sprite sp = body.sprite;
            for (int i = 0; i < _historyPos.Length; i++)
            {
                _historyPos[i] = p;
                _historyRot[i] = r;
                _historyScale[i] = s;
                _historySprite[i] = sp;
            }

            for (int i = 0; i < _ghosts.Length; i++)
            {
                if (_ghosts[i] != null)
                {
                    _ghosts[i].gameObject.SetActive(true);
                }
            }
        }

        private void EnsureGhostsCreated()
        {
            if (body == null) return;
            Transform container = transform.parent != null ? transform.parent : transform;
            for (int i = 0; i < _ghosts.Length; i++)
            {
                if (_ghosts[i] != null) continue;
                var go = new GameObject($"{gameObject.name}_StandGhost_{i}", typeof(SpriteRenderer));
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(container, true);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sortingLayerID = body.sortingLayerID;
                sr.sortingOrder = body.sortingOrder - (i + 1);
                go.SetActive(false);
                _ghosts[i] = sr;
            }
        }

        private void UpdateAfterimageTrail()
        {
            if (!_trailActive || body == null || body.sprite == null) return;

            _trailSampleTimer += Time.deltaTime;
            if (_trailSampleTimer >= 0.028f)
            {
                _trailSampleTimer = 0f;
                _historyHead = (_historyHead + 1) % _historyPos.Length;
                _historyPos[_historyHead] = body.transform.position;
                _historyRot[_historyHead] = body.transform.rotation;
                _historyScale[_historyHead] = body.transform.lossyScale;
                _historySprite[_historyHead] = body.sprite;
            }

            for (int i = 0; i < _ghosts.Length; i++)
            {
                SpriteRenderer g = _ghosts[i];
                if (g == null) continue;
                int delaySteps = (i + 1) * 2;
                int idx = (_historyHead - delaySteps + _historyPos.Length) % _historyPos.Length;
                Sprite sp = _historySprite[idx] != null ? _historySprite[idx] : body.sprite;
                g.sprite = sp;
                g.flipX = body.flipX;
                g.sortingOrder = body.sortingOrder - (i + 1);

                // Slight upward/sideways Stand aura offset + rapid shimmer
                float shimmer = 0.85f + Mathf.Sin(Time.time * 32f + i * 1.7f) * 0.15f;
                Vector3 standOffset = new Vector3((i + 1) * -0.14f * Mathf.Sign(transform.localPosition.x == 0f ? -1f : transform.localPosition.x), (i + 1) * 0.08f, 0f);
                g.transform.position = _historyPos[idx] + standOffset;
                g.transform.rotation = _historyRot[idx];
                g.transform.localScale = _historyScale[idx] * (1.03f + i * 0.04f);

                float alpha = (i == 0 ? 0.46f : 0.26f) * shimmer;
                g.color = new Color(_trailColor.r, _trailColor.g, _trailColor.b, alpha);
            }
        }

        public void SetPose(CharacterPose pose)
        {
            _pose = pose;
            _actionState = 0;
            _overrideSprite = null;
            _overrideFrames = null;
            ApplyPose();
        }

        /// <summary>Triggers an RPS semantic action state on the Animator (Rock/Paper/Scissors).</summary>
        public void PlayAction(ActionType action)
        {
            _actionState = action switch
            {
                ActionType.Rock => 1,
                ActionType.Paper => 2,
                ActionType.Scissors => 3,
                _ => 0
            };
            _overrideSprite = null;
            _overrideFrames = null;

            if (HasAnimatorController)
            {
                if (!bodyAnimator.enabled) bodyAnimator.enabled = true;
                bodyAnimator.SetInteger(ActionStateHash, _actionState);
                bodyAnimator.SetInteger(PoseHash, (int)_pose);
            }
        }

        /// <summary>Shows a specific sprite (e.g. an opponent expression) until the next <see cref="SetPose"/>.</summary>
        public void ShowSprite(Sprite sprite)
        {
            _overrideSprite = sprite;
            _overrideFrames = null;
            _actionState = 0;
            ApplyPose();
        }

        /// <summary>Plays a temporary looping action strip (fallback for non-Animator opponents) until <see cref="SetPose"/> is called.</summary>
        public void PlayActionFrames(Sprite[] frames, float fps = 8f)
        {
            if (frames == null || frames.Length == 0) return;
            if (bodyAnimator != null && bodyAnimator.enabled) bodyAnimator.enabled = false;
            _actionState = 0;
            _overrideSprite = null;
            _overrideFrames = frames;
            _overrideFps = Mathf.Max(1f, fps);
            _overrideTimer = 0f;
            SetBodySprite(frames[0]);
        }

        /// <summary>Applies stage opponent's AnimatorController, animation frames, and pose sprites cleanly.</summary>
        public void ConfigureFromOpponent(OpponentProfileSO opponent)
        {
            _bodyScale = -1f;
            _lastSyncedSprite = null;
            _overrideSprite = null;
            _overrideFrames = null;
            _actionState = 0;
            _idleTimer = 0f;

            if (bodyAnimator == null && body != null)
            {
                bodyAnimator = body.GetComponent<Animator>();
            }

            if (opponent != null && opponent.animatorController != null && bodyAnimator != null)
            {
                bodyAnimator.runtimeAnimatorController = opponent.animatorController;
                bodyAnimator.enabled = true;
                bodyAnimator.Rebind();
                idleFrames = opponent.idleFrames;
                idleFramesPerSecond = Mathf.Max(1f, opponent.idleFramesPerSecond);
                winSprite = opponent.winPoseSprite;
                hitSprite = opponent.hitPoseSprite;
                defeatedSprite = opponent.defeatedPoseSprite;

                SetPose(CharacterPose.Idle);
                bodyAnimator.Update(0f);
                if (body != null && body.sprite != null)
                {
                    SyncBodyTransformToSprite(body.sprite);
                }
                return;
            }

            if (bodyAnimator != null)
            {
                bodyAnimator.runtimeAnimatorController = null;
                bodyAnimator.enabled = false;
            }

            if (opponent != null && opponent.idleFrames != null && opponent.idleFrames.Length > 0)
            {
                idleFrames = opponent.idleFrames;
                idleFramesPerSecond = Mathf.Max(1f, opponent.idleFramesPerSecond);
                winSprite = opponent.winPoseSprite;
                hitSprite = opponent.hitPoseSprite;
                defeatedSprite = opponent.defeatedPoseSprite;
            }
            else if (opponent != null && opponent.idleSprite != null)
            {
                idleFrames = new[] { opponent.idleSprite };
                winSprite = opponent.winPoseSprite;
                hitSprite = opponent.hitPoseSprite;
                defeatedSprite = opponent.defeatedPoseSprite;
            }
            else
            {
                idleFrames = System.Array.Empty<Sprite>();
                winSprite = null;
                hitSprite = null;
                defeatedSprite = null;
            }

            SetPose(CharacterPose.Idle);
        }

        public void ShowEmot(Sprite emotSprite)
        {
            if (emotBubbleRoot == null) return;
            if (emotSprite == null)
            {
                HideEmot();
                return;
            }

            emotBubbleRoot.SetActive(true);
            if (emotBubbleBackground != null && emotBubbleBackground.sprite == null)
            {
                Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                emotBubbleBackground.sprite = rounded;
                emotBubbleBackground.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }

            if (emotBubbleIcon != null)
            {
                emotBubbleIcon.sprite = emotSprite;
                emotBubbleIcon.type = Image.Type.Simple;
                emotBubbleIcon.preserveAspect = true;
                emotBubbleIcon.color = Color.white;
            }
        }

        public void HideEmot()
        {
            if (emotBubbleRoot != null)
            {
                emotBubbleRoot.SetActive(false);
            }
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

            if (_overrideSprite == null && _overrideFrames == null && HasAnimatorController)
            {
                if (!bodyAnimator.enabled) bodyAnimator.enabled = true;
                bodyAnimator.SetInteger(ActionStateHash, _actionState);
                bodyAnimator.SetInteger(PoseHash, (int)_pose);
                if (body.sprite != null)
                {
                    SyncBodyTransformToSprite(body.sprite);
                }
                return;
            }

            if (bodyAnimator != null && bodyAnimator.enabled)
            {
                bodyAnimator.enabled = false;
            }

            Sprite sprite = _overrideSprite;
            if (sprite == null && idleFrames != null && idleFrames.Length > 0)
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
            SyncBodyTransformToSprite(sprite);
        }

        private void SyncBodyTransformToSprite(Sprite sprite)
        {
            if (body == null || sprite == null) return;
            _lastSyncedSprite = sprite;

            // Pose art shares one pixel scale; the placeholder is fitted on its own.
            float scale = sprite == placeholderSprite || !HasPoseSprites
                ? targetHeight / Mathf.Max(0.01f, sprite.bounds.size.y)
                : ReferenceScale(sprite);
            body.transform.localScale = new Vector3(scale, scale, 1f);
            body.transform.localPosition = new Vector3(0f, -sprite.bounds.min.y * scale, 0f);
        }

        private float ReferenceScale(Sprite fallbackSprite)
        {
            if (_bodyScale > 0f) return _bodyScale;
            Sprite reference = idleFrames != null && idleFrames.Length > 0 && idleFrames[0] != null
                ? idleFrames[0]
                : fallbackSprite;
            _bodyScale = targetHeight / Mathf.Max(0.01f, reference.bounds.size.y);
            return _bodyScale;
        }
    }
}
