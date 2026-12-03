using System.Collections.Generic;
using System.IO;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using RPSClash.Runtime;
using RPSClash.UI;
using RPSClash.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RPSClash.Editor
{
    /// <summary>
    /// Generates all ScriptableObject data, runtime state, and event channel assets,
    /// wires persistent UnityEvent listeners & PlayerInput (Invoke Unity Events),
    /// then assembles MainMenu.unity and Gameplay.unity.
    /// </summary>
    public static class RPSClashProjectSetup
    {
        private const string DataRoot = "Assets/RPSClash/DataAssets";
        private const string UpgradesDir = DataRoot + "/Upgrades";
        private const string OpponentsDir = DataRoot + "/Opponents";
        private const string EventsDir = DataRoot + "/Events";
        private const string StateDir = DataRoot + "/RuntimeState";
        private const string InputActionsPath = DataRoot + "/Input/RPSClashInputActions.inputactions";
        private const string MainMenuArtDir = "Assets/RPSClash/Art/MainMenu";
        private const string MainMenuAudioDir = "Assets/RPSClash/Audio/MainMenu";
        private const string ScenesDir = "Assets/RPSClash/Scenes";
        private const string MainMenuScenePath = ScenesDir + "/MainMenu.unity";
        private const string GameplayScenePath = ScenesDir + "/Gameplay.unity";

        [MenuItem("RPS Clash/Setup Complete Project (Data + Scene)")]
        public static void SetupCompleteProject()
        {
            // The scenes are now hand-maintained (World / UI / Systems split); regenerating them discards that layout.
            if (File.Exists(GameplayScenePath)
                && !EditorUtility.DisplayDialog(
                    "RPS Clash Setup",
                    "Gameplay.unity and MainMenu.unity already exist and will be REGENERATED from code, discarding every manual hierarchy change.\n\nContinue?",
                    "Regenerate",
                    "Cancel"))
            {
                return;
            }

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
            ActionVisualSetSO visuals = CreateOrLoadAsset<ActionVisualSetSO>($"{DataRoot}/ActionVisualSet.asset");
            MainMenuThemeSO mainMenuTheme = CreateOrLoadAsset<MainMenuThemeSO>($"{DataRoot}/MainMenuTheme.asset");
            AutoAssignMainMenuAssets(mainMenuTheme);
            EditorUtility.SetDirty(mainMenuTheme);

            List<UpgradeDefinitionSO> upgrades = GenerateUpgradeAssets();
            List<OpponentProfileSO> opponents = GenerateOpponentAssets(upgrades);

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

            BuildAndSaveScenes(balance, visuals, mainMenuTheme, tournamentState, channels, opponents, upgrades);
            Debug.Log("[RPS Clash] Setup Complete! SO Data/Events/State/Input/MainMenuTheme, MainMenu.unity, and Gameplay.unity are ready.");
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

        private static void BuildAndSaveScenes(
            GameBalanceConfigSO balance,
            ActionVisualSetSO visuals,
            MainMenuThemeSO mainMenuTheme,
            TournamentStateSO tournamentState,
            GameplayEventChannelBundle channels,
            List<OpponentProfileSO> opponents,
            List<UpgradeDefinitionSO> upgrades)
        {
            // 1. Gameplay Scene
            Scene gameplayScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            InputActionAsset gameplayInputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (gameplayInputActions == null)
            {
                AssetDatabase.ImportAsset(InputActionsPath, ImportAssetOptions.ForceSynchronousImport);
                gameplayInputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            }
            if (gameplayInputActions == null)
            {
                Debug.LogError($"[RPS Clash] Failed to load InputActionAsset at '{InputActionsPath}'.");
            }

            GameplaySceneRefs refs = RPSClashSceneBootstrap.BuildGameplayHierarchyDetailed(
                balance,
                visuals,
                opponents,
                upgrades,
                tournamentState,
                channels.onAttackResolvedChannel,
                channels.onClashStartedChannel,
                channels,
                gameplayInputActions,
                wireRuntimeFallbackListeners: false,
                worldArt: LoadBattleWorldArt());

            WirePersistentGameplayListeners(refs, gameplayInputActions);

            EditorSceneManager.MarkSceneDirty(gameplayScene);
            EditorSceneManager.SaveScene(gameplayScene, GameplayScenePath);

            // 2. Main Menu Scene (left open so pressing Play starts at Main Menu)
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RPSClashSceneBootstrap.BuildMainMenuHierarchy(mainMenuTheme, "Gameplay");
            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);

            RegisterBuildScenes(MainMenuScenePath, GameplayScenePath);
        }

        private const string ShapeSpritesDir = "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2";
        private const string PlayerArtDir = "Assets/Char";

        /// <summary>Asset-backed sprites for the 2D battle world, so the generated scene serializes them.</summary>
        public static BattleWorldFactory.Art LoadBattleWorldArt()
        {
            BattleWorldFactory.Art fallback = BattleWorldFactory.Art.RuntimeDefaults();
            Sprite square = AssetDatabase.LoadAssetAtPath<Sprite>($"{ShapeSpritesDir}/Square.png");
            Sprite circle = AssetDatabase.LoadAssetAtPath<Sprite>($"{ShapeSpritesDir}/Circle.png");

            return new BattleWorldFactory.Art
            {
                Square = square != null ? square : fallback.Square,
                Circle = circle != null ? circle : fallback.Circle,
                PlayerIdle = LoadSprites($"{PlayerArtDir}/mc.png"),
                PlayerWin = LoadFirstSprite($"{PlayerArtDir}/MC_win.png"),
                PlayerHit = LoadFirstSprite($"{PlayerArtDir}/MC_hit.png"),
                PlayerDefeated = LoadFirstSprite($"{PlayerArtDir}/MC_hit2.png")
            };
        }

        private static Sprite[] LoadSprites(string path)
        {
            var sprites = new List<Sprite>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite) sprites.Add(sprite);
            }
            sprites.Sort((a, b) => EditorUtility.NaturalCompare(a.name, b.name));
            return sprites.ToArray();
        }

        private static Sprite LoadFirstSprite(string path)
        {
            Sprite[] sprites = LoadSprites(path);
            return sprites.Length > 0 ? sprites[0] : null;
        }

        private static void WirePersistentGameplayListeners(GameplaySceneRefs refs, InputActionAsset inputActions)
        {
            if (refs == null) return;

            // A. GameFlowController Inspector UnityEvents -> AudioManager
            if (refs.FlowController != null && refs.AudioManager != null)
            {
                UnityEventTools.AddPersistentListener<ActionType, ActionType, MatchOutcome>(
                    refs.FlowController.OnAttackResolved,
                    refs.AudioManager.HandleAttackResolved);
                UnityEventTools.AddPersistentListener(
                    refs.FlowController.OnClashStarted,
                    refs.AudioManager.PlayClashStart);
                UnityEventTools.AddPersistentListener(
                    refs.FlowController.OnPlayerWinRound,
                    refs.AudioManager.PlayRoundWin);
                UnityEventTools.AddPersistentListener(
                    refs.FlowController.OnAIWinRound,
                    refs.AudioManager.PlayRoundLose);
                UnityEventTools.AddPersistentListener(
                    refs.FlowController.OnRoundDraw,
                    refs.AudioManager.PlayRoundDraw);
                EditorUtility.SetDirty(refs.FlowController);
            }

            // B. Scene ScriptableObject Event Listener Components -> Target Views / Audio / Dock
            if (refs.ArenaAttackResolvedListener != null && refs.BattleArena != null)
            {
                UnityEventTools.AddPersistentListener<ActionType, ActionType, MatchOutcome>(
                    refs.ArenaAttackResolvedListener.Response,
                    refs.BattleArena.HandleAttackResolved);
                EditorUtility.SetDirty(refs.ArenaAttackResolvedListener);
            }

            if (refs.ArenaRoundResolvedListener != null && refs.BattleArena != null)
            {
                UnityEventTools.AddPersistentListener<RoundResolvedEvent>(
                    refs.ArenaRoundResolvedListener.Response,
                    refs.BattleArena.HandleRoundResolved);
                EditorUtility.SetDirty(refs.ArenaRoundResolvedListener);
            }

            if (refs.ArenaClashStartedListener != null && refs.BattleArena != null)
            {
                UnityEventTools.AddPersistentListener(
                    refs.ArenaClashStartedListener.Response,
                    refs.BattleArena.HandleClashStartedFeedback);
                EditorUtility.SetDirty(refs.ArenaClashStartedListener);
            }

            if (refs.SystemsUpgradeListener != null && refs.AudioManager != null)
            {
                UnityEventTools.AddPersistentListener<UpgradeDefinitionSO>(
                    refs.SystemsUpgradeListener.Response,
                    refs.AudioManager.HandleUpgradeApplied);
                EditorUtility.SetDirty(refs.SystemsUpgradeListener);
            }

            if (refs.SystemsStageStartedListener != null && refs.AudioManager != null)
            {
                UnityEventTools.AddPersistentListener(
                    refs.SystemsStageStartedListener.Response,
                    refs.AudioManager.PlayBattleMusic);
                EditorUtility.SetDirty(refs.SystemsStageStartedListener);
            }

            if (refs.SystemsActionSelectedListener != null && refs.AudioManager != null)
            {
                UnityEventTools.AddPersistentListener<ActionType>(
                    refs.SystemsActionSelectedListener.Response,
                    refs.AudioManager.PlayActionSelected);
                EditorUtility.SetDirty(refs.SystemsActionSelectedListener);
            }

            if (refs.SystemsAudioCueListener != null && refs.AudioManager != null)
            {
                UnityEventTools.AddPersistentListener<AudioCuePayload>(
                    refs.SystemsAudioCueListener.Response,
                    refs.AudioManager.HandleAudioCue);
                EditorUtility.SetDirty(refs.SystemsAudioCueListener);
            }

            if (refs.DockStageFinishedListener != null && refs.CommandDock != null)
            {
                UnityEventTools.AddPersistentListener(
                    refs.DockStageFinishedListener.Response,
                    refs.CommandDock.DisableInput);
                EditorUtility.SetDirty(refs.DockStageFinishedListener);
            }

            // C. PlayerInput (Invoke Unity Events)
            if (refs.PlayerInput != null && inputActions != null)
            {
                refs.PlayerInput.defaultActionMap = "Gameplay";
                refs.PlayerInput.actions = inputActions;
                refs.PlayerInput.notificationBehavior = PlayerNotifications.InvokeUnityEvents;

                InputActionMap gameplayMap = inputActions.FindActionMap("Gameplay", throwIfNotFound: false);
                if (gameplayMap != null)
                {
                    var actionEvents = new List<PlayerInput.ActionEvent>();
                    AddPersistentInputListener(actionEvents, gameplayMap, "ChooseCard1", refs.InputRouter.OnChooseCard1);
                    AddPersistentInputListener(actionEvents, gameplayMap, "ChooseCard2", refs.InputRouter.OnChooseCard2);
                    AddPersistentInputListener(actionEvents, gameplayMap, "ChooseCard3", refs.InputRouter.OnChooseCard3);
                    AddPersistentInputListener(actionEvents, gameplayMap, "ChooseCard4", refs.InputRouter.OnChooseCard4);
                    AddPersistentInputListener(actionEvents, gameplayMap, "ChooseCard5", refs.InputRouter.OnChooseCard5);
                    AddPersistentInputListener(actionEvents, gameplayMap, "ClashTap", refs.InputRouter.OnClashTap);
                    AddPersistentInputListener(actionEvents, gameplayMap, "ToggleDebug", refs.InputRouter.OnToggleDebug);
                    refs.PlayerInput.actionEvents = actionEvents.ToArray();
                    EditorUtility.SetDirty(refs.PlayerInput);
                }
            }
        }

        private static void AddPersistentInputListener(
            List<PlayerInput.ActionEvent> list,
            InputActionMap map,
            string actionName,
            UnityAction<InputAction.CallbackContext> callback)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: false);
            if (action == null || callback == null) return;
            var evt = new PlayerInput.ActionEvent(action);
            UnityEventTools.AddPersistentListener(evt, callback);
            list.Add(evt);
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

        private static void RegisterBuildScenes(string mainMenuPath, string gameplayPath)
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(mainMenuPath, true),
                new EditorBuildSettingsScene(gameplayPath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != mainMenuPath && existing.path != gameplayPath)
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolders()
        {
            string[] dirs = { "Assets/RPSClash", DataRoot, UpgradesDir, OpponentsDir, EventsDir, StateDir, DataRoot + "/Input", MainMenuArtDir, MainMenuAudioDir, ScenesDir };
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
