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
        public InputRouter InputRouter;
        public BattleArenaView BattleArena;
        public ActionCommandDock CommandDock;
        public WebtoonReactionPanelView WebtoonReactionPanels;
        public ActionRevealOverlay RevealOverlay;
        public ClashCinematicOverlay ClashCinematicOverlay;
        public ClashOverlayView ClashOverlay;
        public ActionChoicePopup ActionChoicePopup;
        public PopupCanvasPresenter PopupPresenter;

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
            var inputRouter = systemsObj.AddComponent<InputRouter>();
            inputRouter.BindReferences(clash);

            RectTransform root = CreateRootCanvas("Gameplay_Canvas");

            // 1. Battle Arena (Diagonal Pojok x Pojok)
            BattleArenaView arena = CreateBattleArena(root);

            // 2. Bottom Command & Dialogue Dock + Wildcard/Lockdown picker
            ActionCommandDock dock = CreateCommandDock(root);
            ActionChoicePopup choicePopup = CreateActionChoicePopup(root);

            // 2b. Asymmetric Webtoon Reaction Side Panels
            WebtoonReactionPanelView webtoonPanels = CreateWebtoonReactionPanelView(root);

            // 3. Center Reveal Overlay
            ActionRevealOverlay revealOverlay = CreateRevealOverlay(root);

            // 3b. Pre-Clash 2-Character Face-Off Cinematic Overlay
            ClashCinematicOverlay clashCinematicOverlay = CreateClashCinematicOverlay(root);

            // 4. Center Clash Overlay
            ClashOverlayView clashOverlay = CreateClashOverlay(root);

            // 5. Upgrade Selection Screen
            UpgradeSelectionView upgradeView = CreateUpgradeSelectionView(root);

            // 6. Result Screen
            ResultScreenView resultView = CreateResultScreenView(root);

            // Upgrade/result roots are toggled off while hidden; an always-active presenter listens for them.
            var popupPresenter = root.gameObject.AddComponent<PopupCanvasPresenter>();
            popupPresenter.BindViews(upgradeView, resultView);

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
                eventChannels);

            var refs = new GameplaySceneRefs
            {
                FlowController = flow,
                ClashController = clash,
                AudioManager = audio,
                DebugPanel = debugPanel,
                InputRouter = inputRouter,
                BattleArena = arena,
                CommandDock = dock,
                WebtoonReactionPanels = webtoonPanels,
                RevealOverlay = revealOverlay,
                ClashCinematicOverlay = clashCinematicOverlay,
                ClashOverlay = clashOverlay,
                ActionChoicePopup = choicePopup,
                PopupPresenter = popupPresenter
            };
            BindViewChannels(refs, eventChannels);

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

                WireRuntimePlayerInputEvents(playerInput, resolvedInputActions, inputRouter);
            }

            refs.PlayerInput = playerInput;
            refs.ArenaAttackResolvedListener = arenaAttackListener;
            refs.ArenaRoundResolvedListener = arenaRoundListener;
            refs.ArenaClashStartedListener = arenaClashListener;
            refs.SystemsUpgradeListener = systemsUpgradeListener;
            refs.SystemsStageStartedListener = systemsStageStartedListener;
            refs.SystemsActionSelectedListener = systemsActionSelectedListener;
            refs.SystemsAudioCueListener = systemsAudioCueListener;
            refs.DockStageFinishedListener = dockStageFinishedListener;
            return refs;
        }

        /// <summary>
        /// Composition root for presentation: hands every view, popup and the input router the
        /// channels it listens to or raises, so systems never reach into the UI.
        /// </summary>
        public static void BindViewChannels(GameplaySceneRefs refs, GameplayEventChannelBundle ch)
        {
            if (refs == null || ch == null) return;

            refs.BattleArena?.BindEventChannels(
                ch.onStageSetupChannel,
                ch.onArenaHudRefreshChannel,
                ch.onStageResultChannel,
                ch.onPlayerSelectingChannel,
                ch.onHudVisibilityChannel,
                ch.onReactionCinematicChannel);

            if (refs.CommandDock != null)
            {
                refs.CommandDock.BindEventChannels(
                    ch.onHandUpdatedChannel,
                    ch.onIntelBannerChannel,
                    ch.onPlayerSelectingChannel,
                    ch.onHideOverlaysChannel,
                    ch.onHudVisibilityChannel);
                refs.CommandDock.BindIntentChannels(
                    ch.onCardPlayRequestedChannel,
                    ch.onCardDiscardRequestedChannel,
                    ch.onActionChoiceRequestedChannel,
                    ch.onActionChoicePickedChannel,
                    ch.onActionChoiceCancelledChannel);
            }

            refs.RevealOverlay?.BindEventChannels(ch.onAttackRevealChannel, ch.onHideOverlaysChannel, ch.onHideRevealOverlayChannel);
            refs.ClashCinematicOverlay?.BindEventChannels(ch.onClashCinematicChannel, ch.onHideOverlaysChannel, ch.onHideClashCinematicChannel);
            refs.WebtoonReactionPanels?.BindEventChannels(ch.onReactionCinematicChannel, ch.onStageSetupChannel, ch.onHideOverlaysChannel);
            refs.ClashOverlay?.BindEventChannels(
                ch.onClashStartDataChannel,
                ch.onClashUpdatedChannel,
                ch.onClashFinishedChannel,
                ch.onHideOverlaysChannel,
                ch.onHideClashOverlayChannel);

            refs.ActionChoicePopup?.BindEventChannels(
                ch.onActionChoiceRequestedChannel,
                ch.onHideOverlaysChannel,
                ch.onHudVisibilityChannel,
                ch.onActionChoicePickedChannel,
                ch.onActionChoiceCancelledChannel);

            refs.PopupPresenter?.BindEventChannels(
                ch.onUpgradeChoicesOfferedChannel,
                ch.onResultScreenRequestedChannel,
                ch.onHideOverlaysChannel,
                ch.onUpgradeChosenChannel,
                ch.onResultPrimaryActionChannel,
                ch.onResultMainMenuChannel);

            refs.InputRouter?.BindEventChannels(ch.onCardPlayRequestedChannel, ch.onToggleDebugRequestedChannel);
            refs.DebugPanel?.BindEventChannels(ch.onToggleDebugRequestedChannel);
        }

        private static void WireRuntimePlayerInputEvents(
            PlayerInput playerInput,
            InputActionAsset inputActions,
            InputRouter router)
        {
            if (playerInput == null || inputActions == null || router == null) return;
            InputActionMap map = inputActions.FindActionMap("Gameplay", throwIfNotFound: false);
            if (map == null) return;

            var events = new List<PlayerInput.ActionEvent>();
            AddRuntimeInputListener(events, map, "ChooseCard1", router.OnChooseCard1);
            AddRuntimeInputListener(events, map, "ChooseCard2", router.OnChooseCard2);
            AddRuntimeInputListener(events, map, "ChooseCard3", router.OnChooseCard3);
            AddRuntimeInputListener(events, map, "ChooseCard4", router.OnChooseCard4);
            AddRuntimeInputListener(events, map, "ChooseCard5", router.OnChooseCard5);
            AddRuntimeInputListener(events, map, "ClashTap", router.OnClashTap);
            AddRuntimeInputListener(events, map, "ToggleDebug", router.OnToggleDebug);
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

            map.AddAction("ChooseCard1", InputActionType.Button).AddBinding("<Keyboard>/1");
            map.AddAction("ChooseCard2", InputActionType.Button).AddBinding("<Keyboard>/2");
            map.AddAction("ChooseCard3", InputActionType.Button).AddBinding("<Keyboard>/3");
            map.AddAction("ChooseCard4", InputActionType.Button).AddBinding("<Keyboard>/4");
            map.AddAction("ChooseCard5", InputActionType.Button).AddBinding("<Keyboard>/5");
            map.AddAction("ClashTap", InputActionType.Button).AddBinding("<Keyboard>/space");
            map.AddAction("ToggleDebug", InputActionType.Button).AddBinding("<Keyboard>/f1");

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
            var arenaRect = arenaObj.GetComponent<RectTransform>();
            StretchFull(arenaRect);

            // Zoomable stage layer (sky, ground, platforms, actors, reaction badges, laugh bubble)
            var stageObj = new GameObject("ArenaStageContainer", typeof(RectTransform));
            stageObj.transform.SetParent(arenaRect, false);
            var stageRect = stageObj.GetComponent<RectTransform>();
            stageRect.pivot = new Vector2(0.5f, 0.5f);
            StretchFull(stageRect);

            // Sky & Ground split (full-screen Pokemon battle backdrop, ground extends under floating cards)
            GameObject sky = CreatePanel("SkyBackdrop", stageRect, new Color(0.56f, 0.76f, 0.90f, 1f));
            var skyRect = sky.GetComponent<RectTransform>();
            skyRect.anchorMin = new Vector2(0f, 0.60f);
            skyRect.anchorMax = new Vector2(1f, 1f);
            skyRect.offsetMin = Vector2.zero;
            skyRect.offsetMax = Vector2.zero;

            GameObject ground = CreatePanel("GroundBackdrop", stageRect, new Color(0.28f, 0.54f, 0.36f, 1f));
            var groundRect = ground.GetComponent<RectTransform>();
            groundRect.anchorMin = new Vector2(0f, 0f);
            groundRect.anchorMax = new Vector2(1f, 0.60f);
            groundRect.offsetMin = Vector2.zero;
            groundRect.offsetMax = Vector2.zero;

            // TOP-RIGHT: Enemy Oval Platform + Sprite
            GameObject enemyPlatObj = CreateImageObj("EnemyPlatform", stageRect, UiFontHelper.GetOvalSprite(), new Color(0.22f, 0.32f, 0.28f, 0.95f));
            var enemyPlatRect = enemyPlatObj.GetComponent<RectTransform>();
            enemyPlatRect.anchorMin = new Vector2(0.76f, 0.66f);
            enemyPlatRect.anchorMax = new Vector2(0.76f, 0.66f);
            enemyPlatRect.sizeDelta = new Vector2(350f, 98f);

            GameObject enemyActorObj = CreateImageObj("EnemyActor", stageRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.32f, 0.78f, 0.46f, 1f));
            var enemyActorRect = enemyActorObj.GetComponent<RectTransform>();
            enemyActorRect.anchorMin = new Vector2(0.76f, 0.78f);
            enemyActorRect.anchorMax = new Vector2(0.76f, 0.78f);
            enemyActorRect.sizeDelta = new Vector2(200f, 204f);
            Text enemyBadge = CreateText("EnemyBadge", enemyActorRect, "ROOKIE\n[READY]", 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(enemyBadge.GetComponent<RectTransform>());

            // Enemy Floating Reaction Badge
            GameObject eBadgeObj = CreateImageObj("EnemyReactionBadge", stageRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.84f, 0.23f, 0.19f, 0.96f));
            var eBadgeRect = eBadgeObj.GetComponent<RectTransform>();
            eBadgeRect.anchorMin = new Vector2(0.76f, 0.91f);
            eBadgeRect.anchorMax = new Vector2(0.76f, 0.91f);
            eBadgeRect.sizeDelta = new Vector2(170f, 44f);
            Text eBadgeTxt = CreateText("Label", eBadgeRect, "ROCK!", 20, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(eBadgeTxt.GetComponent<RectTransform>());
            eBadgeObj.SetActive(false);

            // MID-LEFT: Player Oval Platform + Sprite (cleanly above raised hand cards)
            GameObject playerPlatObj = CreateImageObj("PlayerPlatform", stageRect, UiFontHelper.GetOvalSprite(), new Color(0.20f, 0.30f, 0.40f, 0.95f));
            var playerPlatRect = playerPlatObj.GetComponent<RectTransform>();
            playerPlatRect.anchorMin = new Vector2(0.22f, 0.43f);
            playerPlatRect.anchorMax = new Vector2(0.22f, 0.43f);
            playerPlatRect.sizeDelta = new Vector2(400f, 110f);

            GameObject playerActorObj = CreateImageObj("PlayerActor", stageRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.22f, 0.56f, 0.88f, 1f));
            var playerActorRect = playerActorObj.GetComponent<RectTransform>();
            playerActorRect.anchorMin = new Vector2(0.22f, 0.56f);
            playerActorRect.anchorMax = new Vector2(0.22f, 0.56f);
            playerActorRect.sizeDelta = new Vector2(220f, 220f);
            Text playerBadge = CreateText("PlayerBadge", playerActorRect, "PLAYER\n[READY]", 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(playerBadge.GetComponent<RectTransform>());

            // Player Floating Reaction Badge
            GameObject pBadgeObj = CreateImageObj("PlayerReactionBadge", stageRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.12f, 0.49f, 0.88f, 0.96f));
            var pBadgeRect = pBadgeObj.GetComponent<RectTransform>();
            pBadgeRect.anchorMin = new Vector2(0.22f, 0.70f);
            pBadgeRect.anchorMax = new Vector2(0.22f, 0.70f);
            pBadgeRect.sizeDelta = new Vector2(170f, 44f);
            Text pBadgeTxt = CreateText("Label", pBadgeRect, "PAPER!", 20, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            StretchFull(pBadgeTxt.GetComponent<RectTransform>());
            pBadgeObj.SetActive(false);

            // Comic Laugh Speech Bubble (positioned dynamically beside Clash winner)
            GameObject laughObj = CreateImageObj("LaughBubble", stageRect, UiFontHelper.GetRoundedRectSprite(), new Color(1f, 0.95f, 0.80f, 0.98f));
            var laughRect = laughObj.GetComponent<RectTransform>();
            laughRect.anchorMin = new Vector2(0.5f, 0.5f);
            laughRect.anchorMax = new Vector2(0.5f, 0.5f);
            laughRect.sizeDelta = new Vector2(190f, 78f);
            Text laughTxt = CreateText("Label", laughRect, "HA! HA! HA!", 22, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(0.14f, 0.14f, 0.18f, 1f));
            StretchFull(laughTxt.GetComponent<RectTransform>());
            laughObj.SetActive(false);

            // HUD Overlay Layer (can slide/fade out cleanly during Clash)
            var hudLayerObj = new GameObject("HUD", typeof(RectTransform));
            hudLayerObj.transform.SetParent(root, false);
            var hudLayerRect = hudLayerObj.GetComponent<RectTransform>();
            StretchFull(hudLayerRect);

            // Top-Right Corner Stage/Round Header
            Text headerText = CreateText("StageRoundHeader", hudLayerRect, "Stage 1/3  ·  Round 1", 28, TextAnchor.UpperRight, FontStyle.Bold, Color.white);
            var hdrRect = headerText.GetComponent<RectTransform>();
            hdrRect.anchorMin = new Vector2(0.55f, 0.92f);
            hdrRect.anchorMax = new Vector2(0.97f, 0.985f);
            hdrRect.offsetMin = Vector2.zero;
            hdrRect.offsetMax = Vector2.zero;
            var hdrCg = headerText.gameObject.AddComponent<CanvasGroup>();

            // TOP-LEFT: Enemy HUD Plate
            CombatantHudPlate enemyPlate = CreateHudPlate(
                "EnemyHudPlate",
                hudLayerRect,
                new Vector2(0.03f, 0.74f),
                new Vector2(0.41f, 0.95f));
            var eHudCg = enemyPlate.gameObject.AddComponent<CanvasGroup>();

            // MID-RIGHT: Player HUD Plate (above Intel banner & raised hand cards)
            CombatantHudPlate playerPlate = CreateHudPlate(
                "PlayerHudPlate",
                hudLayerRect,
                new Vector2(0.58f, 0.39f),
                new Vector2(0.97f, 0.60f));
            var pHudCg = playerPlate.gameObject.AddComponent<CanvasGroup>();

            // Cinematic Letterbox Bars & Winner Callout Banner
            var cinematicLayerObj = new GameObject("CinematicLayer", typeof(RectTransform));
            cinematicLayerObj.transform.SetParent(root, false);
            var cinematicRect = cinematicLayerObj.GetComponent<RectTransform>();
            StretchFull(cinematicRect);

            GameObject topBarObj = CreatePanel("CinematicLetterboxTop", cinematicRect, Color.black);
            var topBarRect = topBarObj.GetComponent<RectTransform>();
            topBarRect.anchorMin = new Vector2(0f, 1f);
            topBarRect.anchorMax = new Vector2(1f, 1f);
            topBarRect.pivot = new Vector2(0.5f, 1f);
            topBarRect.anchoredPosition = Vector2.zero;
            topBarRect.sizeDelta = new Vector2(0f, 0f);
            topBarObj.GetComponent<Image>().raycastTarget = false;

            GameObject bottomBarObj = CreatePanel("CinematicLetterboxBottom", cinematicRect, Color.black);
            var bottomBarRect = bottomBarObj.GetComponent<RectTransform>();
            bottomBarRect.anchorMin = new Vector2(0f, 0f);
            bottomBarRect.anchorMax = new Vector2(1f, 0f);
            bottomBarRect.pivot = new Vector2(0.5f, 0f);
            bottomBarRect.anchoredPosition = Vector2.zero;
            bottomBarRect.sizeDelta = new Vector2(0f, 0f);
            bottomBarObj.GetComponent<Image>().raycastTarget = false;

            GameObject bannerObj = CreateImageObj("CinematicWinnerBanner", cinematicRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.14f, 0.62f, 0.36f, 0.94f));
            var bannerRect = bannerObj.GetComponent<RectTransform>();
            SetAnchors(bannerRect, 0.24f, 0.84f, 0.76f, 0.93f);
            bannerObj.GetComponent<Image>().raycastTarget = false;
            Text bannerTxt = CreateText("Label", bannerRect, "CHALLENGER WINS!", 28, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            bannerTxt.raycastTarget = false;
            StretchFull(bannerTxt.GetComponent<RectTransform>());
            bannerObj.SetActive(false);

            var hudView = hudLayerObj.AddComponent<ArenaHudView>();
            hudView.BindReferences(enemyPlate, playerPlate, headerText, eHudCg, pHudCg, hdrCg);

            var cinematicView = cinematicLayerObj.AddComponent<CinematicLetterboxView>();
            cinematicView.BindReferences(
                topBarRect,
                bottomBarRect,
                bannerObj,
                bannerObj.GetComponent<Image>(),
                bannerTxt);

            var arena = arenaObj.AddComponent<BattleArenaView>();
            arena.BindLayers(hudView, cinematicView);
            arena.BindReferences(
                enemyActorRect,
                enemyActorObj.GetComponent<Image>(),
                enemyBadge,
                enemyPlatObj.GetComponent<Image>(),
                playerActorRect,
                playerActorObj.GetComponent<Image>(),
                playerBadge,
                playerPlatObj.GetComponent<Image>());
            arena.BindCinematicReferences(
                stageRect,
                pBadgeObj,
                pBadgeObj.GetComponent<Image>(),
                pBadgeTxt,
                eBadgeObj,
                eBadgeObj.GetComponent<Image>(),
                eBadgeTxt,
                laughObj,
                laughRect,
                laughObj.GetComponent<Image>(),
                laughTxt);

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
            // Box-free transparent overlay dock spanning lower 40% so full fanned cards & floating pill fit cleanly
            var dockObj = new GameObject("CommandDock", typeof(RectTransform), typeof(CanvasGroup));
            dockObj.transform.SetParent(root, false);
            var dockRect = dockObj.GetComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(1f, 0.40f);
            dockRect.offsetMin = Vector2.zero;
            dockRect.offsetMax = Vector2.zero;

            // Compact Floating Centered Intel & Active Buff Pill
            GameObject intelStrip = CreateImageObj("IntelStatusBanner", dockRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.08f, 0.11f, 0.17f, 0.80f));
            SetAnchors(intelStrip.GetComponent<RectTransform>(), 0.20f, 0.84f, 0.80f, 0.94f);
            intelStrip.GetComponent<Image>().raycastTarget = false;
            Text intelTxt = CreateText(
                "IntelText",
                intelStrip.GetComponent<RectTransform>(),
                "DECK: 21  |  DISCARD: 2/2  |  POWER-UPS: 2/2  |  PLAY A CARD [1-5]",
                18,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                new Color(0.88f, 0.93f, 0.99f, 1f));
            intelTxt.raycastTarget = false;
            StretchFull(intelTxt.GetComponent<RectTransform>());

            // Box-free Centered Fanned 5-Card Hand Container (no Image, no HorizontalLayoutGroup)
            var cardsRow = new GameObject("HandCardsRow", typeof(RectTransform));
            cardsRow.transform.SetParent(dockRect, false);
            var cardsRowRect = cardsRow.GetComponent<RectTransform>();
            cardsRowRect.anchorMin = new Vector2(0.5f, 0f);
            cardsRowRect.anchorMax = new Vector2(0.5f, 0f);
            cardsRowRect.pivot = new Vector2(0.5f, 0f);
            cardsRowRect.anchoredPosition = Vector2.zero;
            cardsRowRect.sizeDelta = new Vector2(1040f, 340f);

            var dock = dockObj.AddComponent<ActionCommandDock>();
            var cardSlots = new List<ActionCommandDock.CardSlotUI>(5);
            for (int i = 0; i < 5; i++)
            {
                cardSlots.Add(CreateHandCardSlot(cardsRow.transform, i, 5, dock));
            }

            dock.BindReferences(intelStrip.GetComponent<Image>(), intelTxt, cardSlots);
            return dock;
        }

        private static ActionChoicePopup CreateActionChoicePopup(RectTransform root)
        {
            // Action Choice Modal (Wildcard / Lockdown): root stays active, VisualRoot toggles.
            var modalObj = new GameObject("ActionChoiceModal", typeof(RectTransform));
            modalObj.transform.SetParent(root, false);
            StretchFull(modalObj.GetComponent<RectTransform>());

            GameObject modalVisualRoot = CreatePanel("VisualRoot", modalObj.GetComponent<RectTransform>(), new Color(0.04f, 0.06f, 0.10f, 0.76f));
            StretchFull(modalVisualRoot.GetComponent<RectTransform>());

            GameObject modalPanel = CreateImageObj("ChoicePanel", modalVisualRoot.GetComponent<RectTransform>(), UiFontHelper.GetRoundedRectSprite(), new Color(0.12f, 0.15f, 0.22f, 0.98f));
            var modalRect = modalPanel.GetComponent<RectTransform>();
            SetAnchors(modalRect, 0.24f, 0.34f, 0.76f, 0.68f);

            Text modalTitle = CreateText("ModalTitle", modalRect, "CHOOSE AN ACTION", 28, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.88f, 0.32f, 1f));
            SetAnchors(modalTitle.GetComponent<RectTransform>(), 0.06f, 0.70f, 0.94f, 0.92f);

            (Button modalRockBtn, _) = CreateMenuButton("ModalRockBtn", modalRect, "ROCK", new Vector2(0.06f, 0.28f), new Vector2(0.34f, 0.64f), new Color(0.75f, 0.28f, 0.22f, 1f));
            (Button modalPaperBtn, _) = CreateMenuButton("ModalPaperBtn", modalRect, "PAPER", new Vector2(0.36f, 0.28f), new Vector2(0.64f, 0.64f), new Color(0.20f, 0.50f, 0.82f, 1f));
            (Button modalScissorsBtn, _) = CreateMenuButton("ModalScissorsBtn", modalRect, "SCISSORS", new Vector2(0.66f, 0.28f), new Vector2(0.94f, 0.64f), new Color(0.80f, 0.56f, 0.16f, 1f));
            (Button modalCancelBtn, _) = CreateMenuButton("ModalCancelBtn", modalRect, "CANCEL", new Vector2(0.38f, 0.06f), new Vector2(0.62f, 0.22f), new Color(0.28f, 0.32f, 0.40f, 1f));

            var popup = modalObj.AddComponent<ActionChoicePopup>();
            popup.BindReferences(modalVisualRoot, modalTitle, modalRockBtn, modalPaperBtn, modalScissorsBtn, modalCancelBtn);
            return popup;
        }

        private static ActionCommandDock.CardSlotUI CreateHandCardSlot(
            Transform parent,
            int index,
            int totalCount,
            ActionCommandDock dock)
        {
            var cardObj = new GameObject($"CardSlot_{index}", typeof(RectTransform));
            cardObj.transform.SetParent(parent, false);
            var cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0f);
            cardRect.anchorMax = new Vector2(0.5f, 0f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(192f, 256f);

            ActionCommandDock.ComputeFanPose(index, totalCount, isHovered: false, out Vector2 initPos, out float initRotZ, out float initScale);
            cardRect.anchoredPosition = initPos;
            cardRect.localRotation = Quaternion.Euler(0f, 0f, initRotZ);
            cardRect.localScale = Vector3.one * initScale;

            var hoverHandler = cardObj.AddComponent<CardSlotHoverHandler>();
            hoverHandler.Bind(dock, index);

            // 1. Soft Drop Shadow
            GameObject shadowObj = CreateImageObj("DropShadow", cardRect, UiFontHelper.GetRoundedRectSprite(), new Color(0f, 0f, 0f, 0.34f));
            var shadowRect = shadowObj.GetComponent<RectTransform>();
            StretchFull(shadowRect);
            shadowRect.offsetMin = new Vector2(5f, -7f);
            shadowRect.offsetMax = new Vector2(5f, -7f);
            Image shadowImg = shadowObj.GetComponent<Image>();
            shadowImg.raycastTarget = false;

            // 2. White Outer Card + Interactive Play Button
            GameObject outerObj = CreateImageObj("OuterCard", cardRect, UiFontHelper.GetRoundedRectSprite(), Color.white);
            StretchFull(outerObj.GetComponent<RectTransform>());
            Image outerImg = outerObj.GetComponent<Image>();
            outerImg.raycastTarget = true;

            var playBtn = outerObj.AddComponent<Button>();
            playBtn.targetGraphic = outerImg;
            playBtn.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(0.98f, 0.99f, 1f, 1f),
                pressedColor = new Color(0.90f, 0.92f, 0.95f, 1f),
                selectedColor = Color.white,
                disabledColor = new Color(0.75f, 0.77f, 0.80f, 0.82f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };

            // 3. Colored Inner Border Frame (inset 8px from crisp white outer border)
            Color defaultAccent = new Color(0.12f, 0.49f, 0.88f, 1f);
            GameObject frameObj = CreateImageObj("ColorBorderFrame", outerObj.GetComponent<RectTransform>(), UiFontHelper.GetRoundedRectSprite(), defaultAccent);
            var frameRect = frameObj.GetComponent<RectTransform>();
            StretchFull(frameRect);
            frameRect.offsetMin = new Vector2(8f, 8f);
            frameRect.offsetMax = new Vector2(-8f, -8f);
            Image frameImg = frameObj.GetComponent<Image>();
            frameImg.raycastTarget = false;

            // 4. Inner White Face (inset 5px from colored frame)
            GameObject faceObj = CreateImageObj("InnerWhiteFace", frameRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.99f, 0.99f, 0.98f, 1f));
            var faceRect = faceObj.GetComponent<RectTransform>();
            StretchFull(faceRect);
            faceRect.offsetMin = new Vector2(5f, 5f);
            faceRect.offsetMax = new Vector2(-5f, -5f);
            Image faceImg = faceObj.GetComponent<Image>();
            faceImg.raycastTarget = false;

            // Top-Left Circular Icon Badge
            GameObject iconObj = CreateImageObj("Icon", faceRect, UiFontHelper.GetCircleSprite(), defaultAccent);
            SetAnchors(iconObj.GetComponent<RectTransform>(), 0.06f, 0.72f, 0.34f, 0.95f);
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.raycastTarget = false;
            Text iconLabel = CreateText("Symbol", iconObj.GetComponent<RectTransform>(), "R", 13, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            iconLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            iconLabel.raycastTarget = false;
            StretchFull(iconLabel.GetComponent<RectTransform>());

            // Top-Right Bold Colored Header Title
            Text titleTxt = CreateText("Title", faceRect, $"CARD [{index + 1}]", 17, TextAnchor.MiddleLeft, FontStyle.Bold, defaultAccent);
            titleTxt.raycastTarget = false;
            SetAnchors(titleTxt.GetComponent<RectTransform>(), 0.37f, 0.71f, 0.95f, 0.95f);

            // Middle Crisp Dark Description / Level Text
            Text subTxt = CreateText("Subtitle", faceRect, "Lv.1 ★\nStandard Attack", 13, TextAnchor.UpperLeft, FontStyle.Bold, new Color(0.16f, 0.19f, 0.24f, 1f));
            subTxt.raycastTarget = false;
            SetAnchors(subTxt.GetComponent<RectTransform>(), 0.07f, 0.44f, 0.93f, 0.70f);

            // Lower Accent Illustration / Category Pill
            GameObject bannerObj = CreateImageObj("AccentBanner", faceRect, UiFontHelper.GetRoundedRectSprite(), new Color(defaultAccent.r, defaultAccent.g, defaultAccent.b, 0.14f));
            var bannerRect = bannerObj.GetComponent<RectTransform>();
            SetAnchors(bannerRect, 0.07f, 0.21f, 0.93f, 0.40f);
            Image bannerImg = bannerObj.GetComponent<Image>();
            bannerImg.raycastTarget = false;

            Text badgeTxt = CreateText("Badge", bannerRect, $"BASIC · [{index + 1}]", 13, TextAnchor.MiddleCenter, FontStyle.Bold, defaultAccent);
            badgeTxt.raycastTarget = false;
            StretchFull(badgeTxt.GetComponent<RectTransform>());

            // Compact Bottom Discard Button
            GameObject discardObj = CreateImageObj("DiscardBtn", faceRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.86f, 0.25f, 0.27f, 0.94f));
            SetAnchors(discardObj.GetComponent<RectTransform>(), 0.16f, 0.04f, 0.84f, 0.17f);
            Image discardImg = discardObj.GetComponent<Image>();
            discardImg.raycastTarget = true;
            var discardBtn = discardObj.AddComponent<Button>();
            discardBtn.targetGraphic = discardImg;
            Text discardLbl = CreateText("Label", discardObj.GetComponent<RectTransform>(), "✕ DISCARD", 11, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            discardLbl.raycastTarget = false;
            StretchFull(discardLbl.GetComponent<RectTransform>());

            return new ActionCommandDock.CardSlotUI
            {
                slotRoot = cardObj,
                slotRect = cardRect,
                playButton = playBtn,
                discardButton = discardBtn,
                shadowImage = shadowImg,
                outerCardImage = outerImg,
                frameImage = frameImg,
                faceImage = faceImg,
                accentBannerImage = bannerImg,
                discardImage = discardImg,
                iconImage = iconImg,
                iconSymbolText = iconLabel,
                categoryBadgeText = badgeTxt,
                titleText = titleTxt,
                subtitleText = subTxt,
                hoverHandler = hoverHandler
            };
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

        private static ClashCinematicOverlay CreateClashCinematicOverlay(RectTransform root)
        {
            var overlayObj = new GameObject("ClashCinematicOverlay", typeof(RectTransform));
            overlayObj.transform.SetParent(root, false);
            StretchFull(overlayObj.GetComponent<RectTransform>());

            GameObject visualRoot = CreatePanel("VisualRoot", overlayObj.GetComponent<RectTransform>(), new Color(0.03f, 0.04f, 0.08f, 0.88f));
            var rect = visualRoot.GetComponent<RectTransform>();
            StretchFull(rect);

            GameObject leftBg = CreatePanel("LeftSplitBg", rect, new Color(0.11f, 0.30f, 0.58f, 0.92f));
            SetAnchors(leftBg.GetComponent<RectTransform>(), 0f, 0f, 0.5f, 1f);

            GameObject rightBg = CreatePanel("RightSplitBg", rect, new Color(0.42f, 0.14f, 0.18f, 0.92f));
            SetAnchors(rightBg.GetComponent<RectTransform>(), 0.5f, 0f, 1f, 1f);

            // Player Face-Off Portrait Card
            GameObject pCard = CreateImageObj("PlayerPortraitCard", rect, UiFontHelper.GetRoundedRectSprite(), new Color(0.10f, 0.14f, 0.22f, 0.96f));
            var pCardRect = pCard.GetComponent<RectTransform>();
            pCardRect.sizeDelta = new Vector2(420f, 500f);

            GameObject pPortrait = CreateImageObj("PlayerPortrait", pCardRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.22f, 0.56f, 0.88f, 1f));
            SetAnchors(pPortrait.GetComponent<RectTransform>(), 0.08f, 0.30f, 0.92f, 0.92f);

            Text pName = CreateText("PlayerName", pCardRect, "CHALLENGER", 34, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            SetAnchors(pName.GetComponent<RectTransform>(), 0.06f, 0.16f, 0.94f, 0.28f);

            Text pMove = CreateText("PlayerMove", pCardRect, "ROCK\nLv.1", 26, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(0.68f, 0.88f, 1f, 1f));
            SetAnchors(pMove.GetComponent<RectTransform>(), 0.06f, 0.03f, 0.94f, 0.16f);

            // Opponent Face-Off Portrait Card
            GameObject eCard = CreateImageObj("EnemyPortraitCard", rect, UiFontHelper.GetRoundedRectSprite(), new Color(0.14f, 0.12f, 0.20f, 0.96f));
            var eCardRect = eCard.GetComponent<RectTransform>();
            eCardRect.sizeDelta = new Vector2(420f, 500f);

            GameObject ePortrait = CreateImageObj("EnemyPortrait", eCardRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.82f, 0.28f, 0.28f, 1f));
            SetAnchors(ePortrait.GetComponent<RectTransform>(), 0.08f, 0.30f, 0.92f, 0.92f);

            Text eName = CreateText("EnemyName", eCardRect, "OPPONENT", 34, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            SetAnchors(eName.GetComponent<RectTransform>(), 0.06f, 0.16f, 0.94f, 0.28f);

            Text eMove = CreateText("EnemyMove", eCardRect, "ROCK\nLv.1", 26, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.82f, 0.62f, 1f));
            SetAnchors(eMove.GetComponent<RectTransform>(), 0.06f, 0.03f, 0.94f, 0.16f);

            // Center VS Burst Emblem + Sub Banner
            GameObject vsObj = CreateImageObj("VsBadge", rect, UiFontHelper.GetCircleSprite(), new Color(0.95f, 0.72f, 0.14f, 1f));
            var vsRect = vsObj.GetComponent<RectTransform>();
            vsRect.sizeDelta = new Vector2(170f, 170f);
            Text vsTxt = CreateText("Label", vsRect, "VS", 56, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(0.10f, 0.10f, 0.14f, 1f));
            StretchFull(vsTxt.GetComponent<RectTransform>());

            GameObject subBanner = CreateImageObj("ClashSubBanner", rect, UiFontHelper.GetRoundedRectSprite(), new Color(0.08f, 0.10f, 0.16f, 0.92f));
            SetAnchors(subBanner.GetComponent<RectTransform>(), 0.22f, 0.12f, 0.78f, 0.20f);
            Text subBannerTxt = CreateText("Label", subBanner.GetComponent<RectTransform>(), "CLASH! ROCK Lv.1 vs Lv.1", 28, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.88f, 0.32f, 1f));
            StretchFull(subBannerTxt.GetComponent<RectTransform>());

            // Cinematic Letterbox & Impact Flash
            GameObject topBar = CreatePanel("LetterboxTop", rect, Color.black);
            var topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = Vector2.zero;
            topRect.sizeDelta = new Vector2(0f, 96f);

            GameObject bottomBar = CreatePanel("LetterboxBottom", rect, Color.black);
            var bottomRect = bottomBar.GetComponent<RectTransform>();
            bottomRect.anchorMin = new Vector2(0f, 0f);
            bottomRect.anchorMax = new Vector2(1f, 0f);
            bottomRect.pivot = new Vector2(0.5f, 0f);
            bottomRect.anchoredPosition = Vector2.zero;
            bottomRect.sizeDelta = new Vector2(0f, 96f);

            GameObject flashObj = CreatePanel("ImpactFlash", rect, new Color(1f, 1f, 1f, 0f));
            StretchFull(flashObj.GetComponent<RectTransform>());
            var flashImg = flashObj.GetComponent<Image>();
            flashImg.raycastTarget = false;

            var overlay = overlayObj.AddComponent<ClashCinematicOverlay>();
            overlay.BindReferences(
                visualRoot,
                topRect,
                bottomRect,
                leftBg.GetComponent<Image>(),
                rightBg.GetComponent<Image>(),
                pCardRect,
                pPortrait.GetComponent<Image>(),
                pName,
                pMove,
                eCardRect,
                ePortrait.GetComponent<Image>(),
                eName,
                eMove,
                vsRect,
                vsTxt,
                subBannerTxt,
                flashImg);
            return overlay;
        }

        private static WebtoonReactionPanelView CreateWebtoonReactionPanelView(RectTransform root)
        {
            var rootObj = new GameObject("WebtoonReactionPanelView", typeof(RectTransform));
            rootObj.transform.SetParent(root, false);
            StretchFull(rootObj.GetComponent<RectTransform>());

            // Transparent non-blocking visual root so arena & cards remain clearly visible
            var visualRoot = new GameObject("VisualRoot", typeof(RectTransform));
            visualRoot.transform.SetParent(rootObj.transform, false);
            var visualRect = visualRoot.GetComponent<RectTransform>();
            StretchFull(visualRect);

            // Left Asymmetric Webtoon Panel (Player) - lower-left edge cut-in
            var leftObj = new GameObject("LeftWebtoonPanel", typeof(RectTransform));
            leftObj.transform.SetParent(visualRect, false);
            var leftRect = leftObj.GetComponent<RectTransform>();
            leftRect.anchorMin = new Vector2(0f, 0.44f);
            leftRect.anchorMax = new Vector2(0f, 0.44f);
            leftRect.pivot = new Vector2(0.5f, 0.5f);
            leftRect.anchoredPosition = new Vector2(182f, 0f);
            leftRect.sizeDelta = new Vector2(310f, 410f);

            GameObject leftFillObj = CreateImageObj("Fill", leftRect, UiFontHelper.GetWebtoonPanelLeftFillSprite(), new Color(0.12f, 0.60f, 0.36f, 1f));
            StretchFull(leftFillObj.GetComponent<RectTransform>());
            leftFillObj.GetComponent<Image>().raycastTarget = false;

            GameObject leftPortraitObj = CreateImageObj("Portrait", leftRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.24f, 0.62f, 0.92f, 1f));
            SetAnchors(leftPortraitObj.GetComponent<RectTransform>(), 0.14f, 0.43f, 0.84f, 0.83f);
            leftPortraitObj.GetComponent<Image>().raycastTarget = false;
            Text leftPortraitFallbackTxt = CreateText("PlayerFaceText", leftPortraitObj.GetComponent<RectTransform>(), "PLAYER\n[WIN!]", 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            leftPortraitFallbackTxt.raycastTarget = false;
            StretchFull(leftPortraitFallbackTxt.GetComponent<RectTransform>());

            Text leftSpeakerTxt = CreateText("Speaker", leftRect, "CHALLENGER", 19, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            leftSpeakerTxt.raycastTarget = false;
            SetAnchors(leftSpeakerTxt.GetComponent<RectTransform>(), 0.12f, 0.31f, 0.86f, 0.41f);

            Text leftDialogueTxt = CreateText("Dialogue", leftRect, "GOTCHA!", 23, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.94f, 0.40f, 1f));
            leftDialogueTxt.raycastTarget = false;
            SetAnchors(leftDialogueTxt.GetComponent<RectTransform>(), 0.12f, 0.19f, 0.86f, 0.31f);

            GameObject leftBorderObj = CreateImageObj("InkBorder", leftRect, UiFontHelper.GetWebtoonPanelLeftBorderSprite(), Color.white);
            StretchFull(leftBorderObj.GetComponent<RectTransform>());
            leftBorderObj.GetComponent<Image>().raycastTarget = false;

            GameObject leftSfxObj = CreateImageObj("SfxBadge", leftRect, UiFontHelper.GetRoundedRectSprite(), new Color(1f, 0.85f, 0.20f, 1f));
            var leftSfxRect = leftSfxObj.GetComponent<RectTransform>();
            leftSfxRect.anchorMin = new Vector2(0.86f, 0.88f);
            leftSfxRect.anchorMax = new Vector2(0.86f, 0.88f);
            leftSfxRect.sizeDelta = new Vector2(148f, 48f);
            leftSfxRect.localRotation = Quaternion.Euler(0f, 0f, 9f);
            leftSfxObj.GetComponent<Image>().raycastTarget = false;
            Text leftSfxTxt = CreateText("Label", leftSfxRect, "BAM!!", 22, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(0.08f, 0.10f, 0.14f, 1f));
            leftSfxTxt.raycastTarget = false;
            StretchFull(leftSfxTxt.GetComponent<RectTransform>());

            // Right Asymmetric Webtoon Panel (Opponent) - upper-right staggered cut-in
            var rightObj = new GameObject("RightWebtoonPanel", typeof(RectTransform));
            rightObj.transform.SetParent(visualRect, false);
            var rightRect = rightObj.GetComponent<RectTransform>();
            rightRect.anchorMin = new Vector2(1f, 0.62f);
            rightRect.anchorMax = new Vector2(1f, 0.62f);
            rightRect.pivot = new Vector2(0.5f, 0.5f);
            rightRect.anchoredPosition = new Vector2(-186f, 0f);
            rightRect.sizeDelta = new Vector2(328f, 380f);

            GameObject rightFillObj = CreateImageObj("Fill", rightRect, UiFontHelper.GetWebtoonPanelRightFillSprite(), new Color(0.46f, 0.14f, 0.24f, 1f));
            StretchFull(rightFillObj.GetComponent<RectTransform>());
            rightFillObj.GetComponent<Image>().raycastTarget = false;

            GameObject rightPortraitObj = CreateImageObj("Portrait", rightRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.82f, 0.28f, 0.28f, 1f));
            SetAnchors(rightPortraitObj.GetComponent<RectTransform>(), 0.15f, 0.43f, 0.85f, 0.83f);
            rightPortraitObj.GetComponent<Image>().raycastTarget = false;
            Text rightPortraitFallbackTxt = CreateText("EnemyFaceText", rightPortraitObj.GetComponent<RectTransform>(), "ROOKIE\n[OUCH!]", 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            rightPortraitFallbackTxt.raycastTarget = false;
            StretchFull(rightPortraitFallbackTxt.GetComponent<RectTransform>());

            Text rightSpeakerTxt = CreateText("Speaker", rightRect, "OPPONENT", 19, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            rightSpeakerTxt.raycastTarget = false;
            SetAnchors(rightSpeakerTxt.GetComponent<RectTransform>(), 0.12f, 0.31f, 0.86f, 0.41f);

            Text rightDialogueTxt = CreateText("Dialogue", rightRect, "NO WAY!!", 23, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.94f, 0.40f, 1f));
            rightDialogueTxt.raycastTarget = false;
            SetAnchors(rightDialogueTxt.GetComponent<RectTransform>(), 0.12f, 0.19f, 0.86f, 0.31f);

            GameObject rightBorderObj = CreateImageObj("InkBorder", rightRect, UiFontHelper.GetWebtoonPanelRightBorderSprite(), Color.white);
            StretchFull(rightBorderObj.GetComponent<RectTransform>());
            rightBorderObj.GetComponent<Image>().raycastTarget = false;

            GameObject rightSfxObj = CreateImageObj("SfxBadge", rightRect, UiFontHelper.GetRoundedRectSprite(), new Color(0.95f, 0.30f, 0.24f, 1f));
            var rightSfxRect = rightSfxObj.GetComponent<RectTransform>();
            rightSfxRect.anchorMin = new Vector2(0.14f, 0.88f);
            rightSfxRect.anchorMax = new Vector2(0.14f, 0.88f);
            rightSfxRect.sizeDelta = new Vector2(148f, 48f);
            rightSfxRect.localRotation = Quaternion.Euler(0f, 0f, -10f);
            rightSfxObj.GetComponent<Image>().raycastTarget = false;
            Text rightSfxTxt = CreateText("Label", rightSfxRect, "GHHK!!", 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            rightSfxTxt.raycastTarget = false;
            StretchFull(rightSfxTxt.GetComponent<RectTransform>());

            var view = rootObj.AddComponent<WebtoonReactionPanelView>();
            view.BindReferences(
                visualRoot,
                leftRect,
                leftFillObj.GetComponent<Image>(),
                leftBorderObj.GetComponent<Image>(),
                leftPortraitObj.GetComponent<Image>(),
                leftSpeakerTxt,
                leftDialogueTxt,
                leftSfxRect,
                leftSfxObj.GetComponent<Image>(),
                leftSfxTxt,
                rightRect,
                rightFillObj.GetComponent<Image>(),
                rightBorderObj.GetComponent<Image>(),
                rightPortraitObj.GetComponent<Image>(),
                rightSpeakerTxt,
                rightDialogueTxt,
                rightSfxRect,
                rightSfxObj.GetComponent<Image>(),
                rightSfxTxt,
                leftPortraitFallbackTxt,
                rightPortraitFallbackTxt);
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
