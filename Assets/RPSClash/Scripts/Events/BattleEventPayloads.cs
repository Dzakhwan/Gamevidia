using System;
using RPSClash.Data;
using RPSClash.Domain.Models;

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

        public AttackRevealPayload(
            ActionType playerAction,
            int playerLevel,
            ActionType aiAction,
            int aiLevel,
            MatchOutcome outcome,
            string opponentName)
        {
            PlayerAction = playerAction;
            PlayerLevel = playerLevel;
            AiAction = aiAction;
            AiLevel = aiLevel;
            Outcome = outcome;
            OpponentName = opponentName;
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
        UpgradeAcquired = 15
    }

    [Serializable]
    public struct AudioCuePayload
    {
        public AudioCueType CueType;
        public ActionType ActionType;
        public float Progress01;

        public AudioCuePayload(AudioCueType cueType, ActionType actionType = ActionType.Rock, float progress01 = 0f)
        {
            CueType = cueType;
            ActionType = actionType;
            Progress01 = progress01;
        }
    }
}
