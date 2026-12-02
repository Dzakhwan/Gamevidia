using System.Collections;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Screen-space battle HUD: cross-corner combatant plates, stage/round header,
    /// and their slide/fade visibility during cinematics.
    /// </summary>
    public sealed class ArenaHudView : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private StageSetupEventChannelSO onStageSetupChannel;
        [SerializeField] private ArenaHudRefreshEventChannelSO onArenaHudRefreshChannel;
        [SerializeField] private HudVisibilityEventChannelSO onHudVisibilityChannel;

        [Header("HUD Plates (Cross-Corner)")]
        [SerializeField] private CombatantHudPlate enemyHudPlate;
        [SerializeField] private CombatantHudPlate playerHudPlate;

        [Header("Header")]
        [SerializeField] private Text stageRoundHeaderText;

        [Header("Visibility Targets")]
        [SerializeField] private CanvasGroup enemyHudCanvasGroup;
        [SerializeField] private RectTransform enemyHudRect;
        [SerializeField] private CanvasGroup playerHudCanvasGroup;
        [SerializeField] private RectTransform playerHudRect;
        [SerializeField] private CanvasGroup headerCanvasGroup;
        [SerializeField] private RectTransform headerRect;

        private static readonly Vector2 EnemyHiddenOffset = new Vector2(-260f, 80f);
        private static readonly Vector2 PlayerHiddenOffset = new Vector2(260f, -80f);
        private static readonly Vector2 HeaderHiddenOffset = new Vector2(0f, 90f);

        private OpponentProfileSO _currentOpponent;
        private Vector2 _enemyHudBasePos;
        private Vector2 _playerHudBasePos;
        private Vector2 _headerBasePos;
        private bool _hudBaseCaptured;
        private Coroutine _hudVisibilityRoutine;

        public CombatantHudPlate EnemyHudPlate => enemyHudPlate;
        public CombatantHudPlate PlayerHudPlate => playerHudPlate;

        public void BindReferences(
            CombatantHudPlate enemyPlate,
            CombatantHudPlate playerPlate,
            Text headerText,
            CanvasGroup eHudCg,
            CanvasGroup pHudCg,
            CanvasGroup hdrCg)
        {
            enemyHudPlate = enemyPlate;
            playerHudPlate = playerPlate;
            stageRoundHeaderText = headerText;
            enemyHudCanvasGroup = eHudCg;
            enemyHudRect = enemyPlate != null ? enemyPlate.GetComponent<RectTransform>() : null;
            playerHudCanvasGroup = pHudCg;
            playerHudRect = playerPlate != null ? playerPlate.GetComponent<RectTransform>() : null;
            headerCanvasGroup = hdrCg;
            headerRect = headerText != null ? headerText.rectTransform : null;
            CaptureHudBasePositions();
        }

        public void BindEventChannels(
            StageSetupEventChannelSO stageSetupChannel,
            ArenaHudRefreshEventChannelSO arenaHudRefreshChannel,
            HudVisibilityEventChannelSO hudVisibilityChannel)
        {
            UnsubscribeChannels();

            if (stageSetupChannel != null) onStageSetupChannel = stageSetupChannel;
            if (arenaHudRefreshChannel != null) onArenaHudRefreshChannel = arenaHudRefreshChannel;
            if (hudVisibilityChannel != null) onHudVisibilityChannel = hudVisibilityChannel;

            if (isActiveAndEnabled)
            {
                SubscribeChannels();
            }
        }

        private void Awake()
        {
            CaptureHudBasePositions();
        }

        private void OnEnable()
        {
            SubscribeChannels();
        }

        private void OnDisable()
        {
            UnsubscribeChannels();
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

            if (onHudVisibilityChannel != null)
            {
                onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
                onHudVisibilityChannel.OnEventRaised.AddListener(HandleHudVisibility);
            }
        }

        private void UnsubscribeChannels()
        {
            if (onStageSetupChannel != null) onStageSetupChannel.OnEventRaised.RemoveListener(HandleStageSetup);
            if (onArenaHudRefreshChannel != null) onArenaHudRefreshChannel.OnEventRaised.RemoveListener(HandleArenaHudRefresh);
            if (onHudVisibilityChannel != null) onHudVisibilityChannel.OnEventRaised.RemoveListener(HandleHudVisibility);
        }

        private void HandleStageSetup(StageSetupPayload payload)
        {
            SetupStage(
                payload.Opponent,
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
            UpdateRoundHeader(payload.TotalStages, payload.RoundNumber);
            RefreshHudState(
                payload.PlayerHp,
                payload.EnemyHp,
                payload.PlayerActions,
                payload.PlayerMods,
                payload.EnemyActions,
                payload.EnemyMods);
        }

        private void HandleHudVisibility(HudVisibilityPayload payload)
        {
            SetHudVisible(payload.Visible, payload.Duration);
        }

        public void SetupStage(
            OpponentProfileSO opponent,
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
            CaptureHudBasePositions();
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

            UpdateRoundHeader(totalStages, roundNumber);
        }

        public void UpdateRoundHeader(int totalStages, int roundNumber)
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
            if (enemyHudRect != null) enemyHudRect.anchoredPosition = visible ? _enemyHudBasePos : _enemyHudBasePos + EnemyHiddenOffset;
            if (playerHudRect != null) playerHudRect.anchoredPosition = visible ? _playerHudBasePos : _playerHudBasePos + PlayerHiddenOffset;
            if (headerRect != null) headerRect.anchoredPosition = visible ? _headerBasePos : _headerBasePos + HeaderHiddenOffset;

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
            Vector2 eTarget = visible ? _enemyHudBasePos : _enemyHudBasePos + EnemyHiddenOffset;
            Vector2 pStart = playerHudRect != null ? playerHudRect.anchoredPosition : _playerHudBasePos;
            Vector2 pTarget = visible ? _playerHudBasePos : _playerHudBasePos + PlayerHiddenOffset;
            Vector2 hStart = headerRect != null ? headerRect.anchoredPosition : _headerBasePos;
            Vector2 hTarget = visible ? _headerBasePos : _headerBasePos + HeaderHiddenOffset;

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
    }
}
