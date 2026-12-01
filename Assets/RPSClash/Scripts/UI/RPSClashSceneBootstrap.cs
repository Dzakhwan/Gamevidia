using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Events;
using RPSClash.Runtime;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RPSClash.UI
{
    public sealed class GameplaySceneRefs
    {
        public GameFlowController FlowController;
        public ClashController ClashController;
        public AudioManager AudioManager;
        public DebugPanelController DebugPanel;
        public PlayerInput PlayerInput;
        public BattleArenaView BattleArena;
        public ActionCommandDock CommandDock;
        public ActionRevealOverlay RevealOverlay;
        public ClashOverlayView ClashOverlay;

        public AttackResolvedEventListener ArenaAttackResolvedListener;
        public RoundResolvedEventListener ArenaRoundResolvedListener;
        public GameEventListener ArenaClashStartedListener;

        public UpgradeEventListener SystemsUpgradeListener;
        public GameEventListener SystemsStageStartedListener;
        public ActionSelectedEventListener SystemsActionSelectedListener;
        public AudioCueEventListener SystemsAudioCueListener;

        public GameEventListener DockStageFinishedListener;
    }

    /// <summary>
    /// Builds the Classic Pokemon / PokeRogue ("Pojok x Pojok") Canvas hierarchy and wires all views,
    /// event channels, scene listeners, and PlayerInput (Invoke Unity Events).
    /// Used both by the Editor Scene Setup tool and as a safe runtime fallback.
    /// </summary>
    public sealed class RPSClashSceneBootstrap : MonoBehaviour
    {
        [SerializeField] private bool autoBuildOnAwakeIfEmpty = true;

        private void Awake()
        {
            if (autoBuildOnAwakeIfEmpty
                && FindFirstObjectByType<GameFlowController>() == null
                && FindFirstObjectByType<MainMenuController>() == null)
            {
                BuildGameplayHierarchy(null, null, null, null);
            }
        }

        public static MainMenuController BuildMainMenuHierarchy(
            MainMenuThemeSO theme = null,
            string gameplaySceneName = "Gameplay")
        {
            EnsureCameraAndEventSystem();

            var systemsObj = new GameObject("MainMenu_Systems");
            var menuCtrl = systemsObj.AddComponent<MainMenuController>();
            var audio = systemsObj.AddComponent<AudioManager>();

            RectTransform root = CreateRootCanvas("MainMenu_Canvas");
            MainMenuView mainMenuView = CreateMainMenuView(root);
            if (theme != null)
            {
                mainMenuView.ApplyTheme(theme);
                if (theme.menuBgm != null) audio.menuBgm = theme.menuBgm;
                if (theme.uiSelectClip != null) audio.uiSelectClip = theme.uiSelectClip;
                if (theme.uiHoverClip != null) audio.uiHoverClip = theme.uiHoverClip;
            }

            menuCtrl.BindReferences(mainMenuView, audio, theme, gameplaySceneName);
            return menuCtrl;
        }

        public static GameFlowController BuildGameplayHierarchy(
            GameBalanceConfigSO balanceConfig,
            ActionVisualSetSO visualSet,
            List<OpponentProfileSO> opponents,
            List<UpgradeDefinitionSO> upgrades,
            TournamentStateSO tournamentState = null,
            AttackResolvedEventChannelSO attackChannel = null,
            GameEventChannelSO clashChannel = null,
            GameplayEventChannelBundle eventChannels = null,
            InputActionAsset inputActions = null,
            bool wireRuntimeFallbackListeners = true)
        {
            return BuildGameplayHierarchyDetailed(
                balanceConfig,
                visualSet,
                opponents,
                upgrades,
                tournamentState,
                attackChannel,
                clashChannel,
                eventChannels,
                inputActions,
                wireRuntimeFallbackListeners).FlowController;
        }

        public static GameplaySceneRefs BuildGameplayHierarchyDetailed(
            GameBalanceConfigSO balanceConfig,
            ActionVisualSetSO visualSet,
            List<OpponentProfileSO> opponents,
            List<UpgradeDefinitionSO> upgrades,
            TournamentStateSO tournamentState = null,
            AttackResolvedEventChannelSO attackChannel = null,
            GameEventChannelSO clashChannel = null,
            GameplayEventChannelBundle eventChannels = null,
            InputActionAsset inputActions = null,
            bool wireRuntimeFallbackListeners = true)
        {
            EnsureCameraAndEventSystem();

            if (eventChannels == null)
            {
                eventChannels = new GameplayEventChannelBundle();
            }
            if (eventChannels.onAttackResolvedChannel == null && attackChannel != null)
            {
                eventChannels.onAttackResolvedChannel = attackChannel;
            }
            if (eventChannels.onClashStartedChannel == null && clashChannel != null)
            {
                eventChannels.onClashStartedChannel = clashChannel;
            }
            eventChannels.EnsureRuntimeDefaults();

            // Root Managers
            var systemsObj = new GameObject("RPSClash_Systems");
            var flow = systemsObj.AddComponent<GameFlowController>();
            var clash = systemsObj.AddComponent<ClashController>();
            var audio = systemsObj.AddComponent<AudioManager>();
            var debugPanel = systemsObj.AddComponent<DebugPanelController>();

            RectTransform root = CreateRootCanvas("Gameplay_Canvas");

            // 1. Battle Arena (Diagonal Pojok x Pojok)
            BattleArenaView arena = CreateBattleArena(root);

            // 2. Bottom Command & Dialogue Dock
            ActionCommandDock dock = CreateCommandDock(root);

            // 3. Center Reveal Overlay
            ActionRevealOverlay revealOverlay = CreateRevealOverlay(root);

            // 4. Center Clash Overlay
            ClashOverlayView clashOverlay = CreateClashOverlay(root);

            // 5. Upgrade Selection Screen
            UpgradeSelectionView upgradeView = CreateUpgradeSelectionView(root);

            // 6. Result Screen
            ResultScreenView resultView = CreateResultScreenView(root);

            // 7. Debug Panel (F1)
            CreateDebugPanel(root, flow, debugPanel);

            if (tournamentState != null)
            {
                tournamentState.BindChannels(
                    eventChannels.onStageStartedChannel,
                    eventChannels.onRoundResolvedChannel,
                    eventChannels.onUpgradeAppliedChannel,
                    eventChannels.onStageFinishedChannel);
            }

            flow.BindDependencies(
                balanceConfig,
                visualSet,
                tournamentState,
                eventChannels.onAttackResolvedChannel,
                eventChannels.onClashStartedChannel,
                opponents,
                upgrades,
                clash,
                audio,
                null,
                arena,
                dock,
                revealOverlay,
                clashOverlay,
                upgradeView,
                resultView,
                eventChannels);

            // Attach Scene Event Listeners
            var arenaAttackListener = arena.gameObject.AddComponent<AttackResolvedEventListener>();
            arenaAttackListener.SetChannel(eventChannels.onAttackResolvedChannel);

            var arenaRoundListener = arena.gameObject.AddComponent<RoundResolvedEventListener>();
            arenaRoundListener.SetChannel(eventChannels.onRoundResolvedChannel);

            var arenaClashListener = arena.gameObject.AddComponent<GameEventListener>();
            arenaClashListener.SetChannel(eventChannels.onClashStartedChannel);

            var systemsUpgradeListener = systemsObj.AddComponent<UpgradeEventListener>();
            systemsUpgradeListener.SetChannel(eventChannels.onUpgradeAppliedChannel);

            var systemsStageStartedListener = systemsObj.AddComponent<GameEventListener>();
            systemsStageStartedListener.SetChannel(eventChannels.onStageStartedChannel);

            var systemsActionSelectedListener = systemsObj.AddComponent<ActionSelectedEventListener>();
            systemsActionSelectedListener.SetChannel(eventChannels.onActionSelectedChannel);

            var systemsAudioCueListener = systemsObj.AddComponent<AudioCueEventListener>();
            systemsAudioCueListener.SetChannel(eventChannels.onAudioCueChannel);

            var dockStageFinishedListener = dock.gameObject.AddComponent<GameEventListener>();
            dockStageFinishedListener.SetChannel(eventChannels.onStageFinishedChannel);

            // Attach PlayerInput (Invoke Unity Events)
            InputActionAsset resolvedInputActions = inputActions != null ? inputActions : CreateRuntimeInputActions();
            var playerInput = systemsObj.AddComponent<PlayerInput>();
            playerInput.defaultActionMap = "Gameplay";
            playerInput.actions = resolvedInputActions;
            playerInput.notificationBehavior = PlayerNotifications.InvokeUnityEvents;

            if (wireRuntimeFallbackListeners)
            {
                arenaAttackListener.Response.AddListener(arena.HandleAttackResolved);
                arenaRoundListener.Response.AddListener(arena.HandleRoundResolved);
                arenaClashListener.Response.AddListener(arena.HandleClashStartedFeedback);

                systemsUpgradeListener.Response.AddListener(audio.HandleUpgradeApplied);
                systemsStageStartedListener.Response.AddListener(audio.PlayBattleMusic);
                systemsActionSelectedListener.Response.AddListener(audio.PlayActionSelected);
                systemsAudioCueListener.Response.AddListener(audio.HandleAudioCue);

                dockStageFinishedListener.Response.AddListener(dock.DisableInput);

                WireRuntimePlayerInputEvents(playerInput, resolvedInputActions, dock, clash, debugPanel);
            }

            return new GameplaySceneRefs
            {
                FlowController = flow,
                ClashController = clash,
                AudioManager = audio,
                DebugPanel = debugPanel,
                PlayerInput = playerInput,
                BattleArena = arena,
                CommandDock = dock,
                RevealOverlay = revealOverlay,
                ClashOverlay = clashOverlay,
                ArenaAttackResolvedListener = arenaAttackListener,
                ArenaRoundResolvedListener = arenaRoundListener,
                ArenaClashStartedListener = arenaClashListener,
                SystemsUpgradeListener = systemsUpgradeListener,
                SystemsStageStartedListener = systemsStageStartedListener,
                SystemsActionSelectedListener = systemsActionSelectedListener,
                SystemsAudioCueListener = systemsAudioCueListener,
                DockStageFinishedListener = dockStageFinishedListener
            };
        }

        private static void WireRuntimePlayerInputEvents(
            PlayerInput playerInput,
            InputActionAsset inputActions,
            ActionCommandDock dock,
            ClashController clash,
            DebugPanelController debugPanel)
        {
            if (playerInput == null || inputActions == null) return;
            InputActionMap map = inputActions.FindActionMap("Gameplay", throwIfNotFound: false);
            if (map == null) return;

            var events = new List<PlayerInput.ActionEvent>();
            AddRuntimeInputListener(events, map, "ChooseRock", dock.OnRockInput);
            AddRuntimeInputListener(events, map, "ChoosePaper", dock.OnPaperInput);
            AddRuntimeInputListener(events, map, "ChooseScissors", dock.OnScissorsInput);
            AddRuntimeInputListener(events, map, "ClashTap", clash.OnClashTapInput);
            AddRuntimeInputListener(events, map, "ToggleDebug", debugPanel.OnToggleDebugInput);
            playerInput.actionEvents = events.ToArray();
        }

        private static void AddRuntimeInputListener(
            List<PlayerInput.ActionEvent> events,
            InputActionMap map,
            string actionName,
            UnityAction<InputAction.CallbackContext> callback)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: false);
            if (action == null || callback == null) return;
            var evt = new PlayerInput.ActionEvent(action);
            evt.AddListener(callback);
            events.Add(evt);
        }

        private static InputActionAsset CreateRuntimeInputActions()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = new InputActionMap("Gameplay");

            InputAction rock = map.AddAction("ChooseRock", InputActionType.Button);
            rock.AddBinding("<Keyboard>/1");
            rock.AddBinding("<Keyboard>/a");

            InputAction paper = map.AddAction("ChoosePaper", InputActionType.Button);
            paper.AddBinding("<Keyboard>/2");
            paper.AddBinding("<Keyboard>/s");

            InputAction scissors = map.AddAction("ChooseScissors", InputActionType.Button);
            scissors.AddBinding("<Keyboard>/3");
            scissors.AddBinding("<Keyboard>/d");

            InputAction clashTap = map.AddAction("ClashTap", InputActionType.Button);
            clashTap.AddBinding("<Keyboard>/space");

            InputAction toggleDebug = map.AddAction("ToggleDebug", InputActionType.Button);
            toggleDebug.AddBinding("<Keyboard>/f1");

            asset.AddActionMap(map);
            return asset;
        }

        private static void EnsureCameraAndEventSystem()
        {
            if (Camera.main == null)
            {
                var camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camObj.tag = "MainCamera";
                var cam = camObj.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.11f, 0.17f, 1f);
                cam.orthographic = true;
            }

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
        }

        private static RectTransform CreateRootCanvas(string canvasName)
        {
            var canvasObj = new GameObject(canvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas.GetComponent<RectTransform>();
        }

        private static BattleArenaView CreateBattleArena(RectTransform root)
        {
            GameObject arenaObj = CreatePanel("BattleArena", root, new Color(0.11f, 0.16f, 0.24f, 1f));
            StretchFull(arenaObj.GetComponent<RectTransform>());
            // Upper 72% for diagonal Pokemon battle field
            var arenaRect = arenaObj.GetComponent<RectTransform>();
            arenaRect.anchorMin = new Vector2(0f, 0.28f);
            arenaRect.anchorMax = new Vector2(1f, 1f);
            arenaRect.offsetMin = Vector2.zero;
            arenaRect.offsetMax = Vector2.zero;

            // Sky & Ground split (classic Pokemon battle backdrop)
            GameObject sky = CreatePanel("SkyBackdrop", arenaRect, new Color(0.56f, 0.76f, 0.90f, 1f));
            var skyRect = sky.GetComponent<RectTransform>();
            skyRect.anchorMin = new Vector2(0f, 0.52f);
            skyRect.anchorMax = new Vector2(1f, 1f);
            skyRect.offsetMin = Vector2.zero;
            skyRect.offsetMax = Vector2.zero;

            GameObject ground = CreatePanel("GroundBackdrop", arenaRect, new Color(0.28f, 0.54f, 0.36f, 1f));
            var groundRect = ground.GetComponent<RectTransform>();
            groundRect.anchorMin = new Vector2(0f, 0f);
            groundRect.anchorMax = new Vector2(1f, 0.52f);
            groundRect.offsetMin = Vector2.zero;
            groundRect.offsetMax = Vector2.zero;

            // Top-Right Corner Stage/Round Header (like Town - 5 in reference)
            Text headerText = CreateText("StageRoundHeader", arenaRect, "Stage 1/3  ·  Round 1", 28, TextAnchor.UpperRight, FontStyle.Bold, Color.white);
            var hdrRect = headerText.GetComponent<RectTransform>();
            hdrRect.anchorMin = new Vector2(0.55f, 0.88f);
            hdrRect.anchorMax = new Vector2(0.97f, 0.97f);
            hdrRect.offsetMin = Vector2.zero;
            hdrRect.offsetMax = Vector2.zero;

            // TOP-LEFT: Enemy HUD Plate
            CombatantHudPlate enemyPlate = CreateHudPlate(
                "EnemyHudPlate",
                arenaRect,
                new Vector2(0.03f, 0.63f),
                new Vector2(0.42f, 0.92f));

            // TOP-RIGHT: Enemy Oval Platform + Sprite
            GameObject enemyPlatObj = CreateImageObj("EnemyPlatform", arenaRect, UiFontHelper.GetOvalSprite(), new Color(0.22f, 0.32f, 0.28f, 0.95f));
            var enemyPlatRect = enemyPlatObj.GetComponent<RectTransform>();
            enemyPlatRect.anchorMin = new Vector2(0.75f, 0.43f);
            enemyPlatRect.anchorMax = new Vector2(0.75f, 0.43f);
            enemyPlatRect.sizeDelta = new Vector2(360f, 105f);

            GameObject enemyActorObj = CreateImageObj("EnemyActor", arenaRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.32f, 0.78f, 0.46f, 1f));
            var enemyActorRect = enemyActorObj.GetComponent<RectTransform>();
            enemyActorRect.anchorMin = new Vector2(0.75f, 0.62f);
            enemyActorRect.anchorMax = new Vector2(0.75f, 0.62f);
            enemyActorRect.sizeDelta = new Vector2(210f, 220f);
            Text enemyBadge = CreateText("EnemyBadge", enemyActorRect, "ROOKIE\n[READY]", 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(enemyBadge.GetComponent<RectTransform>());

            // BOTTOM-LEFT: Player Oval Platform + Sprite (larger foreground perspective)
            GameObject playerPlatObj = CreateImageObj("PlayerPlatform", arenaRect, UiFontHelper.GetOvalSprite(), new Color(0.20f, 0.30f, 0.40f, 0.95f));
            var playerPlatRect = playerPlatObj.GetComponent<RectTransform>();
            playerPlatRect.anchorMin = new Vector2(0.24f, 0.12f);
            playerPlatRect.anchorMax = new Vector2(0.24f, 0.12f);
            playerPlatRect.sizeDelta = new Vector2(430f, 125f);

            GameObject playerActorObj = CreateImageObj("PlayerActor", arenaRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.22f, 0.56f, 0.88f, 1f));
            var playerActorRect = playerActorObj.GetComponent<RectTransform>();
            playerActorRect.anchorMin = new Vector2(0.24f, 0.33f);
            playerActorRect.anchorMax = new Vector2(0.24f, 0.33f);
            playerActorRect.sizeDelta = new Vector2(240f, 240f);
            Text playerBadge = CreateText("PlayerBadge", playerActorRect, "PLAYER\n[READY]", 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(playerBadge.GetComponent<RectTransform>());

            // BOTTOM-RIGHT: Player HUD Plate
            CombatantHudPlate playerPlate = CreateHudPlate(
                "PlayerHudPlate",
                arenaRect,
                new Vector2(0.56f, 0.06f),
                new Vector2(0.97f, 0.36f));

            var arena = arenaObj.AddComponent<BattleArenaView>();
            arena.BindReferences(
                enemyPlate,
                playerPlate,
                headerText,
                enemyActorRect,
                enemyActorObj.GetComponent<Image>(),
                enemyBadge,
                enemyPlatObj.GetComponent<Image>(),
                playerActorRect,
                playerActorObj.GetComponent<Image>(),
                playerBadge,
                playerPlatObj.GetComponent<Image>());

            return arena;
        }

        private static CombatantHudPlate CreateHudPlate(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject plateObj = CreateImageObj(name, parent, UiFontHelper.GetRoundedRectSprite(), new Color(0.11f, 0.13f, 0.19f, 0.94f));
            var rect = plateObj.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text nameTxt = CreateText("NameText", rect, "COMBATANT", 28, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            SetAnchors(nameTxt.GetComponent<RectTransform>(), 0.05f, 0.68f, 0.60f, 0.94f);

            Text subTxt = CreateText("SubtitleText", rect, "Stage 1 · Easy", 20, TextAnchor.MiddleRight, FontStyle.Bold, new Color(0.5f, 0.9f, 0.6f, 1f));
            SetAnchors(subTxt.GetComponent<RectTransform>(), 0.58f, 0.68f, 0.95f, 0.94f);

            // Segmented HP Bar Container
            var hpRow = CreatePanel("HpBarContainer", rect, new Color(0.07f, 0.08f, 0.12f, 1f));
            SetAnchors(hpRow.GetComponent<RectTransform>(), 0.05f, 0.44f, 0.74f, 0.64f);
            var hlg = hpRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.padding = new RectOffset(6, 6, 5, 5);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Text hpValTxt = CreateText("HpValueText", rect, "HP 3/3", 22, TextAnchor.MiddleRight, FontStyle.Bold, Color.white);
            SetAnchors(hpValTxt.GetComponent<RectTransform>(), 0.75f, 0.44f, 0.95f, 0.64f);

            Text actionLvlsTxt = CreateText("ActionLevelsText", rect, "R Lv.1  |  P Lv.1  |  S Lv.1", 20, TextAnchor.MiddleLeft, FontStyle.Bold, new Color(0.84f, 0.90f, 0.98f, 1f));
            SetAnchors(actionLvlsTxt.GetComponent<RectTransform>(), 0.05f, 0.22f, 0.95f, 0.42f);

            Text upgradesTxt = CreateText("UpgradesText", rect, "Upgrades: None", 18, TextAnchor.MiddleLeft, FontStyle.Normal, new Color(0.96f, 0.84f, 0.40f, 1f));
            SetAnchors(upgradesTxt.GetComponent<RectTransform>(), 0.05f, 0.04f, 0.95f, 0.22f);

            var plate = plateObj.AddComponent<CombatantHudPlate>();
            plate.BindReferences(nameTxt, subTxt, hpValTxt, actionLvlsTxt, upgradesTxt, hpRow.transform, plateObj.GetComponent<Image>());
            return plate;
        }

        private static ActionCommandDock CreateCommandDock(RectTransform root)
        {
            GameObject dockObj = CreatePanel("CommandDock", root, new Color(0.09f, 0.11f, 0.16f, 1f));
            var dockRect = dockObj.GetComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(1f, 0.28f);
            dockRect.offsetMin = Vector2.zero;
            dockRect.offsetMax = Vector2.zero;

            // Left: Dialogue Box (~46%)
            GameObject dlgPanel = CreateImageObj("DialogueBox", dockRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.14f, 0.17f, 0.24f, 1f));
            SetAnchors(dlgPanel.GetComponent<RectTransform>(), 0.02f, 0.08f, 0.47f, 0.92f);

            Text speakerTxt = CreateText("SpeakerText", dlgPanel.GetComponent<RectTransform>(), "BATTLE LOG", 22, TextAnchor.MiddleLeft, FontStyle.Bold, new Color(0.98f, 0.82f, 0.30f, 1f));
            SetAnchors(speakerTxt.GetComponent<RectTransform>(), 0.04f, 0.72f, 0.96f, 0.94f);

            Text bodyTxt = CreateText("BodyText", dlgPanel.GetComponent<RectTransform>(), "Welcome to RPS Clash!", 26, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            SetAnchors(bodyTxt.GetComponent<RectTransform>(), 0.04f, 0.08f, 0.96f, 0.70f);

            // Right: 3 Action Cards (~50%)
            GameObject cardsRow = CreatePanel("ActionCardsRow", dockRect, new Color(0f, 0f, 0f, 0f));
            SetAnchors(cardsRow.GetComponent<RectTransform>(), 0.49f, 0.08f, 0.98f, 0.92f);
            var hlg = cardsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            (Button rBtn, Image rFrame, Image rIcon, Text rLvl) = CreateActionCard(cardsRow.transform, "ROCK", "[1]", new Color(0.85f, 0.34f, 0.26f, 1f));
            (Button pBtn, Image pFrame, Image pIcon, Text pLvl) = CreateActionCard(cardsRow.transform, "PAPER", "[2]", new Color(0.24f, 0.60f, 0.90f, 1f));
            (Button sBtn, Image sFrame, Image sIcon, Text sLvl) = CreateActionCard(cardsRow.transform, "SCISSORS", "[3]", new Color(0.90f, 0.66f, 0.18f, 1f));

            var dock = dockObj.AddComponent<ActionCommandDock>();
            dock.BindReferences(
                speakerTxt, bodyTxt,
                rBtn, rFrame, rIcon, rLvl,
                pBtn, pFrame, pIcon, pLvl,
                sBtn, sFrame, sIcon, sLvl);
            return dock;
        }

        private static (Button, Image, Image, Text) CreateActionCard(Transform parent, string title, string hotkey, Color iconTint)
        {
            GameObject cardObj = CreateImageObj($"{title}Card", parent as RectTransform, UiFontHelper.GetRoundedRectSprite(), new Color(0.20f, 0.24f, 0.31f, 1f));
            var btn = cardObj.AddComponent<Button>();
            Image frameImg = cardObj.GetComponent<Image>();
            btn.targetGraphic = frameImg;

            var cardRect = cardObj.GetComponent<RectTransform>();

            GameObject iconObj = CreateImageObj("Icon", cardRect, UiFontHelper.GetRoundedRectSprite(), iconTint);
            SetAnchors(iconObj.GetComponent<RectTransform>(), 0.25f, 0.44f, 0.75f, 0.88f);
            Text iconLabel = CreateText("Symbol", iconObj.GetComponent<RectTransform>(), title.Substring(0, 1), 42, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(iconLabel.GetComponent<RectTransform>());

            Text titleTxt = CreateText("Title", cardRect, $"{title} {hotkey}", 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            SetAnchors(titleTxt.GetComponent<RectTransform>(), 0.06f, 0.22f, 0.94f, 0.42f);

            Text lvlTxt = CreateText("Level", cardRect, "Lv.1 ★", 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            SetAnchors(lvlTxt.GetComponent<RectTransform>(), 0.06f, 0.04f, 0.94f, 0.22f);

            return (btn, frameImg, iconObj.GetComponent<Image>(), lvlTxt);
        }

        private static ActionRevealOverlay CreateRevealOverlay(RectTransform root)
        {
            // Keep root active so Event Channel listeners stay subscribed; toggle VisualRoot child instead.
            var overlayObj = new GameObject("ActionRevealOverlay", typeof(RectTransform));
            overlayObj.transform.SetParent(root, false);
            StretchFull(overlayObj.GetComponent<RectTransform>());

            GameObject visualRoot = CreatePanel("VisualRoot", overlayObj.GetComponent<RectTransform>(), new Color(0.04f, 0.06f, 0.10f, 0.62f));
            var rect = visualRoot.GetComponent<RectTransform>();
            StretchFull(rect);

            GameObject pCard = CreateImageObj("PlayerRevealCard", rect, UiFontHelper.GetRoundedRectSprite(), new Color(0.2f, 0.48f, 0.78f, 0.96f));
            var pRect = pCard.GetComponent<RectTransform>();
            pRect.sizeDelta = new Vector2(260f, 190f);
            Text pText = CreateText("PlayerRevealText", pRect, "PLAYER\nROCK\nLv.1", 28, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(pText.GetComponent<RectTransform>());

            GameObject aCard = CreateImageObj("AiRevealCard", rect, UiFontHelper.GetRoundedRectSprite(), new Color(0.68f, 0.26f, 0.22f, 0.96f));
            var aRect = aCard.GetComponent<RectTransform>();
            aRect.sizeDelta = new Vector2(260f, 190f);
            Text aText = CreateText("AiRevealText", aRect, "OPPONENT\nROCK\nLv.1", 28, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(aText.GetComponent<RectTransform>());

            Text banner = CreateText("RevealBanner", rect, "CLASH!!", 44, TextAnchor.MiddleCenter, FontStyle.Bold, Color.yellow);
            SetAnchors(banner.GetComponent<RectTransform>(), 0.15f, 0.74f, 0.85f, 0.90f);

            var view = overlayObj.AddComponent<ActionRevealOverlay>();
            view.BindReferences(pRect, pText, pCard.GetComponent<Image>(), aRect, aText, aCard.GetComponent<Image>(), banner, visualRoot);
            visualRoot.SetActive(false);
            return view;
        }

        private static ClashOverlayView CreateClashOverlay(RectTransform root)
        {
            // Keep root active so Event Channel listeners stay subscribed; toggle VisualRoot child instead.
            var rootObj = new GameObject("ClashOverlay", typeof(RectTransform));
            rootObj.transform.SetParent(root, false);
            StretchFull(rootObj.GetComponent<RectTransform>());

            GameObject backdrop = CreatePanel("VisualRoot", rootObj.GetComponent<RectTransform>(), new Color(0.04f, 0.05f, 0.09f, 0.76f));
            StretchFull(backdrop.GetComponent<RectTransform>());

            GameObject panel = CreateImageObj("ClashPanel", backdrop.GetComponent<RectTransform>(), UiFontHelper.GetRoundedRectSprite(), new Color(0.12f, 0.15f, 0.22f, 0.98f));
            var panelRect = panel.GetComponent<RectTransform>();
            SetAnchors(panelRect, 0.18f, 0.30f, 0.82f, 0.84f);

            Text title = CreateText("ClashTitle", panelRect, "CLASH!!", 36, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.85f, 0.25f, 1f));
            SetAnchors(title.GetComponent<RectTransform>(), 0.05f, 0.80f, 0.95f, 0.95f);

            Text countdown = CreateText("Countdown", panelRect, "5.0s", 64, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            SetAnchors(countdown.GetComponent<RectTransform>(), 0.35f, 0.58f, 0.65f, 0.80f);

            // Tug-of-War Gauge
            GameObject barBg = CreatePanel("TugOfWarBarBg", panelRect, new Color(0.84f, 0.26f, 0.26f, 1f));
            var barBgRect = barBg.GetComponent<RectTransform>();
            SetAnchors(barBgRect, 0.08f, 0.42f, 0.92f, 0.54f);

            GameObject pFill = CreatePanel("PlayerBarFill", barBgRect, new Color(0.22f, 0.64f, 0.96f, 1f));
            var pFillRect = pFill.GetComponent<RectTransform>();
            SetAnchors(pFillRect, 0f, 0f, 0.5f, 1f);

            GameObject marker = CreatePanel("TugMarker", barBgRect, Color.white);
            var markerRect = marker.GetComponent<RectTransform>();
            markerRect.anchorMin = new Vector2(0.5f, 0.5f);
            markerRect.anchorMax = new Vector2(0.5f, 0.5f);
            markerRect.sizeDelta = new Vector2(12f, 64f);

            Text pFormula = CreateText("PlayerFormula", panelRect, "YOU: 0 taps", 24, TextAnchor.MiddleLeft, FontStyle.Bold, new Color(0.58f, 0.86f, 1f, 1f));
            SetAnchors(pFormula.GetComponent<RectTransform>(), 0.08f, 0.28f, 0.65f, 0.40f);

            Text aiScore = CreateText("AiScore", panelRect, "FOE SCORE: 0", 24, TextAnchor.MiddleRight, FontStyle.Bold, new Color(1f, 0.62f, 0.62f, 1f));
            SetAnchors(aiScore.GetComponent<RectTransform>(), 0.62f, 0.28f, 0.92f, 0.40f);

            Text spacePrompt = CreateText("SpacePrompt", panelRect, "[ MASH SPACE! ]", 34, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.90f, 0.25f, 1f));
            SetAnchors(spacePrompt.GetComponent<RectTransform>(), 0.15f, 0.12f, 0.85f, 0.26f);

            Text resultTxt = CreateText("ClashResult", panelRect, "", 32, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            SetAnchors(resultTxt.GetComponent<RectTransform>(), 0.10f, 0.02f, 0.90f, 0.13f);

            var view = rootObj.AddComponent<ClashOverlayView>();
            view.BindReferences(panelRect, title, countdown, pFormula, aiScore, spacePrompt, resultTxt, pFillRect, markerRect, backdrop);
            backdrop.SetActive(false);
            return view;
        }

        private static UpgradeSelectionView CreateUpgradeSelectionView(RectTransform root)
        {
            GameObject backdrop = CreatePanel("UpgradeSelectionView", root, new Color(0.05f, 0.07f, 0.12f, 0.94f));
            var rect = backdrop.GetComponent<RectTransform>();
            StretchFull(rect);

            Text header = CreateText("HeaderText", rect, "CHOOSE 1 UPGRADE", 44, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.86f, 0.30f, 1f));
            SetAnchors(header.GetComponent<RectTransform>(), 0.10f, 0.78f, 0.90f, 0.92f);

            GameObject row = CreatePanel("CardsRow", rect, Color.clear);
            SetAnchors(row.GetComponent<RectTransform>(), 0.10f, 0.18f, 0.90f, 0.72f);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 32f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            var slots = new List<UpgradeSelectionView.UpgradeCardSlot>();
            for (int i = 0; i < 3; i++)
            {
                GameObject card = CreateImageObj($"UpgradeCard_{i}", row.GetComponent<RectTransform>(), UiFontHelper.GetRoundedRectSprite(), new Color(0.14f, 0.18f, 0.26f, 1f));
                var btn = card.AddComponent<Button>();
                var cRect = card.GetComponent<RectTransform>();

                Text rarity = CreateText("Rarity", cRect, "COMMON", 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.cyan);
                SetAnchors(rarity.GetComponent<RectTransform>(), 0.08f, 0.82f, 0.55f, 0.94f);

                Text category = CreateText("Category", cRect, "CLASH", 20, TextAnchor.MiddleRight, FontStyle.Bold, new Color(0.75f, 0.80f, 0.88f, 1f));
                SetAnchors(category.GetComponent<RectTransform>(), 0.50f, 0.82f, 0.92f, 0.94f);

                Text title = CreateText("Title", cRect, "Upgrade Name", 32, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
                SetAnchors(title.GetComponent<RectTransform>(), 0.08f, 0.56f, 0.92f, 0.78f);

                Text desc = CreateText("Description", cRect, "Upgrade description.", 24, TextAnchor.UpperCenter, FontStyle.Normal, new Color(0.88f, 0.90f, 0.95f, 1f));
                SetAnchors(desc.GetComponent<RectTransform>(), 0.08f, 0.12f, 0.92f, 0.52f);

                slots.Add(new UpgradeSelectionView.UpgradeCardSlot
                {
                    button = btn,
                    borderImage = card.GetComponent<Image>(),
                    rarityText = rarity,
                    categoryText = category,
                    titleText = title,
                    descriptionText = desc
                });
            }

            var view = backdrop.AddComponent<UpgradeSelectionView>();
            view.BindReferences(header, slots);
            backdrop.SetActive(false);
            return view;
        }

        private static ResultScreenView CreateResultScreenView(RectTransform root)
        {
            GameObject backdrop = CreatePanel("ResultScreenView", root, new Color(0.04f, 0.06f, 0.10f, 0.94f));
            var rect = backdrop.GetComponent<RectTransform>();
            StretchFull(rect);

            Text title = CreateText("ResultTitle", rect, "VICTORY!", 64, TextAnchor.MiddleCenter, FontStyle.Bold, Color.yellow);
            SetAnchors(title.GetComponent<RectTransform>(), 0.15f, 0.65f, 0.85f, 0.85f);

            Text summary = CreateText("ResultSummary", rect, "Summary", 28, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white);
            SetAnchors(summary.GetComponent<RectTransform>(), 0.18f, 0.42f, 0.82f, 0.64f);

            (Button pBtn, Text pTxt) = CreateMenuButton("PrimaryButton", rect, "PLAY AGAIN", new Vector2(0.36f, 0.25f), new Vector2(0.64f, 0.36f), new Color(0.22f, 0.68f, 0.42f, 1f));
            (Button mBtn, _) = CreateMenuButton("MainMenuButton", rect, "MAIN MENU", new Vector2(0.36f, 0.11f), new Vector2(0.64f, 0.22f), new Color(0.28f, 0.34f, 0.44f, 1f));

            var view = backdrop.AddComponent<ResultScreenView>();
            view.BindReferences(title, summary, pBtn, pTxt, mBtn);
            backdrop.SetActive(false);
            return view;
        }

        private static MainMenuView CreateMainMenuView(RectTransform root)
        {
            GameObject backdrop = CreatePanel("MainMenuView", root, new Color(0.08f, 0.11f, 0.17f, 1f));
            var rect = backdrop.GetComponent<RectTransform>();
            StretchFull(rect);

            Text title = CreateText("GameTitle", rect, "RPS CLASH", 88, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.85f, 0.25f, 1f));
            SetAnchors(title.GetComponent<RectTransform>(), 0.15f, 0.62f, 0.85f, 0.84f);

            GameObject logoObj = CreateImageObj("TitleLogo", rect, null, Color.white);
            SetAnchors(logoObj.GetComponent<RectTransform>(), 0.22f, 0.62f, 0.78f, 0.88f);
            logoObj.SetActive(false);

            Text tagline = CreateText("Tagline", rect, "Three choices. One winner. No mercy.", 28, TextAnchor.MiddleCenter, FontStyle.Italic, new Color(0.78f, 0.84f, 0.94f, 1f));
            SetAnchors(tagline.GetComponent<RectTransform>(), 0.20f, 0.54f, 0.80f, 0.63f);

            (Button playBtn, _) = CreateMenuButton("PlayButton", rect, "PLAY TOURNAMENT", new Vector2(0.36f, 0.37f), new Vector2(0.64f, 0.48f), new Color(0.22f, 0.68f, 0.42f, 1f));
            (Button muteBtn, Text muteTxt) = CreateMenuButton("MuteButton", rect, "AUDIO: ON", new Vector2(0.36f, 0.24f), new Vector2(0.64f, 0.34f), new Color(0.24f, 0.36f, 0.52f, 1f));
            (Button exitBtn, _) = CreateMenuButton("ExitButton", rect, "EXIT", new Vector2(0.36f, 0.11f), new Vector2(0.64f, 0.21f), new Color(0.55f, 0.24f, 0.26f, 1f));

            var view = backdrop.AddComponent<MainMenuView>();
            view.BindReferences(
                backdrop.GetComponent<Image>(),
                logoObj.GetComponent<Image>(),
                title,
                tagline,
                playBtn,
                muteBtn,
                muteTxt,
                exitBtn);
            return view;
        }

        private static void CreateDebugPanel(RectTransform root, GameFlowController flow, DebugPanelController controller)
        {
            GameObject panel = CreatePanel("DebugPanel_F1", root, new Color(0.05f, 0.05f, 0.08f, 0.90f));
            var rect = panel.GetComponent<RectTransform>();
            SetAnchors(rect, 0.68f, 0.56f, 0.99f, 0.98f);

            Text info = CreateText("DebugInfo", rect, "Debug (F1)", 18, TextAnchor.UpperLeft, FontStyle.Normal, Color.green);
            SetAnchors(info.GetComponent<RectTransform>(), 0.04f, 0.44f, 0.96f, 0.96f);

            (Button b1, _) = CreateMenuButton("ForceClashBtn", rect, "Force Clash", new Vector2(0.04f, 0.28f), new Vector2(0.48f, 0.40f), new Color(0.55f, 0.42f, 0.12f, 1f));
            (Button b2, _) = CreateMenuButton("AddUpgBtn", rect, "+Upgrade", new Vector2(0.52f, 0.28f), new Vector2(0.96f, 0.40f), new Color(0.20f, 0.48f, 0.65f, 1f));
            (Button b3, _) = CreateMenuButton("WinRndBtn", rect, "Win Round", new Vector2(0.04f, 0.14f), new Vector2(0.48f, 0.26f), new Color(0.18f, 0.55f, 0.28f, 1f));
            (Button b4, _) = CreateMenuButton("LoseRndBtn", rect, "Lose Round", new Vector2(0.52f, 0.14f), new Vector2(0.96f, 0.26f), new Color(0.62f, 0.22f, 0.22f, 1f));
            (Button b5, _) = CreateMenuButton("WinStageBtn", rect, "Win Stage", new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.12f), new Color(0.32f, 0.52f, 0.22f, 1f));

            controller.BindReferences(flow, panel, info, b1, b3, b4, b5, b2);
        }

        private static (Button, Text) CreateMenuButton(string name, RectTransform parent, string label, Vector2 min, Vector2 max, Color bg)
        {
            GameObject btnObj = CreateImageObj(name, parent, UiFontHelper.GetRoundedRectSprite(), bg);
            var rect = btnObj.GetComponent<RectTransform>();
            SetAnchors(rect, min.x, min.y, max.x, max.y);
            var btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnObj.GetComponent<Image>();

            Text txt = CreateText("Label", rect, label, 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(txt.GetComponent<RectTransform>());
            return (btn, txt);
        }

        private static GameObject CreatePanel(string name, RectTransform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiFontHelper.GetSolidSprite();
            img.color = color;
            return go;
        }

        private static GameObject CreateImageObj(string name, RectTransform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return go;
        }

        private static Text CreateText(string name, RectTransform parent, string content, int size, TextAnchor align, FontStyle style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = UiFontHelper.GetDefaultFont();
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = align;
            txt.fontStyle = style;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetAnchors(RectTransform rect, float minX, float minY, float maxX, float maxY)
        {
            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
