using System.Collections.Generic;
using System.IO;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using RPSClash.Runtime;
using UnityEditor;
using UnityEngine;

namespace RPSClash.Editor
{
    /// <summary>
    /// Generates the ScriptableObject data, runtime state and event channel assets.
    /// The scenes and prefabs are hand-maintained and are never generated from here.
    /// Re-running resets the default upgrade and opponent assets to their factory values.
    /// </summary>
    public static class RPSClashProjectSetup
    {
        private const string DataRoot = "Assets/RPSClash/DataAssets";
        private const string UpgradesDir = DataRoot + "/Upgrades";
        private const string OpponentsDir = DataRoot + "/Opponents";
        private const string EventsDir = DataRoot + "/Events";
        private const string StateDir = DataRoot + "/RuntimeState";
        private const string MainMenuArtDir = "Assets/RPSClash/Art/MainMenu";
        private const string MainMenuAudioDir = "Assets/RPSClash/Audio/MainMenu";

        [MenuItem("RPS Clash/Setup Data Assets")]
        public static void SetupDataAssets()
        {
            EnsureFolders();

            GameBalanceConfigSO balance = CreateOrLoadAsset<GameBalanceConfigSO>($"{DataRoot}/GameBalanceConfig.asset");
            balance.actionLevelClashFlatBonus = ClashModifiers.DefaultActionLevelFlatBonus;
            balance.enduranceCooldownReduction = 0.05f;
            balance.handSize = 5;
            balance.basicCopiesPerType = 6;
            balance.maxDiscardsPerRound = 2;
            balance.maxPowerUpsPerRound = 2;
            balance.commonPowerUpCopies = 2;
            balance.uncommonPowerUpCopies = 2;
            balance.rarePowerUpCopies = 1;
            if (balance.semanticActionReactionDuration <= 0f) balance.semanticActionReactionDuration = 0.75f;
            if (balance.outcomeReactionDuration < 0.90f) balance.outcomeReactionDuration = 0.95f;
            if (balance.winnerZoomInDuration <= 0f) balance.winnerZoomInDuration = 1.05f;
            if (balance.hudFadeDuration <= 0f) balance.hudFadeDuration = 0.35f;
            if (balance.clashIntroCinematicDuration <= 0f) balance.clashIntroCinematicDuration = 1.35f;
            if (balance.clashWinnerLaughDuration <= 0f) balance.clashWinnerLaughDuration = 1.45f;
            EditorUtility.SetDirty(balance);
            CreateOrLoadAsset<ActionVisualSetSO>($"{DataRoot}/ActionVisualSet.asset");
            MainMenuThemeSO mainMenuTheme = CreateOrLoadAsset<MainMenuThemeSO>($"{DataRoot}/MainMenuTheme.asset");
            AutoAssignMainMenuAssets(mainMenuTheme);
            EditorUtility.SetDirty(mainMenuTheme);

            List<UpgradeDefinitionSO> upgrades = GenerateUpgradeAssets();
            GenerateOpponentAssets(upgrades);

            // Generate ScriptableObject Event Channels (Existing + New)
            var channels = new GameplayEventChannelBundle
            {
                onStageStartedChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnStageStarted.asset"),
                onRoundResolvedChannel = CreateOrLoadAsset<RoundResolvedEventChannelSO>($"{EventsDir}/OnRoundResolved.asset"),
                onUpgradeAppliedChannel = CreateOrLoadAsset<UpgradeEventChannelSO>($"{EventsDir}/OnUpgradeApplied.asset"),
                onStageFinishedChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnStageFinished.asset"),
                onAttackResolvedChannel = CreateOrLoadAsset<AttackResolvedEventChannelSO>($"{EventsDir}/OnAttackResolved.asset"),
                onClashStartedChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnClashStarted.asset"),

                onPlayerSelectingChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnPlayerSelecting.asset"),
                onHideOverlaysChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnHideOverlays.asset"),
                onHideRevealOverlayChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnHideRevealOverlay.asset"),
                onHideClashOverlayChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnHideClashOverlay.asset"),

                onActionSelectedChannel = CreateOrLoadAsset<ActionSelectedEventChannelSO>($"{EventsDir}/OnActionSelected.asset"),
                onStageSetupChannel = CreateOrLoadAsset<StageSetupEventChannelSO>($"{EventsDir}/OnStageSetup.asset"),
                onArenaHudRefreshChannel = CreateOrLoadAsset<ArenaHudRefreshEventChannelSO>($"{EventsDir}/OnArenaHudRefresh.asset"),
                onAttackRevealChannel = CreateOrLoadAsset<AttackRevealEventChannelSO>($"{EventsDir}/OnAttackReveal.asset"),
                onClashStartDataChannel = CreateOrLoadAsset<ClashStartEventChannelSO>($"{EventsDir}/OnClashStartData.asset"),
                onClashUpdatedChannel = CreateOrLoadAsset<ClashUpdateEventChannelSO>($"{EventsDir}/OnClashUpdated.asset"),
                onClashFinishedChannel = CreateOrLoadAsset<ClashFinishedEventChannelSO>($"{EventsDir}/OnClashFinished.asset"),
                onDialogueChannel = CreateOrLoadAsset<DialogueEventChannelSO>($"{EventsDir}/OnDialogue.asset"),
                onStageResultChannel = CreateOrLoadAsset<StageResultEventChannelSO>($"{EventsDir}/OnStageResult.asset"),
                onAudioCueChannel = CreateOrLoadAsset<AudioCueEventChannelSO>($"{EventsDir}/OnAudioCue.asset"),
                onHandUpdatedChannel = CreateOrLoadAsset<HandUpdatedEventChannelSO>($"{EventsDir}/OnHandUpdated.asset"),
                onIntelBannerChannel = CreateOrLoadAsset<IntelBannerEventChannelSO>($"{EventsDir}/OnIntelBanner.asset"),
                onHudVisibilityChannel = CreateOrLoadAsset<HudVisibilityEventChannelSO>($"{EventsDir}/OnHudVisibilityChanged.asset"),
                onClashCinematicChannel = CreateOrLoadAsset<ClashCinematicEventChannelSO>($"{EventsDir}/OnClashCinematic.asset"),
                onReactionCinematicChannel = CreateOrLoadAsset<ReactionCinematicEventChannelSO>($"{EventsDir}/OnReactionCinematic.asset"),

                onActionChoiceRequestedChannel = CreateOrLoadAsset<ActionChoiceRequestEventChannelSO>($"{EventsDir}/OnActionChoiceRequested.asset"),
                onUpgradeChoicesOfferedChannel = CreateOrLoadAsset<UpgradeChoicesEventChannelSO>($"{EventsDir}/OnUpgradeChoicesOffered.asset"),
                onResultScreenRequestedChannel = CreateOrLoadAsset<ResultScreenEventChannelSO>($"{EventsDir}/OnResultScreenRequested.asset"),
                onHideClashCinematicChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnHideClashCinematic.asset"),

                onCardPlayRequestedChannel = CreateOrLoadAsset<CardSlotEventChannelSO>($"{EventsDir}/OnCardPlayRequested.asset"),
                onCardDiscardRequestedChannel = CreateOrLoadAsset<CardSlotEventChannelSO>($"{EventsDir}/OnCardDiscardRequested.asset"),
                onActionChoicePickedChannel = CreateOrLoadAsset<ActionSelectedEventChannelSO>($"{EventsDir}/OnActionChoicePicked.asset"),
                onActionChoiceCancelledChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnActionChoiceCancelled.asset"),
                onUpgradeChosenChannel = CreateOrLoadAsset<UpgradeEventChannelSO>($"{EventsDir}/OnUpgradeChosen.asset"),
                onResultPrimaryActionChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnResultPrimaryAction.asset"),
                onResultMainMenuChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnResultMainMenu.asset"),
                onToggleDebugRequestedChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnToggleDebugRequested.asset")
            };

            // Generate ScriptableObject Runtime State & bind its channels
            TournamentStateSO tournamentState = CreateOrLoadAsset<TournamentStateSO>($"{StateDir}/TournamentState.asset");
            tournamentState.BindChannels(
                channels.onStageStartedChannel,
                channels.onRoundResolvedChannel,
                channels.onUpgradeAppliedChannel,
                channels.onStageFinishedChannel);
            EditorUtility.SetDirty(tournamentState);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[RPS Clash] Data assets ready: balance config, visuals, main menu theme, upgrades, opponents, event channels and tournament state.");
        }

        private static List<UpgradeDefinitionSO> GenerateUpgradeAssets()
        {
            List<UpgradeDefinitionSO> defaults = DefaultDataFactory.CreateDefaultUpgrades();
            var saved = new List<UpgradeDefinitionSO>();

            foreach (UpgradeDefinitionSO def in defaults)
            {
                string path = $"{UpgradesDir}/Upgrade_{def.id}.asset";
                UpgradeDefinitionSO existing = AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(def, path);
                    saved.Add(def);
                }
                else
                {
                    EditorUtility.CopySerialized(def, existing);
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(def);
                    saved.Add(existing);
                }
            }

            return saved;
        }

        private static List<OpponentProfileSO> GenerateOpponentAssets(List<UpgradeDefinitionSO> upgrades)
        {
            List<OpponentProfileSO> defaults = DefaultDataFactory.CreateDefaultOpponents(upgrades);
            var saved = new List<OpponentProfileSO>();

            for (int i = 0; i < defaults.Count; i++)
            {
                OpponentProfileSO def = defaults[i];
                string path = $"{OpponentsDir}/Stage{i + 1}_{def.opponentName}.asset";
                OpponentProfileSO existing = AssetDatabase.LoadAssetAtPath<OpponentProfileSO>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(def, path);
                    saved.Add(def);
                }
                else
                {
                    EditorUtility.CopySerialized(def, existing);
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(def);
                    saved.Add(existing);
                }
            }

            return saved;
        }

        private static void AutoAssignMainMenuAssets(MainMenuThemeSO theme)
        {
            if (theme == null) return;

            theme.backgroundSprite ??= FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "bg", "background");
            theme.titleLogoSprite ??= FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "logo", "title");
            theme.playButtonSprite ??= FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "play");
            theme.muteButtonSprite ??= FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "mute", "audio", "sound");
            theme.exitButtonSprite ??= FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "exit", "quit");

            theme.menuBgm ??= FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "bgm", "music", "menu");
            theme.uiSelectClip ??= FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "click", "select");
            theme.uiHoverClip ??= FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "hover");
        }

        private static T FindFirstAssetByKeyword<T>(string folder, params string[] keywords) where T : Object
        {
            if (!Directory.Exists(folder)) return null;
            string typeFilter = typeof(T) == typeof(Sprite) ? "t:Sprite" : $"t:{typeof(T).Name}";
            string[] guids = AssetDatabase.FindAssets(typeFilter, new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                foreach (string kw in keywords)
                {
                    if (fileName.Contains(kw))
                    {
                        return AssetDatabase.LoadAssetAtPath<T>(path);
                    }
                }
            }
            return null;
        }

        private static T CreateOrLoadAsset<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null) return existing;

            T instance = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(instance, assetPath);
            return instance;
        }

        private static void EnsureFolders()
        {
            string[] dirs = { "Assets/RPSClash", DataRoot, UpgradesDir, OpponentsDir, EventsDir, StateDir, MainMenuArtDir, MainMenuAudioDir };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
            AssetDatabase.Refresh();
        }
    }
}
