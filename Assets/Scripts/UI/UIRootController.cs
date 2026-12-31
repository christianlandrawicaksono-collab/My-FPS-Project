using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Root controller untuk uGUI Canvas utama Project Retake (1920x1080, Scale With Screen Size, match = 0.5).
    /// Menjamin satu EventSystem dengan InputSystemUIInputModule dan koordinasi antara Main Menu & Radial Buy Wheel.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIRootController : MonoBehaviour
    {
        public static UIRootController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        [Header("Core References")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private Canvas rootCanvas;
        [SerializeField] private CanvasScaler canvasScaler;
        [SerializeField] private UIAudioPlayer audioPlayer;
        [SerializeField] private TacticalMainMenuView mainMenuView;
        [SerializeField] private RadialBuyWheelView buyWheelView;
        [SerializeField] private MatchSetupView matchSetupView;
        [SerializeField] private SettingsView settingsView;
        [SerializeField] private ControlsManualView controlsManualView;
        [SerializeField] private PauseMenuView pauseMenuView;
        [SerializeField] private ScoreboardView scoreboardView;
        [SerializeField] private GameplayHudView gameplayHudView;
        [SerializeField] private RadarView radarView;
        [SerializeField] private DamageNumbersPoolView damageNumbersPoolView;
        [SerializeField] private DeathStatePostFX deathStatePostFX;

        public UIThemeConfig Theme => theme != null ? theme : UIThemeConfig.Current;
        public TacticalMainMenuView MainMenuView => mainMenuView;
        public RadialBuyWheelView BuyWheelView => buyWheelView;
        public MatchSetupView MatchSetupView => matchSetupView;
        public SettingsView SettingsView => settingsView;
        public ControlsManualView ControlsManualView => controlsManualView;
        public PauseMenuView PauseMenuView => pauseMenuView;
        public ScoreboardView ScoreboardView => scoreboardView;
        public GameplayHudView GameplayHudView => gameplayHudView;
        public RadarView RadarView => radarView;
        public DamageNumbersPoolView DamageNumbersPoolView => damageNumbersPoolView;
        public DeathStatePostFX DeathStatePostFX => deathStatePostFX;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (theme == null) theme = UIThemeConfig.Current;
            EnsureCanvasConfiguration();
            EnsureEventSystem();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void WireReferences(
            UIThemeConfig config,
            Canvas canvas,
            CanvasScaler scaler,
            UIAudioPlayer audio,
            TacticalMainMenuView menuView,
            RadialBuyWheelView wheelView)
        {
            theme = config;
            rootCanvas = canvas;
            canvasScaler = scaler;
            audioPlayer = audio;
            mainMenuView = menuView;
            buyWheelView = wheelView;
        }

        public void WireOverlayViews(
            MatchSetupView setupView,
            SettingsView setView,
            ControlsManualView ctrlView,
            PauseMenuView pauseView,
            ScoreboardView sbView)
        {
            matchSetupView = setupView;
            settingsView = setView;
            controlsManualView = ctrlView;
            pauseMenuView = pauseView;
            scoreboardView = sbView;
        }

        public void WireGameplayHudViews(
            GameplayHudView hudView,
            RadarView rView,
            DamageNumbersPoolView dmgPool,
            DeathStatePostFX deathFx)
        {
            gameplayHudView = hudView;
            radarView = rView;
            damageNumbersPoolView = dmgPool;
            deathStatePostFX = deathFx;
        }

        private void EnsureCanvasConfiguration()
        {
            if (rootCanvas == null) rootCanvas = GetComponent<Canvas>();
            if (rootCanvas != null)
            {
                rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            if (canvasScaler == null) canvasScaler = GetComponent<CanvasScaler>();
            if (canvasScaler != null)
            {
                canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
                canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                canvasScaler.matchWidthOrHeight = 0.5f;
            }
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }

            StandaloneInputModule legacyModule = es.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                Destroy(legacyModule);
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
    }
}
