using System;
using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Events
{
    [Serializable]
    public struct ClashUpdateData
    {
        public float TimeRemaining;
        public int PlayerInputs;
        public int PlayerMaxInputs;
        public int PlayerScore;
        public int AiScore;
        public bool InputAccepted;
        public bool InputCapped;

        public ClashUpdateData(
            float timeRemaining,
            int playerInputs,
            int playerMaxInputs,
            int playerScore,
            int aiScore,
            bool inputAccepted,
            bool inputCapped)
        {
            TimeRemaining = timeRemaining;
            PlayerInputs = playerInputs;
            PlayerMaxInputs = playerMaxInputs;
            PlayerScore = playerScore;
            AiScore = aiScore;
            InputAccepted = inputAccepted;
            InputCapped = inputCapped;
        }
    }

    [Serializable]
    public struct StageSetupPayload
    {
        public OpponentProfileSO Opponent;
        public int StageIndex;
        public int TotalStages;
        public int RoundNumber;
        public ActionSet PlayerActions;
        public ClashModifiers PlayerMods;
        public int PlayerHp;
        public int PlayerMaxHp;
        public ActionSet EnemyActions;
        public ClashModifiers EnemyMods;
        public int EnemyHp;
        public int EnemyMaxHp;
        public ActionVisualSetSO ActionVisualSet;

        public StageSetupPayload(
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
            int enemyMaxHp,
            ActionVisualSetSO actionVisualSet)
        {
            Opponent = opponent;
            StageIndex = stageIndex;
            TotalStages = totalStages;
            RoundNumber = roundNumber;
            PlayerActions = playerActions;
            PlayerMods = playerMods;
            PlayerHp = playerHp;
            PlayerMaxHp = playerMaxHp;
            EnemyActions = enemyActions;
            EnemyMods = enemyMods;
            EnemyHp = enemyHp;
            EnemyMaxHp = enemyMaxHp;
            ActionVisualSet = actionVisualSet;
        }
    }

    [Serializable]
    public struct ArenaHudRefreshPayload
    {
        public int StageIndex;
        public int TotalStages;
        public int RoundNumber;
        public int PlayerHp;
        public int EnemyHp;
        public ActionSet PlayerActions;
        public ClashModifiers PlayerMods;
        public ActionSet EnemyActions;
        public ClashModifiers EnemyMods;
        public ActionVisualSetSO ActionVisualSet;

        public ArenaHudRefreshPayload(
            int stageIndex,
            int totalStages,
            int roundNumber,
            int playerHp,
            int enemyHp,
            ActionSet playerActions,
            ClashModifiers playerMods,
            ActionSet enemyActions,
            ClashModifiers enemyMods,
            ActionVisualSetSO actionVisualSet)
        {
            StageIndex = stageIndex;
            TotalStages = totalStages;
            RoundNumber = roundNumber;
            PlayerHp = playerHp;
            EnemyHp = enemyHp;
            PlayerActions = playerActions;
            PlayerMods = playerMods;
            EnemyActions = enemyActions;
            EnemyMods = enemyMods;
            ActionVisualSet = actionVisualSet;
        }
    }

    [Serializable]
    public struct AttackRevealPayload
    {
        public ActionType PlayerAction;
        public int PlayerLevel;
        public ActionType AiAction;
        public int AiLevel;
        public MatchOutcome Outcome;
        public string OpponentName;
        public bool IsReversed;
        public bool GuardActive;
        public ActionType? LockedEnemyAction;
        public PowerUpType? EnemySkillUsed;
        public ActionVisualSetSO ActionVisualSet;

        public AttackRevealPayload(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            MatchOutcome outcome,
            string opponentName,
            bool isReversed = false,
            ActionVisualSetSO actionVisualSet = null,
            bool guardActive = false,
            ActionType? lockedEnemyAction = null,
            PowerUpType? enemySkillUsed = null)
        {
            PlayerAction = playerAction;
            PlayerLevel = playerLevel;
            AiAction = aiAction;
            AiLevel = aiLevel;
            Outcome = outcome;
            OpponentName = opponentName;
            IsReversed = isReversed;
            ActionVisualSet = actionVisualSet;
            GuardActive = guardActive;
            LockedEnemyAction = lockedEnemyAction;
            EnemySkillUsed = enemySkillUsed;
        }
    }

    public readonly struct PeekPreviewPayload
    {
        public readonly IReadOnlyList<CardInstance> EnemyHand;
        public readonly string OpponentName;
        public readonly ActionVisualSetSO ActionVisualSet;
        public readonly float DurationSeconds;

        public PeekPreviewPayload(
            IReadOnlyList<CardInstance> enemyHand,
            string opponentName,
            ActionVisualSetSO actionVisualSet,
            float durationSeconds = 2.8f)
        {
            EnemyHand = enemyHand;
            OpponentName = opponentName;
            ActionVisualSet = actionVisualSet;
            DurationSeconds = durationSeconds;
        }
    }

    public static class PeekPreviewNotifier
    {
        public static event Action<PeekPreviewPayload> OnPeekPreviewRequested;

        public static void Raise(PeekPreviewPayload payload)
        {
            OnPeekPreviewRequested?.Invoke(payload);
        }
    }

    public static class DeckSpinWheelNotifier
    {
        public static event Action<float> OnDeckSpinRequested;

        public static void Raise(float durationSeconds)
        {
            OnDeckSpinRequested?.Invoke(durationSeconds);
        }
    }

    [Serializable]
    public struct HandUpdatedPayload
    {
        public IReadOnlyList<CardInstance> Hand;
        public ActionSet PlayerActions;
        public ActionVisualSetSO ActionVisualSet;
        public int DiscardsRemaining;
        public int MaxDiscardsPerRound;
        public int PowerUpsRemaining;
        public int MaxPowerUpsPerRound;
        public int DrawPileCount;
        public int DiscardPileCount;
        public bool InputEnabled;
        public ActionType? LockedPlayerAction;

        /// <summary>Card-type levels (basic and power-up) for the level shown on each card.</summary>
        public CardProgression CardLevels;

        public HandUpdatedPayload(
            IReadOnlyList<CardInstance> hand,
            ActionSet playerActions,
            ActionVisualSetSO actionVisualSet,
            int discardsRemaining,
            int maxDiscardsPerRound,
            int powerUpsRemaining,
            int maxPowerUpsPerRound,
            int drawPileCount,
            int discardPileCount,
            bool inputEnabled,
            CardProgression cardLevels = null,
            ActionType? lockedPlayerAction = null)
        {
            CardLevels = cardLevels;
            LockedPlayerAction = lockedPlayerAction;
            Hand = hand;
            PlayerActions = playerActions;
            ActionVisualSet = actionVisualSet;
            DiscardsRemaining = discardsRemaining;
            MaxDiscardsPerRound = maxDiscardsPerRound;
            PowerUpsRemaining = powerUpsRemaining;
            MaxPowerUpsPerRound = maxPowerUpsPerRound;
            DrawPileCount = drawPileCount;
            DiscardPileCount = discardPileCount;
            InputEnabled = inputEnabled;
        }
    }

    [Serializable]
    public struct IntelBannerPayload
    {
        public string BannerText;
        public bool HasActiveAlert;

        public IntelBannerPayload(string bannerText, bool hasActiveAlert)
        {
            BannerText = bannerText;
            HasActiveAlert = hasActiveAlert;
        }
    }

    [Serializable]
    public struct ClashStartPayload
    {
        public ActionType MatchedAction;
        public int PlayerLevel;
        public int AiLevel;
        public ClashModifiers PlayerModifiers;
        public ClashModifiers AiModifiers;

        public ClashStartPayload(
            ActionType matchedAction,
            int playerLevel,
            int aiLevel,
            ClashModifiers playerModifiers,
            ClashModifiers aiModifiers)
        {
            MatchedAction = matchedAction;
            PlayerLevel = playerLevel;
            AiLevel = aiLevel;
            PlayerModifiers = playerModifiers;
            AiModifiers = aiModifiers;
        }
    }

    [Serializable]
    public struct ClashFinishedPayload
    {
        public int PlayerFinalScore;
        public int AiFinalScore;
        public MatchOutcome Outcome;

        public ClashFinishedPayload(int playerFinalScore, int aiFinalScore, MatchOutcome outcome)
        {
            PlayerFinalScore = playerFinalScore;
            AiFinalScore = aiFinalScore;
            Outcome = outcome;
        }
    }

    [Serializable]
    public struct DialoguePayload
    {
        public string Speaker;
        public string Message;
        public bool Typewriter;

        public DialoguePayload(string speaker, string message, bool typewriter = true)
        {
            Speaker = speaker;
            Message = message;
            Typewriter = typewriter;
        }
    }

    [Serializable]
    public struct StageResultPayload
    {
        public bool PlayerWon;
        public string OpponentName;
        public string Dialogue;

        public StageResultPayload(bool playerWon, string opponentName, string dialogue)
        {
            PlayerWon = playerWon;
            OpponentName = opponentName;
            Dialogue = dialogue;
        }
    }

    public enum AudioCueType
    {
        UiSelect = 0,
        UiHover = 1,
        ClashCountdownTick = 2,
        StageVictory = 3,
        StageDefeat = 4,
        TournamentVictory = 5,
        MenuMusic = 6,
        BattleMusic = 7,
        Reveal = 8,
        RoundWin = 9,
        RoundLose = 10,
        RoundDraw = 11,
        ClashStart = 12,
        ClashWin = 13,
        ClashLose = 14,
        UpgradeAcquired = 15,
        ClashIntro = 16,
        WinnerZoom = 17,
        PlayerLaugh = 18,
        EnemyLaugh = 19
    }

    public enum ReactionCinematicPhase
    {
        SemanticAction = 0,
        OutcomeReaction = 1,
        WinnerZoom = 2,
        WinnerLaugh = 3,
        Reset = 4
    }

    [Serializable]
    public struct HudVisibilityPayload
    {
        public bool Visible;
        public float Duration;

        public HudVisibilityPayload(bool visible, float duration)
        {
            Visible = visible;
            Duration = duration;
        }
    }

    [Serializable]
    public struct ClashCinematicPayload
    {
        public OpponentProfileSO Opponent;
        public ActionType MatchedAction;
        public int PlayerLevel;
        public int AiLevel;
        public float Duration;

        public ClashCinematicPayload(
            OpponentProfileSO opponent,
            ActionType matchedAction,
            int playerLevel,
            int aiLevel,
            float duration)
        {
            Opponent = opponent;
            MatchedAction = matchedAction;
            PlayerLevel = playerLevel;
            AiLevel = aiLevel;
            Duration = duration;
        }
    }

    [Serializable]
    public struct ReactionCinematicPayload
    {
        public ReactionCinematicPhase Phase;
        public ActionType PlayerAction;
        public ActionType AiAction;
        public MatchOutcome Outcome;
        public bool IsReversed;
        public bool GuardTriggered;
        public float Duration;

        public ReactionCinematicPayload(
            ReactionCinematicPhase phase,
            ActionType playerAction,
            ActionType aiAction,
            MatchOutcome outcome,
            bool isReversed,
            bool guardTriggered,
            float duration)
        {
            Phase = phase;
            PlayerAction = playerAction;
            AiAction = aiAction;
            Outcome = outcome;
            IsReversed = isReversed;
            GuardTriggered = guardTriggered;
            Duration = duration;
        }
    }

    [Serializable]
    public struct AudioCuePayload
    {
        public AudioCueType CueType;
        public ActionType ActionType;
        public float Progress01;
        public AudioClip OverrideClip;

        public AudioCuePayload(
            AudioCueType cueType,
            ActionType actionType = ActionType.Rock,
            float progress01 = 0f,
            AudioClip overrideClip = null)
        {
            CueType = cueType;
            ActionType = actionType;
            Progress01 = progress01;
            OverrideClip = overrideClip;
        }
    }
}
