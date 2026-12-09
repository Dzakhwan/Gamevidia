using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RPSClash.Data;
using RPSClash.Domain.Models;
using RPSClash.Events;
using RPSClash.Runtime;
using RPSClash.UI;
using RPSClash.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RPSClash.Editor
{
    /// <summary>
    /// Generates ScriptableObject data, runtime state, and event channel assets,
    /// and syncs RPS Hand, Enemy Priest, and Character Emot art assets into ScriptableObjects, prefabs, and Gameplay.unity.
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
        private const string SfxAudioDir = "Assets/RPSClash/Audio/SFX";
        private const string BackgroundArtDir = "Assets/RPSClash/Art/Background";
        private const string RpsHandArtDir = "Assets/RPSClash/Art/RPSHand";
        private const string PlayerCharArtDir = "Assets/RPSClash/Art/Char/Player";
        private const string CharRootArtDir = "Assets/RPSClash/Art/Char";
        private const string PlayerEmotArtDir = "Assets/RPSClash/Art/Emot/Player";
        private const string EmotRootArtDir = "Assets/RPSClash/Art/Emot";
        private const string PlayerPrefabPath = "Assets/RPSClash/Prefabs/World/PlayerCharacter.prefab";
        private const string EnemyPrefabPath = "Assets/RPSClash/Prefabs/World/EnemyCharacter.prefab";
        private const string GameplayScenePath = "Assets/RPSClash/Scenes/Gameplay.unity";
        private const string MainMenuScenePath = "Assets/RPSClash/Scenes/MainMenu.unity";
        private const string AnimationsRoot = "Assets/RPSClash/Animations";
        private const string BaseAnimDir = AnimationsRoot + "/Base";
        private const string PlayerAnimDir = AnimationsRoot + "/Player";
        private const string GoldfishAnimDir = AnimationsRoot + "/Goldfish";
        private const string BunnyAnimDir = AnimationsRoot + "/Bunny";
        private const string MothAnimDir = AnimationsRoot + "/Moth";
        private const string SeraphAnimDir = AnimationsRoot + "/Seraph";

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
            balance.maxPowerUpsPerRound = 1;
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
            AutoAssignActionVisuals(visuals);
            EditorUtility.SetDirty(visuals);

            CharacterEmotSetSO playerEmots = CreateOrLoadAsset<CharacterEmotSetSO>($"{DataRoot}/PlayerEmotSet.asset");
            AutoAssignPlayerEmots(playerEmots);
            EditorUtility.SetDirty(playerEmots);

            MainMenuThemeSO mainMenuTheme = CreateOrLoadAsset<MainMenuThemeSO>($"{DataRoot}/MainMenuTheme.asset");
            AutoAssignMainMenuAssets(mainMenuTheme);
            EditorUtility.SetDirty(mainMenuTheme);

            GenerateCharacterAnimations();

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
                onResultScreenRequestedChannel = CreateOrLoadAsset<ResultScreenEventChannelSO>($"{EventsDir}/OnResultScreenRequested.asset"),
                onHideClashCinematicChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnHideClashCinematic.asset"),

                onCardPlayRequestedChannel = CreateOrLoadAsset<CardSlotEventChannelSO>($"{EventsDir}/OnCardPlayRequested.asset"),
                onCardDiscardRequestedChannel = CreateOrLoadAsset<CardSlotEventChannelSO>($"{EventsDir}/OnCardDiscardRequested.asset"),
                onActionChoicePickedChannel = CreateOrLoadAsset<ActionSelectedEventChannelSO>($"{EventsDir}/OnActionChoicePicked.asset"),
                onActionChoiceCancelledChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnActionChoiceCancelled.asset"),
                onResultPrimaryActionChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnResultPrimaryAction.asset"),
                onResultMainMenuChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnResultMainMenu.asset"),
                onToggleDebugRequestedChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnToggleDebugRequested.asset"),

                onLevelUpReviewRequestedChannel = CreateOrLoadAsset<LevelUpReviewEventChannelSO>($"{EventsDir}/OnLevelUpReviewRequested.asset"),
                onPaymentRequestedChannel = CreateOrLoadAsset<PaymentEventChannelSO>($"{EventsDir}/OnPaymentRequested.asset"),
                onShopRequestedChannel = CreateOrLoadAsset<ShopEventChannelSO>($"{EventsDir}/OnShopRequested.asset"),
                onLevelUpContinueChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnLevelUpContinue.asset"),
                onPaymentCashOutChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnPaymentCashOut.asset"),
                onShopPurchaseRequestedChannel = CreateOrLoadAsset<UpgradeEventChannelSO>($"{EventsDir}/OnShopPurchaseRequested.asset"),
                onShopContinueChannel = CreateOrLoadAsset<GameEventChannelSO>($"{EventsDir}/OnShopContinue.asset")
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

            Debug.Log("[RPS Clash] Data assets ready: balance config, ActionVisualSet (RPSHand), PlayerEmotSet, Enemy Priest, event channels and tournament state.");
        }

        [MenuItem("RPS Clash/Wire Art Into Prefabs And Gameplay Scene")]
        public static void WireArtIntoPrefabsAndGameplayScene()
        {
            SetupMainMenuModes();
            WireCharacterPrefab(PlayerPrefabPath, isPlayer: true);
            WireCharacterPrefab(EnemyPrefabPath, isPlayer: false);

            if (!File.Exists(GameplayScenePath))
            {
                Debug.LogWarning($"[RPS Clash] Gameplay scene not found at {GameplayScenePath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);

            ActionVisualSetSO visuals = AssetDatabase.LoadAssetAtPath<ActionVisualSetSO>($"{DataRoot}/ActionVisualSet.asset");
            CharacterEmotSetSO playerEmots = AssetDatabase.LoadAssetAtPath<CharacterEmotSetSO>($"{DataRoot}/PlayerEmotSet.asset");
            OpponentProfileSO stage1 = AssetDatabase.LoadAssetAtPath<OpponentProfileSO>($"{OpponentsDir}/Stage1_Goldfish.asset");
            OpponentProfileSO stage2 = AssetDatabase.LoadAssetAtPath<OpponentProfileSO>($"{OpponentsDir}/Stage2_Bunny.asset");
            OpponentProfileSO stage3 = AssetDatabase.LoadAssetAtPath<OpponentProfileSO>($"{OpponentsDir}/Stage3_Moth.asset");
            OpponentProfileSO stage4 = AssetDatabase.LoadAssetAtPath<OpponentProfileSO>($"{OpponentsDir}/Stage4_Seraph.asset");
            Sprite arenaBgSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{BackgroundArtDir}/Background Painted.png")
                ?? LoadPrimarySpriteAtPath($"{BackgroundArtDir}/Background Painted.png")
                ?? LoadFirstSpriteInFolder(BackgroundArtDir);

            SpriteRenderer arenaBackdropRenderer = EnsureArenaBackdrop(scene, arenaBgSprite);

            var stageView = Object.FindFirstObjectByType<BattleStageView>(FindObjectsInactive.Include);
            if (stageView != null)
            {
                var so = new SerializedObject(stageView);
                AssignPropertyIfPresent(so, "actionVisualSet", visuals);
                AssignPropertyIfPresent(so, "playerEmotSet", playerEmots);
                if (arenaBackdropRenderer != null)
                {
                    AssignPropertyIfPresent(so, "arenaBackdrop", arenaBackdropRenderer);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(stageView);
            }

            var webtoonView = Object.FindFirstObjectByType<WebtoonReactionPanelView>(FindObjectsInactive.Include);
            if (webtoonView != null)
            {
                var so = new SerializedObject(webtoonView);
                AssignPropertyIfPresent(so, "playerEmotSet", playerEmots);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(webtoonView);
            }

            var clashCinematic = Object.FindFirstObjectByType<ClashCinematicOverlay>(FindObjectsInactive.Include);
            if (clashCinematic != null)
            {
                var so = new SerializedObject(clashCinematic);
                AssignPropertyIfPresent(so, "playerEmotSet", playerEmots);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(clashCinematic);
            }

            var revealOverlay = Object.FindFirstObjectByType<ActionRevealOverlay>(FindObjectsInactive.Include);
            if (revealOverlay != null)
            {
                WireActionRevealHandIcons(revealOverlay, visuals);
            }

            var choicePopup = Object.FindFirstObjectByType<ActionChoicePopup>(FindObjectsInactive.Include);
            if (choicePopup != null)
            {
                WireActionChoicePopupIcons(choicePopup, visuals);
            }

            WireMinimalistHudAndJojoFx(scene, webtoonView, revealOverlay, clashCinematic);

            var flow = Object.FindFirstObjectByType<GameFlowController>(FindObjectsInactive.Include);
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                var balanceAsset = AssetDatabase.LoadAssetAtPath<GameBalanceConfigSO>($"{DataRoot}/GameBalanceConfig.asset");
                var stateAsset = AssetDatabase.LoadAssetAtPath<TournamentStateSO>($"{StateDir}/TournamentState.asset");
                AssignPropertyIfPresent(so, "balanceConfig", balanceAsset);
                AssignPropertyIfPresent(so, "tournamentState", stateAsset);
                AssignPropertyIfPresent(so, "actionVisualSet", visuals);
                SerializedProperty oppProp = so.FindProperty("stageOpponents");
                if (oppProp != null && oppProp.isArray)
                {
                    OpponentProfileSO[] desired = { stage1, stage2, stage3, stage4 };
                    oppProp.arraySize = desired.Length;
                    for (int i = 0; i < desired.Length; i++)
                    {
                        if (desired[i] != null)
                        {
                            oppProp.GetArrayElementAtIndex(i).objectReferenceValue = desired[i];
                        }
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flow);
            }

            var audio = Object.FindFirstObjectByType<AudioManager>(FindObjectsInactive.Include);
            if (audio != null)
            {
                AutoAssignAudioManagerSfx(audio, includeGameplay: true);
                EditorUtility.SetDirty(audio);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[RPS Clash] Wired RPS Hand, Enemy Priest, and Character Emots into Prefabs and Gameplay.unity.");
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
            string[] legacyPaths =
            {
                $"{OpponentsDir}/Stage1_Rookie.asset",
                $"{OpponentsDir}/Stage1_Priest.asset",
                $"{OpponentsDir}/Stage2_Trickster.asset",
                $"{OpponentsDir}/Stage3_Champion.asset"
            };
            foreach (string legacyPath in legacyPaths)
            {
                if (File.Exists(legacyPath))
                {
                    AssetDatabase.DeleteAsset(legacyPath);
                }
            }

            List<OpponentProfileSO> defaults = DefaultDataFactory.CreateDefaultOpponents(upgrades);
            var saved = new List<OpponentProfileSO>();

            for (int i = 0; i < defaults.Count; i++)
            {
                OpponentProfileSO def = defaults[i];
                AutoAssignOpponentArt(def);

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

        private static void AutoAssignActionVisuals(ActionVisualSetSO visuals)
        {
            if (visuals == null) return;

            Sprite rock = LoadPrimarySpriteAtPath($"{RpsHandArtDir}/batu.png");
            Sprite paper = LoadPrimarySpriteAtPath($"{RpsHandArtDir}/kertas.png");
            Sprite scissors = LoadPrimarySpriteAtPath($"{RpsHandArtDir}/gunting.png");

            if (rock != null)
            {
                visuals.rockLv1 = rock;
                visuals.rockLv2 = rock;
                visuals.rockLv3 = rock;
            }

            if (paper != null)
            {
                visuals.paperLv1 = paper;
                visuals.paperLv2 = paper;
                visuals.paperLv3 = paper;
            }

            if (scissors != null)
            {
                visuals.scissorsLv1 = scissors;
                visuals.scissorsLv2 = scissors;
                visuals.scissorsLv3 = scissors;
            }
        }

        private static void AutoAssignPlayerEmots(CharacterEmotSetSO emots)
        {
            if (emots == null) return;

            Sprite neutral = FindPrimarySpriteByKeyword(PlayerEmotArtDir, "neutral", "idle");
            Sprite happy = FindPrimarySpriteByKeyword(PlayerEmotArtDir, "happy");
            Sprite happy2 = FindPrimarySpriteByKeyword(PlayerEmotArtDir, "happy2", "laugh");
            Sprite angry = FindPrimarySpriteByKeyword(PlayerEmotArtDir, "angry");
            Sprite shocked = FindPrimarySpriteByKeyword(PlayerEmotArtDir, "shock", "surprised");
            Sprite sad = FindPrimarySpriteByKeyword(PlayerEmotArtDir, "sad", "defeat");

            emots.idleEmot = neutral != null ? neutral : happy;
            emots.confidentEmot = neutral != null ? neutral : happy;
            emots.happyEmot = happy;
            emots.laughEmot = happy2 != null ? happy2 : happy;
            emots.angryEmot = angry;
            emots.surprisedEmot = shocked;
            emots.defeatedEmot = sad;
        }

        private static string GetOpponentCharArtDir(string opponentName)
        {
            if (string.Equals(opponentName, "Bunny", StringComparison.OrdinalIgnoreCase))
            {
                return $"{CharRootArtDir}/Bunny/sprite";
            }

            return $"{CharRootArtDir}/{opponentName}";
        }

        private static string GetOpponentAnimDir(string opponentName)
        {
            return $"{AnimationsRoot}/{opponentName}";
        }

        private static string GetOpponentSpritePath(string charDir, string opponentName, string pose)
        {
            string lower = opponentName.ToLowerInvariant();
            string exact = $"{charDir}/tebel_{lower}_{pose}.png";
            if (File.Exists(exact)) return exact;

            if (string.Equals(opponentName, "Goldfish", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(pose, "rock", StringComparison.OrdinalIgnoreCase))
            {
                string typoPath = $"{charDir}/tebel_golfish_rock.png";
                if (File.Exists(typoPath)) return typoPath;
            }

            if (!Directory.Exists(charDir)) return exact;
            string[] files = Directory.GetFiles(charDir, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string fileName = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                if (fileName.Contains(pose.ToLowerInvariant()))
                {
                    return file.Replace("\\", "/");
                }
            }

            return exact;
        }

        private static void AutoAssignOpponentArt(OpponentProfileSO opponent)
        {
            if (opponent == null || string.IsNullOrWhiteSpace(opponent.opponentName)) return;

            string charDir = GetOpponentCharArtDir(opponent.opponentName);
            string animDir = GetOpponentAnimDir(opponent.opponentName);
            string overridePath = $"{animDir}/{opponent.opponentName}_Override.overrideController";

            opponent.animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(overridePath);
            opponent.idleFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponent.opponentName, "idle"));
            opponent.rockActionFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponent.opponentName, "rock"));
            opponent.paperActionFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponent.opponentName, "paper"));
            opponent.scissorsActionFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponent.opponentName, "scissors"));
            opponent.winPoseSprite = LoadPrimarySpriteAtPath(GetOpponentSpritePath(charDir, opponent.opponentName, "win"));
            opponent.idleFramesPerSecond = 6f;
            opponent.portraitFocusTopCrop = false;

            string emotDir = $"{EmotRootArtDir}/{opponent.opponentName}";
            if (Directory.Exists(emotDir))
            {
                opponent.idleSprite = FindPrimarySpriteByKeyword(emotDir, "neutral", "idle") ?? opponent.idleSprite;
                opponent.confidentSprite = FindPrimarySpriteByKeyword(emotDir, "confident", "smug", "neutral", "idle") ?? opponent.confidentSprite;
                opponent.happySprite = FindPrimarySpriteByKeyword(emotDir, "happy", "win") ?? opponent.happySprite;
                opponent.laughSprite = FindPrimarySpriteByKeyword(emotDir, "happy2", "laugh", "happy") ?? opponent.laughSprite;
                opponent.angrySprite = FindPrimarySpriteByKeyword(emotDir, "angry") ?? opponent.angrySprite;
                opponent.surprisedSprite = FindPrimarySpriteByKeyword(emotDir, "shock", "surprised") ?? opponent.surprisedSprite;
                opponent.defeatedSprite = FindPrimarySpriteByKeyword(emotDir, "sad", "defeat", "hit") ?? opponent.defeatedSprite;
            }
        }

        private static void WireCharacterPrefab(string prefabPath, bool isPlayer)
        {
            if (!File.Exists(prefabPath)) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var charView = root.GetComponent<CharacterView>();
                if (charView == null) return;

                var so = new SerializedObject(charView);
                SerializedProperty targetHProp = so.FindProperty("targetHeight");
                if (targetHProp != null)
                {
                    targetHProp.floatValue = isPlayer ? 5.55f : 2.65f;
                }
                Transform bodyTr = root.transform.Find("Body");
                if (bodyTr != null)
                {
                    Animator bodyAnim = bodyTr.GetComponent<Animator>();
                    if (bodyAnim == null)
                    {
                        bodyAnim = bodyTr.gameObject.AddComponent<Animator>();
                    }
                    bodyAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    bodyAnim.applyRootMotion = false;
                    bodyAnim.runtimeAnimatorController = isPlayer
                        ? AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{PlayerAnimDir}/MC_Override.overrideController")
                        : null;
                    AssignPropertyIfPresent(so, "bodyAnimator", bodyAnim);
                }

                if (isPlayer)
                {
                    AssignPropertyIfPresent(so, "winSprite", LoadPrimarySpriteAtPath($"{PlayerCharArtDir}/tebel_MC_win.png"));
                    AssignPropertyIfPresent(so, "hitSprite", LoadPrimarySpriteAtPath($"{PlayerCharArtDir}/tebel_MC_hit.png"));
                    AssignPropertyIfPresent(so, "defeatedSprite", LoadPrimarySpriteAtPath($"{PlayerCharArtDir}/tebel_MC_hit2.png"));
                }

                Transform overhead = root.transform.Find("Overhead");
                if (overhead != null)
                {
                    Transform reactionBadge = overhead.Find("ReactionBadge");
                    if (reactionBadge != null)
                    {
                        if (reactionBadge is RectTransform badgeRect)
                        {
                            badgeRect.anchorMin = new Vector2(0.5f, 0f);
                            badgeRect.anchorMax = new Vector2(0.5f, 0f);
                            badgeRect.pivot = new Vector2(0.5f, 0.5f);
                            badgeRect.anchoredPosition = isPlayer ? new Vector2(95f, 555f) : new Vector2(0f, 305f);
                            badgeRect.sizeDelta = new Vector2(Mathf.Max(badgeRect.sizeDelta.x, 204f), Mathf.Max(badgeRect.sizeDelta.y, 48f));
                        }

                        Image handIcon = EnsureOrUpdateBadgeHandIcon(reactionBadge);
                        AssignPropertyIfPresent(so, "reactionBadgeIcon", handIcon);

                        Transform labelTr = reactionBadge.Find("Label");
                        if (labelTr is RectTransform labelRect)
                        {
                            labelRect.offsetMin = new Vector2(44f, 0f);
                        }
                    }

                    (GameObject bubbleRoot, Image bubbleBg, Image bubbleIcon) = EnsureEmotBubble(overhead, isPlayer);
                    AssignPropertyIfPresent(so, "emotBubbleRoot", bubbleRoot);
                    AssignPropertyIfPresent(so, "emotBubbleBackground", bubbleBg);
                    AssignPropertyIfPresent(so, "emotBubbleIcon", bubbleIcon);
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Image EnsureOrUpdateBadgeHandIcon(Transform reactionBadge)
        {
            Transform existing = reactionBadge.Find("HandIcon");
            GameObject iconObj;
            if (existing != null)
            {
                iconObj = existing.gameObject;
            }
            else
            {
                iconObj = new GameObject("HandIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(reactionBadge, false);
            }

            var rect = iconObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(24f, 0f);
            rect.sizeDelta = new Vector2(34f, 34f);

            var img = iconObj.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;
            return img;
        }

        private static (GameObject root, Image bg, Image icon) EnsureEmotBubble(Transform overhead, bool isPlayer)
        {
            Transform existing = overhead.Find("EmotBubble");
            GameObject bubbleObj;
            if (existing != null)
            {
                bubbleObj = existing.gameObject;
            }
            else
            {
                bubbleObj = new GameObject("EmotBubble", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bubbleObj.transform.SetParent(overhead, false);
            }

            var rect = bubbleObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = isPlayer ? new Vector2(175f, 445f) : new Vector2(-145f, 250f);
            rect.sizeDelta = new Vector2(112f, 112f);

            var bgImg = bubbleObj.GetComponent<Image>();
            bgImg.color = new Color(1f, 1f, 1f, 0.96f);
            bgImg.raycastTarget = false;

            Transform existingIcon = bubbleObj.transform.Find("EmotIcon");
            GameObject iconObj;
            if (existingIcon != null)
            {
                iconObj = existingIcon.gameObject;
            }
            else
            {
                iconObj = new GameObject("EmotIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(bubbleObj.transform, false);
            }

            var iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(10f, 10f);
            iconRect.offsetMax = new Vector2(-10f, -10f);

            var iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.color = Color.white;

            bubbleObj.SetActive(false);
            return (bubbleObj, bgImg, iconImg);
        }

        private static void WireActionRevealHandIcons(ActionRevealOverlay overlay, ActionVisualSetSO visuals)
        {
            var so = new SerializedObject(overlay);
            AssignPropertyIfPresent(so, "actionVisualSet", visuals);

            Transform visualRoot = overlay.transform.Find("VisualRoot");
            if (visualRoot != null)
            {
                Transform pCard = visualRoot.Find("PlayerRevealCard");
                if (pCard != null)
                {
                    Image pHand = EnsureRevealCardHandIcon(pCard, "HandIcon", "PlayerRevealText");
                    AssignPropertyIfPresent(so, "playerHandIconImage", pHand);
                }

                Transform aCard = visualRoot.Find("AiRevealCard");
                if (aCard != null)
                {
                    Image aHand = EnsureRevealCardHandIcon(aCard, "HandIcon", "AiRevealText");
                    AssignPropertyIfPresent(so, "aiHandIconImage", aHand);
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(overlay);
        }

        private static Image EnsureRevealCardHandIcon(Transform cardTransform, string iconName, string labelName)
        {
            Transform existing = cardTransform.Find(iconName);
            GameObject iconObj;
            if (existing != null)
            {
                iconObj = existing.gameObject;
            }
            else
            {
                iconObj = new GameObject(iconName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(cardTransform, false);
            }

            var rect = iconObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.15f, 0.45f);
            rect.anchorMax = new Vector2(0.85f, 0.94f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var img = iconObj.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;

            Transform labelTr = cardTransform.Find(labelName);
            if (labelTr is RectTransform labelRect)
            {
                labelRect.anchorMin = new Vector2(0.04f, 0.04f);
                labelRect.anchorMax = new Vector2(0.96f, 0.44f);
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                Text txt = labelTr.GetComponent<Text>();
                if (txt != null) txt.fontSize = 22;
            }

            return img;
        }

        private static void WireActionChoicePopupIcons(ActionChoicePopup popup, ActionVisualSetSO visuals)
        {
            var so = new SerializedObject(popup);
            AssignPropertyIfPresent(so, "actionVisualSet", visuals);

            Transform visualRoot = popup.transform.Find("VisualRoot");
            Transform choicePanel = visualRoot != null ? visualRoot.Find("ChoicePanel") : null;
            if (choicePanel != null)
            {
                AssignPropertyIfPresent(so, "rockIconImage", EnsureButtonHandIcon(choicePanel.Find("ModalRockBtn")));
                AssignPropertyIfPresent(so, "paperIconImage", EnsureButtonHandIcon(choicePanel.Find("ModalPaperBtn")));
                AssignPropertyIfPresent(so, "scissorsIconImage", EnsureButtonHandIcon(choicePanel.Find("ModalScissorsBtn")));
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(popup);
        }

        private static Image EnsureButtonHandIcon(Transform btnTransform)
        {
            if (btnTransform == null) return null;

            Transform existing = btnTransform.Find("HandIcon");
            GameObject iconObj;
            if (existing != null)
            {
                iconObj = existing.gameObject;
            }
            else
            {
                iconObj = new GameObject("HandIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(btnTransform, false);
            }

            var rect = iconObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(36f, 0f);
            rect.sizeDelta = new Vector2(48f, 48f);

            var img = iconObj.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;

            Transform labelTr = btnTransform.Find("Label");
            if (labelTr is RectTransform labelRect)
            {
                labelRect.offsetMin = new Vector2(54f, 0f);
            }

            return img;
        }

        [MenuItem("RPS Clash/Generate Character Animations")]
        public static void GenerateCharacterAnimations()
        {
            EnsureFolders();

            AnimationClip baseIdle = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_Idle.anim", Array.Empty<Sprite>(), 6f);
            AnimationClip baseWin = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_Win.anim", Array.Empty<Sprite>(), 6f);
            AnimationClip baseHit = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_Hit.anim", Array.Empty<Sprite>(), 6f);
            AnimationClip baseDefeated = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_Defeated.anim", Array.Empty<Sprite>(), 6f);
            AnimationClip baseRock = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_ActionRock.anim", Array.Empty<Sprite>(), 8f);
            AnimationClip basePaper = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_ActionPaper.anim", Array.Empty<Sprite>(), 8f);
            AnimationClip baseScissors = CreateOrUpdateSpriteClip($"{BaseAnimDir}/Base_ActionScissors.anim", Array.Empty<Sprite>(), 8f);

            AnimatorController baseController = CreateOrUpdateBaseCharacterController(
                $"{AnimationsRoot}/BaseCharacter.controller",
                baseIdle,
                baseWin,
                baseHit,
                baseDefeated,
                baseRock,
                basePaper,
                baseScissors);

            Sprite[] mcIdleFrames = LoadAnimationFramesAtPath($"{PlayerCharArtDir}/tebel_MC_idle.png");
            Sprite mcWinSprite = LoadPrimarySpriteAtPath($"{PlayerCharArtDir}/tebel_MC_win.png");
            Sprite mcHitSprite = LoadPrimarySpriteAtPath($"{PlayerCharArtDir}/tebel_MC_hit.png");
            Sprite mcDefeatSprite = LoadPrimarySpriteAtPath($"{PlayerCharArtDir}/tebel_MC_hit2.png");

            AnimationClip mcIdle = CreateOrUpdateSpriteClip($"{PlayerAnimDir}/MC_Idle.anim", mcIdleFrames, 6f);
            AnimationClip mcWin = CreateOrUpdateSpriteClip($"{PlayerAnimDir}/MC_Win.anim", mcWinSprite != null ? new[] { mcWinSprite } : mcIdleFrames, 6f);
            AnimationClip mcHit = CreateOrUpdateSpriteClip($"{PlayerAnimDir}/MC_Hit.anim", mcHitSprite != null ? new[] { mcHitSprite } : mcIdleFrames, 6f);
            AnimationClip mcDefeated = CreateOrUpdateSpriteClip($"{PlayerAnimDir}/MC_Defeated.anim", mcDefeatSprite != null ? new[] { mcDefeatSprite } : mcIdleFrames, 6f);

            CreateOrUpdateOverrideController(
                $"{PlayerAnimDir}/MC_Override.overrideController",
                baseController,
                new (AnimationClip baseClip, AnimationClip overrideClip)[]
                {
                    (baseIdle, mcIdle),
                    (baseWin, mcWin),
                    (baseHit, mcHit),
                    (baseDefeated, mcDefeated),
                    (baseRock, mcIdle),
                    (basePaper, mcIdle),
                    (baseScissors, mcIdle)
                });

            string[] opponentNames = { "Goldfish", "Bunny", "Moth", "Seraph" };
            foreach (string opponentName in opponentNames)
            {
                string charDir = GetOpponentCharArtDir(opponentName);
                string animDir = GetOpponentAnimDir(opponentName);
                if (!Directory.Exists(animDir))
                {
                    Directory.CreateDirectory(animDir);
                }

                Sprite[] idleFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponentName, "idle"));
                Sprite[] rockFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponentName, "rock"));
                Sprite[] paperFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponentName, "paper"));
                Sprite[] scissorsFrames = LoadAnimationFramesAtPath(GetOpponentSpritePath(charDir, opponentName, "scissors"));
                Sprite winPose = LoadPrimarySpriteAtPath(GetOpponentSpritePath(charDir, opponentName, "win"));

                AnimationClip oppIdle = CreateOrUpdateSpriteClip($"{animDir}/{opponentName}_Idle.anim", idleFrames, 6f);
                AnimationClip oppRock = CreateOrUpdateSpriteClip($"{animDir}/{opponentName}_Rock.anim", rockFrames, 8f);
                AnimationClip oppPaper = CreateOrUpdateSpriteClip($"{animDir}/{opponentName}_Paper.anim", paperFrames, 8f);
                AnimationClip oppScissors = CreateOrUpdateSpriteClip($"{animDir}/{opponentName}_Scissors.anim", scissorsFrames, 8f);
                AnimationClip oppWin = CreateOrUpdateSpriteClip(
                    $"{animDir}/{opponentName}_Win.anim",
                    winPose != null ? new[] { winPose } : (paperFrames.Length > 0 ? new[] { paperFrames[0] } : idleFrames),
                    6f);
                AnimationClip oppHit = CreateOrUpdateSpriteClip(
                    $"{animDir}/{opponentName}_Hit.anim",
                    rockFrames.Length > 0 ? new[] { rockFrames[0] } : idleFrames,
                    6f);
                AnimationClip oppDefeated = CreateOrUpdateSpriteClip(
                    $"{animDir}/{opponentName}_Defeated.anim",
                    scissorsFrames.Length > 0 ? new[] { scissorsFrames[0] } : idleFrames,
                    6f);

                CreateOrUpdateOverrideController(
                    $"{animDir}/{opponentName}_Override.overrideController",
                    baseController,
                    new (AnimationClip baseClip, AnimationClip overrideClip)[]
                    {
                        (baseIdle, oppIdle),
                        (baseWin, oppWin),
                        (baseHit, oppHit),
                        (baseDefeated, oppDefeated),
                        (baseRock, oppRock),
                        (basePaper, oppPaper),
                        (baseScissors, oppScissors)
                    });
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[RPS Clash] Generated BaseCharacter.controller, sprite AnimationClips, MC_Override, and opponent overrides (Goldfish, Bunny, Moth, Seraph).");
        }

        private static AnimationClip CreateOrUpdateSpriteClip(string clipPath, Sprite[] frames, float fps)
        {
            float safeFps = Mathf.Max(1f, fps);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = safeFps;
            EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");

            if (frames != null && frames.Length > 0)
            {
                ObjectReferenceKeyframe[] keys;
                if (frames.Length == 1)
                {
                    keys = new[]
                    {
                        new ObjectReferenceKeyframe { time = 0f, value = frames[0] },
                        new ObjectReferenceKeyframe { time = 1f / safeFps, value = frames[0] }
                    };
                }
                else
                {
                    keys = new ObjectReferenceKeyframe[frames.Length + 1];
                    for (int i = 0; i < frames.Length; i++)
                    {
                        keys[i] = new ObjectReferenceKeyframe
                        {
                            time = i / safeFps,
                            value = frames[i]
                        };
                    }
                    keys[frames.Length] = new ObjectReferenceKeyframe
                    {
                        time = (frames.Length - 0.01f) / safeFps,
                        value = frames[frames.Length - 1]
                    };
                }

                AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keys);
            }
            else
            {
                AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, Array.Empty<ObjectReferenceKeyframe>());
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController CreateOrUpdateBaseCharacterController(
            string controllerPath,
            AnimationClip baseIdle,
            AnimationClip baseWin,
            AnimationClip baseHit,
            AnimationClip baseDefeated,
            AnimationClip baseRock,
            AnimationClip basePaper,
            AnimationClip baseScissors)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            // Ensure required integer parameters exist without duplicates.
            bool hasPose = controller.parameters.Any(p => p.name == "Pose" && p.type == AnimatorControllerParameterType.Int);
            bool hasAction = controller.parameters.Any(p => p.name == "ActionState" && p.type == AnimatorControllerParameterType.Int);
            for (int i = controller.parameters.Length - 1; i >= 0; i--)
            {
                string pName = controller.parameters[i].name;
                if ((pName == "Pose" && !hasPose) || (pName == "ActionState" && !hasAction) || (pName != "Pose" && pName != "ActionState"))
                {
                    controller.RemoveParameter(i);
                }
            }
            if (!controller.parameters.Any(p => p.name == "Pose")) controller.AddParameter("Pose", AnimatorControllerParameterType.Int);
            if (!controller.parameters.Any(p => p.name == "ActionState")) controller.AddParameter("ActionState", AnimatorControllerParameterType.Int);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState EnsureState(string stateName, AnimationClip motion, Vector3 pos, bool isDefault)
            {
                AnimatorState state = sm.states.FirstOrDefault(s => s.state.name == stateName).state;
                if (state == null)
                {
                    state = sm.AddState(stateName, pos);
                }
                state.motion = motion;
                state.writeDefaultValues = false;
                if (isDefault)
                {
                    sm.defaultState = state;
                }
                return state;
            }

            AnimatorState idleState = EnsureState("Idle", baseIdle, new Vector3(260f, 0f, 0f), isDefault: true);
            AnimatorState winState = EnsureState("Win", baseWin, new Vector3(260f, 70f, 0f), isDefault: false);
            AnimatorState hitState = EnsureState("Hit", baseHit, new Vector3(260f, 140f, 0f), isDefault: false);
            AnimatorState defeatedState = EnsureState("Defeated", baseDefeated, new Vector3(260f, 210f, 0f), isDefault: false);
            AnimatorState rockState = EnsureState("ActionRock", baseRock, new Vector3(540f, 40f, 0f), isDefault: false);
            AnimatorState paperState = EnsureState("ActionPaper", basePaper, new Vector3(540f, 110f, 0f), isDefault: false);
            AnimatorState scissorsState = EnsureState("ActionScissors", baseScissors, new Vector3(540f, 180f, 0f), isDefault: false);

            foreach (AnimatorStateTransition existing in sm.anyStateTransitions.ToArray())
            {
                sm.RemoveAnyStateTransition(existing);
            }

            void AddAnyTransition(AnimatorState dest, int actionValue, int? poseValue)
            {
                AnimatorStateTransition tr = sm.AddAnyStateTransition(dest);
                tr.hasExitTime = false;
                tr.hasFixedDuration = true;
                tr.duration = 0f;
                tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.Equals, actionValue, "ActionState");
                if (poseValue.HasValue)
                {
                    tr.AddCondition(AnimatorConditionMode.Equals, poseValue.Value, "Pose");
                }
            }

            AddAnyTransition(idleState, 0, 0);
            AddAnyTransition(winState, 0, 1);
            AddAnyTransition(hitState, 0, 2);
            AddAnyTransition(defeatedState, 0, 3);
            AddAnyTransition(rockState, 1, null);
            AddAnyTransition(paperState, 2, null);
            AddAnyTransition(scissorsState, 3, null);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorOverrideController CreateOrUpdateOverrideController(
            string overridePath,
            AnimatorController baseController,
            (AnimationClip baseClip, AnimationClip overrideClip)[] mappings)
        {
            AnimatorOverrideController overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (overrideController == null)
            {
                overrideController = new AnimatorOverrideController(baseController);
                AssetDatabase.CreateAsset(overrideController, overridePath);
            }
            else if (overrideController.runtimeAnimatorController != baseController)
            {
                overrideController.runtimeAnimatorController = baseController;
            }

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(mappings.Length);
            foreach (var (baseClip, overrideClip) in mappings)
            {
                overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(baseClip, overrideClip));
            }
            overrideController.ApplyOverrides(overrides);
            EditorUtility.SetDirty(overrideController);
            return overrideController;
        }

        private static Sprite LoadPrimarySpriteAtPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            Sprite[] subSprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToArray();
            if (subSprites.Length > 0)
            {
                return subSprites.OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite[] LoadAnimationFramesAtPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return Array.Empty<Sprite>();
            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
        }

        private static Sprite FindPrimarySpriteByKeyword(string folder, params string[] keywords)
        {
            if (!Directory.Exists(folder)) return null;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                foreach (string kw in keywords)
                {
                    if (fileName.Contains(kw))
                    {
                        Sprite s = LoadPrimarySpriteAtPath(path);
                        if (s != null) return s;
                    }
                }
            }

            return null;
        }

        private static void AssignPropertyIfPresent(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                Debug.LogWarning($"[RPS Clash] Serialized property '{propName}' not found on {so.targetObject?.name}.");
                return;
            }

            if (value == null)
            {
                Debug.LogWarning($"[RPS Clash] Assigning null to '{propName}' on {so.targetObject?.name}.");
            }

            prop.objectReferenceValue = value;
        }

        private static void AutoAssignMainMenuAssets(MainMenuThemeSO theme)
        {
            if (theme == null) return;

            if (theme.backgroundSprite == null) theme.backgroundSprite = FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "bg", "background");
            if (theme.titleLogoSprite == null) theme.titleLogoSprite = FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "logo", "title");
            if (theme.playButtonSprite == null) theme.playButtonSprite = FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "play");
            if (theme.muteButtonSprite == null) theme.muteButtonSprite = FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "mute", "audio", "sound");
            if (theme.exitButtonSprite == null) theme.exitButtonSprite = FindFirstAssetByKeyword<Sprite>(MainMenuArtDir, "exit", "quit");

            if (theme.menuBgm == null) theme.menuBgm = FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "bgm", "music", "menu");
            if (theme.uiSelectClip == null) theme.uiSelectClip = FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "click", "select");
            if (theme.uiHoverClip == null) theme.uiHoverClip = FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "hover");
        }

        private static void AutoAssignAudioManagerSfx(AudioManager audio, bool includeGameplay)
        {
            if (audio == null) return;

            static void AssignIfUnset(ref AudioClip slot, AudioClip clip)
            {
                if (slot == null && clip != null) slot = clip;
            }

            AudioClip selectClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MainMenuAudioDir}/sfx_ui_select.wav")
                ?? FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "click", "select");
            AudioClip hoverClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MainMenuAudioDir}/sfx_ui_hover.wav")
                ?? FindFirstAssetByKeyword<AudioClip>(MainMenuAudioDir, "hover");

            AssignIfUnset(ref audio.uiSelectClip, selectClip);
            AssignIfUnset(ref audio.uiHoverClip, hoverClip);

            if (!includeGameplay) return;

            AudioClip LoadSfx(string fileName) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAudioDir}/{fileName}");

            AssignIfUnset(ref audio.actionRockClip, LoadSfx("sfx_action_rock.wav"));
            AssignIfUnset(ref audio.actionPaperClip, LoadSfx("sfx_action_paper.wav"));
            AssignIfUnset(ref audio.actionScissorsClip, LoadSfx("sfx_action_scissors.wav"));
            AssignIfUnset(ref audio.actionRevealClip, LoadSfx("sfx_action_reveal.wav"));
            AssignIfUnset(ref audio.roundWinClip, LoadSfx("sfx_round_win.wav"));
            AssignIfUnset(ref audio.roundLoseClip, LoadSfx("sfx_round_lose.wav"));
            AssignIfUnset(ref audio.roundDrawClip, LoadSfx("sfx_round_draw.wav"));
            AssignIfUnset(ref audio.clashStartClip, LoadSfx("sfx_clash_start.wav"));
            AssignIfUnset(ref audio.clashTickClip, LoadSfx("sfx_clash_tick.wav"));
            AssignIfUnset(ref audio.clashTapClip, LoadSfx("sfx_clash_tap.wav"));
            AssignIfUnset(ref audio.clashWinClip, LoadSfx("sfx_clash_win.wav"));
            AssignIfUnset(ref audio.clashLoseClip, LoadSfx("sfx_clash_lose.wav"));
            AssignIfUnset(ref audio.upgradeAcquiredClip, LoadSfx("sfx_upgrade_acquired.wav"));
            AssignIfUnset(ref audio.stageVictoryClip, LoadSfx("sfx_stage_victory.wav"));
            AssignIfUnset(ref audio.stageDefeatClip, LoadSfx("sfx_stage_defeat.wav"));
            AssignIfUnset(ref audio.tournamentVictoryClip, LoadSfx("sfx_tournament_victory.wav"));
            AssignIfUnset(ref audio.clashIntroClip, LoadSfx("sfx_clash_intro.wav"));
            AssignIfUnset(ref audio.winnerZoomClip, LoadSfx("sfx_winner_zoom.wav"));
            AssignIfUnset(ref audio.playerLaughClip, LoadSfx("sfx_player_laugh.wav"));
            AssignIfUnset(ref audio.enemyLaughClip, LoadSfx("sfx_enemy_laugh.wav"));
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

        private static Sprite LoadFirstSpriteInFolder(string folder)
        {
            if (!Directory.Exists(folder)) return null;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Sprite s = LoadPrimarySpriteAtPath(path);
                if (s != null) return s;
            }
            return null;
        }

        private static SpriteRenderer EnsureArenaBackdrop(Scene scene, Sprite bgSprite)
        {
            GameObject worldRoot = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "World");
            if (worldRoot == null)
            {
                worldRoot = new GameObject("World");
            }

            Transform envTr = worldRoot.transform.Find("Environment");
            if (envTr == null)
            {
                var envObj = new GameObject("Environment");
                envObj.transform.SetParent(worldRoot.transform, false);
                envTr = envObj.transform;
            }

            Transform skyTr = envTr.Find("SkyBackdrop");
            if (skyTr != null) skyTr.gameObject.SetActive(bgSprite == null);

            Transform groundTr = envTr.Find("GroundBackdrop");
            if (groundTr != null) groundTr.gameObject.SetActive(bgSprite == null);

            if (bgSprite == null) return null;

            Transform backdropTr = envTr.Find("ArenaBackdrop");
            GameObject backdropObj;
            if (backdropTr != null)
            {
                backdropObj = backdropTr.gameObject;
            }
            else
            {
                backdropObj = new GameObject("ArenaBackdrop", typeof(SpriteRenderer));
                backdropObj.transform.SetParent(envTr, false);
            }

            backdropObj.SetActive(true);
            var sr = backdropObj.GetComponent<SpriteRenderer>();
            sr.sprite = bgSprite;
            sr.color = Color.white;
            sr.sortingOrder = -95;

            Camera cam = Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
            float orthoSize = cam != null ? cam.orthographicSize : 5.4f;
            const float defaultAspect = 16f / 9f;
            float camHeight = orthoSize * 2f;
            float camWidth = camHeight * defaultAspect;

            Bounds spriteBounds = bgSprite.bounds;
            const float overShoulderFloorOffset = 0.65f;
            float scale = Mathf.Max(
                camWidth / Mathf.Max(0.01f, spriteBounds.size.x),
                camHeight / Mathf.Max(0.01f, spriteBounds.size.y)) * 1.14f;

            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            backdropObj.transform.localScale = new Vector3(scale, scale, 1f);
            backdropObj.transform.position = new Vector3(
                camPos.x - spriteBounds.center.x * scale,
                camPos.y - spriteBounds.center.y * scale + overShoulderFloorOffset,
                0f);

            EditorUtility.SetDirty(backdropObj);
            return sr;
        }

        private static void WireMinimalistHudAndJojoFx(
            Scene scene,
            WebtoonReactionPanelView webtoonView,
            ActionRevealOverlay revealOverlay,
            ClashCinematicOverlay clashCinematic)
        {
            // 0. Over-the-shoulder grounded arena positions & scales (Image 2 perspective)
            GameObject worldRoot = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "World");
            if (worldRoot != null)
            {
                Color groundShadow = new Color(0.07f, 0.05f, 0.04f, 0.36f);
                Transform characters = worldRoot.transform.Find("Characters");
                Transform arena = worldRoot.transform.Find("Arena");

                Transform playerTr = characters != null ? characters.Find("PlayerCharacter") : null;
                if (playerTr != null)
                {
                    playerTr.position = new Vector3(-4.95f, -4.10f, 0f);
                    CharacterView pChar = playerTr.GetComponent<CharacterView>();
                    if (pChar != null)
                    {
                        var soP = new SerializedObject(pChar);
                        SerializedProperty pH = soP.FindProperty("targetHeight");
                        if (pH != null) pH.floatValue = 5.55f;
                        soP.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(pChar);
                    }
                    EditorUtility.SetDirty(playerTr.gameObject);
                }

                Transform enemyTr = characters != null ? characters.Find("EnemyCharacter") : null;
                if (enemyTr != null)
                {
                    enemyTr.position = new Vector3(3.25f, -3.35f, 0f);
                    CharacterView eChar = enemyTr.GetComponent<CharacterView>();
                    if (eChar != null)
                    {
                        var soE = new SerializedObject(eChar);
                        SerializedProperty eH = soE.FindProperty("targetHeight");
                        if (eH != null) eH.floatValue = 2.65f;
                        soE.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(eChar);
                    }
                    EditorUtility.SetDirty(enemyTr.gameObject);
                }

                Transform pPlatTr = arena != null ? arena.Find("PlayerPlatform") : null;
                if (pPlatTr != null)
                {
                    pPlatTr.position = new Vector3(-4.95f, -4.10f, 0f);
                    pPlatTr.localScale = new Vector3(4.9f, 0.86f, 1f);
                    SpriteRenderer sr = pPlatTr.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.color = groundShadow;
                    EditorUtility.SetDirty(pPlatTr.gameObject);
                }

                Transform ePlatTr = arena != null ? arena.Find("EnemyPlatform") : null;
                if (ePlatTr != null)
                {
                    ePlatTr.position = new Vector3(3.25f, -3.35f, 0f);
                    ePlatTr.localScale = new Vector3(2.55f, 0.48f, 1f);
                    SpriteRenderer sr = ePlatTr.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.color = groundShadow;
                    EditorUtility.SetDirty(ePlatTr.gameObject);
                }
            }

            GameObject uiRoot = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "UI");
            if (uiRoot == null) return;

            Transform gameplayCanvas = uiRoot.transform.Find("GameplayCanvas");
            if (gameplayCanvas == null) return;

            // 1. Minimalist HUD plates (Enemy Top-Right, Player Bottom-Left as in Image 2)
            Transform hud = gameplayCanvas.Find("HUD");
            if (hud != null)
            {
                Transform stageRoundHeader = hud.Find("StageRoundHeader");
                if (stageRoundHeader != null)
                {
                    stageRoundHeader.gameObject.SetActive(false);
                    EditorUtility.SetDirty(stageRoundHeader.gameObject);
                }

                ConfigureMinimalistHudPlate(
                    hud.Find("EnemyHudPlate"),
                    new Vector2(0.67f, 0.87f),
                    new Vector2(0.98f, 0.96f));

                ConfigureMinimalistHudPlate(
                    hud.Find("PlayerHudPlate"),
                    new Vector2(0.02f, 0.03f),
                    new Vector2(0.33f, 0.12f));
            }

            // 2. Bottom-right partial Radial Card Wheel (Image 1) & top-center active-only Intel alert
            Transform commandDock = gameplayCanvas.Find("CommandDock");
            if (commandDock is RectTransform dockRt)
            {
                dockRt.anchorMin = Vector2.zero;
                dockRt.anchorMax = Vector2.one;
                dockRt.offsetMin = Vector2.zero;
                dockRt.offsetMax = Vector2.zero;
                dockRt.anchoredPosition = Vector2.zero;
                EditorUtility.SetDirty(dockRt);

                Transform handRow = commandDock.Find("HandCardsRow");
                if (handRow is RectTransform rowRt)
                {
                    rowRt.anchorMin = Vector2.zero;
                    rowRt.anchorMax = Vector2.one;
                    rowRt.offsetMin = Vector2.zero;
                    rowRt.offsetMax = Vector2.zero;
                    rowRt.anchoredPosition = Vector2.zero;

                    for (int i = 0; i < rowRt.childCount; i++)
                    {
                        if (rowRt.GetChild(i) is RectTransform cardRt)
                        {
                            cardRt.anchorMin = new Vector2(1f, 0f);
                            cardRt.anchorMax = new Vector2(1f, 0f);
                            cardRt.pivot = new Vector2(0.5f, 0.5f);
                            cardRt.sizeDelta = new Vector2(192f, 256f);
                            ActionCommandDock.ComputeWheelPose(i, rowRt.childCount, false, out Vector2 pos, out float rotZ, out float scale);
                            cardRt.anchoredPosition = pos;
                            cardRt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                            cardRt.localScale = Vector3.one * scale;
                            EditorUtility.SetDirty(cardRt);
                        }
                    }
                    EditorUtility.SetDirty(rowRt);
                }

                Transform intelBanner = commandDock.Find("IntelStatusBanner");
                if (intelBanner is RectTransform intelRt)
                {
                    intelRt.anchorMin = new Vector2(0.31f, 0.88f);
                    intelRt.anchorMax = new Vector2(0.63f, 0.95f);
                    intelRt.offsetMin = Vector2.zero;
                    intelRt.offsetMax = Vector2.zero;
                    intelRt.anchoredPosition = Vector2.zero;
                    intelBanner.gameObject.SetActive(false);
                    EditorUtility.SetDirty(intelBanner.gameObject);
                }
            }

            // 2. Ensure JojoScreenFxView under CinematicLayer and bind live scene event channels
            Transform cinematicLayer = gameplayCanvas.Find("CinematicLayer");
            if (cinematicLayer != null)
            {
                Transform existingFx = cinematicLayer.Find("JojoScreenFxView");
                GameObject fxObj;
                if (existingFx != null)
                {
                    fxObj = existingFx.gameObject;
                }
                else
                {
                    fxObj = new GameObject("JojoScreenFxView", typeof(RectTransform), typeof(JojoScreenFxView));
                    fxObj.transform.SetParent(cinematicLayer, false);
                }

                fxObj.SetActive(true);
                fxObj.transform.SetAsFirstSibling();

                var fxRt = fxObj.GetComponent<RectTransform>();
                fxRt.anchorMin = Vector2.zero;
                fxRt.anchorMax = Vector2.one;
                fxRt.offsetMin = Vector2.zero;
                fxRt.offsetMax = Vector2.zero;

                var fxView = fxObj.GetComponent<JojoScreenFxView>();
                if (fxView == null) fxView = fxObj.AddComponent<JojoScreenFxView>();

                Object reactionCh = webtoonView != null
                    ? new SerializedObject(webtoonView).FindProperty("onReactionCinematicChannel")?.objectReferenceValue
                    : null;
                Object hideCh = webtoonView != null
                    ? new SerializedObject(webtoonView).FindProperty("onHideOverlaysChannel")?.objectReferenceValue
                    : null;
                Object revealCh = revealOverlay != null
                    ? new SerializedObject(revealOverlay).FindProperty("onAttackRevealChannel")?.objectReferenceValue
                    : null;
                Object clashCh = clashCinematic != null
                    ? new SerializedObject(clashCinematic).FindProperty("onClashCinematicChannel")?.objectReferenceValue
                    : null;

                var soFx = new SerializedObject(fxView);
                if (reactionCh != null) AssignPropertyIfPresent(soFx, "onReactionCinematicChannel", reactionCh);
                if (revealCh != null) AssignPropertyIfPresent(soFx, "onAttackRevealChannel", revealCh);
                if (clashCh != null) AssignPropertyIfPresent(soFx, "onClashCinematicChannel", clashCh);
                if (hideCh != null) AssignPropertyIfPresent(soFx, "onHideOverlaysChannel", hideCh);
                soFx.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(fxView);
            }

            WirePauseMenu(uiRoot, hud);
        }

        private static void WirePauseMenu(GameObject uiRoot, Transform hud)
        {
            if (uiRoot == null) return;

            Button pauseBtn = null;
            if (hud != null)
            {
                Transform existingBtn = hud.Find("PauseButton");
                GameObject btnObj;
                if (existingBtn != null)
                {
                    btnObj = existingBtn.gameObject;
                }
                else
                {
                    btnObj = new GameObject("PauseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                    btnObj.transform.SetParent(hud, false);
                }

                btnObj.SetActive(true);
                var btnRt = btnObj.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0.02f, 0.89f);
                btnRt.anchorMax = new Vector2(0.075f, 0.96f);
                btnRt.offsetMin = Vector2.zero;
                btnRt.offsetMax = Vector2.zero;

                var btnImg = btnObj.GetComponent<Image>();
                btnImg.sprite = UiFontHelper.GetJojoHudPlateSprite();
                btnImg.color = new Color(0.14f, 0.10f, 0.24f, 0.92f);

                pauseBtn = btnObj.GetComponent<Button>();
                pauseBtn.targetGraphic = btnImg;

                Transform labelTr = btnObj.transform.Find("Label");
                GameObject lblObj = labelTr != null
                    ? labelTr.gameObject
                    : new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                if (labelTr == null) lblObj.transform.SetParent(btnObj.transform, false);

                var lblRt = lblObj.GetComponent<RectTransform>();
                lblRt.anchorMin = Vector2.zero;
                lblRt.anchorMax = Vector2.one;
                lblRt.offsetMin = Vector2.zero;
                lblRt.offsetMax = Vector2.zero;

                var lblTxt = lblObj.GetComponent<Text>();
                lblTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                lblTxt.fontSize = 24;
                lblTxt.fontStyle = FontStyle.BoldAndItalic;
                lblTxt.alignment = TextAnchor.MiddleCenter;
                lblTxt.color = new Color(1f, 0.88f, 0.22f, 1f);
                lblTxt.text = "||";
                lblTxt.raycastTarget = false;
                EditorUtility.SetDirty(btnObj);
            }

            Transform popupCanvas = uiRoot.transform.Find("PopupCanvas");
            if (popupCanvas == null) return;

            Transform existingPause = popupCanvas.Find("PauseMenuView");
            GameObject pauseObj;
            if (existingPause != null)
            {
                pauseObj = existingPause.gameObject;
            }
            else
            {
                pauseObj = new GameObject("PauseMenuView", typeof(RectTransform), typeof(PauseMenuView));
                pauseObj.transform.SetParent(popupCanvas, false);
            }

            pauseObj.SetActive(true);
            var pauseRt = pauseObj.GetComponent<RectTransform>();
            pauseRt.anchorMin = Vector2.zero;
            pauseRt.anchorMax = Vector2.one;
            pauseRt.offsetMin = Vector2.zero;
            pauseRt.offsetMax = Vector2.zero;

            var pauseView = pauseObj.GetComponent<PauseMenuView>();
            if (pauseView == null) pauseView = pauseObj.AddComponent<PauseMenuView>();

            var flow = Object.FindFirstObjectByType<GameFlowController>(FindObjectsInactive.Include);
            var so = new SerializedObject(pauseView);
            if (flow != null) AssignPropertyIfPresent(so, "gameFlow", flow);
            if (pauseBtn != null) AssignPropertyIfPresent(so, "hudPauseButton", pauseBtn);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pauseView);
        }

        private static void ConfigureMinimalistHudPlate(Transform plateTr, Vector2 anchorMin, Vector2 anchorMax)
        {
            if (plateTr == null) return;

            if (plateTr is RectTransform plateRt)
            {
                plateRt.anchorMin = anchorMin;
                plateRt.anchorMax = anchorMax;
                plateRt.offsetMin = Vector2.zero;
                plateRt.offsetMax = Vector2.zero;
                plateRt.anchoredPosition = Vector2.zero;
            }

            if (plateTr.Find("NameText") is RectTransform nameRt)
            {
                nameRt.anchorMin = new Vector2(0.13f, 0.50f);
                nameRt.anchorMax = new Vector2(0.94f, 0.90f);
                nameRt.offsetMin = Vector2.zero;
                nameRt.offsetMax = Vector2.zero;
                Text nameTxt = nameRt.GetComponent<Text>();
                if (nameTxt != null)
                {
                    nameTxt.fontSize = 26;
                    nameTxt.fontStyle = FontStyle.BoldAndItalic;
                    nameTxt.alignment = TextAnchor.MiddleLeft;
                }
            }

            if (plateTr.Find("HpBarContainer") is RectTransform hpRt)
            {
                hpRt.anchorMin = new Vector2(0.07f, 0.16f);
                hpRt.anchorMax = new Vector2(0.89f, 0.46f);
                hpRt.offsetMin = Vector2.zero;
                hpRt.offsetMax = Vector2.zero;
            }

            string[] legacyChildren = { "SubtitleText", "HpValueText", "ActionLevelsText", "UpgradesText" };
            foreach (string childName in legacyChildren)
            {
                Transform ch = plateTr.Find(childName);
                if (ch != null)
                {
                    ch.gameObject.SetActive(false);
                    EditorUtility.SetDirty(ch.gameObject);
                }
            }

            EditorUtility.SetDirty(plateTr.gameObject);
        }

        [MenuItem("RPS Clash/Setup Main Menu Modes")]
        public static void SetupMainMenuModes()
        {
            if (!File.Exists(MainMenuScenePath))
            {
                Debug.LogWarning($"[RPS Clash] MainMenu scene not found at {MainMenuScenePath}");
                return;
            }

            Scene menuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            var menuView = Object.FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include);
            if (menuView != null)
            {
                Transform playTr = menuView.transform.Find("PlayButton");
                if (playTr is RectTransform storyRt)
                {
                    storyRt.anchorMin = new Vector2(0.24f, 0.37f);
                    storyRt.anchorMax = new Vector2(0.485f, 0.48f);
                    storyRt.offsetMin = Vector2.zero;
                    storyRt.offsetMax = Vector2.zero;

                    Text storyLabel = playTr.Find("Label")?.GetComponent<Text>();
                    if (storyLabel != null)
                    {
                        storyLabel.text = "STORY MODE";
                    }

                    Transform endlessTr = menuView.transform.Find("EndlessButton");
                    GameObject endlessObj;
                    if (endlessTr != null)
                    {
                        endlessObj = endlessTr.gameObject;
                    }
                    else
                    {
                        endlessObj = Object.Instantiate(playTr.gameObject, menuView.transform, false);
                        endlessObj.name = "EndlessButton";
                        endlessObj.transform.SetSiblingIndex(playTr.GetSiblingIndex() + 1);
                    }

                    if (endlessObj.transform is RectTransform endlessRt)
                    {
                        endlessRt.anchorMin = new Vector2(0.515f, 0.37f);
                        endlessRt.anchorMax = new Vector2(0.76f, 0.48f);
                        endlessRt.offsetMin = Vector2.zero;
                        endlessRt.offsetMax = Vector2.zero;
                    }

                    Text endlessLabel = endlessObj.transform.Find("Label")?.GetComponent<Text>();
                    if (endlessLabel != null)
                    {
                        endlessLabel.text = "ENDLESS MODE";
                    }

                    Image endlessImg = endlessObj.GetComponent<Image>();
                    if (endlessImg != null)
                    {
                        endlessImg.color = new Color(0.52f, 0.24f, 0.72f, 1f);
                    }

                    var so = new SerializedObject(menuView);
                    AssignPropertyIfPresent(so, "storyButton", playTr.GetComponent<Button>());
                    AssignPropertyIfPresent(so, "storyButtonImage", playTr.GetComponent<Image>());
                    AssignPropertyIfPresent(so, "endlessButton", endlessObj.GetComponent<Button>());
                    AssignPropertyIfPresent(so, "endlessButtonImage", endlessImg);
                    AssignPropertyIfPresent(so, "playButton", playTr.GetComponent<Button>());
                    AssignPropertyIfPresent(so, "playButtonImage", playTr.GetComponent<Image>());
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(menuView);
                }
            }

            MainMenuThemeSO mainMenuTheme = AssetDatabase.LoadAssetAtPath<MainMenuThemeSO>($"{DataRoot}/MainMenuTheme.asset");
            if (mainMenuTheme != null)
            {
                AutoAssignMainMenuAssets(mainMenuTheme);
                EditorUtility.SetDirty(mainMenuTheme);
            }

            var menuAudio = Object.FindFirstObjectByType<AudioManager>(FindObjectsInactive.Include);
            if (menuAudio != null)
            {
                AutoAssignAudioManagerSfx(menuAudio, includeGameplay: false);
                EditorUtility.SetDirty(menuAudio);
            }

            var menuController = Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            if (menuController != null && mainMenuTheme != null)
            {
                var soCtrl = new SerializedObject(menuController);
                SerializedProperty themeProp = soCtrl.FindProperty("menuTheme");
                if (themeProp != null && themeProp.objectReferenceValue == null)
                {
                    themeProp.objectReferenceValue = mainMenuTheme;
                    soCtrl.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(menuController);
                }
            }

            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene);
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
            string[] dirs =
            {
                "Assets/RPSClash", DataRoot, UpgradesDir, OpponentsDir, EventsDir, StateDir,
                MainMenuArtDir, MainMenuAudioDir, SfxAudioDir, BackgroundArtDir, AnimationsRoot, BaseAnimDir, PlayerAnimDir,
                GoldfishAnimDir, BunnyAnimDir, MothAnimDir, SeraphAnimDir
            };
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
