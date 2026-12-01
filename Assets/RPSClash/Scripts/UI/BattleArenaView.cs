using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Coordinates the Classic Pokemon / PokeRogue diagonal ("Pojok x Pojok") battle arena:
    /// Enemy on Top-Right platform with Enemy HUD on Top-Left;
    /// Player on Bottom-Left platform with Player HUD on Bottom-Right.
    /// Handles HUD slide/fade visibility, RPS semantic action animations, outcome reactions,
    /// camera-like stage zoom-in on winners, cinematic letterbox bars, and post-Clash laugh animation.
    /// </summary>
    public sealed class BattleArenaView : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private StageSetupEventChannelSO onStageSetupChannel;
        [SerializeField] private ArenaHudRefreshEventChannelSO onArenaHudRefreshChannel;
        [SerializeField] private StageResultEventChannelSO onStageResultChannel;
        [SerializeField] private GameEventChannelSO onPlayerSelectingChannel;
        [SerializeField] private HudVisibilityEventChannelSO onHudVisibilityChannel;
        [SerializeField] private ReactionCinematicEventChannelSO onReactionCinematicChannel;

        [Header("HUD Plates (Cross-Corner)")]
        [SerializeField] private CombatantHudPlate enemyHudPlate;
        [SerializeField] private CombatantHudPlate playerHudPlate;

        [Header("Header")]
        [SerializeField] private Text stageRoundHeaderText;

        [Header("Corner Characters & Platforms")]
        [SerializeField] private RectTransform enemyActorRect;
        [SerializeField] private Image enemySpriteImage;
        [SerializeField] private Text enemyFallbackBadgeText;
        [SerializeField] private Image enemyPlatformImage;

        [SerializeField] private RectTransform playerActorRect;
        [SerializeField] private Image playerSpriteImage;
        [SerializeField] private Text playerFallbackBadgeText;
        [SerializeField] private Image playerPlatformImage;

        [Header("Cinematic Zoom & HUD Layers")]
        [SerializeField] private RectTransform arenaStageContainer;
        [SerializeField] private CanvasGroup enemyHudCanvasGroup;
        [SerializeField] private RectTransform enemyHudRect;
        [SerializeField] private CanvasGroup playerHudCanvasGroup;
        [SerializeField] private RectTransform playerHudRect;
        [SerializeField] private CanvasGroup headerCanvasGroup;
        [SerializeField] private RectTransform headerRect;
        [SerializeField] private RectTransform letterboxTopRect;
        [SerializeField] private RectTransform letterboxBottomRect;

        [Header("Reaction Badges, Laugh Bubble & Winner Banner")]
        [SerializeField] private GameObject playerReactionBadgeRoot;
        [SerializeField] private Image playerReactionBadgeBg;
        [SerializeField] private Text playerReactionBadgeText;

        [SerializeField] private GameObject enemyReactionBadgeRoot;
        [SerializeField] private Image enemyReactionBadgeBg;
        [SerializeField] private Text enemyReactionBadgeText;

        [SerializeField] private GameObject laughBubbleRoot;
        [SerializeField] private RectTransform laughBubbleRect;
        [SerializeField] private Image laughBubbleBg;
        [SerializeField] private Text laughBubbleText;

        [SerializeField] private GameObject cinematicBannerRoot;
        [SerializeField] private Image cinematicBannerBg;
        [SerializeField] private Text cinematicBannerText;

        private OpponentProfileSO _currentOpponent;
        private Vector2 _enemyBasePos;
        private Vector2 _playerBasePos;
        private Vector2 _enemyHudBasePos;
        private Vector2 _playerHudBasePos;
        private Vector2 _headerBasePos;
        private bool _basePosCaptured;
        private bool _hudBaseCaptured;
        private bool _reactionCinematicPlayedThisRound;

        private Coroutine _hudVisibilityRoutine;
        private Coroutine _zoomRoutine;
        private Coroutine _playerActorRoutine;
        private Coroutine _enemyActorRoutine;
        private Coroutine _laughRoutine;

        public CombatantHudPlate EnemyHudPlate => enemyHudPlate;
        public CombatantHudPlate PlayerHudPlate => playerHudPlate;

        public void BindReferences(
            CombatantHudPlate enemyPlate,
            CombatantHudPlate playerPlate,
            Text headerText,
            RectTransform enemyRect,
            Image enemyImg,
            Text enemyFallbackTxt,
            Image enemyPlatImg,
            RectTransform playerRect,
            Image playerImg,
            Text playerFallbackTxt,
            Image playerPlatImg)
        {
            enemyHudPlate = enemyPlate;
            playerHudPlate = playerPlate;
            stageRoundHeaderText = headerText;
            enemyActorRect = enemyRect;
            enemySpriteImage = enemyImg;
            enemyFallbackBadgeText = enemyFallbackTxt;
            enemyPlatformImage = enemyPlatImg;
            playerActorRect = playerRect;
            playerSpriteImage = playerImg;
            playerFallbackBadgeText = playerFallbackTxt;
            playerPlatformImage = playerPlatImg;
            CaptureBasePositions();
            CaptureHudBasePositions();
        }

        public void BindCinematicReferences(
            RectTransform stageContainer,
            CanvasGroup eHudCg,
            RectTransform eHudRect,
            CanvasGroup pHudCg,
            RectTransform pHudRect,
            CanvasGroup hdrCg,
            RectTransform hdrRect,
            RectTransform topLetterbox,
            RectTransform bottomLetterbox,
            GameObject pBadgeRoot,
            Image pBadgeBg,
            Text pBadgeTxt,
            GameObject eBadgeRoot,
            Image eBadgeBg,
            Text eBadgeTxt,
            GameObject laughRoot,
            RectTransform laughRect,
            Image laughBg,
            Text laughTxt,
            GameObject bannerRoot,
            Image bannerBg,
            Text bannerTxt)
        {
            arenaStageContainer = stageContainer;
            enemyHudCanvasGroup = eHudCg;
            enemyHudRect = eHudRect;
            playerHudCanvasGroup = pHudCg;
            playerHudRect = pHudRect;
            headerCanvasGroup = hdrCg;
            headerRect = hdrRect;
            letterboxTopRect = topLetterbox;
            letterboxBottomRect = bottomLetterbox;
            playerReactionBadgeRoot = pBadgeRoot;
            playerReactionBadgeBg = pBadgeBg;
            playerReactionBadgeText = pBadgeTxt;
            enemyReactionBadgeRoot = eBadgeRoot;
            enemyReactionBadgeBg = eBadgeBg;
            enemyReactionBadgeText = eBadgeTxt;
            laughBubbleRoot = laughRoot;
            laughBubbleRect = laughRect;
            laughBubbleBg = laughBg;
            laughBubbleText = laughTxt;
            cinematicBannerRoot = bannerRoot;
            cinematicBannerBg = bannerBg;
            cinematicBannerText = bannerTxt;

            CaptureHudBasePositions();
            EnsureProceduralSprites();
            ResetCinematicVisualsImmediate();
        }

        public void BindEventChannels(
            StageSetupEventChannelSO stageSetupChannel,
            ArenaHudRefreshEventChannelSO arenaHudRefreshChannel,
            StageResultEventChannelSO stageResultChannel,
            GameEventChannelSO playerSelectingChannel,
            HudVisibilityEventChannelSO hudVisibilityChannel = null,
            ReactionCinematicEventChannelSO reactionCinematicChannel = null)
        {
            UnsubscribeChannels();

            if (stageSetupChannel != null) onStageSetupChannel = stageSetupChannel;
            if (arenaHudRefreshChannel != null) onArenaHudRefreshChannel = arenaHudRefreshChannel;
            if (stageResultChannel != null) onStageResultChannel = stageResultChannel;
            if (playerSelectingChannel != null) onPlayerSelectingChannel = playerSelectingChannel;
            if (hudVisibilityChannel != null) onHudVisibilityChannel = hudVisibilityChannel;
            if (reactionCinematicChannel != null) onReactionCinematicChannel = reactionCinematicChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            CaptureBasePositions();
            CaptureHudBasePositions();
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

        /// <summary>
        /// Target for AttackResolvedEventListener on OnAttackResolved.asset.
        /// </summary>
        public void HandleAttackResolved(ActionType playerAction, ActionType aiAction, MatchOutcome outcome)
        {
            SetPlayerPose(playerAction.ToString().ToUpperInvariant());
        }

        /// <summary>
        /// Target for RoundResolvedEventListener on OnRoundResolved.asset.
        /// </summary>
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

        /// <summary>
        /// Target for GameEventListener on OnClashStarted.asset.
        /// </summary>
        public void HandleClashStartedFeedback()
        {
            SetEnemyExpression(NpcExpression.Surprised);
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

            if (onArenaHudRefreshChannel != null)
            {
                onArenaHudRefreshChannel.OnEventRaised.RemoveListener(HandleArenaHudRefresh);
                onArenaHudRefreshChannel.OnEventRaised.AddListener(HandleArenaHudRefresh);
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

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
                onHudVisibilityChannel.OnEventRaised.AddListener(HandleHudVisibility);
            }

            if (onReactionCinematicChannel != null)
            {
                onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReactionCinematic);
                onReactionCinematicChannel.OnEventRaised.AddListener(HandleReactionCinematic);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onStageSetupChannel != null)
            {
                onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
            }

            if (onArenaHudRefreshChannel != null)
            {
                onArenaHudRefreshChannel.OnEventRaised.RemoveListener(HandleArenaHudRefresh);
            }

            if (onStageResultChannel != null)
            {
                onStageResultChannel.OnEventRaised.RemoveListener(HandleStageResult);
            }

            if (onPlayerSelectingChannel != null)
            {
                onPlayerSelectingChannel.OnEventRaised.RemoveListener(HandlePlayerSelecting);
            }

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
            }

            if (onReactionCinematicChannel != null)
            {
                onReactionCinematicChannel.OnEventRaised.RemoveListener(HandleReactionCinematic);
            }
        }

        private void HandleStageSetup(StageSetupPayload payload)
        {
            SetupStage(
                payload.Opponent,
                payload.StageIndex,
                payload.TotalStages,
                payload.RoundNumber,
                payload.PlayerActions,
                payload.PlayerMods,
                payload.PlayerHp,
                payload.PlayerMaxHp,
                payload.EnemyActions,
                payload.EnemyMods,
                payload.EnemyHp,
                payload.EnemyMaxHp);
        }

        private void HandleArenaHudRefresh(ArenaHudRefreshPayload payload)
        {
            UpdateRoundHeader(payload.StageIndex, payload.TotalStages, payload.RoundNumber);
            RefreshHudState(
                payload.PlayerHp,
                payload.EnemyHp,
                payload.PlayerActions,
                payload.PlayerMods,
                payload.EnemyActions,
                payload.EnemyMods);
        }

        private void HandleStageResult(StageResultPayload payload)
        {
            SetEnemyExpression(payload.PlayerWon ? NpcExpression.Defeated : NpcExpression.Happy);
        }

        private void HandlePlayerSelecting()
        {
            _reactionCinematicPlayedThisRound = false;
            SetEnemyExpression(NpcExpression.Idle);
            SetPlayerPose("YOUR MOVE");
        }

        private void HandleHudVisibility(HudVisibilityPayload payload)
        {
            SetHudVisible(payload.Visible, payload.Duration);
        }

        public void SetHudVisible(bool visible, float duration)
        {
            CaptureHudBasePositions();

            if (_hudVisibilityRoutine != null)
            {
                StopCoroutine(_hudVisibilityRoutine);
                _hudVisibilityRoutine = null;
            }

            if (duration <= 0.01f || !gameObject.activeInHierarchy)
            {
                ApplyHudVisibilityImmediate(visible);
                return;
            }

            _hudVisibilityRoutine = StartCoroutine(PlayHudVisibilityRoutine(visible, duration));
        }

        private void HandleReactionCinematic(ReactionCinematicPayload payload)
        {
            EnsureProceduralSprites();
            CaptureBasePositions();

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

        public void SetupStage(
            OpponentProfileSO opponent,
            int stageIndex,
            int totalStages,
            int roundNumber,
            ActionSet playerActions,
            ClashModifiers playerMods,
            int playerHp,
            int playerMaxHp,
            ActionSet enemyActions,
            ClashModifiers enemyMods,
            int enemyHp,
            int enemyMaxHp)
        {
            _currentOpponent = opponent;
            _reactionCinematicPlayedThisRound = false;
            CaptureBasePositions();
            CaptureHudBasePositions();
            EnsureProceduralSprites();

            StopCinematicActorAndZoomCoroutines();
            ResetCinematicVisualsImmediate();
            SetHudVisible(true, 0f);

            if (enemyHudPlate != null && opponent != null)
            {
                enemyHudPlate.SetupCombatant(
                    opponent.opponentName,
                    $"{opponent.stageTitle} · {opponent.difficulty}",
                    enemyMaxHp,
                    enemyHp,
                    enemyActions,
                    enemyMods,
                    opponent.themeColor);
            }

            if (playerHudPlate != null)
            {
                playerHudPlate.SetupCombatant(
                    "CHALLENGER",
                    "Player",
                    playerMaxHp,
                    playerHp,
                    playerActions,
                    playerMods,
                    new Color(0.32f, 0.74f, 0.98f, 1f));
            }

            if (enemyPlatformImage != null && opponent != null)
            {
                enemyPlatformImage.color = Color.Lerp(opponent.themeColor, new Color(0.20f, 0.24f, 0.30f, 1f), 0.6f);
            }

            if (playerPlatformImage != null)
            {
                playerPlatformImage.color = new Color(0.22f, 0.34f, 0.44f, 1f);
            }

            UpdateRoundHeader(stageIndex, totalStages, roundNumber);
            SetEnemyExpression(NpcExpression.Confident);
            SetPlayerPose("READY");
        }

        public void UpdateRoundHeader(int stageIndex, int totalStages, int roundNumber)
        {
            if (stageRoundHeaderText != null && _currentOpponent != null)
            {
                stageRoundHeaderText.text = $"{_currentOpponent.stageTitle}/{totalStages}  ·  Round {roundNumber}";
            }
        }

        public void RefreshHudState(
            int playerHp,
            int enemyHp,
            ActionSet playerActions,
            ClashModifiers playerMods,
            ActionSet enemyActions,
            ClashModifiers enemyMods)
        {
            if (playerHudPlate != null)
            {
                playerHudPlate.UpdateHp(playerHp);
                playerHudPlate.UpdateActionAndUpgrades(playerActions, playerMods);
            }

            if (enemyHudPlate != null)
            {
                enemyHudPlate.UpdateHp(enemyHp);
                enemyHudPlate.UpdateActionAndUpgrades(enemyActions, enemyMods);
            }
        }

        public void SetEnemyExpression(NpcExpression expression)
        {
            if (_currentOpponent == null || enemySpriteImage == null)
            {
                return;
            }

            Sprite exprSprite = _currentOpponent.GetExpressionSprite(expression);
            if (exprSprite != null)
            {
                enemySpriteImage.sprite = exprSprite;
                enemySpriteImage.type = Image.Type.Simple;
                enemySpriteImage.color = Color.white;
                if (enemyFallbackBadgeText != null) enemyFallbackBadgeText.text = string.Empty;
            }
            else
            {
                Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                enemySpriteImage.sprite = rounded;
                enemySpriteImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                enemySpriteImage.color = GetExpressionTint(_currentOpponent.themeColor, expression);
                if (enemyFallbackBadgeText != null)
                {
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
                    enemyFallbackBadgeText.text = $"{_currentOpponent.opponentName.ToUpperInvariant()}\n[{tag}]";
                }
            }
        }

        public void SetPlayerPose(string statusTag)
        {
            if (playerSpriteImage != null)
            {
                if (playerSpriteImage.sprite == null)
                {
                    Sprite rounded = UiFontHelper.GetRoundedRectSprite();
                    playerSpriteImage.sprite = rounded;
                    playerSpriteImage.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                }
                playerSpriteImage.color = new Color(0.22f, 0.56f, 0.88f, 1f);
            }

            if (playerFallbackBadgeText != null)
            {
                playerFallbackBadgeText.text = $"PLAYER\n[{statusTag}]";
            }
        }

        public void PlayOutcomeFeedback(MatchOutcome outcome)
        {
            CaptureBasePositions();
            StopActorRoutines();
            ResetActorTransformsImmediate();

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            if (outcome == MatchOutcome.PlayerWin)
            {
                SetPlayerPose("ATTACK!");
                _playerActorRoutine = StartCoroutine(LungeRoutine(playerActorRect, _playerBasePos, new Vector2(36f, 22f)));
                _enemyActorRoutine = StartCoroutine(ShakeRoutine(enemyActorRect, _enemyBasePos, 14f, 0.35f));
            }
            else if (outcome == MatchOutcome.AIWin)
            {
                SetPlayerPose("HIT!");
                _enemyActorRoutine = StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-36f, -22f)));
                _playerActorRoutine = StartCoroutine(ShakeRoutine(playerActorRect, _playerBasePos, 14f, 0.35f));
            }
            else if (outcome == MatchOutcome.Clash)
            {
                SetPlayerPose("CLASH!");
                _playerActorRoutine = StartCoroutine(LungeRoutine(playerActorRect, _playerBasePos, new Vector2(22f, 14f)));
                _enemyActorRoutine = StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-22f, -14f)));
            }
        }

        private void PlaySemanticActionReaction(ReactionCinematicPayload payload)
        {
            _reactionCinematicPlayedThisRound = true;
            StopActorRoutines();
            ResetActorTransformsImmediate();
            SetBadgeActive(laughBubbleRoot, false);
            SetBadgeActive(cinematicBannerRoot, false);

            SetPlayerPose(payload.PlayerAction.ToString().ToUpperInvariant() + "!");
            SetEnemyExpression(NpcExpression.Surprised);
            if (enemyFallbackBadgeText != null && _currentOpponent != null && _currentOpponent.GetExpressionSprite(NpcExpression.Surprised) == null)
            {
                enemyFallbackBadgeText.text = $"{_currentOpponent.opponentName.ToUpperInvariant()}\n[{payload.AiAction.ToString().ToUpperInvariant()}!]";
            }

            SetReactionBadge(playerReactionBadgeRoot, playerReactionBadgeBg, playerReactionBadgeText, payload.PlayerAction);
            SetReactionBadge(enemyReactionBadgeRoot, enemyReactionBadgeBg, enemyReactionBadgeText, payload.AiAction);

            TryTriggerAnimator(playerActorRect, payload.PlayerAction.ToString());
            TryTriggerAnimator(enemyActorRect, payload.AiAction.ToString());

            if (!gameObject.activeInHierarchy) return;
            float dur = Mathf.Max(0.25f, payload.Duration);
            _playerActorRoutine = StartCoroutine(PlaySemanticActionRoutine(playerActorRect, _playerBasePos, payload.PlayerAction, 1f, dur));
            _enemyActorRoutine = StartCoroutine(PlaySemanticActionRoutine(enemyActorRect, _enemyBasePos, payload.AiAction, -1f, dur));
        }

        private void PlayOutcomeReaction(ReactionCinematicPayload payload)
        {
            _reactionCinematicPlayedThisRound = true;
            StopActorRoutines();
            ResetActorTransformsImmediate();
            SetBadgeActive(playerReactionBadgeRoot, false);
            SetBadgeActive(enemyReactionBadgeRoot, false);
            SetBadgeActive(laughBubbleRoot, false);

            if (!gameObject.activeInHierarchy) return;

            if (payload.GuardTriggered)
            {
                SetPlayerPose("GUARDED!");
                SetEnemyExpression(NpcExpression.Surprised);
                SetCinematicBanner("GUARD SAVED YOU!", new Color(0.14f, 0.56f, 0.72f, 0.94f));
                _playerActorRoutine = StartCoroutine(FlashAndBounceRoutine(playerActorRect, _playerBasePos, playerSpriteImage, new Color(0.32f, 0.90f, 1f, 1f), 0.45f));
                _enemyActorRoutine = StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-24f, -14f)));
                return;
            }

            if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                SetPlayerPose("WIN!");
                SetEnemyExpression(NpcExpression.Angry);
                SetCinematicBanner(payload.IsReversed ? "REVERSED! YOU WIN!" : "COUNTER HIT! YOU WIN!", new Color(0.14f, 0.60f, 0.34f, 0.94f));
                TryTriggerAnimator(playerActorRect, "Win");
                TryTriggerAnimator(enemyActorRect, "Lose");

                _playerActorRoutine = StartCoroutine(LungeRoutine(playerActorRect, _playerBasePos, new Vector2(46f, 26f)));
                _enemyActorRoutine = StartCoroutine(HitShakeAndFlashRoutine(enemyActorRect, _enemyBasePos, enemySpriteImage, 18f, 0.42f));
            }
            else if (payload.Outcome == MatchOutcome.AIWin)
            {
                SetPlayerPose("HIT!");
                SetEnemyExpression(NpcExpression.Happy);
                SetCinematicBanner(payload.IsReversed ? "REVERSED! AI WINS!" : "COUNTERED! AI WINS!", new Color(0.72f, 0.18f, 0.22f, 0.94f));
                TryTriggerAnimator(playerActorRect, "Lose");
                TryTriggerAnimator(enemyActorRect, "Win");

                _enemyActorRoutine = StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-46f, -26f)));
                _playerActorRoutine = StartCoroutine(HitShakeAndFlashRoutine(playerActorRect, _playerBasePos, playerSpriteImage, 18f, 0.42f));
            }
            else
            {
                SetPlayerPose("DRAW!");
                SetEnemyExpression(NpcExpression.Confident);
                SetCinematicBanner("DRAW! NO DAMAGE", new Color(0.54f, 0.46f, 0.16f, 0.94f));
                _playerActorRoutine = StartCoroutine(LungeRoutine(playerActorRect, _playerBasePos, new Vector2(18f, 10f)));
                _enemyActorRoutine = StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-18f, -10f)));
            }
        }

        private void PlayWinnerZoom(ReactionCinematicPayload payload)
        {
            SetBadgeActive(playerReactionBadgeRoot, false);
            SetBadgeActive(enemyReactionBadgeRoot, false);
            SetBadgeActive(laughBubbleRoot, false);

            bool aiWon = payload.Outcome == MatchOutcome.AIWin;
            bool hasWinner = payload.Outcome == MatchOutcome.PlayerWin || aiWon;
            RectTransform targetActor = aiWon ? enemyActorRect : playerActorRect;
            float targetScale = hasWinner ? 1.42f : 1.20f;

            if (payload.GuardTriggered)
            {
                SetCinematicBanner("GUARD SHIELD ACTIVATED!", new Color(0.14f, 0.56f, 0.72f, 0.94f));
            }
            else if (payload.Outcome == MatchOutcome.PlayerWin)
            {
                SetCinematicBanner("CHALLENGER WINS THE ROUND!", new Color(0.14f, 0.62f, 0.36f, 0.95f));
            }
            else if (aiWon)
            {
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
            _zoomRoutine = StartCoroutine(ZoomStageRoutine(targetActor, targetScale, 78f, duration * 0.42f, holdPulseTarget: hasWinner));
        }

        private void PlayWinnerLaugh(ReactionCinematicPayload payload)
        {
            StopLaughRoutine();
            SetBadgeActive(playerReactionBadgeRoot, false);
            SetBadgeActive(enemyReactionBadgeRoot, false);

            bool aiWon = payload.Outcome == MatchOutcome.AIWin;
            RectTransform winnerRect = aiWon ? enemyActorRect : playerActorRect;
            string foeName = _currentOpponent != null ? _currentOpponent.opponentName.ToUpperInvariant() : "OPPONENT";

            if (aiWon)
            {
                SetEnemyExpression(NpcExpression.Laugh);
                SetPlayerPose("DEFEATED...");
                SetCinematicBanner($"{foeName} LAUGHS IN VICTORY!", new Color(0.78f, 0.20f, 0.24f, 0.95f));
            }
            else
            {
                SetPlayerPose("HAHAHA!");
                SetEnemyExpression(NpcExpression.Angry);
                SetCinematicBanner("CHALLENGER LAUGHS IN VICTORY!", new Color(0.14f, 0.64f, 0.36f, 0.95f));
            }

            TryTriggerAnimator(winnerRect, "Laugh");

            if (laughBubbleRoot != null && laughBubbleRect != null && winnerRect != null)
            {
                laughBubbleRoot.SetActive(true);
                laughBubbleRect.anchoredPosition = winnerRect.anchoredPosition + (aiWon ? new Vector2(-190f, 70f) : new Vector2(195f, 75f));
                if (laughBubbleText != null)
                {
                    laughBubbleText.text = aiWon ? "MWUHAHA!\nHA! HA!" : "HA! HA! HA!";
                }
            }

            if (!gameObject.activeInHierarchy) return;

            float duration = Mathf.Max(0.5f, payload.Duration);
            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            _zoomRoutine = StartCoroutine(ZoomStageRoutine(winnerRect, 1.48f, 86f, 0.28f, holdPulseTarget: false));
            _laughRoutine = StartCoroutine(PlayLaughRoutine(winnerRect, aiWon ? _enemyBasePos : _playerBasePos, duration));
        }

        private void PlayCinematicReset(float duration)
        {
            StopLaughRoutine();
            StopActorRoutines();
            ResetActorTransformsImmediate();
            SetBadgeActive(playerReactionBadgeRoot, false);
            SetBadgeActive(enemyReactionBadgeRoot, false);
            SetBadgeActive(laughBubbleRoot, false);
            SetBadgeActive(cinematicBannerRoot, false);

            if (!gameObject.activeInHierarchy || duration <= 0.01f)
            {
                ResetZoomAndLetterboxImmediate();
                return;
            }

            if (_zoomRoutine != null) StopCoroutine(_zoomRoutine);
            _zoomRoutine = StartCoroutine(ResetZoomRoutine(duration));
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
            if (_playerActorRoutine != null) { StopCoroutine(_playerActorRoutine); _playerActorRoutine = null; }
            if (_enemyActorRoutine != null) { StopCoroutine(_enemyActorRoutine); _enemyActorRoutine = null; }
        }

        private void ResetActorTransformsImmediate()
        {
            if (enemyActorRect != null)
            {
                enemyActorRect.anchoredPosition = _enemyBasePos;
                enemyActorRect.localRotation = Quaternion.identity;
                enemyActorRect.localScale = Vector3.one;
            }
            if (playerActorRect != null)
            {
                playerActorRect.anchoredPosition = _playerBasePos;
                playerActorRect.localRotation = Quaternion.identity;
                playerActorRect.localScale = Vector3.one;
            }
        }

        private void ResetZoomAndLetterboxImmediate()
        {
            if (arenaStageContainer != null)
            {
                arenaStageContainer.anchoredPosition = Vector2.zero;
                arenaStageContainer.localScale = Vector3.one;
            }
            SetLetterboxHeight(0f);
        }

        private void ResetCinematicVisualsImmediate()
        {
            ResetActorTransformsImmediate();
            ResetZoomAndLetterboxImmediate();
            SetBadgeActive(playerReactionBadgeRoot, false);
            SetBadgeActive(enemyReactionBadgeRoot, false);
            SetBadgeActive(laughBubbleRoot, false);
            SetBadgeActive(cinematicBannerRoot, false);
        }

        private void SetLetterboxHeight(float height)
        {
            if (letterboxTopRect != null)
            {
                letterboxTopRect.sizeDelta = new Vector2(letterboxTopRect.sizeDelta.x, height);
            }
            if (letterboxBottomRect != null)
            {
                letterboxBottomRect.sizeDelta = new Vector2(letterboxBottomRect.sizeDelta.x, height);
            }
        }

        private void SetReactionBadge(GameObject rootObj, Image bgImg, Text txt, ActionType action)
        {
            if (rootObj != null) rootObj.SetActive(true);
            if (bgImg != null)
            {
                EnsureRoundedSliced(bgImg);
                bgImg.color = GetActionBadgeColor(action);
            }
            if (txt != null)
            {
                txt.text = $"{action.ToString().ToUpperInvariant()}!";
            }
        }

        private void SetCinematicBanner(string label, Color bgColor)
        {
            if (cinematicBannerRoot != null) cinematicBannerRoot.SetActive(true);
            if (cinematicBannerBg != null)
            {
                EnsureRoundedSliced(cinematicBannerBg);
                cinematicBannerBg.color = bgColor;
            }
            if (cinematicBannerText != null)
            {
                cinematicBannerText.text = label;
            }
        }

        private static void SetBadgeActive(GameObject obj, bool active)
        {
            if (obj != null) obj.SetActive(active);
        }

        private void EnsureProceduralSprites()
        {
            EnsureRoundedSliced(playerReactionBadgeBg);
            EnsureRoundedSliced(enemyReactionBadgeBg);
            EnsureRoundedSliced(laughBubbleBg);
            EnsureRoundedSliced(cinematicBannerBg);
            EnsureRoundedSliced(playerSpriteImage);
            if (enemySpriteImage != null && enemySpriteImage.sprite == null)
            {
                EnsureRoundedSliced(enemySpriteImage);
            }
        }

        private static void EnsureRoundedSliced(Image img)
        {
            if (img == null || img.sprite != null) return;
            Sprite rounded = UiFontHelper.GetRoundedRectSprite();
            img.sprite = rounded;
            img.type = rounded != null && rounded.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        private void CaptureBasePositions()
        {
            if (_basePosCaptured) return;
            if (enemyActorRect != null) _enemyBasePos = enemyActorRect.anchoredPosition;
            if (playerActorRect != null) _playerBasePos = playerActorRect.anchoredPosition;
            _basePosCaptured = true;
        }

        private void CaptureHudBasePositions()
        {
            if (_hudBaseCaptured) return;
            if (enemyHudRect != null) _enemyHudBasePos = enemyHudRect.anchoredPosition;
            if (playerHudRect != null) _playerHudBasePos = playerHudRect.anchoredPosition;
            if (headerRect != null) _headerBasePos = headerRect.anchoredPosition;
            if (enemyHudRect != null || playerHudRect != null || headerRect != null)
            {
                _hudBaseCaptured = true;
            }
        }

        private void ApplyHudVisibilityImmediate(bool visible)
        {
            if (enemyHudRect != null) enemyHudRect.anchoredPosition = visible ? _enemyHudBasePos : _enemyHudBasePos + new Vector2(-260f, 80f);
            if (playerHudRect != null) playerHudRect.anchoredPosition = visible ? _playerHudBasePos : _playerHudBasePos + new Vector2(260f, -80f);
            if (headerRect != null) headerRect.anchoredPosition = visible ? _headerBasePos : _headerBasePos + new Vector2(0f, 90f);

            SetCanvasGroup(enemyHudCanvasGroup, visible ? 1f : 0f, visible);
            SetCanvasGroup(playerHudCanvasGroup, visible ? 1f : 0f, visible);
            SetCanvasGroup(headerCanvasGroup, visible ? 1f : 0f, visible);
        }

        private static void SetCanvasGroup(CanvasGroup cg, float alpha, bool interactable)
        {
            if (cg == null) return;
            cg.alpha = alpha;
            cg.interactable = interactable;
            cg.blocksRaycasts = interactable;
        }

        private IEnumerator PlayHudVisibilityRoutine(bool visible, float duration)
        {
            Vector2 eStart = enemyHudRect != null ? enemyHudRect.anchoredPosition : _enemyHudBasePos;
            Vector2 eTarget = visible ? _enemyHudBasePos : _enemyHudBasePos + new Vector2(-260f, 80f);
            Vector2 pStart = playerHudRect != null ? playerHudRect.anchoredPosition : _playerHudBasePos;
            Vector2 pTarget = visible ? _playerHudBasePos : _playerHudBasePos + new Vector2(260f, -80f);
            Vector2 hStart = headerRect != null ? headerRect.anchoredPosition : _headerBasePos;
            Vector2 hTarget = visible ? _headerBasePos : _headerBasePos + new Vector2(0f, 90f);

            float startAlpha = enemyHudCanvasGroup != null ? enemyHudCanvasGroup.alpha : (visible ? 0f : 1f);
            float targetAlpha = visible ? 1f : 0f;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (enemyHudRect != null) enemyHudRect.anchoredPosition = Vector2.Lerp(eStart, eTarget, t);
                if (playerHudRect != null) playerHudRect.anchoredPosition = Vector2.Lerp(pStart, pTarget, t);
                if (headerRect != null) headerRect.anchoredPosition = Vector2.Lerp(hStart, hTarget, t);

                float a = Mathf.Lerp(startAlpha, targetAlpha, t);
                SetCanvasGroup(enemyHudCanvasGroup, a, false);
                SetCanvasGroup(playerHudCanvasGroup, a, false);
                SetCanvasGroup(headerCanvasGroup, a, false);
                yield return null;
            }

            ApplyHudVisibilityImmediate(visible);
            _hudVisibilityRoutine = null;
        }

        private Vector2 ComputeClampedZoomOffset(RectTransform targetActor, float targetScale)
        {
            if (arenaStageContainer == null || targetActor == null) return Vector2.zero;

            Vector3 localPoint = arenaStageContainer.InverseTransformPoint(targetActor.position);
            Vector2 rawOffset = new Vector2(-localPoint.x * targetScale, -localPoint.y * targetScale);

            Rect stageRect = arenaStageContainer.rect;
            float maxX = Mathf.Max(0f, (targetScale - 1f) * stageRect.width * 0.5f);
            float maxY = Mathf.Max(0f, (targetScale - 1f) * stageRect.height * 0.5f);

            return new Vector2(Mathf.Clamp(rawOffset.x, -maxX, maxX), Mathf.Clamp(rawOffset.y, -maxY, maxY));
        }

        private IEnumerator ZoomStageRoutine(RectTransform targetActor, float targetScale, float letterboxHeight, float zoomDuration, bool holdPulseTarget)
        {
            if (arenaStageContainer == null) yield break;

            Vector2 startPos = arenaStageContainer.anchoredPosition;
            Vector3 startScale = arenaStageContainer.localScale;
            Vector2 endPos = ComputeClampedZoomOffset(targetActor, targetScale);
            Vector3 endScale = new Vector3(targetScale, targetScale, 1f);
            float startBar = letterboxTopRect != null ? letterboxTopRect.sizeDelta.y : 0f;

            float elapsed = 0f;
            float dur = Mathf.Max(0.15f, zoomDuration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                arenaStageContainer.anchoredPosition = Vector2.Lerp(startPos, endPos, t);
                arenaStageContainer.localScale = Vector3.Lerp(startScale, endScale, t);
                SetLetterboxHeight(Mathf.Lerp(startBar, letterboxHeight, t));
                yield return null;
            }

            arenaStageContainer.anchoredPosition = endPos;
            arenaStageContainer.localScale = endScale;
            SetLetterboxHeight(letterboxHeight);

            if (holdPulseTarget && targetActor != null)
            {
                float pulseElapsed = 0f;
                while (pulseElapsed < 1.5f)
                {
                    pulseElapsed += Time.deltaTime;
                    float s = 1.04f + Mathf.Sin(pulseElapsed * 10f) * 0.04f;
                    targetActor.localScale = new Vector3(s, s, 1f);
                    yield return null;
                }
            }
        }

        private IEnumerator ResetZoomRoutine(float duration)
        {
            if (arenaStageContainer == null)
            {
                SetLetterboxHeight(0f);
                yield break;
            }

            Vector2 startPos = arenaStageContainer.anchoredPosition;
            Vector3 startScale = arenaStageContainer.localScale;
            float startBar = letterboxTopRect != null ? letterboxTopRect.sizeDelta.y : 0f;

            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                arenaStageContainer.anchoredPosition = Vector2.Lerp(startPos, Vector2.zero, t);
                arenaStageContainer.localScale = Vector3.Lerp(startScale, Vector3.one, t);
                SetLetterboxHeight(Mathf.Lerp(startBar, 0f, t));
                yield return null;
            }

            ResetZoomAndLetterboxImmediate();
            _zoomRoutine = null;
        }

        private IEnumerator PlayLaughRoutine(RectTransform winnerRect, Vector2 basePos, float duration)
        {
            if (winnerRect == null) yield break;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float laughWave = Mathf.Abs(Mathf.Sin(elapsed * 15f));
                float tilt = Mathf.Sin(elapsed * 15f) * 6f;

                winnerRect.anchoredPosition = basePos + new Vector2(0f, laughWave * 16f);
                winnerRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
                winnerRect.localScale = new Vector3(1f + laughWave * 0.05f, 1f - laughWave * 0.03f, 1f);

                if (laughBubbleRect != null)
                {
                    float bScale = 1f + laughWave * 0.14f;
                    laughBubbleRect.localScale = new Vector3(bScale, bScale, 1f);
                }

                yield return null;
            }

            winnerRect.anchoredPosition = basePos;
            winnerRect.localRotation = Quaternion.identity;
            winnerRect.localScale = Vector3.one;
            if (laughBubbleRect != null) laughBubbleRect.localScale = Vector3.one;
            _laughRoutine = null;
        }

        private static IEnumerator PlaySemanticActionRoutine(
            RectTransform target,
            Vector2 basePos,
            ActionType action,
            float directionSign,
            float duration)
        {
            if (target == null) yield break;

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
                        target.anchoredPosition = basePos + new Vector2(0f, -16f * p);
                        target.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.16f, 0.84f, 1f), p);
                    }
                    else if (t < 0.72f)
                    {
                        float p = Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.37f);
                        target.anchoredPosition = basePos + new Vector2(10f * directionSign * p, Mathf.Lerp(-16f, 24f, p));
                        target.localScale = Vector3.Lerp(new Vector3(1.16f, 0.84f, 1f), new Vector3(0.94f, 1.12f, 1f), p);
                    }
                    else
                    {
                        float p = Mathf.SmoothStep(0f, 1f, (t - 0.72f) / 0.28f);
                        target.anchoredPosition = Vector2.Lerp(basePos + new Vector2(10f * directionSign, 24f), basePos, p);
                        target.localScale = Vector3.Lerp(new Vector3(0.94f, 1.12f, 1f), Vector3.one, p);
                    }
                }
                else if (action == ActionType.Paper)
                {
                    // Wide sweeping guard/wrap motion
                    float wave = Mathf.Sin(t * Mathf.PI * 2f);
                    float env = Mathf.Sin(t * Mathf.PI);
                    target.anchoredPosition = basePos + new Vector2(wave * 26f * directionSign, env * 12f);
                    target.localRotation = Quaternion.Euler(0f, 0f, -wave * 7f * directionSign);
                    float s = 1f + env * 0.08f;
                    target.localScale = new Vector3(s, s, 1f);
                }
                else
                {
                    // Double quick diagonal cross-slash
                    float snip = Mathf.Sin(t * Mathf.PI * 4f);
                    float env = Mathf.Sin(t * Mathf.PI);
                    target.anchoredPosition = basePos + new Vector2(snip * 20f * directionSign, Mathf.Abs(snip) * 14f);
                    target.localRotation = Quaternion.Euler(0f, 0f, snip * -12f * directionSign);
                    float s = 1f + env * 0.06f;
                    target.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            target.anchoredPosition = basePos;
            target.localRotation = Quaternion.identity;
            target.localScale = Vector3.one;
        }

        private static IEnumerator HitShakeAndFlashRoutine(
            RectTransform target,
            Vector2 basePos,
            Image targetImage,
            float magnitude,
            float duration)
        {
            Color originalColor = targetImage != null ? targetImage.color : Color.white;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float damper = 1f - progress;

                if (target != null)
                {
                    Vector2 offset = Random.insideUnitCircle * (magnitude * damper);
                    target.anchoredPosition = basePos + offset;
                }

                if (targetImage != null)
                {
                    targetImage.color = Color.Lerp(new Color(1f, 0.35f, 0.35f, 1f), originalColor, progress);
                }

                yield return null;
            }

            if (target != null) target.anchoredPosition = basePos;
            if (targetImage != null) targetImage.color = originalColor;
        }

        private static IEnumerator FlashAndBounceRoutine(
            RectTransform target,
            Vector2 basePos,
            Image targetImage,
            Color flashColor,
            float duration)
        {
            Color originalColor = targetImage != null ? targetImage.color : Color.white;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float bounce = Mathf.Sin(t * Mathf.PI);
                if (target != null)
                {
                    target.anchoredPosition = basePos + new Vector2(0f, bounce * 18f);
                    float s = 1f + bounce * 0.1f;
                    target.localScale = new Vector3(s, s, 1f);
                }
                if (targetImage != null)
                {
                    targetImage.color = Color.Lerp(flashColor, originalColor, t);
                }
                yield return null;
            }

            if (target != null)
            {
                target.anchoredPosition = basePos;
                target.localScale = Vector3.one;
            }
            if (targetImage != null) targetImage.color = originalColor;
        }

        private static void TryTriggerAnimator(RectTransform target, string triggerName)
        {
            if (target == null || string.IsNullOrEmpty(triggerName)) return;
            Animator anim = target.GetComponent<Animator>();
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

        private static IEnumerator ShakeRoutine(RectTransform target, Vector2 basePos, float magnitude, float duration)
        {
            if (target == null) yield break;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float damper = 1f - (elapsed / duration);
                Vector2 offset = Random.insideUnitCircle * (magnitude * damper);
                target.anchoredPosition = basePos + offset;
                yield return null;
            }
            target.anchoredPosition = basePos;
        }

        private static IEnumerator LungeRoutine(RectTransform target, Vector2 basePos, Vector2 delta)
        {
            if (target == null) yield break;
            const float halfDuration = 0.12f;
            float t = 0f;
            while (t < halfDuration)
            {
                t += Time.deltaTime;
                target.anchoredPosition = Vector2.Lerp(basePos, basePos + delta, t / halfDuration);
                yield return null;
            }
            t = 0f;
            while (t < halfDuration)
            {
                t += Time.deltaTime;
                target.anchoredPosition = Vector2.Lerp(basePos + delta, basePos, t / halfDuration);
                yield return null;
            }
            target.anchoredPosition = basePos;
        }
    }
}
