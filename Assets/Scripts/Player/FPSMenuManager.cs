using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using FPSFramework.Player;
using FPSFramework.Combat;

namespace FPSFramework.UI
{
    public enum MenuState
    {
        MainMenu,
        InGame,
        Paused,
        Settings,
        Controls,
        MatchSetup
    }

    /// <summary>
    /// Pengelola Antarmuka Terpadu (Unified Tactical Menu System):
    /// - Main Menu Title Screen (Start screen pembuka, Play, Settings, Controls, Quit).
    /// - In-Game Pause Menu (Tombol ESC saat match berjalan).
    /// - Panel Pengaturan Interaktif (Sensitivitas Mouse, FOV, Master/SFX Volume, Warna Crosshair).
    /// - Penyimpanan Pengaturan Permanen via PlayerPrefs.
    /// - Kartu Panduan Tombol (How to Play / Field Manual).
    /// </summary>
    public class FPSMenuManager : MonoBehaviour
    {
        private static FPSMenuManager _instance;
        public static FPSMenuManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<FPSMenuManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("FPSMenuManager");
                        _instance = go.AddComponent<FPSMenuManager>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureMenuExists()
        {
            var _ = Instance;
        }

        [Header("State Menu")]
        [SerializeField] private MenuState initialState = MenuState.MainMenu;

        public MenuState CurrentState { get; private set; } = MenuState.MainMenu;
        public bool IsMainMenuActive => CurrentState == MenuState.MainMenu;
        public bool IsPaused => CurrentState == MenuState.Paused;
        public bool IsMatchStarted { get; private set; } = false;
        /// <summary>
        /// True ketika tampilan gameplay aktif (HUD & Radar tampil; bukan MainMenu, FlyIn, atau Pause/Submenu).
        /// </summary>
        public bool IsCombatAllowed => GameStateCoordinator.ExistingInstance != null
            ? GameStateCoordinator.ExistingInstance.IsInMatchView
            : (CurrentState == MenuState.InGame && !IsTransitioningFlyIn);
        public bool IsTransitioningFlyIn { get; private set; } = false;

        [Header("Cinematic Sky Camera & Fly-In")]
        [SerializeField] private Vector3 skyCameraBasePos = new Vector3(14.0f, 13.5f, 38.0f);
        [SerializeField] private Vector3 skyLookTarget = new Vector3(20.0f, 2.0f, 56.0f);
        [SerializeField] private float flyInDuration = 1.6f;
        [SerializeField] private float flyInArcHeight = 3.5f;

        private Transform _camTransform;
        private Vector3 _originalCamLocalPos;
        private Quaternion _originalCamLocalRot;
        private Coroutine _flyInRoutine;

        // State Pengaturan (PlayerPrefs Persistence)
        public float MouseSensitivity { get; private set; } = 1.5f;
        public bool InvertY { get; private set; } = false;
        public float FieldOfView { get; private set; } = 75f;
        public float MasterVolume { get; private set; } = 1.0f;
        public float SFXVolume { get; private set; } = 1.0f;
        public float VoiceVolume { get; private set; } = 1.0f;
        public float UIVolume { get; private set; } = 1.0f;
        public int CrosshairColorIndex { get; private set; } = 0;
        public bool CrosshairDot { get; private set; } = true;
        public bool CrosshairOutline { get; private set; } = true;
        public bool EnableDamageNumbers { get; private set; } = true;

        // Palet Warna Crosshair Kompetitif
        public static readonly Color[] CrosshairPalette = new Color[]
        {
            new Color(0.0f, 0.95f, 1.0f, 1.0f),  // 0: Cyan Neon (Default)
            new Color(0.15f, 0.95f, 0.35f, 1.0f), // 1: Emerald Green (CS Pro)
            new Color(1.0f, 0.25f, 0.25f, 1.0f),  // 2: Crimson Red
            new Color(1.0f, 0.85f, 0.15f, 1.0f),  // 3: Amber Yellow
            new Color(1.0f, 1.0f, 1.0f, 1.0f)     // 4: Clean White
        };

        public static readonly string[] CrosshairPaletteNames = new string[]
        {
            "CYAN NEON",
            "EMERALD GREEN",
            "CRIMSON RED",
            "AMBER YELLOW",
            "CLEAN WHITE"
        };

        // State Match Format & AI Difficulty
        public int SelectedTargetWins { get; private set; } = 3;
        public BotDifficulty SelectedBotDifficulty { get; private set; } = BotDifficulty.Tactical;

        // Temporary match setup options
        private int _tempTargetWins = 3;
        private BotDifficulty _tempBotDifficulty = BotDifficulty.Tactical;

        // Public draft accessors for uGUI screens (Batch 5.2.2)
        public int TempTargetWins
        {
            get => _tempTargetWins;
            set => _tempTargetWins = (value == 5 || value == 9) ? value : 3;
        }
        public BotDifficulty TempBotDifficulty
        {
            get => _tempBotDifficulty;
            set => _tempBotDifficulty = System.Enum.IsDefined(typeof(BotDifficulty), value) ? value : BotDifficulty.Tactical;
        }
        public float TempSensitivity
        {
            get => _tempSensitivity;
            set => _tempSensitivity = Mathf.Clamp(value, 0.2f, 4.0f);
        }
        public bool TempInvertY
        {
            get => _tempInvertY;
            set => _tempInvertY = value;
        }
        public float TempFOV
        {
            get => _tempFOV;
            set => _tempFOV = Mathf.Clamp(value, 60f, 100f);
        }
        public float TempMasterVol
        {
            get => _tempMasterVol;
            set => _tempMasterVol = Mathf.Clamp01(value);
        }
        public float TempSFXVol
        {
            get => _tempSFXVol;
            set => _tempSFXVol = Mathf.Clamp01(value);
        }
        public float TempVoiceVol
        {
            get => _tempVoiceVol;
            set => _tempVoiceVol = Mathf.Clamp01(value);
        }
        public float TempUIVol
        {
            get => _tempUIVol;
            set => _tempUIVol = Mathf.Clamp01(value);
        }
        public int TempCrosshairColorIdx
        {
            get => _tempCrosshairColorIdx;
            set => _tempCrosshairColorIdx = Mathf.Clamp(value, 0, CrosshairPalette.Length - 1);
        }
        public bool TempCrosshairDot
        {
            get => _tempCrosshairDot;
            set => _tempCrosshairDot = value;
        }
        public bool TempCrosshairOutline
        {
            get => _tempCrosshairOutline;
            set => _tempCrosshairOutline = value;
        }
        public bool TempDamageNumbers
        {
            get => _tempDamageNumbers;
            set => _tempDamageNumbers = value;
        }
        public MenuState PreviousState => _previousState;

        // State Navigasi
        private MenuState _previousState = MenuState.MainMenu;

        // Temporary sliders for settings UI
        private float _tempSensitivity = 1.5f;
        private bool _tempInvertY = false;
        private float _tempFOV = 75f;
        private float _tempMasterVol = 1.0f;
        private float _tempSFXVol = 1.0f;
        private float _tempVoiceVol = 1.0f;
        private float _tempUIVol = 1.0f;
        private int _tempCrosshairColorIdx = 0;
        private bool _tempCrosshairDot = true;
        private bool _tempCrosshairOutline = true;
        private bool _tempDamageNumbers = true;

        // Audio & Visual Assets (audio clips cached static across reloads; _pixelTex destroyed in OnDestroy)
        private AudioSource _audioSource;
        private static AudioClip _hoverClip;
        private static AudioClip _clickClip;
        private static AudioClip _startChimeClip;
        private static AudioClip _pauseClip;
        private static AudioClip _whooshClip;
        private Texture2D _pixelTex;

        // UI Styles & IMGUI Interaction State
        [System.NonSerialized] private GUIStyle _titleStyle;
        [System.NonSerialized] private GUIStyle _subTitleStyle;
        [System.NonSerialized] private GUIStyle _headerStyle;
        [System.NonSerialized] private GUIStyle _bodyStyle;
        [System.NonSerialized] private GUIStyle _buttonStyle;
        [System.NonSerialized] private GUIStyle _labelStyle;
        [System.NonSerialized] private GUIStyle _valueLabelStyle;
        [System.NonSerialized] private bool _stylesInitialized = false;

        private Event _currentEvent;
        private bool _isRepaintEvent;
        private int _widgetIdCounter;
        private int _pressedWidgetId = -1;
        private int _activeSliderId = -1;
        private bool _clearHotControlNextGUI;

        // Cached strings to minimize OnGUI GC allocations
        private int _cachedMainTargetWins = -1;
        private BotDifficulty _cachedMainBotDiff = (BotDifficulty)(-1);
        private string _cachedMainSubtitle = "";
        private int _cachedPauseRound = -1;
        private int _cachedPauseScoreP = -1;
        private int _cachedPauseScoreB = -1;
        private string _cachedPauseRoundInfo = "TACTICAL TOURNAMENT MATCH";
        private int _cachedSensHundredths = int.MinValue;
        private string _cachedSensText = "1.50x";
        private int _cachedFovInt = int.MinValue;
        private string _cachedFovText = "75 DEG";
        private int _cachedMasterPct = int.MinValue;
        private string _cachedMasterText = "100%";
        private int _cachedSfxPct = int.MinValue;
        private string _cachedSfxText = "100%";

        // Static cached Controls Manual tables (synchronized with actual gameplay code)
        private static readonly string[,] _controlsMovementRows = new string[,]
        {
            { "W, A, S, D", "Move & Strafe (Run 6.2 m/s)" },
            { "LEFT SHIFT", "Silent Walk (3.2 m/s)" },
            { "LEFT CTRL / C", "Crouch (Silent, 2.2 m/s)" },
            { "SPACEBAR", "Jump" },
            { "F3 KEY", "Toggle Physics Telemetry" }
        };

        private static readonly string[,] _controlsInventoryRows = new string[,]
        {
            { "1 / NUMPAD 1", "Slot 1: Primary (SMG-K / AWP)" },
            { "2 / NUMPAD 2", "Slot 2: Secondary Pistol-A (12/36)" },
            { "3 / NUMPAD 3", "Slot 3: Combat Tactical Knife" },
            { "4 / NUMPAD 4", "Slot 4: Frag Grenade (Max 1)" },
            { "SCROLL WHEEL", "Seamless Fast Weapon Cycle" }
        };

        private static readonly string[,] _controlsCombatRows = new string[,]
        {
            { "LEFT CLICK", "Fire / Knife Slash (40 Dmg)" },
            { "RIGHT CLICK", "AWP Scope / Knife Backstab (120 Dmg)" },
            { "GRENADE LMB", "High Velocity Long Throw (18 m/s)" },
            { "GRENADE RMB", "Underhand Short Roll (8 m/s)" },
            { "R KEY", "Reload Weapon Magazine" }
        };

        private static readonly string[,] _controlsObjectivesRows = new string[,]
        {
            { "B KEY", "Open Buy Menu ($800 starting cash)" },
            { "HOLD E KEY", "Defuse C4 Bomb (5s kit / 10s no kit)" },
            { "KNIFE SPEED", "+12% Run Speed when equipped" },
            { "ARMOR", "Kevlar 65% body / 70% helmet" },
            { "ESC KEY", "Close Menu / Pause Match" }
        };

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            // Inisialisasi Audio
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
            RuntimeAssetCatalog.AssignMixerGroup(_audioSource, RuntimeAssetCatalog.UIGroup);

            if (_hoverClip == null) _hoverClip = GenerateTone(850f, 0.025f, 0.25f);
            if (_clickClip == null) _clickClip = GenerateTone(1250f, 0.045f, 0.5f);
            if (_pauseClip == null) _pauseClip = GenerateTwoTone(500f, 750f, 0.08f, 0.5f);
            if (_startChimeClip == null) _startChimeClip = GenerateMajorChord(0.5f);
            if (_whooshClip == null) _whooshClip = GenerateWhooshSound(1.2f);

            // Inisialisasi Tekstur Pixel
            _pixelTex = new Texture2D(1, 1);
            _pixelTex.SetPixel(0, 0, Color.white);
            _pixelTex.Apply();

            // Muat Pengaturan Tersimpan
            LoadSettings();

            CurrentState = initialState;
            _previousState = CurrentState;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_pixelTex != null)
            {
                Destroy(_pixelTex);
                _pixelTex = null;
            }
        }

        private void Start()
        {
            ApplySettingsToSystems();

            CacheCameraReferences();

            if (CurrentState == MenuState.MainMenu)
            {
                IsMatchStarted = false;
                SyncCoordinatorMenuState();
                SetupSkyCamera();
            }
            else
            {
                StartMatch();
            }
        }

        private void Update()
        {
            HandleKeyboardInput();
            UpdateSkyCameraOrbit();
        }

        private void HandleKeyboardInput()
        {
            // Saat transisi fly-in, biarkan FlyInTransitionRoutine yang mengonsumsi tombol skip/ESC
            if (IsTransitioningFlyIn) return;

            FPSInputReader input = FPSInputReader.Instance;
            bool escPressed = input != null
                ? input.ConsumeCancelTriggered()
                : (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);

            if (!escPressed) return;

            // Satu pintu ESC: jika Radial Buy Wheel berada di Tier 2 -> kembali ke Tier 1 dulu, lalu tutup Buy Menu jika di Tier 1
            if (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.IsBuyMenuOpen)
            {
                if (RadialBuyWheelView.Instance != null && RadialBuyWheelView.Instance.TryHandleCancel())
                {
                    return;
                }
                FPSEconomyManager.Instance.CloseBuyMenu();
                return;
            }

            if (CurrentState == MenuState.InGame)
            {
                PauseMatch();
            }
            else if (CurrentState == MenuState.Paused)
            {
                ResumeMatch();
            }
            else if (CurrentState == MenuState.Settings || CurrentState == MenuState.Controls || CurrentState == MenuState.MatchSetup)
            {
                ReturnFromSubmenu();
            }
        }

        #region State Transitions

        public void StartMatch()
        {
            if (CurrentState == MenuState.MainMenu)
            {
                if (_flyInRoutine != null) StopCoroutine(_flyInRoutine);
                _flyInRoutine = StartCoroutine(FlyInTransitionRoutine());
                return;
            }

            CompleteMatchStart();
        }

        private void CompleteMatchStart()
        {
            CurrentState = MenuState.InGame;
            IsMatchStarted = true;
            IsTransitioningFlyIn = false;

            // Bersihkan seluruh trigger tombol skip/ESC agar tidak bocor ke frame pertama gameplay
            FPSInputReader.Instance?.ClearAllTransientTriggers();
            SyncCoordinatorMenuState();

            var overlay = FindAnyObjectByType<FPSWeaponOverlayCamera>();
            if (overlay != null)
            {
                overlay.SetOverlayVisible(true);
            }

            PlaySound(_startChimeClip, 0.85f);
        }

        public void PauseMatch()
        {
            if (CurrentState != MenuState.InGame) return;

            CurrentState = MenuState.Paused;
            SyncCoordinatorMenuState();

            if (!IsUguiPauseMenuActive()) PlaySound(_pauseClip, 0.65f);
            else UIAudioPlayer.Instance?.PlayBackCancel();
        }

        public void ResumeMatch()
        {
            if (CurrentState != MenuState.Paused) return;

            CurrentState = MenuState.InGame;
            SyncCoordinatorMenuState();

            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void RestartMatch()
        {
            // Reset ronde ke FreezeTime terlebih dahulu agar tidak terjadi 1-frame unlock
            if (TacticalRoundManager.Instance != null)
            {
                TacticalRoundManager.Instance.RestartMatch();
            }

            CurrentState = MenuState.InGame;
            IsMatchStarted = true;
            IsTransitioningFlyIn = false;
            FPSInputReader.Instance?.ClearAllTransientTriggers();
            SyncCoordinatorMenuState();

            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void ReturnToMainMenu()
        {
            if (_flyInRoutine != null)
            {
                StopCoroutine(_flyInRoutine);
                _flyInRoutine = null;
            }
            IsTransitioningFlyIn = false;

            CurrentState = MenuState.MainMenu;
            IsMatchStarted = false;

            if (TacticalRoundManager.Instance != null)
            {
                TacticalRoundManager.Instance.RestartMatch();
            }

            FPSInputReader.Instance?.ClearAllTransientTriggers();
            SyncCoordinatorMenuState();
            SetupSkyCamera();

            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void OpenMatchSetup()
        {
            _previousState = CurrentState;
            _tempTargetWins = SelectedTargetWins;
            _tempBotDifficulty = SelectedBotDifficulty;
            CurrentState = MenuState.MatchSetup;
            SyncCoordinatorMenuState();
            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void OpenSettings()
        {
            _previousState = CurrentState;
            _tempSensitivity = MouseSensitivity;
            _tempInvertY = InvertY;
            _tempFOV = FieldOfView;
            _tempMasterVol = MasterVolume;
            _tempSFXVol = SFXVolume;
            _tempVoiceVol = VoiceVolume;
            _tempUIVol = UIVolume;
            _tempCrosshairColorIdx = CrosshairColorIndex;
            _tempCrosshairDot = CrosshairDot;
            _tempCrosshairOutline = CrosshairOutline;
            _tempDamageNumbers = EnableDamageNumbers;

            CurrentState = MenuState.Settings;
            SyncCoordinatorMenuState();
            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void OpenControls()
        {
            _previousState = CurrentState;
            CurrentState = MenuState.Controls;
            SyncCoordinatorMenuState();
            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void ReturnFromSubmenu()
        {
            if (CurrentState == MenuState.Settings)
            {
                RestoreSavedAudioVolumes();
            }
            CurrentState = _previousState;
            SyncCoordinatorMenuState();
            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void PreviewAudioVolumes()
        {
            RuntimeAssetCatalog.ApplyVolumeSettings(_tempMasterVol, _tempSFXVol, _tempVoiceVol, _tempUIVol);
        }

        public void RestoreSavedAudioVolumes()
        {
            RuntimeAssetCatalog.ApplyVolumeSettings(MasterVolume, SFXVolume, VoiceVolume, UIVolume);
        }

        public void QuitGame()
        {
            PlayLegacyClickIfNoUgui(0.6f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ResetWidgetInteractionState()
        {
            _pressedWidgetId = -1;
            _activeSliderId = -1;
            _clearHotControlNextGUI = true;
        }

        private void SyncCoordinatorMenuState()
        {
            ResetWidgetInteractionState();
            bool isPausedMenu = IsMatchStarted && CurrentState != MenuState.InGame;
            GameStateCoordinator.Instance?.SetMenuState(IsMatchStarted, isPausedMenu, IsTransitioningFlyIn);
        }

        private void OnDisable()
        {
            if (GameStateCoordinator.ExistingInstance == null)
            {
                Time.timeScale = 1.0f;
            }
            if (_camTransform != null)
            {
                _camTransform.localPosition = _originalCamLocalPos;
                _camTransform.localRotation = _originalCamLocalRot;
            }
            var overlay = FindAnyObjectByType<FPSWeaponOverlayCamera>();
            if (overlay != null)
            {
                overlay.SetOverlayVisible(true);
            }
        }

        #endregion

        #region Settings Management & PlayerPrefs

        public void LoadSettings()
        {
            MouseSensitivity = PlayerPrefs.GetFloat("Settings_Sensitivity", 1.5f);
            InvertY = PlayerPrefs.GetInt("Settings_InvertY", 0) == 1;
            FieldOfView = PlayerPrefs.GetFloat("Settings_FOV", 75f);
            MasterVolume = PlayerPrefs.GetFloat("Settings_MasterVol", 1.0f);
            SFXVolume = PlayerPrefs.GetFloat("Settings_SFXVol", 1.0f);
            VoiceVolume = PlayerPrefs.GetFloat("Settings_VoiceVol", 1.0f);
            UIVolume = PlayerPrefs.GetFloat("Settings_UIVol", 1.0f);
            CrosshairColorIndex = PlayerPrefs.GetInt("Settings_CrosshairColor", 0);
            CrosshairColorIndex = Mathf.Clamp(CrosshairColorIndex, 0, CrosshairPalette.Length - 1);
            CrosshairDot = PlayerPrefs.GetInt("Settings_CrosshairDot", 1) == 1;
            CrosshairOutline = PlayerPrefs.GetInt("Settings_CrosshairOutline", 1) == 1;
            EnableDamageNumbers = PlayerPrefs.GetInt("Settings_DamageNumbers", 1) == 1;

            SelectedTargetWins = PlayerPrefs.GetInt("Match_TargetWins", 3);
            if (SelectedTargetWins != 3 && SelectedTargetWins != 5 && SelectedTargetWins != 9)
            {
                SelectedTargetWins = 3;
            }
            SelectedBotDifficulty = (BotDifficulty)PlayerPrefs.GetInt("Match_BotDifficulty", 1);
            if (!System.Enum.IsDefined(typeof(BotDifficulty), SelectedBotDifficulty))
            {
                SelectedBotDifficulty = BotDifficulty.Tactical;
            }
        }

        public void SaveSettings()
        {
            MouseSensitivity = _tempSensitivity;
            InvertY = _tempInvertY;
            FieldOfView = _tempFOV;
            MasterVolume = _tempMasterVol;
            SFXVolume = _tempSFXVol;
            VoiceVolume = _tempVoiceVol;
            UIVolume = _tempUIVol;
            CrosshairColorIndex = _tempCrosshairColorIdx;
            CrosshairDot = _tempCrosshairDot;
            CrosshairOutline = _tempCrosshairOutline;
            EnableDamageNumbers = _tempDamageNumbers;

            PlayerPrefs.SetFloat("Settings_Sensitivity", MouseSensitivity);
            PlayerPrefs.SetInt("Settings_InvertY", InvertY ? 1 : 0);
            PlayerPrefs.SetFloat("Settings_FOV", FieldOfView);
            PlayerPrefs.SetFloat("Settings_MasterVol", MasterVolume);
            PlayerPrefs.SetFloat("Settings_SFXVol", SFXVolume);
            PlayerPrefs.SetFloat("Settings_VoiceVol", VoiceVolume);
            PlayerPrefs.SetFloat("Settings_UIVol", UIVolume);
            PlayerPrefs.SetInt("Settings_CrosshairColor", CrosshairColorIndex);
            PlayerPrefs.SetInt("Settings_CrosshairDot", CrosshairDot ? 1 : 0);
            PlayerPrefs.SetInt("Settings_CrosshairOutline", CrosshairOutline ? 1 : 0);
            PlayerPrefs.SetInt("Settings_DamageNumbers", EnableDamageNumbers ? 1 : 0);
            PlayerPrefs.Save();

            ApplySettingsToSystems();
            PlayLegacyClickIfNoUgui(0.75f);
            ReturnFromSubmenu();
        }

        public void ResetSettingsToDefault()
        {
            _tempSensitivity = 1.5f;
            _tempInvertY = false;
            _tempFOV = 75f;
            _tempMasterVol = 1.0f;
            _tempSFXVol = 1.0f;
            _tempVoiceVol = 1.0f;
            _tempUIVol = 1.0f;
            _tempCrosshairColorIdx = 0;
            _tempCrosshairDot = true;
            _tempCrosshairOutline = true;
            _tempDamageNumbers = true;
            PreviewAudioVolumes();
            PlayLegacyClickIfNoUgui(0.6f);
        }

        public void ApplySettingsToSystems()
        {
            // 1. Sensitivitas Mouse & Invert Y
            if (FPSCameraController.Instance != null)
            {
                FPSCameraController.Instance.MouseSensitivity = MouseSensitivity;
                FPSCameraController.Instance.InvertY = InvertY;
            }

            // 2. Field of View (FOV) + sinkronkan ke FPSCameraController & semua FPSWeapon (termasuk AWP)
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                FPSWeapon activeGun = FPSWeaponManager.Instance != null ? FPSWeaponManager.Instance.ActiveGun : null;
                if (activeGun == null || !activeGun.IsScoped)
                {
                    mainCam.fieldOfView = FieldOfView;
                }
            }
            FPSCameraController.Instance?.SetBaseFov(FieldOfView);
            FPSWeaponManager.Instance?.SyncAllWeaponsDefaultFov(FieldOfView);
            FPSWeaponOverlayCamera overlayCam = FindAnyObjectByType<FPSWeaponOverlayCamera>();
            if (overlayCam != null)
            {
                FPSWeapon activeGun = FPSWeaponManager.Instance != null ? FPSWeaponManager.Instance.ActiveGun : null;
                if (activeGun == null || !activeGun.IsScoped)
                {
                    overlayCam.SyncCameraFOV(FieldOfView);
                }
            }

            // 3. Audio Volume via AudioMixer (hindari double-attenuation AudioListener.volume)
            AudioListener.volume = 1.0f;
            RuntimeAssetCatalog.AssignMixerGroup(_audioSource, RuntimeAssetCatalog.UIGroup);
            RuntimeAssetCatalog.ApplyVolumeSettings(MasterVolume, SFXVolume, VoiceVolume, UIVolume);

            // 4. Crosshair Color, Dot, Outline & Floating Damage Numbers
            Color selectedChColor = (CrosshairColorIndex >= 0 && CrosshairColorIndex < CrosshairPalette.Length)
                ? CrosshairPalette[CrosshairColorIndex]
                : CrosshairPalette[0];

            FPSTacticalHUD hud = FindAnyObjectByType<FPSTacticalHUD>();
            if (hud != null)
            {
                hud.CrosshairColor = selectedChColor;
                hud.EnableDamageNumbers = EnableDamageNumbers;
            }

            UIRootController uiRoot = UIRootController.Instance;
            if (uiRoot != null)
            {
                uiRoot.GameplayHudView?.ApplyCrosshairSettings(selectedChColor, CrosshairDot, CrosshairOutline);
                if (uiRoot.DamageNumbersPoolView != null)
                {
                    uiRoot.DamageNumbersPoolView.EnableDamageNumbers = EnableDamageNumbers;
                }
            }

            // 5. Format Pertandingan & Kesulitan Bot
            if (TacticalRoundManager.Instance != null)
            {
                TacticalRoundManager.Instance.TargetRoundWins = SelectedTargetWins;
                TacticalRoundManager.Instance.CurrentBotDifficulty = SelectedBotDifficulty;
                TacticalRoundManager.Instance.ApplyBotDifficultyToAll();
            }
        }

        public void DeployMatchWithSelectedConfig()
        {
            SelectedTargetWins = _tempTargetWins;
            SelectedBotDifficulty = _tempBotDifficulty;

            PlayerPrefs.SetInt("Match_TargetWins", SelectedTargetWins);
            PlayerPrefs.SetInt("Match_BotDifficulty", (int)SelectedBotDifficulty);
            PlayerPrefs.Save();

            ApplySettingsToSystems();

            PlaySound(_startChimeClip, 0.85f);
            StartMatch();
        }

        #endregion

        #region IMGUI Rendering

        private void OnGUI()
        {
            Event e = Event.current;
            if (e == null) return;

            if (_clearHotControlNextGUI)
            {
                GUIUtility.hotControl = 0;
                _clearHotControlNextGUI = false;
            }

            if (IsTransitioningFlyIn)
            {
                if (e.type == EventType.Repaint && !IsUguiGameplayHudActive())
                {
                    DrawFlyInHint();
                }
                return;
            }

            if (CurrentState == MenuState.InGame) return;

            bool isMouseEvent = e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.MouseUp;
            if (e.type != EventType.Repaint && !isMouseEvent) return;

            _currentEvent = e;
            _isRepaintEvent = e.type == EventType.Repaint;
            _widgetIdCounter = 0;

            InitStyles();

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            switch (CurrentState)
            {
                case MenuState.MainMenu:
                    DrawMainMenu();
                    break;
                case MenuState.Paused:
                    DrawPauseMenu();
                    break;
                case MenuState.Settings:
                    DrawSettingsModal();
                    break;
                case MenuState.Controls:
                    DrawControlsModal();
                    break;
                case MenuState.MatchSetup:
                    DrawMatchSetupModal();
                    break;
            }

            if (e.type == EventType.MouseUp && e.button == 0)
            {
                _pressedWidgetId = -1;
                if (_activeSliderId >= 0)
                {
                    _activeSliderId = -1;
                    GUIUtility.hotControl = 0;
                }
            }

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private bool IsUguiMainMenuActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.MainMenuView != null && root.MainMenuView.isActiveAndEnabled;
        }

        private bool IsUguiMatchSetupActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.MatchSetupView != null && root.MatchSetupView.isActiveAndEnabled;
        }

        private bool IsUguiSettingsActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.SettingsView != null && root.SettingsView.isActiveAndEnabled;
        }

        private bool IsUguiControlsActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.ControlsManualView != null && root.ControlsManualView.isActiveAndEnabled;
        }

        private bool IsUguiPauseMenuActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.PauseMenuView != null && root.PauseMenuView.isActiveAndEnabled;
        }

        private bool IsUguiGameplayHudActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.GameplayHudView != null && root.GameplayHudView.isActiveAndEnabled;
        }

        private void PlayLegacyClickIfNoUgui(float volume)
        {
            if (UIAudioPlayer.Instance == null)
            {
                PlaySound(_clickClip, volume);
            }
        }

        private void DrawMainMenu()
        {
            if (IsUguiMainMenuActive()) return;

            float startX = 64f;
            float startY = 100f;

            if (_isRepaintEvent)
            {
                // Dark gradient backdrop vignette di sisi kiri
                DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.45f));
                DrawSolidRect(new Rect(0, 0, 560f, Screen.height), new Color(0.04f, 0.05f, 0.07f, 0.94f));
                DrawBorder(new Rect(0, 0, 560f, Screen.height), new Color(0.0f, 0.85f, 1.0f, 0.4f), 1.5f);

                // Left vertical neon glow accent
                DrawSolidRect(new Rect(0, 0, 5f, Screen.height), new Color(0.0f, 0.95f, 1.0f, 1f));

                // Badge Turnamen Esports
                DrawSolidRect(new Rect(startX, startY, 210f, 26f), new Color(0.0f, 0.85f, 1.0f, 0.18f));
                DrawBorder(new Rect(startX, startY, 210f, 26f), new Color(0.0f, 0.85f, 1.0f, 0.7f), 1f);
                _labelStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
                _labelStyle.fontSize = 11;
                _labelStyle.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(startX + 10f, startY + 4f, 190f, 20f), "COMPETITIVE ARENA PROTOCOL", _labelStyle);
            }

            startY += 40f;

            if (_isRepaintEvent)
            {
                // Judul Game Besar
                _titleStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(startX, startY, 480f, 54f), "PROJECT RETAKE", _titleStyle);
            }

            startY += 48f;

            if (_isRepaintEvent)
            {
                // Sub-teks Deskripsi Taktis & Format Aktif (di-cache saat config berubah)
                if (_cachedMainTargetWins != SelectedTargetWins || _cachedMainBotDiff != SelectedBotDifficulty)
                {
                    _cachedMainTargetWins = SelectedTargetWins;
                    _cachedMainBotDiff = SelectedBotDifficulty;
                    string formatDesc = SelectedTargetWins switch
                    {
                        5 => "FIRST TO 5 WINS // STANDARD MATCH",
                        9 => "FIRST TO 9 WINS // CHAMPIONSHIP",
                        _ => "FIRST TO 3 WINS // SHORT MATCH"
                    };
                    string diffBadge = SelectedBotDifficulty switch
                    {
                        BotDifficulty.Recruit => "BOTS: RECRUIT",
                        BotDifficulty.Veteran => "BOTS: VETERAN (PRO)",
                        _ => "BOTS: TACTICAL"
                    };
                    _cachedMainSubtitle = $"{formatDesc} // {diffBadge}";
                }
                _subTitleStyle.normal.textColor = new Color(0.65f, 0.72f, 0.8f);
                GUI.Label(new Rect(startX, startY, 460f, 24f), _cachedMainSubtitle, _subTitleStyle);
            }

            startY += 65f;

            // Tombol-Tombol Navigasi Utama
            float btnW = 380f;
            float btnH = 58f;
            float spacing = 14f;

            if (DrawTacticalButton(new Rect(startX, startY, btnW, btnH), "PLAY MATCH", "Configure format & deploy to competitive arena", true))
            {
                OpenMatchSetup();
                return;
            }
            startY += btnH + spacing;

            if (DrawTacticalButton(new Rect(startX, startY, btnW, btnH), "SETTINGS", "Configure mouse sensitivity, optics & audio", false))
            {
                OpenSettings();
                return;
            }
            startY += btnH + spacing;

            if (DrawTacticalButton(new Rect(startX, startY, btnW, btnH), "CONTROLS & MANUAL", "View keyboard bindings and combat mechanics", false))
            {
                OpenControls();
                return;
            }
            startY += btnH + spacing;

            if (DrawTacticalButton(new Rect(startX, startY, btnW, btnH), "QUIT GAME", "Exit to desktop", false))
            {
                QuitGame();
                return;
            }

            if (_isRepaintEvent)
            {
                // Footer build tag
                float footerY = Screen.height - 40f;
                _labelStyle.normal.textColor = new Color(0.4f, 0.45f, 0.5f);
                _labelStyle.fontSize = 11;
                _labelStyle.fontStyle = FontStyle.Normal;
                GUI.Label(new Rect(startX, footerY, 400f, 20f), "ENGINE: UNITY URP // VERSION 1.2 TOURNAMENT", _labelStyle);
            }
        }

        private void DrawPauseMenu()
        {
            if (IsUguiPauseMenuActive()) return;

            float w = 440f;
            float h = 370f;
            float x = (Screen.width - w) * 0.5f;
            float y = Mathf.Max(12f, (Screen.height - h) * 0.5f);

            if (_isRepaintEvent)
            {
                // Dimmed screen backdrop
                DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.75f));

                // Box Container
                DrawSolidRect(new Rect(x, y, w, h), new Color(0.05f, 0.07f, 0.1f, 0.96f));
                DrawBorder(new Rect(x, y, w, h), new Color(0.0f, 0.85f, 1.0f, 0.7f), 1.5f);
                DrawSolidRect(new Rect(x, y, w, 4f), new Color(0.0f, 0.95f, 1.0f, 1f));

                // Header Pause
                _headerStyle.normal.textColor = Color.white;
                _headerStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y + 14f, w, 26f), "MATCH PAUSED", _headerStyle);

                TacticalRoundManager rm = TacticalRoundManager.Instance;
                if (rm != null)
                {
                    if (_cachedPauseRound != rm.CurrentRound || _cachedPauseScoreP != rm.PlayerScore || _cachedPauseScoreB != rm.BotScore)
                    {
                        _cachedPauseRound = rm.CurrentRound;
                        _cachedPauseScoreP = rm.PlayerScore;
                        _cachedPauseScoreB = rm.BotScore;
                        _cachedPauseRoundInfo = $"ROUND {rm.CurrentRound} // SCORE: CT {rm.PlayerScore} - {rm.BotScore} T";
                    }
                }
                else
                {
                    _cachedPauseRoundInfo = "TACTICAL TOURNAMENT MATCH";
                }

                _subTitleStyle.normal.textColor = new Color(0.0f, 0.85f, 1.0f);
                _subTitleStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y + 42f, w, 20f), _cachedPauseRoundInfo, _subTitleStyle);
                _subTitleStyle.alignment = TextAnchor.MiddleLeft;
            }

            float btnW = 340f;
            float btnH = 38f;
            float btnX = x + (w - btnW) * 0.5f;
            float btnY = y + 72f;
            float spacing = 8f;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "RESUME MATCH", "Continue battle [ESC]", true))
            {
                ResumeMatch();
                return;
            }
            btnY += btnH + spacing;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "RESTART MATCH", "Reset tournament to Round 1", false))
            {
                RestartMatch();
                return;
            }
            btnY += btnH + spacing;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "SETTINGS", "Adjust mouse sensitivity & audio", false))
            {
                OpenSettings();
                return;
            }
            btnY += btnH + spacing;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "CONTROLS MANUAL", "View key bindings", false))
            {
                OpenControls();
                return;
            }
            btnY += btnH + spacing;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "RETURN TO MAIN MENU", "Quit current match to title", false))
            {
                ReturnToMainMenu();
                return;
            }
            btnY += btnH + spacing;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "QUIT GAME", "Exit to desktop", false))
            {
                QuitGame();
            }
        }

        private void DrawSettingsModal()
        {
            if (IsUguiSettingsActive()) return;

            float w = 660f;
            float h = 450f;
            float x = (Screen.width - w) * 0.5f;
            float y = Mathf.Max(10f, (Screen.height - h) * 0.5f);

            if (_isRepaintEvent)
            {
                // Dimmed backdrop
                DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.82f));

                // Main Panel
                DrawSolidRect(new Rect(x, y, w, h), new Color(0.05f, 0.07f, 0.1f, 0.96f));
                DrawBorder(new Rect(x, y, w, h), new Color(0.0f, 0.85f, 1.0f, 0.8f), 1.5f);
                DrawSolidRect(new Rect(x, y, w, 4f), new Color(0.0f, 0.95f, 1.0f, 1f));

                // Header
                _headerStyle.normal.textColor = Color.white;
                _headerStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y + 14f, w, 26f), "TACTICAL SETTINGS & OPTICS", _headerStyle);
                _headerStyle.alignment = TextAnchor.MiddleLeft;
            }

            float contentX = x + 30f;
            float contentW = w - 60f;
            float curY = y + 46f;

            // SECTION 1: MOUSE & INPUT CONTROLS
            if (_isRepaintEvent) DrawCategoryHeader(contentX, curY, contentW, "1. MOUSE & INPUT CONTROLS");
            curY += 22f;

            int sensHundredths = Mathf.RoundToInt(_tempSensitivity * 100f);
            if (sensHundredths != _cachedSensHundredths) { _cachedSensHundredths = sensHundredths; _cachedSensText = $"{sensHundredths * 0.01f:F2}x"; }
            _tempSensitivity = DrawSlider(0, new Rect(contentX, curY, contentW, 26f), "MOUSE SENSITIVITY", _tempSensitivity, 0.2f, 4.0f, _cachedSensText);
            curY += 30f;

            _tempInvertY = DrawToggle(new Rect(contentX, curY, contentW, 24f), "INVERT VERTICAL LOOK (Y-AXIS)", _tempInvertY);
            curY += 30f;

            // SECTION 2: OPTICS & DISPLAY
            if (_isRepaintEvent) DrawCategoryHeader(contentX, curY, contentW, "2. OPTICS & RETICLE DISPLAY");
            curY += 22f;

            int fovInt = Mathf.RoundToInt(_tempFOV);
            if (fovInt != _cachedFovInt) { _cachedFovInt = fovInt; _cachedFovText = $"{fovInt} DEG"; }
            _tempFOV = DrawSlider(1, new Rect(contentX, curY, contentW, 26f), "FIELD OF VIEW (FOV)", _tempFOV, 60f, 100f, _cachedFovText);
            curY += 30f;

            // Crosshair Color Selector & Live Preview Box
            curY = DrawCrosshairColorSelector(contentX, curY, contentW);
            curY += 10f;

            // SECTION 3: AUDIO MASTER
            if (_isRepaintEvent) DrawCategoryHeader(contentX, curY, contentW, "3. AUDIO MASTER");
            curY += 22f;

            int masterPct = Mathf.RoundToInt(_tempMasterVol * 100f);
            if (masterPct != _cachedMasterPct) { _cachedMasterPct = masterPct; _cachedMasterText = $"{masterPct}%"; }
            _tempMasterVol = DrawSlider(2, new Rect(contentX, curY, contentW, 26f), "MASTER VOLUME", _tempMasterVol, 0.0f, 1.0f, _cachedMasterText);
            curY += 30f;

            int sfxPct = Mathf.RoundToInt(_tempSFXVol * 100f);
            if (sfxPct != _cachedSfxPct) { _cachedSfxPct = sfxPct; _cachedSfxText = $"{sfxPct}%"; }
            _tempSFXVol = DrawSlider(3, new Rect(contentX, curY, contentW, 26f), "SFX & COMBAT VOLUME", _tempSFXVol, 0.0f, 1.0f, _cachedSfxText);
            curY += 36f;

            // ACTION BUTTONS: [SAVE & APPLY], [RESET DEFAULTS], [BACK]
            float btnW = (contentW - 16f) / 3f;
            float btnH = 36f;

            if (DrawTacticalButton(new Rect(contentX, curY, btnW, btnH), "SAVE & APPLY", "", true))
            {
                SaveSettings();
                return;
            }

            if (DrawTacticalButton(new Rect(contentX + btnW + 8f, curY, btnW, btnH), "RESET DEFAULTS", "", false))
            {
                ResetSettingsToDefault();
                return;
            }

            if (DrawTacticalButton(new Rect(contentX + (btnW + 8f) * 2f, curY, btnW, btnH), "BACK [ESC]", "", false))
            {
                ReturnFromSubmenu();
            }
        }

        private void DrawControlsModal()
        {
            if (IsUguiControlsActive()) return;

            float w = 760f;
            float h = 450f;
            float x = (Screen.width - w) * 0.5f;
            float y = Mathf.Max(10f, (Screen.height - h) * 0.5f);

            if (_isRepaintEvent)
            {
                // Dimmed backdrop
                DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.82f));

                // Main Panel
                DrawSolidRect(new Rect(x, y, w, h), new Color(0.05f, 0.07f, 0.1f, 0.96f));
                DrawBorder(new Rect(x, y, w, h), new Color(0.0f, 0.85f, 1.0f, 0.8f), 1.5f);
                DrawSolidRect(new Rect(x, y, w, 4f), new Color(0.0f, 0.95f, 1.0f, 1f));

                // Header
                _headerStyle.normal.textColor = Color.white;
                _headerStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y + 14f, w, 26f), "TACTICAL CONTROLS & FIELD MANUAL", _headerStyle);
                _headerStyle.alignment = TextAnchor.MiddleLeft;

                float colW = 340f;
                float colH = 155f;
                float col1X = x + 25f;
                float col2X = x + w - colW - 25f;
                float row1Y = y + 46f;
                float row2Y = row1Y + colH + 10f;

                DrawGuideBox(col1X, row1Y, colW, colH, "MOVEMENT CONTROLS", _controlsMovementRows);
                DrawGuideBox(col2X, row1Y, colW, colH, "WEAPON INVENTORY", _controlsInventoryRows);
                DrawGuideBox(col1X, row2Y, colW, colH, "COMBAT MECHANICS", _controlsCombatRows);
                DrawGuideBox(col2X, row2Y, colW, colH, "OBJECTIVES & ECONOMY", _controlsObjectivesRows);
            }

            // Back Button
            float btnW = 200f;
            float btnH = 34f;
            float btnX = x + (w - btnW) * 0.5f;
            float btnY = y + h - btnH - 12f;

            if (DrawTacticalButton(new Rect(btnX, btnY, btnW, btnH), "BACK [ESC]", "", true))
            {
                ReturnFromSubmenu();
            }
        }

        private void DrawMatchSetupModal()
        {
            if (IsUguiMatchSetupActive()) return;

            float w = 680f;
            float h = 460f;
            float x = (Screen.width - w) * 0.5f;
            float y = Mathf.Max(10f, (Screen.height - h) * 0.5f);

            if (_isRepaintEvent)
            {
                // Dimmed screen backdrop
                DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.82f));

                // Container Box
                DrawSolidRect(new Rect(x, y, w, h), new Color(0.05f, 0.07f, 0.1f, 0.96f));
                DrawBorder(new Rect(x, y, w, h), new Color(0.0f, 0.85f, 1.0f, 0.8f), 1.5f);
                DrawSolidRect(new Rect(x, y, w, 4f), new Color(0.0f, 0.95f, 1.0f, 1f));

                // Header Modal
                _headerStyle.normal.textColor = Color.white;
                _headerStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y + 14f, w, 26f), "OPERATION DEPLOYMENT // MATCH SETUP", _headerStyle);
                _headerStyle.alignment = TextAnchor.MiddleLeft;
            }

            float contentX = x + 30f;
            float contentW = w - 60f;
            float curY = y + 46f;

            // SECTION 1: MATCH FORMAT (TARGET ROUND WINS)
            if (_isRepaintEvent) DrawCategoryHeader(contentX, curY, contentW, "1. TOURNAMENT FORMAT (TARGET ROUND WINS)");
            curY += 28f;

            float colGap = 10f;
            float colW = (contentW - colGap * 2f) / 3f;
            float optH = 50f;

            bool isFT3 = _tempTargetWins == 3;
            if (DrawSelectableCard(new Rect(contentX, curY, colW, optH), "SHORT MATCH", "FIRST TO 3 WINS", isFT3))
            {
                _tempTargetWins = 3;
                PlaySound(_clickClip, 0.6f);
            }

            bool isFT5 = _tempTargetWins == 5;
            if (DrawSelectableCard(new Rect(contentX + colW + colGap, curY, colW, optH), "STANDARD", "FIRST TO 5 WINS", isFT5))
            {
                _tempTargetWins = 5;
                PlaySound(_clickClip, 0.6f);
            }

            bool isFT9 = _tempTargetWins == 9;
            if (DrawSelectableCard(new Rect(contentX + (colW + colGap) * 2f, curY, colW, optH), "CHAMPIONSHIP", "FIRST TO 9 WINS", isFT9))
            {
                _tempTargetWins = 9;
                PlaySound(_clickClip, 0.6f);
            }
            curY += optH + 8f;

            if (_isRepaintEvent)
            {
                string formatDesc = _tempTargetWins switch
                {
                    5 => "ESTIMATED DURATION: 10 - 15 MINS // Standard competitive esports format with deep weapon economy management.",
                    9 => "ESTIMATED DURATION: 20 - 30 MINS // Marathon championship tournament. Endurance test of economy, retakes, and bomb plants.",
                    _ => "ESTIMATED DURATION: 5 - 8 MINS // Fast-paced combat. Ideal for quick warmups, reflexes, and aim practice."
                };
                DrawSolidRect(new Rect(contentX, curY, contentW, 24f), new Color(0.0f, 0.85f, 1.0f, 0.08f));
                DrawBorder(new Rect(contentX, curY, contentW, 24f), new Color(0.0f, 0.85f, 1.0f, 0.25f), 1f);
                _labelStyle.normal.textColor = new Color(0.0f, 0.85f, 1.0f, 0.9f);
                _labelStyle.fontSize = 10;
                _labelStyle.fontStyle = FontStyle.Normal;
                GUI.Label(new Rect(contentX + 10f, curY + 3f, contentW - 20f, 18f), formatDesc, _labelStyle);
            }
            curY += 36f;

            // SECTION 2: AI BOT DIFFICULTY
            if (_isRepaintEvent) DrawCategoryHeader(contentX, curY, contentW, "2. ENEMY BOT AI DIFFICULTY");
            curY += 28f;

            bool isRecruit = _tempBotDifficulty == BotDifficulty.Recruit;
            if (DrawSelectableCard(new Rect(contentX, curY, colW, optH), "RECRUIT", "CASUAL TRAINING", isRecruit))
            {
                _tempBotDifficulty = BotDifficulty.Recruit;
                PlaySound(_clickClip, 0.6f);
            }

            bool isTactical = _tempBotDifficulty == BotDifficulty.Tactical;
            if (DrawSelectableCard(new Rect(contentX + colW + colGap, curY, colW, optH), "TACTICAL", "ESPORTS STANDARD", isTactical))
            {
                _tempBotDifficulty = BotDifficulty.Tactical;
                PlaySound(_clickClip, 0.6f);
            }

            bool isVeteran = _tempBotDifficulty == BotDifficulty.Veteran;
            if (DrawSelectableCard(new Rect(contentX + (colW + colGap) * 2f, curY, colW, optH), "VETERAN", "PRO & AGGRESSIVE", isVeteran))
            {
                _tempBotDifficulty = BotDifficulty.Veteran;
                PlaySound(_clickClip, 0.6f);
            }
            curY += optH + 8f;

            if (_isRepaintEvent)
            {
                string diffIntel = _tempBotDifficulty switch
                {
                    BotDifficulty.Recruit => "BOT INTEL: Reaction 0.48s | Burst: 2 Shots | Inaccuracy: Loose (0.08) | Damage: 10/Hit | Relaxed aim checking.",
                    BotDifficulty.Veteran => "BOT INTEL: Reaction 0.16s | Burst: 4 Shots | Inaccuracy: Laser (0.018) | Damage: 16/Hit (Body).",
                    _ => "BOT INTEL: Reaction 0.35s | Burst: 3 Shots | Inaccuracy: Balanced (0.045) | Damage: 14/Hit (Body)."
                };
                Color diffBorderCol = _tempBotDifficulty switch
                {
                    BotDifficulty.Recruit => new Color(0.2f, 0.85f, 0.4f, 0.35f),
                    BotDifficulty.Veteran => new Color(1.0f, 0.35f, 0.25f, 0.45f),
                    _ => new Color(0.0f, 0.85f, 1.0f, 0.25f)
                };
                Color diffBgCol = _tempBotDifficulty switch
                {
                    BotDifficulty.Recruit => new Color(0.05f, 0.18f, 0.08f, 0.4f),
                    BotDifficulty.Veteran => new Color(0.20f, 0.05f, 0.05f, 0.4f),
                    _ => new Color(0.0f, 0.85f, 1.0f, 0.08f)
                };
                Color diffTextCol = _tempBotDifficulty switch
                {
                    BotDifficulty.Recruit => new Color(0.4f, 0.95f, 0.5f, 0.95f),
                    BotDifficulty.Veteran => new Color(1.0f, 0.45f, 0.35f, 0.95f),
                    _ => new Color(0.0f, 0.85f, 1.0f, 0.9f)
                };
                DrawSolidRect(new Rect(contentX, curY, contentW, 24f), diffBgCol);
                DrawBorder(new Rect(contentX, curY, contentW, 24f), diffBorderCol, 1f);
                _labelStyle.normal.textColor = diffTextCol;
                GUI.Label(new Rect(contentX + 10f, curY + 3f, contentW - 20f, 18f), diffIntel, _labelStyle);
            }
            curY += 44f;

            // ACTION BUTTONS: [DEPLOY TO ARENA], [BACK TO TITLE]
            float btnW = (contentW - 14f) * 0.5f;
            float btnH = 44f;

            if (DrawTacticalButton(new Rect(contentX, curY, btnW, btnH), "DEPLOY TO ARENA", "Enter combat with selected configuration", true))
            {
                DeployMatchWithSelectedConfig();
                return;
            }

            if (DrawTacticalButton(new Rect(contentX + btnW + 14f, curY, btnW, btnH), "BACK TO TITLE", "Return to main title screen", false))
            {
                ReturnFromSubmenu();
            }
        }

        #endregion

        #region UI Helper Widgets

        private bool DrawSelectableCard(Rect rect, string title, string subtitle, bool isSelected)
        {
            int widgetId = _widgetIdCounter++;
            Vector2 mousePos = _currentEvent.mousePosition;
            bool isHovered = rect.Contains(mousePos);

            if (_isRepaintEvent)
            {
                Color bgCol = isSelected ?
                    new Color(0.0f, 0.40f, 0.50f, 0.90f) :
                    (isHovered ? new Color(0.12f, 0.16f, 0.22f, 0.92f) : new Color(0.06f, 0.08f, 0.12f, 0.80f));

                Color borderCol = isSelected ?
                    new Color(0.0f, 0.95f, 1.0f, 1.0f) :
                    (isHovered ? new Color(0.0f, 0.85f, 1.0f, 0.7f) : new Color(0.25f, 0.35f, 0.45f, 0.5f));

                DrawSolidRect(rect, bgCol);
                DrawBorder(rect, borderCol, isSelected ? 2.0f : 1.0f);

                if (isSelected)
                {
                    DrawSolidRect(new Rect(rect.x, rect.y, 4f, rect.height), new Color(0.0f, 0.95f, 1.0f));
                }

                _buttonStyle.normal.textColor = isSelected ? Color.white : (isHovered ? Color.white : new Color(0.8f, 0.85f, 0.9f));
                _buttonStyle.fontSize = 12;
                _buttonStyle.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 20f, 18f), title, _buttonStyle);

                _labelStyle.normal.textColor = isSelected ? new Color(0.8f, 0.95f, 1.0f) : new Color(0.5f, 0.58f, 0.68f);
                _labelStyle.fontSize = 9;
                _labelStyle.fontStyle = FontStyle.Normal;
                GUI.Label(new Rect(rect.x + 12f, rect.y + 26f, rect.width - 20f, 16f), subtitle, _labelStyle);
                return false;
            }

            if (_currentEvent.type == EventType.MouseDown && _currentEvent.button == 0 && isHovered)
            {
                _pressedWidgetId = widgetId;
                _currentEvent.Use();
                return false;
            }

            if (_currentEvent.type == EventType.MouseUp && _currentEvent.button == 0 && _pressedWidgetId == widgetId)
            {
                _pressedWidgetId = -1;
                _currentEvent.Use();
                return isHovered;
            }

            return false;
        }

        private bool DrawTacticalButton(Rect rect, string text, string subtext, bool isPrimary)
        {
            int widgetId = _widgetIdCounter++;
            Vector2 mousePos = _currentEvent.mousePosition;
            bool isHovered = rect.Contains(mousePos);

            if (_isRepaintEvent)
            {
                Color bgCol = isPrimary ?
                    (isHovered ? new Color(0.0f, 0.45f, 0.55f, 0.95f) : new Color(0.0f, 0.28f, 0.38f, 0.90f)) :
                    (isHovered ? new Color(0.12f, 0.16f, 0.22f, 0.95f) : new Color(0.07f, 0.09f, 0.13f, 0.88f));

                Color borderCol = isPrimary ?
                    (isHovered ? new Color(0.2f, 1.0f, 1.0f, 1.0f) : new Color(0.0f, 0.85f, 1.0f, 0.8f)) :
                    (isHovered ? new Color(0.0f, 0.85f, 1.0f, 0.9f) : new Color(0.25f, 0.32f, 0.4f, 0.6f));

                // Background & Border
                DrawSolidRect(rect, bgCol);
                DrawBorder(rect, borderCol, isHovered ? 1.5f : 1f);

                // Left accent bar on hover
                if (isHovered || isPrimary)
                {
                    DrawSolidRect(new Rect(rect.x, rect.y, 4f, rect.height), isPrimary ? new Color(0.0f, 0.95f, 1.0f) : new Color(0.0f, 0.85f, 1.0f));
                }

                // Text
                _buttonStyle.normal.textColor = isHovered ? Color.white : (isPrimary ? Color.white : new Color(0.85f, 0.9f, 0.95f));
                _buttonStyle.fontSize = isPrimary ? 14 : 13;
                _buttonStyle.fontStyle = FontStyle.Bold;

                float textY = string.IsNullOrEmpty(subtext) ? rect.y + (rect.height - 20f) * 0.5f : rect.y + 7f;
                GUI.Label(new Rect(rect.x + 16f, textY, rect.width - 24f, 22f), text, _buttonStyle);

                if (!string.IsNullOrEmpty(subtext))
                {
                    _labelStyle.normal.textColor = isHovered ? new Color(0.7f, 0.9f, 1.0f) : new Color(0.48f, 0.55f, 0.65f);
                    _labelStyle.fontSize = 10;
                    _labelStyle.fontStyle = FontStyle.Normal;
                    GUI.Label(new Rect(rect.x + 16f, textY + 20f, rect.width - 24f, 16f), subtext, _labelStyle);
                }
                return false;
            }

            if (_currentEvent.type == EventType.MouseDown && _currentEvent.button == 0 && isHovered)
            {
                _pressedWidgetId = widgetId;
                _currentEvent.Use();
                return false;
            }

            if (_currentEvent.type == EventType.MouseUp && _currentEvent.button == 0 && _pressedWidgetId == widgetId)
            {
                _pressedWidgetId = -1;
                _currentEvent.Use();
                return isHovered;
            }

            return false;
        }

        private float DrawSlider(int sliderId, Rect rect, string label, float value, float minVal, float maxVal, string displayVal)
        {
            float labelW = 200f;
            float valW = 90f;
            float sliderW = rect.width - labelW - valW - 20f;
            float sliderX = rect.x + labelW + 10f;
            float sliderY = rect.y + 8f;
            float sliderH = 10f;

            int controlId = GUIUtility.GetControlID(90100 + sliderId, FocusType.Passive);
            Vector2 mousePos = _currentEvent.mousePosition;
            Rect hitRect = new Rect(sliderX - 8f, sliderY - 8f, sliderW + 16f, sliderH + 16f);

            switch (_currentEvent.type)
            {
                case EventType.MouseDown:
                    if (_currentEvent.button == 0 && hitRect.Contains(mousePos))
                    {
                        GUIUtility.hotControl = controlId;
                        _activeSliderId = sliderId;
                        float newRatio = Mathf.Clamp01((mousePos.x - sliderX) / sliderW);
                        value = minVal + newRatio * (maxVal - minVal);
                        _currentEvent.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (_currentEvent.button == 0 && (GUIUtility.hotControl == controlId || _activeSliderId == sliderId))
                    {
                        float newRatio = Mathf.Clamp01((mousePos.x - sliderX) / sliderW);
                        value = minVal + newRatio * (maxVal - minVal);
                        _currentEvent.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (_currentEvent.button == 0 && (GUIUtility.hotControl == controlId || _activeSliderId == sliderId))
                    {
                        GUIUtility.hotControl = 0;
                        _activeSliderId = -1;
                        _currentEvent.Use();
                    }
                    break;
                case EventType.Repaint:
                    _labelStyle.normal.textColor = Color.white;
                    _labelStyle.fontSize = 12;
                    _labelStyle.fontStyle = FontStyle.Bold;
                    GUI.Label(new Rect(rect.x, rect.y + 4f, labelW, 24f), label, _labelStyle);

                    DrawSolidRect(new Rect(sliderX, sliderY, sliderW, sliderH), new Color(0.12f, 0.15f, 0.2f, 1f));

                    float ratio = Mathf.Clamp01((value - minVal) / (maxVal - minVal));
                    DrawSolidRect(new Rect(sliderX, sliderY, sliderW * ratio, sliderH), new Color(0.0f, 0.85f, 1.0f, 1f));
                    DrawBorder(new Rect(sliderX, sliderY, sliderW, sliderH), new Color(0.25f, 0.35f, 0.45f, 0.8f), 1f);

                    // Handle Thumb
                    float thumbX = sliderX + sliderW * ratio - 6f;
                    DrawSolidRect(new Rect(thumbX, sliderY - 4f, 12f, sliderH + 8f), Color.white);
                    DrawBorder(new Rect(thumbX, sliderY - 4f, 12f, sliderH + 8f), new Color(0.0f, 0.85f, 1.0f), 1f);

                    // Value Tag
                    _valueLabelStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
                    _valueLabelStyle.fontSize = 12;
                    _valueLabelStyle.fontStyle = FontStyle.Bold;
                    _valueLabelStyle.alignment = TextAnchor.MiddleRight;
                    GUI.Label(new Rect(rect.x + rect.width - valW, rect.y + 4f, valW, 24f), displayVal, _valueLabelStyle);
                    _valueLabelStyle.alignment = TextAnchor.MiddleLeft;
                    break;
            }

            return value;
        }

        private bool DrawToggle(Rect rect, string label, bool val)
        {
            int widgetId = _widgetIdCounter++;
            float boxSize = 22f;
            Rect boxRect = new Rect(rect.x + rect.width - boxSize - 10f, rect.y + 2f, boxSize, boxSize);
            bool hit = rect.Contains(_currentEvent.mousePosition) || boxRect.Contains(_currentEvent.mousePosition);

            if (_isRepaintEvent)
            {
                _labelStyle.normal.textColor = Color.white;
                _labelStyle.fontSize = 12;
                _labelStyle.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(rect.x, rect.y + 4f, rect.width - boxSize - 20f, 24f), label, _labelStyle);

                DrawSolidRect(boxRect, val ? new Color(0.0f, 0.55f, 0.7f, 1f) : new Color(0.12f, 0.15f, 0.2f, 1f));
                DrawBorder(boxRect, val ? new Color(0.0f, 0.95f, 1.0f) : new Color(0.3f, 0.38f, 0.48f), 1.5f);

                if (val)
                {
                    DrawSolidRect(new Rect(boxRect.x + 4f, boxRect.y + 4f, boxSize - 8f, boxSize - 8f), Color.white);
                }
                return val;
            }

            if (_currentEvent.type == EventType.MouseDown && _currentEvent.button == 0 && hit)
            {
                _pressedWidgetId = widgetId;
                _currentEvent.Use();
            }
            else if (_currentEvent.type == EventType.MouseUp && _currentEvent.button == 0 && _pressedWidgetId == widgetId)
            {
                _pressedWidgetId = -1;
                _currentEvent.Use();
                if (hit)
                {
                    val = !val;
                    PlaySound(_clickClip, 0.5f);
                }
            }

            return val;
        }

        private float DrawCrosshairColorSelector(float startX, float startY, float totalW)
        {
            float labelW = 200f;
            if (_isRepaintEvent)
            {
                _labelStyle.normal.textColor = Color.white;
                _labelStyle.fontSize = 12;
                _labelStyle.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(startX, startY + 4f, labelW, 22f), "CROSSHAIR COLOR", _labelStyle);
            }

            float swatchX = startX + labelW + 10f;
            float swatchSize = 24f;
            float spacing = 6f;

            for (int i = 0; i < CrosshairPalette.Length; i++)
            {
                int widgetId = _widgetIdCounter++;
                Rect swRect = new Rect(swatchX + i * (swatchSize + spacing), startY + 2f, swatchSize, swatchSize);
                bool isSelected = (_tempCrosshairColorIdx == i);
                bool hit = swRect.Contains(_currentEvent.mousePosition);

                if (_isRepaintEvent)
                {
                    DrawSolidRect(swRect, CrosshairPalette[i]);
                    DrawBorder(swRect, isSelected ? Color.white : new Color(0.15f, 0.2f, 0.25f, 0.8f), isSelected ? 2.5f : 1f);

                    if (isSelected)
                    {
                        DrawBorder(new Rect(swRect.x - 2f, swRect.y - 2f, swRect.width + 4f, swRect.height + 4f), new Color(0.0f, 0.95f, 1.0f), 1.5f);
                    }
                }
                else if (_currentEvent.type == EventType.MouseDown && _currentEvent.button == 0 && hit)
                {
                    _pressedWidgetId = widgetId;
                    _currentEvent.Use();
                }
                else if (_currentEvent.type == EventType.MouseUp && _currentEvent.button == 0 && _pressedWidgetId == widgetId)
                {
                    _pressedWidgetId = -1;
                    _currentEvent.Use();
                    if (hit)
                    {
                        _tempCrosshairColorIdx = i;
                        PlaySound(_clickClip, 0.5f);
                    }
                }
            }

            if (_isRepaintEvent)
            {
                // Live Crosshair Preview Box
                float previewSize = 44f;
                float previewX = startX + totalW - previewSize - 10f;
                float previewY = startY - 8f;
                Rect prevBox = new Rect(previewX, previewY, previewSize, previewSize);

                DrawSolidRect(prevBox, new Color(0.08f, 0.1f, 0.14f, 0.95f));
                DrawBorder(prevBox, new Color(0.3f, 0.4f, 0.5f, 0.8f), 1f);

                // Draw Crosshair Preview Lines inside box
                Color crossCol = CrosshairPalette[_tempCrosshairColorIdx];
                float cx = prevBox.x + previewSize * 0.5f;
                float cy = prevBox.y + previewSize * 0.5f;
                float gap = 3f;
                float len = 7f;
                float th = 2f;

                DrawSolidRect(new Rect(cx - len - gap, cy - th * 0.5f, len, th), crossCol); // Left
                DrawSolidRect(new Rect(cx + gap, cy - th * 0.5f, len, th), crossCol);         // Right
                DrawSolidRect(new Rect(cx - th * 0.5f, cy - len - gap, th, len), crossCol); // Top
                DrawSolidRect(new Rect(cx - th * 0.5f, cy + gap, th, len), crossCol);         // Bottom
            }

            return startY + 30f;
        }

        private void DrawCategoryHeader(float x, float y, float w, string title)
        {
            DrawSolidRect(new Rect(x, y, w, 20f), new Color(0.0f, 0.85f, 1.0f, 0.12f));
            DrawSolidRect(new Rect(x, y, 3f, 20f), new Color(0.0f, 0.95f, 1.0f));

            _labelStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
            _labelStyle.fontSize = 11;
            _labelStyle.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(x + 10f, y + 2f, w - 20f, 18f), title, _labelStyle);
        }

        private void DrawGuideBox(float x, float y, float w, float h, string title, string[,] keyPairs)
        {
            DrawSolidRect(new Rect(x, y, w, h), new Color(0.07f, 0.09f, 0.13f, 0.92f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.22f, 0.28f, 0.36f, 0.7f), 1f);
            DrawSolidRect(new Rect(x, y, w, 22f), new Color(0.0f, 0.85f, 1.0f, 0.15f));
            DrawSolidRect(new Rect(x, y, 3f, 22f), new Color(0.0f, 0.95f, 1.0f));

            _labelStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
            _labelStyle.fontSize = 11;
            _labelStyle.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(x + 10f, y + 2f, w - 20f, 18f), title, _labelStyle);

            float rowY = y + 26f;
            int count = keyPairs.GetLength(0);
            for (int i = 0; i < count; i++)
            {
                string key = keyPairs[i, 0];
                string desc = keyPairs[i, 1];

                // Key Badge
                _valueLabelStyle.normal.textColor = Color.white;
                _valueLabelStyle.fontSize = 10;
                _valueLabelStyle.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(x + 10f, rowY, 115f, 20f), key, _valueLabelStyle);

                // Description
                _labelStyle.normal.textColor = new Color(0.7f, 0.76f, 0.84f);
                _labelStyle.fontSize = 10;
                _labelStyle.fontStyle = FontStyle.Normal;
                GUI.Label(new Rect(x + 128f, rowY, w - 136f, 20f), desc, _labelStyle);

                rowY += 24f;
            }
        }

        private void DrawSolidRect(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _pixelTex);
            GUI.color = old;
        }

        private void DrawBorder(Rect rect, Color color, float thickness)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), _pixelTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height - thickness, rect.width, thickness), _pixelTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), _pixelTex);
            GUI.DrawTexture(new Rect(rect.x + rect.width - thickness, rect.y, thickness, rect.height), _pixelTex);
            GUI.color = old;
        }

        private void InitStyles()
        {
            if (_stylesInitialized) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _subTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft
            };

            _buttonStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft
            };

            _valueLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _stylesInitialized = true;
        }

        #endregion

        #region Procedural Audio Generation

        private void PlaySound(AudioClip clip, float volume)
        {
            if (clip != null && _audioSource != null)
            {
                _audioSource.pitch = 1.0f;
                // Volume diatur oleh AudioMixer group UI & MasterVolume
                _audioSource.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip GenerateTone(float frequency, float duration, float amplitude)
        {
            int sampleRate = 44100;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = 1.0f - (t / duration); // Linear decay
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create("Proc_Tone", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip GenerateTwoTone(float freq1, float freq2, float duration, float amplitude)
        {
            int sampleRate = 44100;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];
            int half = totalSamples / 2;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = i < half ? freq1 : freq2;
                float env = 1.0f - ((float)i / totalSamples);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create("Proc_TwoTone", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip GenerateMajorChord(float duration)
        {
            int sampleRate = 44100;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            float[] freqs = { 440f, 554.37f, 659.25f }; // A Major (A4, C#5, E5)

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 3.5f);
                float val = 0f;
                foreach (float f in freqs)
                {
                    val += Mathf.Sin(2f * Mathf.PI * f * t);
                }
                samples[i] = (val / freqs.Length) * 0.7f * env;
            }

            AudioClip clip = AudioClip.Create("Proc_MajorChord", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        #endregion

        #region Cinematic Sky Camera & Fly-In Helper Methods

        private void CacheCameraReferences()
        {
            if (_camTransform == null)
            {
                Camera cam = Camera.main;
                if (cam == null && FPSCameraController.Instance != null)
                {
                    cam = FPSCameraController.Instance.GetComponentInChildren<Camera>();
                }
                if (cam != null)
                {
                    _camTransform = cam.transform;
                    _originalCamLocalPos = _camTransform.localPosition;
                    _originalCamLocalRot = _camTransform.localRotation;
                }
            }
        }

        private void SetupSkyCamera()
        {
            CacheCameraReferences();
            if (_camTransform == null) return;

            _camTransform.position = skyCameraBasePos;
            _camTransform.rotation = Quaternion.LookRotation(skyLookTarget - skyCameraBasePos);

            var overlay = FindAnyObjectByType<FPSWeaponOverlayCamera>();
            if (overlay != null)
            {
                overlay.SetOverlayVisible(false);
            }
        }

        private void UpdateSkyCameraOrbit()
        {
            if (CurrentState != MenuState.MainMenu || IsTransitioningFlyIn || _camTransform == null) return;

            float t = Time.unscaledTime;
            float offsetX = Mathf.Sin(t * 0.35f) * 1.2f;
            float offsetY = Mathf.Cos(t * 0.22f) * 0.35f;
            float offsetZ = Mathf.Cos(t * 0.28f) * 1.0f;

            Vector3 dynamicPos = skyCameraBasePos + new Vector3(offsetX, offsetY, offsetZ);
            _camTransform.position = dynamicPos;
            _camTransform.rotation = Quaternion.LookRotation(skyLookTarget - dynamicPos);
        }

        private void GetTargetEyeTransform(out Vector3 eyePos, out Quaternion eyeRot)
        {
            if (FPSCameraController.Instance != null)
            {
                FPSCameraController.Instance.GetEyeWorldTransform(out eyePos, out eyeRot);
            }
            else
            {
                GameObject player = GameObject.Find("Player_Capsule");
                if (player != null)
                {
                    eyePos = player.transform.position + Vector3.up * 1.65f;
                    eyeRot = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
                }
                else
                {
                    eyePos = new Vector3(0f, 2.65f, 66f);
                    eyeRot = Quaternion.Euler(0f, 180f, 0f);
                }
            }
        }

        private IEnumerator FlyInTransitionRoutine()
        {
            IsTransitioningFlyIn = true;
            SyncCoordinatorMenuState();

            CacheCameraReferences();
            if (_camTransform == null)
            {
                IsTransitioningFlyIn = false;
                CompleteMatchStart();
                yield break;
            }

            Vector3 startPos = _camTransform.position;
            Quaternion startRot = _camTransform.rotation;

            Vector3 targetEyePos;
            Quaternion targetEyeRot;
            GetTargetEyeTransform(out targetEyePos, out targetEyeRot);

            float duration = flyInDuration > 0.1f ? flyInDuration : 1.6f;
            float elapsed = 0f;

            PlaySound(_whooshClip, 0.75f);

            // Tunda satu frame agar klik tombol PLAY MATCH tidak langsung melewati transisi fly-in
            yield return null;

            while (elapsed < duration)
            {
                // Lewati transisi (Skip) lewat FPSInputReader agar konsisten dan terkonsumsi bersih
                FPSInputReader input = FPSInputReader.Instance;
                bool skipPressed = input != null
                    ? (input.ConsumeCancelTriggered() || input.ConsumeRestartOrSkipTriggered())
                    : ((Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)) ||
                       (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame));

                if (skipPressed)
                {
                    break;
                }

                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);

                // Easing Hermite SmoothStep
                float smoothT = progress * progress * (3f - 2f * progress);

                GetTargetEyeTransform(out targetEyePos, out targetEyeRot);

                // Jalur parabola aerodinamis agar kamera tidak menabrak atap bangunan Site A
                Vector3 currentPos = Vector3.Lerp(startPos, targetEyePos, smoothT);
                currentPos.y += Mathf.Sin(progress * Mathf.PI) * flyInArcHeight;

                _camTransform.position = currentPos;
                _camTransform.rotation = Quaternion.Slerp(startRot, targetEyeRot, smoothT);

                yield return null;
            }

            // Kembalikan posisi kamera secara presisi ke pivot kepala bodi
            if (_camTransform != null)
            {
                _camTransform.localPosition = _originalCamLocalPos;
                _camTransform.localRotation = _originalCamLocalRot;
            }

            IsTransitioningFlyIn = false;
            CompleteMatchStart();
        }

        private void DrawFlyInHint()
        {
            InitStyles();
            float w = 240f;
            float h = 30f;
            float x = Screen.width - w - 24f;
            float y = Screen.height - h - 20f;

            DrawSolidRect(new Rect(x, y, w, h), new Color(0.04f, 0.06f, 0.09f, 0.75f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.0f, 0.85f, 1.0f, 0.5f), 1f);

            _labelStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
            _labelStyle.fontSize = 11;
            _labelStyle.fontStyle = FontStyle.Bold;
            _labelStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(x, y, w, h), "PRESS SPACE TO SKIP", _labelStyle);
            _labelStyle.alignment = TextAnchor.MiddleLeft;
        }

        private static AudioClip GenerateWhooshSound(float duration)
        {
            int sampleRate = 44100;
            int totalSamples = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];
            float invSampleRate = 1f / sampleRate;
            float phase = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float env = Mathf.Sin(t * Mathf.PI);
                float freq = 120f + Mathf.Sin(t * Mathf.PI) * 200f;
                phase += 2f * Mathf.PI * freq * invSampleRate;
                float noise = (UnityEngine.Random.value * 2f - 1f) * 0.35f;
                samples[i] = (Mathf.Sin(phase) * 0.65f + noise) * env * 0.6f;
            }

            AudioClip clip = AudioClip.Create("FlyIn_Whoosh", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        #endregion
    }
}
