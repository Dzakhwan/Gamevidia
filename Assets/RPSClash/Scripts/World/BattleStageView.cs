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
        private static readonly Color PlayerStandAura = new Color(0.18f, 0.94f, 1f, 1f);
        private static readonly Color EnemyStandAura = new Color(1f, 0.20f, 0.72f, 1f);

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
            StopCinematicActorAndZoomCoroutines();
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

            Color groundShadow = new Color(0.07f, 0.05f, 0.04f, 0.36f);
            if (enemyPlatform != null)
            {
                enemyPlatform.color = groundShadow;
            }

            if (playerPlatform != null)
            {
                playerPlatform.color = groundShadow;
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
            playerCharacter.SetTrailActive(true, PlayerStandAura);
            enemyCharacter.SetTrailActive(true, EnemyStandAura);
            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            _zoomRoutine = StartCoroutine(SemanticDutchPunchRoutine(dur));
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
                playerCharacter.SetTrailActive(true, PlayerStandAura);
                if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
                _zoomRoutine = StartCoroutine(ImpactCameraWhipRoutine(-4f, 22f, 0.36f));
                _playerRoutine = StartCoroutine(FlashAndBounceRoutine(playerCharacter, new Color(0.32f, 0.90f, 1f, 1f), 0.45f));
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-34f, -18f)));
                return;
            }

            if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                SetPlayerPose("WIN!");
                SetEnemyExpression(NpcExpression.Angry);
                ShowPlayerEmot(NpcExpression.Happy);
                ShowEnemyEmotIfDedicated(NpcExpression.Angry);
                SetCinematicBanner(payload.IsReversed ? "REVERSED!! ORA!!" : "COUNTER HIT!! YOU WIN!", new Color(0.14f, 0.60f, 0.34f, 0.94f));
                TryTriggerAnimator(playerCharacter, "Win");
                TryTriggerAnimator(enemyCharacter, "Lose");

                playerCharacter.SetTrailActive(true, PlayerStandAura);
                if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
                _zoomRoutine = StartCoroutine(ImpactCameraWhipRoutine(-6.5f, 34f, 0.42f));
                _playerRoutine = StartCoroutine(LungeRoutine(playerCharacter, new Vector2(72f, 22f)));
                _enemyRoutine = StartCoroutine(HitShakeAndFlashRoutine(enemyCharacter, 30f, 0.48f, -1f));
            }
            else if (payload.Outcome == MatchOutcome.AIWin)
            {
                SetPlayerPose("HIT!");
                SetEnemyExpression(NpcExpression.Happy);
                ShowPlayerEmot(NpcExpression.Surprised);
                ShowEnemyEmotIfDedicated(NpcExpression.Happy);
                SetCinematicBanner(payload.IsReversed ? "REVERSED!! NANI?!" : "COUNTERED!! AI WINS!", new Color(0.72f, 0.18f, 0.22f, 0.94f));
                TryTriggerAnimator(playerCharacter, "Lose");
                TryTriggerAnimator(enemyCharacter, "Win");

                enemyCharacter.SetTrailActive(true, EnemyStandAura);
                if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
                _zoomRoutine = StartCoroutine(ImpactCameraWhipRoutine(6.5f, 34f, 0.42f));
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-72f, -22f)));
                _playerRoutine = StartCoroutine(HitShakeAndFlashRoutine(playerCharacter, 30f, 0.48f, 1f));
            }
            else
            {
                SetPlayerPose("DRAW!");
                SetEnemyExpression(NpcExpression.Confident);
                ShowPlayerEmot(NpcExpression.Angry);
                ShowEnemyEmotIfDedicated(NpcExpression.Confident);
                SetCinematicBanner("STAND CLASH!! NO DAMAGE!", new Color(0.54f, 0.46f, 0.16f, 0.94f));
                playerCharacter.SetTrailActive(true, PlayerStandAura);
                enemyCharacter.SetTrailActive(true, EnemyStandAura);
                if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
                _zoomRoutine = StartCoroutine(ImpactCameraWhipRoutine(3.2f, 20f, 0.34f));
                _playerRoutine = StartCoroutine(LungeRoutine(playerCharacter, new Vector2(30f, 16f)));
                _enemyRoutine = StartCoroutine(LungeRoutine(enemyCharacter, new Vector2(-30f, -16f)));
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
            float dutchAngle = hasWinner ? (aiWon ? 5.2f : -5.2f) : 0f;
            if (hasWinner && target != null)
            {
                target.SetTrailActive(true, aiWon ? EnemyStandAura : PlayerStandAura);
            }
            _zoomRoutine = StartCoroutine(ZoomCameraRoutine(target, hasWinner ? 1.50f : 1.22f, 82f, duration * 0.38f, holdPulseTarget: hasWinner, dutchAngleZ: dutchAngle));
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
                if (laughBubbleBg != null)
                {
                    laughBubbleBg.sprite = UiFontHelper.GetSpikyBurstSprite();
                    laughBubbleBg.type = Image.Type.Simple;
                    laughBubbleBg.color = aiWon ? new Color(1f, 0.26f, 0.56f, 0.98f) : new Color(1f, 0.88f, 0.18f, 0.98f);
                }
                if (laughBubbleText != null)
                {
                    laughBubbleText.text = aiWon ? "MUDA!! HAHA!!\nWRYYYY!!" : "WAHAHAHA!!\nYARE YARE!!";
                    laughBubbleText.color = aiWon ? Color.white : new Color(0.08f, 0.06f, 0.12f, 1f);
                }
            }

            if (!gameObject.activeInHierarchy || winner == null) return;

            winner.SetTrailActive(true, aiWon ? EnemyStandAura : PlayerStandAura);
            float duration = Mathf.Max(0.5f, payload.Duration);
            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            _zoomRoutine = StartCoroutine(ZoomCameraRoutine(winner, 1.56f, 90f, 0.24f, holdPulseTarget: false, dutchAngleZ: aiWon ? 6f : -6f));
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
            const float overShoulderFloorOffset = 0.65f;
            float scale = Mathf.Max(
                camWidth / Mathf.Max(0.01f, spriteBounds.size.x),
                camHeight / Mathf.Max(0.01f, spriteBounds.size.y)) * 1.14f;

            Vector3 camPos = _cameraBaseCaptured
                ? _cameraBasePosition
                : (cam != null ? cam.transform.position : Vector3.zero);

            arenaBackdrop.transform.localScale = new Vector3(scale, scale, 1f);
            arenaBackdrop.transform.position = new Vector3(
                camPos.x - spriteBounds.center.x * scale,
                camPos.y - spriteBounds.center.y * scale + overShoulderFloorOffset,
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
                cam.transform.localRotation = Quaternion.identity;
                cam.orthographicSize = _cameraBaseSize;
            }
            SetLetterboxHeight(0f);
        }

        private IEnumerator SemanticDutchPunchRoutine(float duration)
        {
            CaptureCameraBase();
            Camera cam = ResolveCamera();
            if (cam == null) yield break;

            float targetAngle = Random.value > 0.5f ? 2.8f : -2.8f;
            float targetSize = _cameraBaseSize / 1.07f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float punch = t < 0.22f ? Mathf.SmoothStep(0f, 1f, t / 0.22f) : Mathf.Lerp(1f, 0.5f, (t - 0.22f) / 0.78f);
                Vector2 jitter = Random.insideUnitCircle * (6f * PixelsToUnits * punch);
                cam.transform.position = _cameraBasePosition + (Vector3)jitter;
                cam.transform.localRotation = Quaternion.Euler(0f, 0f, targetAngle * punch);
                cam.orthographicSize = Mathf.Lerp(_cameraBaseSize, targetSize, punch);
                SetLetterboxHeight(34f * punch);
                yield return null;
            }
            _zoomRoutine = null;
        }

        private IEnumerator ImpactCameraWhipRoutine(float dutchAngleZ, float pixelShakeMagnitude, float duration)
        {
            CaptureCameraBase();
            Camera cam = ResolveCamera();
            if (cam == null) yield break;

            float targetSize = _cameraBaseSize / 1.12f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float damper = 1f - u;
                Vector2 shake = Random.insideUnitCircle * (pixelShakeMagnitude * damper * PixelsToUnits);
                cam.transform.position = _cameraBasePosition + (Vector3)shake;
                cam.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(dutchAngleZ * 1.25f, dutchAngleZ * 0.65f, u));
                cam.orthographicSize = Mathf.Lerp(targetSize, _cameraBaseSize / 1.05f, u);
                SetLetterboxHeight(Mathf.Lerp(58f, 42f, u));
                yield return null;
            }
            _zoomRoutine = null;
        }

        private IEnumerator ZoomCameraRoutine(CharacterView target, float zoomScale, float letterboxHeight, float zoomDuration, bool holdPulseTarget, float dutchAngleZ = 0f)
        {
            CaptureCameraBase();
            Camera cam = ResolveCamera();
            if (cam == null)
            {
                _zoomRoutine = null;
                yield break;
            }

            Vector3 startPos = cam.transform.position;
            float startSize = cam.orthographicSize;
            Quaternion startRot = cam.transform.localRotation;
            Quaternion endRot = Quaternion.Euler(0f, 0f, dutchAngleZ);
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
                cam.transform.localRotation = Quaternion.Slerp(startRot, endRot, t);
                cam.orthographicSize = Mathf.Lerp(startSize, endSize, t);
                SetLetterboxHeight(Mathf.Lerp(startBar, letterboxHeight, t));
                yield return null;
            }

            cam.transform.position = endPos;
            cam.transform.localRotation = endRot;
            cam.orthographicSize = endSize;
            SetLetterboxHeight(letterboxHeight);

            if (holdPulseTarget && target != null)
            {
                float pulseElapsed = 0f;
                while (pulseElapsed < 1.5f)
                {
                    pulseElapsed += Time.deltaTime;
                    float s = 1.06f + Mathf.Sin(pulseElapsed * 18f) * 0.05f;
                    float poseTilt = Mathf.Sin(pulseElapsed * 14f) * 3.5f;
                    target.Root.localScale = new Vector3(s, s, 1f);
                    target.Root.localRotation = Quaternion.Euler(0f, 0f, poseTilt);
                    cam.transform.position = endPos + (Vector3)(Random.insideUnitCircle * (3.5f * PixelsToUnits));
                    yield return null;
                }
            }

            _zoomRoutine = null;
        }

        private IEnumerator ResetCameraRoutine(float duration)
        {
            Camera cam = ResolveCamera();
            if (cam == null || !_cameraBaseCaptured)
            {
                SetLetterboxHeight(0f);
                _zoomRoutine = null;
                yield break;
            }

            Vector3 startPos = cam.transform.position;
            Quaternion startRot = cam.transform.localRotation;
            float startSize = cam.orthographicSize;
            float startBar = CurrentLetterboxHeight;

            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                cam.transform.position = Vector3.Lerp(startPos, _cameraBasePosition, t);
                cam.transform.localRotation = Quaternion.Slerp(startRot, Quaternion.identity, t);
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
            Vector3 bubbleBase = laughBubbleRect != null ? laughBubbleRect.position : Vector3.zero;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float laughWave = Mathf.Abs(Mathf.Sin(elapsed * 22f));
                float tilt = Mathf.Sin(elapsed * 22f) * 11f;

                root.localPosition = basePos + new Vector3(Mathf.Sin(elapsed * 30f) * 6f * PixelsToUnits, laughWave * 24f * PixelsToUnits, 0f);
                root.localRotation = Quaternion.Euler(0f, 0f, tilt);
                root.localScale = new Vector3(1.04f + laughWave * 0.09f, 1.04f - laughWave * 0.05f, 1f);

                if (laughBubbleRect != null)
                {
                    float bScale = 1.05f + laughWave * 0.22f;
                    laughBubbleRect.localScale = new Vector3(bScale, bScale, 1f);
                    laughBubbleRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 26f) * 7f);
                    laughBubbleRect.position = bubbleBase + (Vector3)(Random.insideUnitCircle * 0.05f);
                }

                yield return null;
            }

            winner.ResetMotion();
            if (laughBubbleRect != null)
            {
                laughBubbleRect.localScale = Vector3.one;
                laughBubbleRect.localRotation = Quaternion.identity;
            }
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

                if (t < 0.18f)
                {
                    // Dramatic JoJo anticipation wind-up recoil
                    float p = t / 0.18f;
                    target.localPosition = Offset(-28f * directionSign * p, -12f * p);
                    target.localRotation = Quaternion.Euler(0f, 0f, 10f * directionSign * p);
                    target.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.18f, 0.84f, 1f), p);
                }
                else if (t < 0.34f)
                {
                    // Instant anime snap-dash forward
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.16f);
                    float dashX = action == ActionType.Rock ? 52f : action == ActionType.Scissors ? 62f : 44f;
                    float dashY = action == ActionType.Rock ? 28f : 20f;
                    target.localPosition = Vector3.Lerp(Offset(-28f * directionSign, -12f), Offset(dashX * directionSign, dashY), p);
                    target.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(10f, -11f, p) * directionSign);
                    target.localScale = Vector3.Lerp(new Vector3(1.18f, 0.84f, 1f), new Vector3(0.92f, 1.15f, 1f), p);
                }
                else if (t < 0.78f)
                {
                    // Trembling JoJo pose hold!
                    float dashX = action == ActionType.Rock ? 52f : action == ActionType.Scissors ? 62f : 44f;
                    float dashY = action == ActionType.Rock ? 28f : 20f;
                    Vector2 tremor = Random.insideUnitCircle * 6f;
                    target.localPosition = Offset(dashX * directionSign + tremor.x, dashY + tremor.y);
                    float poseLean = action == ActionType.Paper ? 8f : -9f;
                    target.localRotation = Quaternion.Euler(0f, 0f, poseLean * directionSign + Random.Range(-2f, 2f));
                    target.localScale = new Vector3(1.08f, 1.08f, 1f);
                }
                else
                {
                    // Snap back to ready stance
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.78f) / 0.22f);
                    float dashX = action == ActionType.Rock ? 52f : action == ActionType.Scissors ? 62f : 44f;
                    float dashY = action == ActionType.Rock ? 28f : 20f;
                    target.localPosition = Vector3.Lerp(Offset(dashX * directionSign, dashY), basePos, p);
                    target.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, 0f, -8f * directionSign), Quaternion.identity, p);
                    target.localScale = Vector3.Lerp(new Vector3(1.08f, 1.08f, 1f), Vector3.one, p);
                }

                yield return null;
            }

            character.ResetMotion();
        }

        private static IEnumerator HitShakeAndFlashRoutine(CharacterView character, float magnitude, float duration, float knockbackSign = 1f)
        {
            Transform target = character.Root;
            Vector3 basePos = character.BasePosition;
            Color originalColor = character.Tint;
            Color[] bizarreFlash =
            {
                Color.white,
                new Color(1f, 0.16f, 0.78f, 1f),
                new Color(0.20f, 0.95f, 1f, 1f),
                new Color(1f, 0.25f, 0.25f, 1f)
            };

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float damper = 1f - progress;

                Vector2 offset = Random.insideUnitCircle * (magnitude * damper * PixelsToUnits);
                Vector3 recoil = new Vector3(-28f * knockbackSign * damper * PixelsToUnits, -10f * damper * PixelsToUnits, 0f);
                target.localPosition = basePos + recoil + (Vector3)offset;
                target.localRotation = Quaternion.Euler(0f, 0f, -18f * knockbackSign * damper + Random.Range(-5f, 5f) * damper);
                target.localScale = new Vector3(1f + 0.12f * damper, 1f - 0.10f * damper, 1f);

                int idx = (int)(elapsed * 28f) % bizarreFlash.Length;
                character.Tint = progress < 0.65f ? bizarreFlash[idx] : Color.Lerp(bizarreFlash[3], originalColor, (progress - 0.65f) / 0.35f);
                yield return null;
            }

            character.ResetMotion();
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
            float dirSign = Mathf.Sign(pixelDelta.x == 0f ? 1f : pixelDelta.x);
            const float snapDuration = 0.08f;
            const float holdDuration = 0.14f;
            const float returnDuration = 0.14f;

            float t = 0f;
            while (t < snapDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / snapDuration);
                target.localPosition = Vector3.Lerp(basePos, basePos + delta * 1.12f, u);
                target.localRotation = Quaternion.Euler(0f, 0f, -10f * dirSign * u);
                target.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.12f, 1.08f, 1f), u);
                yield return null;
            }

            t = 0f;
            while (t < holdDuration)
            {
                t += Time.deltaTime;
                Vector2 tremor = Random.insideUnitCircle * (5f * PixelsToUnits);
                target.localPosition = basePos + delta + (Vector3)tremor;
                yield return null;
            }

            t = 0f;
            while (t < returnDuration)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / returnDuration));
                target.localPosition = Vector3.Lerp(basePos + delta, basePos, u);
                target.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, 0f, -10f * dirSign), Quaternion.identity, u);
                target.localScale = Vector3.Lerp(new Vector3(1.12f, 1.08f, 1f), Vector3.one, u);
                yield return null;
            }
            character.ResetMotion();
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
