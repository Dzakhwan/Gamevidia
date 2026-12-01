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
    /// Reacts to ScriptableObject Event Channels and Inspector Event Listeners.
    /// </summary>
    public sealed class BattleArenaView : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private StageSetupEventChannelSO onStageSetupChannel;
        [SerializeField] private ArenaHudRefreshEventChannelSO onArenaHudRefreshChannel;
        [SerializeField] private StageResultEventChannelSO onStageResultChannel;
        [SerializeField] private GameEventChannelSO onPlayerSelectingChannel;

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

        private OpponentProfileSO _currentOpponent;
        private Vector2 _enemyBasePos;
        private Vector2 _playerBasePos;
        private bool _basePosCaptured;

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
        }

        public void BindEventChannels(
            StageSetupEventChannelSO stageSetupChannel,
            ArenaHudRefreshEventChannelSO arenaHudRefreshChannel,
            StageResultEventChannelSO stageResultChannel,
            GameEventChannelSO playerSelectingChannel)
        {
            UnsubscribeChannels();

            if (stageSetupChannel != null) onStageSetupChannel = stageSetupChannel;
            if (arenaHudRefreshChannel != null) onArenaHudRefreshChannel = arenaHudRefreshChannel;
            if (stageResultChannel != null) onStageResultChannel = stageResultChannel;
            if (playerSelectingChannel != null) onPlayerSelectingChannel = playerSelectingChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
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
            PlayOutcomeFeedback(evt.Outcome);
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
            PlayOutcomeFeedback(MatchOutcome.Clash);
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
            SetEnemyExpression(NpcExpression.Idle);
            SetPlayerPose("YOUR MOVE");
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
            CaptureBasePositions();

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
                enemySpriteImage.color = Color.white;
                if (enemyFallbackBadgeText != null) enemyFallbackBadgeText.text = string.Empty;
            }
            else
            {
                enemySpriteImage.sprite = UiFontHelper.GetRoundedRectSprite();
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
                        _ => "READY"
                    };
                    enemyFallbackBadgeText.text = $"{_currentOpponent.opponentName.ToUpperInvariant()}\n[{tag}]";
                }
            }
        }

        public void SetPlayerPose(string statusTag)
        {
            if (playerSpriteImage != null && playerSpriteImage.sprite == null)
            {
                playerSpriteImage.sprite = UiFontHelper.GetRoundedRectSprite();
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
            StopAllCoroutines();
            if (enemyActorRect != null) enemyActorRect.anchoredPosition = _enemyBasePos;
            if (playerActorRect != null) playerActorRect.anchoredPosition = _playerBasePos;

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            if (outcome == MatchOutcome.PlayerWin)
            {
                SetPlayerPose("ATTACK!");
                StartCoroutine(LungeRoutine(playerActorRect, _playerBasePos, new Vector2(36f, 22f)));
                StartCoroutine(ShakeRoutine(enemyActorRect, _enemyBasePos, 14f, 0.35f));
            }
            else if (outcome == MatchOutcome.AIWin)
            {
                SetPlayerPose("HIT!");
                StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-36f, -22f)));
                StartCoroutine(ShakeRoutine(playerActorRect, _playerBasePos, 14f, 0.35f));
            }
            else if (outcome == MatchOutcome.Clash)
            {
                SetPlayerPose("CLASH!");
                StartCoroutine(LungeRoutine(playerActorRect, _playerBasePos, new Vector2(22f, 14f)));
                StartCoroutine(LungeRoutine(enemyActorRect, _enemyBasePos, new Vector2(-22f, -14f)));
            }
        }

        private void CaptureBasePositions()
        {
            if (_basePosCaptured) return;
            if (enemyActorRect != null) _enemyBasePos = enemyActorRect.anchoredPosition;
            if (playerActorRect != null) _playerBasePos = playerActorRect.anchoredPosition;
            _basePosCaptured = true;
        }

        private static Color GetExpressionTint(Color baseColor, NpcExpression expr)
        {
            return expr switch
            {
                NpcExpression.Angry => Color.Lerp(baseColor, new Color(0.95f, 0.25f, 0.25f, 1f), 0.45f),
                NpcExpression.Surprised => Color.Lerp(baseColor, new Color(0.98f, 0.85f, 0.30f, 1f), 0.35f),
                NpcExpression.Happy => Color.Lerp(baseColor, new Color(0.35f, 0.95f, 0.55f, 1f), 0.3f),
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
