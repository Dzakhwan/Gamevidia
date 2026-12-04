using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using RPSClash.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.World
{
    /// <summary>
    /// 2D world-space battle stage for the diagonal ("Pojok x Pojok") layout: enemy on the upper-right platform,
    /// player on the lower-left. Drives RPS semantic reactions, outcome hits, the camera zoom on the winner and
    /// the post-Clash laugh. Screen-space HUD lives in <see cref="ArenaHudView"/>; letterbox and winner banner in
    /// <see cref="CinematicLetterboxView"/>.
    /// </summary>
    public sealed class BattleStageView : MonoBehaviour
    {
        // Motion amounts were tuned in 1920x1080 canvas pixels; the world uses 100 pixels per unit.
        private const float PixelsToUnits = 0.01f;

        [Header("Event Channels")]
        [SerializeField] private StageSetupEventChannelSO onStageSetupChannel;
        [SerializeField] private StageResultEventChannelSO onStageResultChannel;
        [SerializeField] private GameEventChannelSO onPlayerSelectingChannel;
        [SerializeField] private ReactionCinematicEventChannelSO onReactionCinematicChannel;

        [Header("Screen-Space Layers")]
        [SerializeField] private CinematicLetterboxView cinematicLayer;

        [Header("Visual Sets")]
        [SerializeField] private ActionVisualSetSO actionVisualSet;
        [SerializeField] private CharacterEmotSetSO playerEmotSet;

        [Header("World")]
        [SerializeField] private Camera battleCamera;
        [SerializeField] private SpriteRenderer arenaBackdrop;
        [SerializeField] private CharacterView playerCharacter;
        [SerializeField] private CharacterView enemyCharacter;
        [SerializeField] private SpriteRenderer playerPlatform;
        [SerializeField] private SpriteRenderer enemyPlatform;

        [Header("Laugh Bubble (world-space canvas)")]
        [SerializeField] private GameObject laughBubbleRoot;
        [SerializeField] private RectTransform laughBubbleRect;
        [SerializeField] private Image laughBubbleBg;
        [SerializeField] private Text laughBubbleText;

        private static readonly Color PlayerPlaceholderTint = new Color(0.22f, 0.56f, 0.88f, 1f);

        private OpponentProfileSO _currentOpponent;
        private bool _reactionCinematicPlayedThisRound;
        private Vector3 _cameraBasePosition;
        private float _cameraBaseSize;
        private bool _cameraBaseCaptured;

        private Coroutine _zoomRoutine;
        private Coroutine _playerRoutine;
        private Coroutine _enemyRoutine;
        private Coroutine _laughRoutine;

        private void Awake()
        {
            CaptureCameraBase();
            FitBackdropToCamera();
            EnsureProceduralSprites();
            ResetCinematicVisualsImmediate();
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
        }

        /// <summary>Target for the AttackResolvedEventListener.</summary>
        public void HandleAttackResolved(ActionType playerAction, ActionType aiAction, MatchOutcome outcome)
        {
            SetPlayerPose(playerAction.ToString().ToUpperInvariant());
        }

        /// <summary>Target for the RoundResolvedEventListener.</summary>
        public void HandleRoundResolved(RoundResolvedEvent evt)
        {
            if (!_reactionCinematicPlayedThisRound)
            {
                PlayOutcomeFeedback(evt.Outcome);
            }

            if (evt.Outcome == MatchOutcome.PlayerWin)
            {
                SetEnemyExpression(NpcExpression.Angry);
            }
            else if (evt.Outcome == MatchOutcome.AIWin)
            {
                SetEnemyExpression(NpcExpression.Happy);
            }
            else
            {
                SetEnemyExpression(NpcExpression.Confident);
            }
        }

        /// <summary>Target for the GameEventListener on the clash-started channel.</summary>
        public void HandleClashStartedFeedback()
        {
            SetEnemyExpression(NpcExpression.Surprised);
            ShowPlayerEmot(NpcExpression.Angry);
            if (!_reactionCinematicPlayedThisRound)
            {
                PlayOutcomeFeedback(MatchOutcome.Clash);
            }
        }

        private void SubscribeChannels()
        {
            if (onStageSetupChannel != null)
            {
                onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
                onStageSetupChannel.OnEventRaised.AddListener(HandleStageSetup);
            }

            if (onStageResultChannel != null)
            {
                onStageResultChannel.OnEventRaised.RemoveListener(HandleStageResult);
                onStageResultChannel.OnEventRaised.AddListener(HandleStageResult);
            }

            if (onPlayerSelectingChannel != null)
            {
                onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
                onPlayerSelectingChannel.OnEventRaised.AddListener(HandlePlayerSelecting);
            }

            if (onReactionCinematicChannel != null)
            {
                onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReactionCinematic);
                onReactionCinematicChannel.OnEventRaised.AddListener(HandleReactionCinematic);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onStageSetupChannel != null) onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
            if (onStageResultChannel != null) onStageResultChannel.OnEventRaised.RemoveListener(HandleStageResult);
            if (onPlayerSelectingChannel != null) onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
            if (onReactionCinematicChannel != null) onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReactionCinematic);
        }

        private void HandleStageSetup(StageSetupPayload payload)
        {
            if (payload.ActionVisualSet != null)
            {
                actionVisualSet = payload.ActionVisualSet;
            }
            SetupStage(payload.Opponent);
        }

        private void HandleStageResult(StageResultPayload payload)
        {
            SetEnemyExpression(payload.PlayerWon ? NpcExpression.Defeated : NpcExpression.Happy);
            ShowPlayerEmot(payload.PlayerWon ? NpcExpression.Laugh : NpcExpression.Defeated);
            ShowEnemyEmotIfDedicated(payload.PlayerWon ? NpcExpression.Defeated : NpcExpression.Laugh);
        }

        private void HandlePlayerSelecting()
        {
            _reactionCinematicPlayedThisRound = false;
            HideEmotBubbles();
            SetEnemyExpression(NpcExpression.Idle);
            SetPlayerPose("YOUR MOVE");
        }

        private void HandleReactionCinematic(ReactionCinematicPayload payload)
        {
            EnsureProceduralSprites();

            switch (payload.Phase)
            {
                case ReactionCinematicPhase.SemanticAction:
                    PlaySemanticActionReaction(payload);
                    break;
                case ReactionCinematicPhase.OutcomeReaction:
                    PlayOutcomeReaction(payload);
                    break;
                case ReactionCinematicPhase.WinnerZoom:
                    PlayWinnerZoom(payload);
                    break;
                case ReactionCinematicPhase.WinnerLaugh:
                    PlayWinnerLaugh(payload);
                    break;
                case ReactionCinematicPhase.Reset:
                    PlayCinematicReset(payload.Duration);
                    break;
            }
        }

        public void SetupStage(OpponentProfileSO opponent)
        {
            _currentOpponent = opponent;
            _reactionCinematicPlayedThisRound = false;
            CaptureCameraBase();
            FitBackdropToCamera();
            EnsureProceduralSprites();

            StopCinematicActorAndZoomCoroutines();
            ResetCinematicVisualsImmediate();
            HideEmotBubbles();
            enemyCharacter?.ConfigureFromOpponent(opponent);

            if (enemyPlatform != null && opponent != null)
            {
                enemyPlatform.color = Color.Lerp(opponent.themeColor, new Color(0.20f, 0.24f, 0.30f, 1f), 0.6f);
            }

            if (playerPlatform != null)
            {
                playerPlatform.color = new Color(0.22f, 0.34f, 0.44f, 1f);
            }

            SetEnemyExpression(NpcExpression.Confident);
            SetPlayerPose("READY");
        }

        public void SetEnemyExpression(NpcExpression expression)
        {
            if (_currentOpponent == null || enemyCharacter == null)
            {
                return;
            }

            if (enemyCharacter.HasPoseSprites)
            {
                CharacterPose pose = expression switch
                {
                    NpcExpression.Defeated => CharacterPose.Defeated,
                    NpcExpression.Angry => CharacterPose.Hit,
                    NpcExpression.Happy or NpcExpression.Laugh => CharacterPose.Win,
                    _ => CharacterPose.Idle
                };
                enemyCharacter.SetPose(pose);
                enemyCharacter.Tint = Color.white;
                enemyCharacter.SetLabel(null);
                return;
            }

            Sprite exprSprite = _currentOpponent.GetExpressionSprite(expression);
            if (exprSprite != null)
            {
                enemyCharacter.ShowSprite(exprSprite);
                enemyCharacter.Tint = Color.white;
                enemyCharacter.SetLabel(null);
                return;
            }

            enemyCharacter.SetPose(CharacterPose.Idle);
            enemyCharacter.Tint = GetExpressionTint(_currentOpponent.themeColor, expression);
            string tag = expression switch
            {
                NpcExpression.Confident => "SMUG",
                NpcExpression.Surprised => "SHOCK!",
                NpcExpression.Happy => "HAHA!",
                NpcExpression.Angry => "GRR!",
                NpcExpression.Defeated => "K.O.",
                NpcExpression.Laugh => "HAHAHA!",
                _ => "READY"
            };
            enemyCharacter.SetLabel($"{_currentOpponent.opponentName.ToUpperInvariant()}\n[{tag}]");
        }

        public void SetPlayerPose(string statusTag)
        {
            if (playerCharacter == null) return;

            playerCharacter.SetPose(PoseForTag(statusTag));
            if (playerCharacter.HasPoseSprites)
            {
                playerCharacter.Tint = Color.white;
                playerCharacter.SetLabel(null);
            }
            else
            {
                playerCharacter.Tint = PlayerPlaceholderTint;
                playerCharacter.SetLabel($"PLAYER\n[{statusTag}]");
            }
        }

        private static CharacterPose PoseForTag(string statusTag)
        {
            return statusTag switch
            {
                "WIN!" or "ATTACK!" or "HAHAHA!" => CharacterPose.Win,
                "HIT!" => CharacterPose.Hit,
                "DEFEATED..." => CharacterPose.Defeated,
                _ => CharacterPose.Idle
            };
        }

        public void PlayOutcomeFeedback(MatchOutcome outcome)
        {
            StopActorRoutines();
            ResetActorMotionImmediate();

            if (!gameObject.activeInHierarchy || playerCharacter == null || enemyCharacter == null)
            {
                return;
            }

            if (outcome == MatchOutcome.PlayerWin)
            {
                SetPlayerPose("ATTACK!");
                _playerRoutine = StartCoroutine(LungeRoutine(playerCharacter, new Vector2(36f, 22f)));
                _enemyRoutine = StartCoroutine(ShakeRoutine(enemyCharacter, 14f, 0.35f));
            }
            else if (outcome == MatchOutcome.AIWin)
            {
                SetPlayerPose("HIT!");
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-36f, -22f)));
                _playerRoutine = StartCoroutine(ShakeRoutine(playerCharacter, 14f, 0.35f));
            }
            else if (outcome == MatchOutcome.Clash)
            {
                SetPlayerPose("CLASH!");
                _playerRoutine = StartCoroutine(LungeRoutine(playerCharacter, new Vector2(22f, 14f)));
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-22f, -14f)));
            }
        }

        private void PlaySemanticActionReaction(ReactionCinematicPayload payload)
        {
            _reactionCinematicPlayedThisRound = true;
            StopActorRoutines();
            ResetActorMotionImmediate();
            HideEmotBubbles();
            SetActive(laughBubbleRoot, false);
            if (cinematicLayer != null) cinematicLayer.HideBanner();

            SetPlayerPose(payload.PlayerAction.ToString().ToUpperInvariant() + "!");
            SetEnemyExpression(NpcExpression.Surprised);
            if (enemyCharacter != null && _currentOpponent != null)
            {
                if (enemyCharacter.HasAnimatorController)
                {
                    enemyCharacter.PlayAction(payload.AiAction);
                }
                else
                {
                    Sprite[] actionFrames = _currentOpponent.GetActionFrames(payload.AiAction);
                    if (actionFrames != null && actionFrames.Length > 0)
                    {
                        enemyCharacter.PlayActionFrames(actionFrames, Mathf.Max(6f, _currentOpponent.idleFramesPerSecond * 1.3f));
                    }
                    else if (!enemyCharacter.HasPoseSprites && _currentOpponent.GetExpressionSprite(NpcExpression.Surprised) == null)
                    {
                        enemyCharacter.SetLabel($"{_currentOpponent.opponentName.ToUpperInvariant()}\n[{payload.AiAction.ToString().ToUpperInvariant()}!]");
                    }
                }
            }

            SetReactionBadge(playerCharacter, payload.PlayerAction);
            SetReactionBadge(enemyCharacter, payload.AiAction);

            TryTriggerAnimator(playerCharacter, payload.PlayerAction.ToString());
            TryTriggerAnimator(enemyCharacter, payload.AiAction.ToString());

            if (!gameObject.activeInHierarchy || playerCharacter == null || enemyCharacter == null) return;
            float dur = Mathf.Max(0.25f, payload.Duration);
            _playerRoutine = StartCoroutine(PlaySemanticActionRoutine(playerCharacter, payload.PlayerAction, 1f, dur));
            _enemyRoutine = StartCoroutine(PlaySemanticActionRoutine(enemyCharacter, payload.AiAction, -1f, dur));
        }

        private void PlayOutcomeReaction(ReactionCinematicPayload payload)
        {
            _reactionCinematicPlayedThisRound = true;
            StopActorRoutines();
            ResetActorMotionImmediate();
            HideReactionBadges();
            SetActive(laughBubbleRoot, false);

            if (!gameObject.activeInHierarchy || playerCharacter == null || enemyCharacter == null) return;

            if (payload.GuardTriggered)
            {
                SetPlayerPose("GUARDED!");
                SetEnemyExpression(NpcExpression.Surprised);
                ShowPlayerEmot(NpcExpression.Surprised);
                ShowEnemyEmotIfDedicated(NpcExpression.Surprised);
                SetCinematicBanner("GUARD SAVED YOU!", new Color(0.14f, 0.56f, 0.72f, 0.94f));
                _playerRoutine = StartCoroutine(FlashAndBounceRoutine(playerCharacter, new Color(0.32f, 0.90f, 1f, 1f), 0.45f));
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-24f, -14f)));
                return;
            }

            if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                SetPlayerPose("WIN!");
                SetEnemyExpression(NpcExpression.Angry);
                ShowPlayerEmot(NpcExpression.Happy);
                ShowEnemyEmotIfDedicated(NpcExpression.Angry);
                SetCinematicBanner(payload.IsReversed ? "REVERSED! YOU WIN!" : "COUNTER HIT! YOU WIN!", new Color(0.14f, 0.60f, 0.34f, 0.94f));
                TryTriggerAnimator(playerCharacter, "Win");
                TryTriggerAnimator(enemyCharacter, "Lose");

                _playerRoutine = StartCoroutine(LungeRoutine(playerCharacter, new Vector2(46f, 26f)));
                _enemyRoutine = StartCoroutine(HitShakeAndFlashRoutine(enemyCharacter, 18f, 0.42f));
            }
            else if (payload.Outcome == MatchOutcome.AIWin)
            {
                SetPlayerPose("HIT!");
                SetEnemyExpression(NpcExpression.Happy);
                ShowPlayerEmot(NpcExpression.Surprised);
                ShowEnemyEmotIfDedicated(NpcExpression.Happy);
                SetCinematicBanner(payload.IsReversed ? "REVERSED! AI WINS!" : "COUNTERED! AI WINS!", new Color(0.72f, 0.18f, 0.22f, 0.94f));
                TryTriggerAnimator(playerCharacter, "Lose");
                TryTriggerAnimator(enemyCharacter, "Win");

                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-46f, -26f)));
                _playerRoutine = StartCoroutine(HitShakeAndFlashRoutine(playerCharacter, 18f, 0.42f));
            }
            else
            {
                SetPlayerPose("DRAW!");
                SetEnemyExpression(NpcExpression.Confident);
                ShowPlayerEmot(NpcExpression.Angry);
                ShowEnemyEmotIfDedicated(NpcExpression.Confident);
                SetCinematicBanner("DRAW! NO DAMAGE", new Color(0.54f, 0.46f, 0.16f, 0.94f));
                _playerRoutine = StartCoroutine(LungeRoutine(playerCharacter, new Vector2(18f, 10f)));
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-18f, -10f)));
            }
        }

        private void PlayWinnerZoom(ReactionCinematicPayload payload)
        {
            HideReactionBadges();
            SetActive(laughBubbleRoot, false);

            bool aiWon = payload.Outcome == MatchOutcome.AIWin;
            bool hasWinner = payload.Outcome == MatchOutcome.PlayerWin || aiWon;
            CharacterView target = aiWon ? enemyCharacter : playerCharacter;
            float targetScale = hasWinner ? 1.42f : 1.20f;

            if (payload.GuardTriggered)
            {
                ShowPlayerEmot(NpcExpression.Happy);
                SetCinematicBanner("GUARD SHIELD ACTIVATED!", new Color(0.14f, 0.56f, 0.72f, 0.94f));
            }
            else if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                ShowPlayerEmot(NpcExpression.Laugh);
                SetCinematicBanner("CHALLENGER WINS THE ROUND!", new Color(0.14f, 0.62f, 0.36f, 0.95f));
            }
            else if (aiWon)
            {
                ShowPlayerEmot(NpcExpression.Defeated);
                ShowEnemyEmotIfDedicated(NpcExpression.Laugh);
                string foe = _currentOpponent != null ? _currentOpponent.opponentName.ToUpperInvariant() : "OPPONENT";
                SetCinematicBanner($"{foe} WINS THE ROUND!", new Color(0.76f, 0.18f, 0.22f, 0.95f));
            }
            else
            {
                SetCinematicBanner("ROUND DRAW!", new Color(0.54f, 0.46f, 0.16f, 0.95f));
            }

            if (!gameObject.activeInHierarchy) return;

            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            float duration = Mathf.Max(0.35f, payload.Duration);
            _zoomRoutine = StartCoroutine(ZoomCameraRoutine(target, targetScale, 78f, duration * 0.42f, holdPulseTarget: hasWinner));
        }

        private void PlayWinnerLaugh(ReactionCinematicPayload payload)
        {
            StopLaughRoutine();
            HideReactionBadges();

            bool aiWon = payload.Outcome == MatchOutcome.AIWin;
            CharacterView winner = aiWon ? enemyCharacter : playerCharacter;
            string foeName = _currentOpponent != null ? _currentOpponent.opponentName.ToUpperInvariant() : "OPPONENT";

            if (aiWon)
            {
                SetEnemyExpression(NpcExpression.Laugh);
                SetPlayerPose("DEFEATED...");
                ShowPlayerEmot(NpcExpression.Defeated);
                ShowEnemyEmotIfDedicated(NpcExpression.Laugh);
                SetCinematicBanner($"{foeName} LAUGHS IN VICTORY!", new Color(0.78f, 0.20f, 0.24f, 0.95f));
            }
            else
            {
                SetPlayerPose("HAHAHA!");
                SetEnemyExpression(NpcExpression.Angry);
                ShowPlayerEmot(NpcExpression.Laugh);
                ShowEnemyEmotIfDedicated(NpcExpression.Angry);
                SetCinematicBanner("CHALLENGER LAUGHS IN VICTORY!", new Color(0.14f, 0.64f, 0.36f, 0.95f));
            }

            TryTriggerAnimator(winner, "Laugh");

            if (laughBubbleRoot != null && laughBubbleRect != null && winner != null)
            {
                laughBubbleRoot.SetActive(true);
                laughBubbleRect.position = winner.HeadPosition + (aiWon ? new Vector3(-1.9f, -0.3f, 0f) : new Vector3(1.95f, -0.3f, 0f));
                if (laughBubbleText != null)
                {
                    laughBubbleText.text = aiWon ? "MWUHAHA!\nHA! HA!" : "HA! HA! HA!";
                }
            }

            if (!gameObject.activeInHierarchy || winner == null) return;

            float duration = Mathf.Max(0.5f, payload.Duration);
            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            _zoomRoutine = StartCoroutine(ZoomCameraRoutine(winner, 1.48f, 86f, 0.28f, holdPulseTarget: false));
            _laughRoutine = StartCoroutine(PlayLaughRoutine(winner, duration));
        }

        private void PlayCinematicReset(float duration)
        {
            StopLaughRoutine();
            StopActorRoutines();
            ResetActorMotionImmediate();
            HideReactionBadges();
            HideEmotBubbles();
            SetEnemyExpression(NpcExpression.Idle);
            SetActive(laughBubbleRoot, false);
            if (cinematicLayer != null) cinematicLayer.HideBanner();

            if (!gameObject.activeInHierarchy || duration <= 0.01f)
            {
                ResetCameraAndLetterboxImmediate();
                return;
            }

            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            _zoomRoutine = StartCoroutine(ResetCameraRoutine(duration));
        }

        private void StopCinematicActorAndZoomCoroutines()
        {
            if (_zoomRoutine != null) { StopCoroutine(_zoomRoutine); _zoomRoutine = null; }
            StopLaughRoutine();
            StopActorRoutines();
        }

        private void StopLaughRoutine()
        {
            if (_laughRoutine != null)
            {
                StopCoroutine(_laughRoutine);
                _laughRoutine = null;
            }
        }

        private void StopActorRoutines()
        {
            if (_playerRoutine != null) { StopCoroutine(_playerRoutine); _playerRoutine = null; }
            if (_enemyRoutine != null) { StopCoroutine(_enemyRoutine); _enemyRoutine = null; }
        }

        private void ResetActorMotionImmediate()
        {
            if (playerCharacter != null) playerCharacter.ResetMotion();
            if (enemyCharacter != null) enemyCharacter.ResetMotion();
        }

        private void ResetCinematicVisualsImmediate()
        {
            ResetActorMotionImmediate();
            ResetCameraAndLetterboxImmediate();
            HideReactionBadges();
            SetActive(laughBubbleRoot, false);
            if (cinematicLayer != null) cinematicLayer.HideBanner();
        }

        private void HideReactionBadges()
        {
            if (playerCharacter != null) SetActive(playerCharacter.ReactionBadgeRoot, false);
            if (enemyCharacter != null) SetActive(enemyCharacter.ReactionBadgeRoot, false);
        }

        private void SetReactionBadge(CharacterView character, ActionType action)
        {
            if (character == null) return;
            SetActive(character.ReactionBadgeRoot, true);
            if (character.ReactionBadgeBackground != null)
            {
                EnsureRoundedSliced(character.ReactionBadgeBackground);
                character.ReactionBadgeBackground.color = GetActionBadgeColor(action);
            }
            if (character.ReactionBadgeText != null)
            {
                character.ReactionBadgeText.text = $"{action.ToString().ToUpperInvariant()}!";
            }
            if (character.ReactionBadgeIcon != null)
            {
                Sprite handSprite = actionVisualSet != null ? actionVisualSet.GetSprite(action, 1) : null;
                if (handSprite != null)
                {
                    character.ReactionBadgeIcon.sprite = handSprite;
                    character.ReactionBadgeIcon.type = Image.Type.Simple;
                    character.ReactionBadgeIcon.preserveAspect = true;
                    character.ReactionBadgeIcon.color = Color.white;
                    character.ReactionBadgeIcon.gameObject.SetActive(true);
                }
                else
                {
                    character.ReactionBadgeIcon.gameObject.SetActive(false);
                }
            }
        }

        private void ShowPlayerEmot(NpcExpression expression)
        {
            if (playerCharacter == null || playerEmotSet == null) return;
            playerCharacter.ShowEmot(playerEmotSet.GetEmot(expression));
        }

        private void ShowEnemyEmotIfDedicated(NpcExpression expression)
        {
            if (enemyCharacter == null) return;
            if (_currentOpponent != null && _currentOpponent.HasDedicatedEmotSprites)
            {
                enemyCharacter.ShowEmot(_currentOpponent.GetExpressionSprite(expression));
            }
            else
            {
                enemyCharacter.HideEmot();
            }
        }

        private void HideEmotBubbles()
        {
            playerCharacter?.HideEmot();
            enemyCharacter?.HideEmot();
        }

        private void SetCinematicBanner(string label, Color bgColor)
        {
            if (cinematicLayer != null) cinematicLayer.ShowBanner(label, bgColor);
        }

        private void SetLetterboxHeight(float height)
        {
            if (cinematicLayer != null) cinematicLayer.SetLetterboxHeight(height);
        }

        private float CurrentLetterboxHeight => cinematicLayer != null ? cinematicLayer.LetterboxHeight : 0f;

        private static void SetActive(GameObject obj, bool active)
        {
            if (obj != null) obj.SetActive(active);
        }

        private void EnsureProceduralSprites()
        {
            if (playerCharacter != null) EnsureRoundedSliced(playerCharacter.ReactionBadgeBackground);
            if (enemyCharacter != null) EnsureRoundedSliced(enemyCharacter.ReactionBadgeBackground);
            EnsureRoundedSliced(laughBubbleBg);
        }

        private static void EnsureRoundedSliced(Image img)
        {
            if (img == null || img.sprite != null) return;
            Sprite rounded = UiFontHelper.GetRoundedRectSprite();
            img.sprite = rounded;
            img.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        private Camera ResolveCamera()
        {
            if (battleCamera == null) battleCamera = Camera.main;
            return battleCamera;
        }

        private void CaptureCameraBase()
        {
            if (_cameraBaseCaptured) return;
            Camera cam = ResolveCamera();
            if (cam == null) return;
            _cameraBasePosition = cam.transform.position;
            _cameraBaseSize = cam.orthographicSize;
            _cameraBaseCaptured = true;
        }

        private void FitBackdropToCamera()
        {
            if (arenaBackdrop == null || arenaBackdrop.sprite == null) return;

            Camera cam = ResolveCamera();
            float orthoSize = _cameraBaseCaptured ? _cameraBaseSize : (cam != null ? cam.orthographicSize : 5.4f);
            float aspect = cam != null && cam.aspect > 0.01f ? cam.aspect : (16f / 9f);
            float camHeight = orthoSize * 2f;
            float camWidth = camHeight * aspect;

            Bounds spriteBounds = arenaBackdrop.sprite.bounds;
            float scale = Mathf.Max(
                camWidth / Mathf.Max(0.01f, spriteBounds.size.x),
                camHeight / Mathf.Max(0.01f, spriteBounds.size.y)) * 1.02f;

            Vector3 camPos = _cameraBaseCaptured
                ? _cameraBasePosition
                : (cam != null ? cam.transform.position : Vector3.zero);

            arenaBackdrop.transform.localScale = new Vector3(scale, scale, 1f);
            arenaBackdrop.transform.position = new Vector3(
                camPos.x - spriteBounds.center.x * scale,
                camPos.y - spriteBounds.center.y * scale,
                0f);
        }

        private Vector3 ComputeClampedCameraTarget(CharacterView target, float zoomScale)
        {
            Camera cam = ResolveCamera();
            if (cam == null || target == null) return _cameraBasePosition;

            Vector3 focus = target.Body != null ? target.Body.bounds.center : target.Root.position;
            float halfHeight = _cameraBaseSize;
            float halfWidth = _cameraBaseSize * cam.aspect;
            float keep = 1f - 1f / zoomScale;
            float maxX = halfWidth * keep;
            float maxY = halfHeight * keep;

            return new Vector3(
                _cameraBasePosition.x + Mathf.Clamp(focus.x - _cameraBasePosition.x, -maxX, maxX),
                _cameraBasePosition.y + Mathf.Clamp(focus.y - _cameraBasePosition.y, -maxY, maxY),
                _cameraBasePosition.z);
        }

        private void ResetCameraAndLetterboxImmediate()
        {
            Camera cam = ResolveCamera();
            if (cam != null && _cameraBaseCaptured)
            {
                cam.transform.position = _cameraBasePosition;
                cam.orthographicSize = _cameraBaseSize;
            }
            SetLetterboxHeight(0f);
        }

        private IEnumerator ZoomCameraRoutine(CharacterView target, float zoomScale, float letterboxHeight, float zoomDuration, bool holdPulseTarget)
        {
            CaptureCameraBase();
            Camera cam = ResolveCamera();
            if (cam == null) yield break;

            Vector3 startPos = cam.transform.position;
            float startSize = cam.orthographicSize;
            Vector3 endPos = ComputeClampedCameraTarget(target, zoomScale);
            float endSize = _cameraBaseSize / zoomScale;
            float startBar = CurrentLetterboxHeight;

            float elapsed = 0f;
            float dur = Mathf.Max(0.15f, zoomDuration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                cam.transform.position = Vector3.Lerp(startPos, endPos, t);
                cam.orthographicSize = Mathf.Lerp(startSize, endSize, t);
                SetLetterboxHeight(Mathf.Lerp(startBar, letterboxHeight, t));
                yield return null;
            }

            cam.transform.position = endPos;
            cam.orthographicSize = endSize;
            SetLetterboxHeight(letterboxHeight);

            if (holdPulseTarget && target != null)
            {
                float pulseElapsed = 0f;
                while (pulseElapsed < 1.5f)
                {
                    pulseElapsed += Time.deltaTime;
                    float s = 1.04f + Mathf.Sin(pulseElapsed * 10f) * 0.04f;
                    target.Root.localScale = new Vector3(s, s, 1f);
                    yield return null;
                }
            }
        }

        private IEnumerator ResetCameraRoutine(float duration)
        {
            Camera cam = ResolveCamera();
            if (cam == null || !_cameraBaseCaptured)
            {
                SetLetterboxHeight(0f);
                yield break;
            }

            Vector3 startPos = cam.transform.position;
            float startSize = cam.orthographicSize;
            float startBar = CurrentLetterboxHeight;

            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                cam.transform.position = Vector3.Lerp(startPos, _cameraBasePosition, t);
                cam.orthographicSize = Mathf.Lerp(startSize, _cameraBaseSize, t);
                SetLetterboxHeight(Mathf.Lerp(startBar, 0f, t));
                yield return null;
            }

            ResetCameraAndLetterboxImmediate();
            _zoomRoutine = null;
        }

        private IEnumerator PlayLaughRoutine(CharacterView winner, float duration)
        {
            Transform root = winner.Root;
            Vector3 basePos = winner.BasePosition;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float laughWave = Mathf.Abs(Mathf.Sin(elapsed * 15f));
                float tilt = Mathf.Sin(elapsed * 15f) * 6f;

                root.localPosition = basePos + new Vector3(0f, laughWave * 16f * PixelsToUnits, 0f);
                root.localRotation = Quaternion.Euler(0f, 0f, tilt);
                root.localScale = new Vector3(1f + laughWave * 0.05f, 1f - laughWave * 0.03f, 1f);

                if (laughBubbleRect != null)
                {
                    float bScale = 1f + laughWave * 0.14f;
                    laughBubbleRect.localScale = new Vector3(bScale, bScale, 1f);
                }

                yield return null;
            }

            winner.ResetMotion();
            if (laughBubbleRect != null) laughBubbleRect.localScale = Vector3.one;
            _laughRoutine = null;
        }

        private static IEnumerator PlaySemanticActionRoutine(CharacterView character, ActionType action, float directionSign, float duration)
        {
            Transform target = character.Root;
            Vector3 basePos = character.BasePosition;
            Vector3 Offset(float x, float y) => basePos + new Vector3(x * PixelsToUnits, y * PixelsToUnits, 0f);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (action == ActionType.Rock)
                {
                    // Heavy squash-and-stomp motion
                    if (t < 0.35f)
                    {
                        float p = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                        target.localPosition = Offset(0f, -16f * p);
                        target.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.16f, 0.84f, 1f), p);
                    }
                    else if (t < 0.72f)
                    {
                        float p = Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.37f);
                        target.localPosition = Offset(10f * directionSign * p, Mathf.Lerp(-16f, 24f, p));
                        target.localScale = Vector3.Lerp(new Vector3(1.16f, 0.84f, 1f), new Vector3(0.94f, 1.12f, 1f), p);
                    }
                    else
                    {
                        float p = Mathf.SmoothStep(0f, 1f, (t - 0.72f) / 0.28f);
                        target.localPosition = Vector3.Lerp(Offset(10f * directionSign, 24f), basePos, p);
                        target.localScale = Vector3.Lerp(new Vector3(0.94f, 1.12f, 1f), Vector3.one, p);
                    }
                }
                else if (action == ActionType.Paper)
                {
                    // Wide sweeping guard/wrap motion
                    float wave = Mathf.Sin(t * Mathf.PI * 2f);
                    float env = Mathf.Sin(t * Mathf.PI);
                    target.localPosition = Offset(wave * 26f * directionSign, env * 12f);
                    target.localRotation = Quaternion.Euler(0f, 0f, -wave * 7f * directionSign);
                    float s = 1f + env * 0.08f;
                    target.localScale = new Vector3(s, s, 1f);
                }
                else
                {
                    // Double quick diagonal cross-slash
                    float snip = Mathf.Sin(t * Mathf.PI * 4f);
                    float env = Mathf.Sin(t * Mathf.PI);
                    target.localPosition = Offset(snip * 20f * directionSign, Mathf.Abs(snip) * 14f);
                    target.localRotation = Quaternion.Euler(0f, 0f, snip * -12f * directionSign);
                    float s = 1f + env * 0.06f;
                    target.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            character.ResetMotion();
        }

        private static IEnumerator HitShakeAndFlashRoutine(CharacterView character, float magnitude, float duration)
        {
            Transform target = character.Root;
            Vector3 basePos = character.BasePosition;
            Color originalColor = character.Tint;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float damper = 1f - progress;

                Vector2 offset = Random.insideUnitCircle * (magnitude * damper * PixelsToUnits);
                target.localPosition = basePos + (Vector3)offset;
                character.Tint = Color.Lerp(new Color(1f, 0.35f, 0.35f, 1f), originalColor, progress);
                yield return null;
            }

            target.localPosition = basePos;
            character.Tint = originalColor;
        }

        private static IEnumerator FlashAndBounceRoutine(CharacterView character, Color flashColor, float duration)
        {
            Transform target = character.Root;
            Vector3 basePos = character.BasePosition;
            Color originalColor = character.Tint;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float bounce = Mathf.Sin(t * Mathf.PI);
                target.localPosition = basePos + new Vector3(0f, bounce * 18f * PixelsToUnits, 0f);
                float s = 1f + bounce * 0.1f;
                target.localScale = new Vector3(s, s, 1f);
                character.Tint = Color.Lerp(flashColor, originalColor, t);
                yield return null;
            }

            target.localPosition = basePos;
            target.localScale = Vector3.one;
            character.Tint = originalColor;
        }

        private static IEnumerator ShakeRoutine(CharacterView character, float magnitude, float duration)
        {
            Transform target = character.Root;
            Vector3 basePos = character.BasePosition;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float damper = 1f - (elapsed / duration);
                Vector2 offset = Random.insideUnitCircle * (magnitude * damper * PixelsToUnits);
                target.localPosition = basePos + (Vector3)offset;
                yield return null;
            }
            target.localPosition = basePos;
        }

        private static IEnumerator LungeRoutine(CharacterView character, Vector2 pixelDelta)
        {
            Transform target = character.Root;
            Vector3 basePos = character.BasePosition;
            Vector3 delta = new Vector3(pixelDelta.x * PixelsToUnits, pixelDelta.y * PixelsToUnits, 0f);
            const float halfDuration = 0.12f;
            float t = 0f;
            while (t < halfDuration)
            {
                t += Time.deltaTime;
                target.localPosition = Vector3.Lerp(basePos, basePos + delta, t / halfDuration);
                yield return null;
            }
            t = 0f;
            while (t < halfDuration)
            {
                t += Time.deltaTime;
                target.localPosition = Vector3.Lerp(basePos + delta, basePos, t / halfDuration);
                yield return null;
            }
            target.localPosition = basePos;
        }

        private static void TryTriggerAnimator(CharacterView character, string triggerName)
        {
            if (character == null || string.IsNullOrEmpty(triggerName)) return;
            Animator anim = character.GetComponent<Animator>();
            if (anim == null || anim.runtimeAnimatorController == null) return;

            AnimatorControllerParameter[] parameters = anim.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].type == AnimatorControllerParameterType.Trigger && parameters[i].name == triggerName)
                {
                    anim.SetTrigger(triggerName);
                    return;
                }
            }
        }

        private static Color GetActionBadgeColor(ActionType action)
        {
            return action switch
            {
                ActionType.Rock => new Color(0.84f, 0.23f, 0.19f, 0.96f),
                ActionType.Paper => new Color(0.12f, 0.49f, 0.88f, 0.96f),
                ActionType.Scissors => new Color(0.88f, 0.56f, 0.08f, 0.96f),
                _ => new Color(0.24f, 0.28f, 0.36f, 0.96f)
            };
        }

        private static Color GetExpressionTint(Color baseColor, NpcExpression expr)
        {
            return expr switch
            {
                NpcExpression.Angry => Color.Lerp(baseColor, new Color(0.95f, 0.25f, 0.25f, 1f), 0.45f),
                NpcExpression.Surprised => Color.Lerp(baseColor, new Color(0.98f, 0.85f, 0.30f, 1f), 0.35f),
                NpcExpression.Happy => Color.Lerp(baseColor, new Color(0.35f, 0.95f, 0.55f, 1f), 0.3f),
                NpcExpression.Laugh => Color.Lerp(baseColor, new Color(1f, 0.78f, 0.22f, 1f), 0.45f),
                NpcExpression.Defeated => new Color(0.32f, 0.34f, 0.38f, 1f),
                _ => baseColor
            };
        }
    }
}
