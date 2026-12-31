using System.Collections.Generic;
using UnityEngine;
using FPSFramework.Combat;
using FPSFramework.UI;

namespace FPSFramework.Player
{
    /// <summary>
    /// Tactical Combat HUD & Floating Damage Numbers ala Tactical Shooter (CS2 / Valorant):
    /// 1. Floating 3D Damage Numbers (Popup text dengan drop shadow: Bodyshot putih, Headshot CRIT merah/emas).
    /// 2. Tactical Minimalist HUD (Status HP bar di kiri bawah, Ammo counter & Reload bar di kanan bawah).
    /// 3. Elimination Banner (Notifikasi eliminasi saat dummy tewas dengan kill cue sound).
    /// 4. Dynamic Crosshair dengan Follow Recoil CS2 (cl_crosshair_recoil 1) dan Hitmarker X.
    /// 5. Tombol F3 untuk toggle panel telemetri fisika debug.
    /// Didesain bersih, elegan, dan tanpa emotikon.
    /// </summary>
    public class FPSTacticalHUD : MonoBehaviour
    {
        [Header("Referensi Komponen")]
        [SerializeField] private FPSMovementController movementController;
        [SerializeField] private FPSWeapon weapon;
        [SerializeField] private PlayerHealth playerHealth;

        [Header("Floating 3D Damage Numbers")]
        [Tooltip("Aktifkan teks damage melayang saat peluru mengenai target.")]
        [SerializeField] private bool enableDamageNumbers = true;
        [SerializeField] private float damageNumberDuration = 0.85f;
        [SerializeField] private float floatUpSpeed = 1.3f;
        [SerializeField] private Color bodyDamageColor = Color.white;
        [SerializeField] private Color headDamageColor = new Color(1.0f, 0.25f, 0.25f); // Crimson Red

        [Header("CS2 Follow Recoil & Crosshair")]
        [Tooltip("Crosshair mengikuti arah hentakan peluru (CS2 Follow Recoil).")]
        [SerializeField] private bool followRecoil = true;
        [SerializeField] private float followRecoilSnappiness = 32f;
        [SerializeField] private Color crosshairColor = Color.cyan;

        public Color CrosshairColor
        {
            get => crosshairColor;
            set => crosshairColor = value;
        }

        public bool EnableDamageNumbers
        {
            get => enableDamageNumbers;
            set => enableDamageNumbers = value;
        }

        private bool IsUguiHudActive()
        {
            UIRootController root = UIRootController.Instance;
            return root != null && root.GameplayHudView != null && root.GameplayHudView.isActiveAndEnabled;
        }

        [Header("Tactical Elimination Banner")]
        [Tooltip("Tampilkan banner eliminasi saat target tewas.")]
        [SerializeField] private bool enableEliminationBanner = true;
        [SerializeField] private float bannerDuration = 2.2f;

        [Header("Debug Telemetry")]
        [Tooltip("Tampilkan kotak telemetri fisika pergerakan (dapat di-toggle dengan tombol F3).")]
        [SerializeField] private bool showDebugTelemetry = false;

        // Struktur data untuk floating damage popup
        private class DamagePopup
        {
            public Vector3 WorldPos;
            public string Text;
            public GUIContent Content;
            public bool IsHeadshot;
            public float RemainingTime;
            public float MaxDuration;
            public Vector3 Velocity;
        }

        private readonly List<DamagePopup> _activePopups = new List<DamagePopup>();

        // Struktur data untuk Tactical Esports Killfeed
        private class KillfeedEntry
        {
            public string Attacker;
            public string WeaponTag;
            public string Victim;
            public bool WasHeadshot;
            public float RemainingTime;
            public float SlideTimer;
            public bool SizesMeasured;
            public float AttackerWidth;
            public float WeaponWidth;
            public float VictimWidth;
            public float TotalWidth;
        }

        private readonly List<KillfeedEntry> _activeKillfeed = new List<KillfeedEntry>();
        private const float KillfeedDuration = 5.0f;
        private const int MaxKillfeedEntries = 4;

        // Multi-Kill Streak State
        private int _killStreakCount = 0;
        private float _lastKillTime = -99f;
        private const float KillStreakWindow = 4.5f;

        // Elimination Banner State
        private float _bannerTimer;
        private string _bannerText = "";
        private string _cachedBannerLabel = "";
        private bool _bannerIsHeadshot = false;

        // Hitmarker State
        private float _hitmarkerTimer;
        private bool _hitmarkerIsHeadshot;

        // Player Health & Damage Feedback State
        private PlayerHealth _playerHealth;
        private float _damageFlashTimer;

        // Crosshair, Scope & Proximity State (diperbarui di Update(), dibaca di OnGUI())
        private Vector2 _smoothCrosshairScreenPos;
        private bool _isCrosshairInitialized;
        private float _smoothCrosshairGap = 6f;
        private float _cachedCrosshairTotalSpread;
        private bool _cachedScopeIsMoving;
        private float _cachedScopeJitter;
        private bool _isNearDroppedC4;
        private float _plantedC4Distance = float.MaxValue;
        private int _lastScreenW;
        private int _lastScreenH;
        private int _pressedBuyButtonId = -1;
        private Camera _cachedMainCamera;
        private FPSTacticalRadar _radar;

        // Audio & Visual Helpers
        private AudioSource _audioSource;
        private AudioClip _procKillChime;
        private AudioClip _procHeadshotClip;
        private AudioClip _procBodyshotClip;
        private Texture2D _pixelTex;
        private Texture2D _scopeApertureTexture;

        // Cached Styles (NonSerialized agar tidak ter-serialisasi blank oleh Editor / Domain Reload)
        [System.NonSerialized] private bool _stylesInitialized;
        [System.NonSerialized] private GUIStyle _hudTitleStyle;
        [System.NonSerialized] private GUIStyle _hudTitleCenterStyle;
        [System.NonSerialized] private GUIStyle _hudBigNumStyle;
        [System.NonSerialized] private GUIStyle _hudSubStyle;
        [System.NonSerialized] private GUIStyle _badgeStyle;
        [System.NonSerialized] private GUIStyle _cashStyle;
        [System.NonSerialized] private GUIStyle _buyHintStyle;
        [System.NonSerialized] private GUIStyle _buyTitleStyle;
        [System.NonSerialized] private GUIStyle _buyInfoStyle;
        [System.NonSerialized] private GUIStyle _buyFooterStyle;
        [System.NonSerialized] private GUIStyle _buyCatStyle;
        [System.NonSerialized] private GUIStyle _buyItemNameStyle;
        [System.NonSerialized] private GUIStyle _buyItemPriceStyle;
        [System.NonSerialized] private GUIStyle _buyItemDescStyle;
        [System.NonSerialized] private GUIStyle _scopeInfoStyle;
        [System.NonSerialized] private GUIStyle _scopeStatusStyle;
        [System.NonSerialized] private GUIStyle _damageTextStyle;
        [System.NonSerialized] private GUIStyle _bannerStyle;
        [System.NonSerialized] private GUIStyle _debugStyle;
        [System.NonSerialized] private GUIStyle _scoreboardTimerStyle;
        [System.NonSerialized] private GUIStyle _scoreboardTeamStyle;
        [System.NonSerialized] private GUIStyle _scoreboardScoreStyle;
        [System.NonSerialized] private GUIStyle _scoreboardSubStyle;
        [System.NonSerialized] private GUIStyle _roundBannerBigStyle;
        [System.NonSerialized] private GUIStyle _roundBannerSubStyle;

        // Cached Static Labels & Slot Arrays (Zero GC per frame)
        private static readonly string[] _slotLabels4Rifle = { "1 SMG", "2 PSTL", "3 KNIF", "4 NADE" };
        private static readonly string[] _slotLabels4Awp = { "1 AWP", "2 PSTL", "3 KNIF", "4 NADE" };
        private static readonly string[] _slotLabels5Rifle = { "1 SMG", "2 PSTL", "3 KNIF", "4 NADE", "5 C4" };
        private static readonly string[] _slotLabels5Awp = { "1 AWP", "2 PSTL", "3 KNIF", "4 NADE", "5 C4" };
        private static readonly WeaponSlot[] _slots4 = { WeaponSlot.Primary, WeaponSlot.Secondary, WeaponSlot.Melee, WeaponSlot.Grenade };
        private static readonly WeaponSlot[] _slots5 = { WeaponSlot.Primary, WeaponSlot.Secondary, WeaponSlot.Melee, WeaponSlot.Grenade, WeaponSlot.C4 };
        private static readonly float[] _scopeTickRatios = { 0.2f, 0.4f, 0.6f, 0.8f };
        private static string[] _intStrings;

        // Cached Dynamic Strings (diperbarui hanya saat nilainya berubah)
        private int _cachedCashValue = int.MinValue;
        private string _cachedCashText = "$0";
        private int _cachedBuyCash = int.MinValue;
        private int _cachedBuyTimeSec = int.MinValue;
        private string _cachedBuyHeaderText = "";
        private int _cachedReserveAmmoValue = int.MinValue;
        private string _cachedReserveAmmoText = "/ 0";
        private int _cachedDefuseTenths = int.MinValue;
        private string _cachedDefuseTimeText = "0.0s";
        private int _cachedFragCount = int.MinValue;
        private string _cachedFragDescText = "High explosive blast radius (0/1)";
        private int _cachedTimerKey = int.MinValue;
        private bool _cachedTimerWasBomb;
        private string _cachedTimerText = "00:00";
        private int _cachedRoundNumber = int.MinValue;
        private RoundState _cachedRoundState = (RoundState)(-1);
        private string _cachedRoundSiteName = "";
        private string _cachedRoundLabel = "";
        private int _cachedLastScoreP = int.MinValue;
        private int _cachedLastScoreB = int.MinValue;
        private string _cachedRoundEndScoreText = "";
        private string _cachedMatchFinalScoreText = "";
        private SniperScopeStage _cachedScopeStage = SniperScopeStage.Unscoped;
        private int _cachedScopeMagTenths = int.MinValue;
        private string _cachedScopeZoomText = "MAG: 1.0x [WIDE]";
        private int _cachedTelSpeedHundredths = int.MinValue;
        private int _cachedTelMaxSpeedTenths = int.MinValue;
        private string _cachedTelSpeedText = "Speed: 0.00 m/s (Max: 0.0)";
        private int _cachedTelInaccHundredths = int.MinValue;
        private string _cachedTelInaccText = "Inaccuracy Mod: 0.00x";
        private readonly GUIContent _measureContent = new GUIContent();
        private float _cachedHsBadgeWidth = 30f;
        private bool _hsBadgeMeasured;
        private string _cachedWeaponNameUpper = "";
        private string _cachedWeaponNameSource = "";

        private void Awake()
        {
            if (movementController == null)
            {
                movementController = GetComponent<FPSMovementController>() ?? GetComponentInParent<FPSMovementController>();
            }

            if (weapon == null)
            {
                weapon = GetComponentInChildren<FPSWeapon>() ?? GetComponentInParent<FPSWeapon>();
            }

            if (playerHealth == null)
            {
                playerHealth = GetComponent<PlayerHealth>() ?? GetComponentInParent<PlayerHealth>();
            }
            _playerHealth = playerHealth;

            // Inisialisasi AudioSource untuk UI feedback
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
            RuntimeAssetCatalog.AssignMixerGroup(_audioSource, RuntimeAssetCatalog.SFXGroup);

            // Buat tekstur 1x1 untuk menggambar bar & kotak solid
            _pixelTex = new Texture2D(1, 1);
            _pixelTex.SetPixel(0, 0, Color.white);
            _pixelTex.Apply();

            EnsureIntStringCache();
            _cachedMainCamera = Camera.main;
            _radar = GetComponent<FPSTacticalRadar>() ?? GetComponentInParent<FPSTacticalRadar>();

            GenerateKillChimeAudio();
            GenerateHitAudio();
        }

        private void Start()
        {
            // Pastikan Radar Tactical otomatis terpasang
            if (_radar == null)
            {
                _radar = GetComponent<FPSTacticalRadar>() ?? GetComponentInParent<FPSTacticalRadar>();
                if (_radar == null)
                {
                    _radar = gameObject.AddComponent<FPSTacticalRadar>();
                }
            }

            // Pastikan TacticalRoundManager aktif di scene
            if (FindAnyObjectByType<TacticalRoundManager>() == null)
            {
                GameObject roundMgr = new GameObject("TacticalRoundManager");
                roundMgr.AddComponent<TacticalRoundManager>();
            }

            // Pastikan FPSEconomyManager aktif di scene
            if (FindAnyObjectByType<FPSEconomyManager>() == null)
            {
                GameObject ecoMgr = new GameObject("FPSEconomyManager");
                ecoMgr.AddComponent<FPSEconomyManager>();
            }

            // Pastikan FPSMenuManager aktif di scene
            if (FindAnyObjectByType<FPSMenuManager>() == null)
            {
                GameObject menuMgr = new GameObject("FPSMenuManager");
                menuMgr.AddComponent<FPSMenuManager>();
            }

            if (FPSMenuManager.Instance != null && FPSMenuManager.Instance.CrosshairColorIndex >= 0 && FPSMenuManager.Instance.CrosshairColorIndex < FPSMenuManager.CrosshairPalette.Length)
            {
                crosshairColor = FPSMenuManager.CrosshairPalette[FPSMenuManager.Instance.CrosshairColorIndex];
            }
        }

        private void OnEnable()
        {
            FPSWeapon.OnAnyTargetHit += HandleTargetHit;
            FPSWeapon.OnAnyDamageDealt += HandleDamageDealt;
            TargetDummy.OnDummyEliminated += HandleDummyEliminated;

            if (_playerHealth == null)
            {
                _playerHealth = playerHealth ?? GetComponent<PlayerHealth>() ?? GetComponentInParent<PlayerHealth>() ?? FindAnyObjectByType<PlayerHealth>();
            }

            if (_playerHealth != null)
            {
                _playerHealth.OnDamaged += HandlePlayerDamaged;
            }
        }

        private void OnDisable()
        {
            FPSWeapon.OnAnyTargetHit -= HandleTargetHit;
            FPSWeapon.OnAnyDamageDealt -= HandleDamageDealt;
            TargetDummy.OnDummyEliminated -= HandleDummyEliminated;

            if (_playerHealth != null)
            {
                _playerHealth.OnDamaged -= HandlePlayerDamaged;
            }
        }

        private void OnDestroy()
        {
            if (_pixelTex != null) { Destroy(_pixelTex); _pixelTex = null; }
            if (_scopeApertureTexture != null) { Destroy(_scopeApertureTexture); _scopeApertureTexture = null; }
            if (_procKillChime != null) { Destroy(_procKillChime); _procKillChime = null; }
            if (_procHeadshotClip != null) { Destroy(_procHeadshotClip); _procHeadshotClip = null; }
            if (_procBodyshotClip != null) { Destroy(_procBodyshotClip); _procBodyshotClip = null; }
        }

        private void HandlePlayerDamaged(Vector3 dir)
        {
            _damageFlashTimer = 0.35f;

            // Micro view-punch saat terkena damage (arah lateral acak ringan + sentakan pitch ke atas)
            float pitchPunch = Random.Range(-2.4f, -1.2f);
            float rollPunch = Random.Range(-2.2f, 2.2f);
            FPSCameraController.Instance?.AddViewPunch(new Vector3(pitchPunch, 0f, rollPunch));
        }

        private void Update()
        {
            // Toggle panel telemetri dengan tombol F3 melalui FPSInputReader
            if (FPSInputReader.Instance != null && FPSInputReader.Instance.ConsumeDebugTelemetryTriggered())
            {
                showDebugTelemetry = !showDebugTelemetry;
            }

            // Cari weapon jika belum terhubung
            if (weapon == null)
            {
                weapon = GetComponentInChildren<FPSWeapon>() ?? GetComponentInParent<FPSWeapon>();
            }

            // Update hitmarker timer
            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
            }

            // Update banner timer
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.deltaTime;
            }

            // Update damage flash timer
            if (_damageFlashTimer > 0f)
            {
                _damageFlashTimer -= Time.deltaTime;
            }

            // Update floating damage popups
            UpdateDamagePopups();

            // Update killfeed timers
            for (int i = _activeKillfeed.Count - 1; i >= 0; i--)
            {
                KillfeedEntry kf = _activeKillfeed[i];
                kf.RemainingTime -= Time.deltaTime;
                if (kf.SlideTimer > 0f) kf.SlideTimer -= Time.deltaTime;

                if (kf.RemainingTime <= 0f)
                {
                    _activeKillfeed.RemoveAt(i);
                }
            }

            if (_cachedMainCamera == null)
            {
                _cachedMainCamera = Camera.main;
            }

            // Reset tombol tekan Buy Menu bila menu tidak terbuka
            if (FPSEconomyManager.Instance == null || !FPSEconomyManager.Instance.IsBuyMenuOpen)
            {
                _pressedBuyButtonId = -1;
            }

            UpdateCrosshairAndScopeState();
            UpdateBombProximityState();
        }

        private void UpdateCrosshairAndScopeState()
        {
            FPSWeapon curWeapon = (FPSWeaponManager.Instance != null && FPSWeaponManager.Instance.ActiveGun != null)
                ? FPSWeaponManager.Instance.ActiveGun
                : weapon;

            float inaccuracy = movementController != null ? movementController.InaccuracyModifier : 0f;
            float totalSpread = inaccuracy;
            if (curWeapon != null)
            {
                totalSpread += (curWeapon.CurrentSpread * 15f) + (curWeapon.BurstBulletIndex * 0.035f);
            }
            _cachedCrosshairTotalSpread = totalSpread;

            float targetGap = 6f + (totalSpread * 22f);
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                _smoothCrosshairGap = Mathf.Lerp(_smoothCrosshairGap, targetGap, 1f - Mathf.Exp(-22f * dt));
            }

            int screenW = Screen.width;
            int screenH = Screen.height;
            if (_lastScreenW != screenW || _lastScreenH != screenH)
            {
                _lastScreenW = screenW;
                _lastScreenH = screenH;
                _isCrosshairInitialized = false;
            }

            Vector2 targetCrosshairPos = new Vector2(screenW * 0.5f, screenH * 0.5f);
            if (followRecoil && curWeapon != null && _cachedMainCamera != null)
            {
                Vector3 worldAimPoint = curWeapon.GetCurrentRecoilAimPoint(30f);
                Vector3 screenPoint = _cachedMainCamera.WorldToScreenPoint(worldAimPoint);
                if (screenPoint.z > 0f)
                {
                    targetCrosshairPos = new Vector2(screenPoint.x, screenH - screenPoint.y);
                }
            }

            if (!_isCrosshairInitialized)
            {
                _smoothCrosshairScreenPos = targetCrosshairPos;
                _isCrosshairInitialized = true;
            }
            else if (dt > 0f)
            {
                _smoothCrosshairScreenPos = Vector2.Lerp(_smoothCrosshairScreenPos, targetCrosshairPos, 1f - Mathf.Exp(-followRecoilSnappiness * dt));
            }

            _cachedScopeIsMoving = inaccuracy > 0.04f;
            _cachedScopeJitter = (curWeapon != null && curWeapon.IsScoped && _cachedScopeIsMoving && dt > 0f)
                ? Random.Range(-1.5f, 1.5f)
                : 0f;
        }

        private void UpdateBombProximityState()
        {
            if (_cachedMainCamera == null)
            {
                _isNearDroppedC4 = false;
                _plantedC4Distance = float.MaxValue;
                return;
            }

            Vector3 camPos = _cachedMainCamera.transform.position;
            if (PlantedC4.ActiveC4 != null)
            {
                _isNearDroppedC4 = false;
                _plantedC4Distance = Vector3.Distance(camPos, PlantedC4.ActiveC4.transform.position);
            }
            else
            {
                _plantedC4Distance = float.MaxValue;
                GameObject dropped = EnemyHumanoidAI.ActiveDroppedC4;
                _isNearDroppedC4 = dropped != null && Vector3.Distance(camPos, dropped.transform.position) <= 12f;
            }
        }

        private void UpdateDamagePopups()
        {
            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                DamagePopup popup = _activePopups[i];
                popup.RemainingTime -= Time.deltaTime;

                if (popup.RemainingTime <= 0f)
                {
                    _activePopups.RemoveAt(i);
                    continue;
                }

                popup.WorldPos += popup.Velocity * Time.deltaTime;
                popup.Velocity = Vector3.Lerp(popup.Velocity, Vector3.up * 0.4f, Time.deltaTime * 3f);
            }
        }

        private void HandleTargetHit(bool isHeadshot)
        {
            _hitmarkerIsHeadshot = isHeadshot;
            _hitmarkerTimer = 0.16f;

            // Audio feedback instan
            if (_audioSource != null)
            {
                AudioClip clipToPlay = isHeadshot ? _procHeadshotClip : _procBodyshotClip;
                if (clipToPlay != null)
                {
                    _audioSource.pitch = isHeadshot ? Random.Range(1.02f, 1.08f) : Random.Range(0.96f, 1.02f);
                    _audioSource.PlayOneShot(clipToPlay, isHeadshot ? 0.95f : 0.75f);
                }
            }
        }

        private void HandleDamageDealt(float damage, bool isHeadshot, Vector3 hitPoint)
        {
            if (!enableDamageNumbers) return;

            // Beri sedikit offset acak agar burst berturut-turut tidak saling menumpuk
            Vector3 scatter = Random.insideUnitSphere * 0.12f;
            scatter.y = Mathf.Abs(scatter.y);

            string popupText = isHeadshot ? $"CRIT {damage:F0}" : $"-{damage:F0}";
            DamagePopup popup = new DamagePopup
            {
                WorldPos = hitPoint + Vector3.up * 0.2f + scatter,
                Text = popupText,
                Content = new GUIContent(popupText),
                IsHeadshot = isHeadshot,
                RemainingTime = damageNumberDuration,
                MaxDuration = damageNumberDuration,
                Velocity = Vector3.up * floatUpSpeed + (_cachedMainCamera != null ? _cachedMainCamera.transform.right : Vector3.right) * Random.Range(-0.25f, 0.25f)
            };

            _activePopups.Add(popup);
        }

        private void HandleDummyEliminated(string dummyName, bool wasHeadshot)
        {
            // 1. Multi-Kill Streak Calculation
            if (Time.time - _lastKillTime <= KillStreakWindow)
            {
                _killStreakCount++;
            }
            else
            {
                _killStreakCount = 1;
            }
            _lastKillTime = Time.time;

            string streakText = "TARGET ELIMINATED";
            float streakPitch = 1.0f;

            switch (_killStreakCount)
            {
                case 1:
                    streakText = wasHeadshot ? "HEADSHOT ELIMINATION" : "TARGET ELIMINATED";
                    streakPitch = wasHeadshot ? 1.08f : 1.0f;
                    break;
                case 2:
                    streakText = wasHeadshot ? "DOUBLE KILL [HEADSHOT]" : "DOUBLE KILL";
                    streakPitch = 1.26f;
                    break;
                case 3:
                    streakText = wasHeadshot ? "TRIPLE KILL [HEADSHOT]" : "TRIPLE KILL";
                    streakPitch = 1.50f;
                    break;
                default:
                    streakText = $"MULTI KILL x{_killStreakCount}";
                    streakPitch = Mathf.Min(2.0f, 1.5f + (_killStreakCount - 3) * 0.15f);
                    break;
            }

            if (enableEliminationBanner)
            {
                _bannerIsHeadshot = wasHeadshot;
                _bannerText = streakText;
                _cachedBannerLabel = $"[ {streakText} ]";
                _bannerTimer = bannerDuration;
            }

            // Play elimination audio chime dengan progresi chord CS2 / Valorant
            if (_procKillChime != null && _audioSource != null)
            {
                _audioSource.pitch = streakPitch;
                _audioSource.PlayOneShot(_procKillChime, 0.9f);
            }

            // 2. Tambahkan ke Tactical Esports Killfeed (Pojok Kanan Atas)
            string cleanVictim = dummyName.Replace("Enemy_", "").Replace("Target_", "").Replace("(Clone)", "").Replace("_", " ").Trim().ToUpper();
            if (string.IsNullOrEmpty(cleanVictim)) cleanVictim = "ENEMY";

            string currentWeapon = "SMG-K TACTICAL";
            if (FPSWeaponManager.Instance != null)
            {
                if (FPSWeaponManager.Instance.ActiveSlot == WeaponSlot.Melee) currentWeapon = "COMBAT KNIFE";
                else if (FPSWeaponManager.Instance.ActiveSlot == WeaponSlot.Grenade) currentWeapon = "FRAG GRENADE";
                else if (FPSWeaponManager.Instance.ActiveGun != null) currentWeapon = FPSWeaponManager.Instance.ActiveGun.WeaponName.ToUpper();
            }
            else if (weapon != null)
            {
                currentWeapon = weapon.WeaponName.ToUpper();
            }

            KillfeedEntry entry = new KillfeedEntry
            {
                Attacker = "CT (YOU)",
                WeaponTag = $"[{currentWeapon}]",
                Victim = cleanVictim,
                WasHeadshot = wasHeadshot,
                RemainingTime = KillfeedDuration,
                SlideTimer = 0.22f
            };

            _activeKillfeed.Add(entry);
            if (_activeKillfeed.Count > MaxKillfeedEntries)
            {
                _activeKillfeed.RemoveAt(0);
            }
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e == null) return;

            // Sembunyikan seluruh HUD in-game jika berada di menu (Main Menu, Pause, Settings, Controls)
            if (FPSFramework.UI.FPSMenuManager.Instance != null && !FPSFramework.UI.FPSMenuManager.Instance.IsCombatAllowed)
            {
                _pressedBuyButtonId = -1;
                return;
            }

            bool isRepaint = e.type == EventType.Repaint;
            bool hasUguiHud = IsUguiHudActive();
            bool hasUguiBuyWheel = RadialBuyWheelView.Instance != null && RadialBuyWheelView.Instance.isActiveAndEnabled;
            bool isUguiBuyWheelOpen = hasUguiBuyWheel && RadialBuyWheelView.Instance.IsOpen;
            bool isUguiScoreboardOpen = UIRootController.Instance != null
                && UIRootController.Instance.ScoreboardView != null
                && UIRootController.Instance.ScoreboardView.IsShown;
            bool isBuyMenuOpen = !hasUguiBuyWheel && FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.IsBuyMenuOpen;

            // Seluruh elemen non-interaktif hanya digambar pada EventType.Repaint
            if (!isRepaint && !isBuyMenuOpen) return;

            // Bila uGUI HUD Batch 5.2.3 aktif, skip seluruh HUD legacy kecuali Debug Telemetry [F3] & fallback Buy Menu
            if (hasUguiHud)
            {
                if (isRepaint && showDebugTelemetry)
                {
                    InitStyles();
                    Color savedCol = GUI.color;
                    Matrix4x4 savedMat = GUI.matrix;
                    DrawDebugTelemetry();
                    GUI.matrix = savedMat;
                    GUI.color = savedCol;
                }
                if (isBuyMenuOpen)
                {
                    InitStyles();
                    Color savedCol = GUI.color;
                    Matrix4x4 savedMat = GUI.matrix;
                    DrawBuyMenuPanel(e, isRepaint);
                    GUI.matrix = savedMat;
                    GUI.color = savedCol;
                }
                return;
            }

            InitStyles();

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            if (isRepaint)
            {
                // 0. Red Screen Damage Vignette Flash saat tertembak
                if (_damageFlashTimer > 0f)
                {
                    DrawDamageFlashVignette();
                }

                // 1. Gambar Floating Damage Numbers di dunia 3D
                if (enableDamageNumbers)
                {
                    DrawFloatingDamageNumbers();
                }

                // 2. Gambar Crosshair & Follow Recoil & Hitmarker (sembunyikan saat uGUI Buy Wheel / Tab Scoreboard terbuka)
                if (!isUguiBuyWheelOpen && !isUguiScoreboardOpen)
                {
                    DrawCrosshairAndHitmarker();
                }

                // 3. Gambar HUD Pojok Kiri Bawah (Health, Armor, Cash)
                DrawHealthWidget();
                DrawArmorAndKitWidget();
                DrawCashWidget();

                // 4. Gambar HUD Pojok Kanan Bawah (Weapon Slots & Ammo)
                DrawWeaponSlotsWidget();
                DrawAmmoWidget();

                // 4b. Gambar Defusal Meter / Prompt jika ada bom aktif
                DrawBombDefusalWidget();

                // 5. Gambar Elimination Banner
                if (_bannerTimer > 0f)
                {
                    DrawEliminationBanner();
                }

                // 6. Gambar Debug Telemetry jika aktif (F3)
                if (showDebugTelemetry)
                {
                    DrawDebugTelemetry();
                }

                // 7. Gambar Tactical Esports Killfeed di Pojok Kanan Atas
                DrawTacticalKillfeed();

                // 8. Gambar Top-Center Esports Scoreboard
                DrawTopCenterScoreboard();

                // 9. Gambar Round State Transition Banner
                DrawRoundStateBanner();
            }

            // 10. Gambar & tangani input Tactical Buy Menu jika tombol 'B' ditekan dan menu aktif
            if (isBuyMenuOpen)
            {
                DrawBuyMenuPanel(e, isRepaint);
            }

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        #region Render Subsystems

        private void DrawFloatingDamageNumbers()
        {
            Camera cam = _cachedMainCamera;
            if (cam == null) return;

            for (int i = 0; i < _activePopups.Count; i++)
            {
                DamagePopup popup = _activePopups[i];
                Vector3 screenPoint = cam.WorldToScreenPoint(popup.WorldPos);
                if (screenPoint.z <= 0.4f) continue; // Di belakang kamera

                // Konversi koordinat layar ke GUI (0,0 di kiri atas)
                float screenX = screenPoint.x;
                float screenY = Screen.height - screenPoint.y;

                float progress = 1f - (popup.RemainingTime / popup.MaxDuration);
                float alpha = popup.RemainingTime < 0.3f ? (popup.RemainingTime / 0.3f) : 1f;

                Color col = popup.IsHeadshot ? headDamageColor : bodyDamageColor;
                col.a = alpha;

                // Scale punch saat awal muncul
                int fontSize = popup.IsHeadshot ? 20 : 16;
                if (progress < 0.2f)
                {
                    float punch = Mathf.Lerp(1.3f, 1.0f, progress / 0.2f);
                    fontSize = Mathf.RoundToInt(fontSize * punch);
                }

                _damageTextStyle.fontSize = fontSize;
                _damageTextStyle.fontStyle = popup.IsHeadshot ? FontStyle.Bold : FontStyle.Normal;

                Vector2 size = _damageTextStyle.CalcSize(popup.Content);
                Rect rect = new Rect(screenX - size.x / 2f, screenY - size.y / 2f, size.x, size.y);

                DrawOutlineText(rect, popup.Text, _damageTextStyle, col, new Color(0f, 0f, 0f, alpha * 0.8f), 1.5f);
            }
        }

        private void DrawHealthWidget()
        {
            float w = 220f;
            float h = 64f;
            float x = 30f;
            float y = Screen.height - h - 30f;

            float currentHp = 100f;
            float maxHp = 100f;

            if (_playerHealth != null)
            {
                currentHp = _playerHealth.CurrentHealth;
                maxHp = _playerHealth.MaxHealth;
            }

            float hpRatio = Mathf.Clamp01(currentHp / Mathf.Max(1f, maxHp));

            Color accentCol = hpRatio > 0.5f ? new Color(0.2f, 0.75f, 0.45f, 1f) :
                              (hpRatio > 0.25f ? new Color(0.9f, 0.75f, 0.2f, 1f) : new Color(0.95f, 0.25f, 0.25f, 1f));

            // Background panel
            DrawSolidRect(new Rect(x, y, w, h), new Color(0.08f, 0.09f, 0.11f, 0.85f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.25f, 0.28f, 0.32f, 0.6f), 1f);

            // Left accent bar
            DrawSolidRect(new Rect(x, y, 4f, h), accentCol);

            // Health Title & Value
            _hudTitleStyle.normal.textColor = new Color(0.7f, 0.75f, 0.8f);
            GUI.Label(new Rect(x + 14f, y + 8f, 80f, 20f), "HEALTH", _hudTitleStyle);

            _hudBigNumStyle.normal.textColor = accentCol;
            GUI.Label(new Rect(x + 14f, y + 24f, 90f, 32f), GetIntString(Mathf.CeilToInt(currentHp)), _hudBigNumStyle);

            // Horizontal Health Bar Fill
            float barX = x + 105f;
            float barY = y + 36f;
            float barW = 100f;
            float barH = 10f;

            DrawSolidRect(new Rect(barX, barY, barW, barH), new Color(0.18f, 0.2f, 0.24f, 1f));
            DrawSolidRect(new Rect(barX, barY, barW * hpRatio, barH), accentCol);
        }

        private void DrawArmorAndKitWidget()
        {
            float w = 180f;
            float h = 64f;
            float x = 260f;
            float y = Screen.height - h - 30f;

            float armor = 0f;
            float maxArmor = 100f;
            bool hasHelmet = false;

            if (_playerHealth != null)
            {
                armor = _playerHealth.CurrentArmor;
                maxArmor = _playerHealth.MaxArmor;
                hasHelmet = _playerHealth.HasHelmet;
            }

            float armorRatio = Mathf.Clamp01(armor / Mathf.Max(1f, maxArmor));
            Color armorCol = new Color(0.25f, 0.65f, 0.95f, 1f); // Tactical Cyan Shield

            // Background panel
            DrawSolidRect(new Rect(x, y, w, h), new Color(0.08f, 0.09f, 0.11f, 0.85f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.25f, 0.28f, 0.32f, 0.6f), 1f);

            // Left accent bar
            DrawSolidRect(new Rect(x, y, 4f, h), armorCol);

            // Title & Value
            _hudTitleStyle.normal.textColor = new Color(0.7f, 0.75f, 0.8f);
            GUI.Label(new Rect(x + 14f, y + 8f, 60f, 20f), "ARMOR", _hudTitleStyle);

            _hudBigNumStyle.normal.textColor = armor > 0f ? armorCol : new Color(0.45f, 0.48f, 0.52f);
            GUI.Label(new Rect(x + 14f, y + 24f, 70f, 32f), GetIntString(Mathf.CeilToInt(armor)), _hudBigNumStyle);

            // Horizontal Armor Bar Fill
            float barX = x + 85f;
            float barY = y + 36f;
            float barW = 85f;
            float barH = 10f;

            DrawSolidRect(new Rect(barX, barY, barW, barH), new Color(0.18f, 0.2f, 0.24f, 1f));
            if (armor > 0f)
            {
                DrawSolidRect(new Rect(barX, barY, barW * armorRatio, barH), armorCol);
            }

            // Badges: Helmet & Defuse Kit
            float badgeX = x + 85f;
            float badgeY = y + 10f;

            if (hasHelmet)
            {
                DrawSolidRect(new Rect(badgeX, badgeY, 40f, 16f), new Color(0.85f, 0.70f, 0.15f, 0.9f));
                GUI.Label(new Rect(badgeX, badgeY, 40f, 16f), "HELM", _badgeStyle);
                badgeX += 44f;
            }

            if (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.HasDefuseKit)
            {
                DrawSolidRect(new Rect(badgeX, badgeY, 36f, 16f), new Color(0.2f, 0.8f, 0.4f, 0.9f));
                GUI.Label(new Rect(badgeX, badgeY, 36f, 16f), "KIT", _badgeStyle);
            }
        }

        private void DrawCashWidget()
        {
            int cash = FPSEconomyManager.Instance != null ? FPSEconomyManager.Instance.CurrentCash : 800;
            if (cash != _cachedCashValue)
            {
                _cachedCashValue = cash;
                _cachedCashText = $"${cash:N0}";
            }

            float w = 220f;
            float h = 32f;
            float x = 30f;
            float y = Screen.height - 64f - 30f - 38f;

            DrawSolidRect(new Rect(x, y, w, h), new Color(0.08f, 0.09f, 0.11f, 0.85f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.25f, 0.28f, 0.32f, 0.6f), 1f);

            // Left accent green neon
            DrawSolidRect(new Rect(x, y, 4f, h), new Color(0.2f, 0.9f, 0.4f));

            GUI.Label(new Rect(x + 14f, y + 4f, 120f, 24f), _cachedCashText, _cashStyle);

            // Buy Menu Hint button
            if (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.IsBuyPeriodActive)
            {
                GUI.Label(new Rect(x + w - 75f, y + 4f, 65f, 24f), "[B] BUY", _buyHintStyle);
            }
        }

        private void DrawBuyMenuPanel(Event e, bool isRepaint)
        {
            FPSEconomyManager eco = FPSEconomyManager.Instance;
            if (eco == null) return;

            bool isMouseEvent = e.type == EventType.MouseDown || e.type == EventType.MouseUp;
            if (!isRepaint && !isMouseEvent) return;

            float panelW = 760f;
            float panelH = 470f;
            float panelX = (Screen.width - panelW) * 0.5f;
            float panelY = (Screen.height - panelH) * 0.5f;

            if (isRepaint)
            {
                // Dim background overlay
                DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.65f));

                // Main Window Panel
                DrawSolidRect(new Rect(panelX, panelY, panelW, panelH), new Color(0.09f, 0.11f, 0.14f, 0.96f));
                DrawBorder(new Rect(panelX, panelY, panelW, panelH), new Color(0.25f, 0.75f, 0.95f, 0.85f), 2f);

                // Header Bar
                DrawSolidRect(new Rect(panelX, panelY, panelW, 52f), new Color(0.06f, 0.07f, 0.09f, 1f));
                DrawSolidRect(new Rect(panelX, panelY + 50f, panelW, 2f), new Color(0.25f, 0.75f, 0.95f, 0.6f));

                GUI.Label(new Rect(panelX + 20f, panelY + 14f, 410f, 28f), "TACTICAL REQUISITION / BUY MENU", _buyTitleStyle);

                int buySec = Mathf.CeilToInt(eco.BuyTimeRemaining);
                if (buySec != _cachedBuyTimeSec || eco.CurrentCash != _cachedBuyCash)
                {
                    _cachedBuyTimeSec = buySec;
                    _cachedBuyCash = eco.CurrentCash;
                    _cachedBuyHeaderText = $"BUY TIME: {buySec}s   |   CASH: ${eco.CurrentCash:N0}";
                }
                GUI.Label(new Rect(panelX + panelW - 310f, panelY + 14f, 290f, 28f), _cachedBuyHeaderText, _buyInfoStyle);

                // Footer bar
                DrawSolidRect(new Rect(panelX, panelY + panelH - 36f, panelW, 36f), new Color(0.06f, 0.07f, 0.09f, 1f));
                GUI.Label(new Rect(panelX, panelY + panelH - 32f, panelW, 28f), "PRESS [B] OR [ESC] TO CLOSE BUY MENU", _buyFooterStyle);
            }

            // Content Columns: 3 Columns
            float colW = 230f;
            float colGap = 15f;
            float startX = panelX + 20f;
            float startY = panelY + 65f;

            // Kolom 1: GEAR & DEFENSE
            if (isRepaint) DrawBuyCategoryColumn(startX, startY, colW, "EQUIPMENT & DEFENSE");
            if (DrawBuyItemButton(e, isRepaint, 0, startX, startY + 30f, colW, 70f, "KEVLAR VEST", "$650", "Body damage reduction 65%",
                eco.CurrentCash >= FPSEconomyManager.CostKevlarVest && (_playerHealth == null || _playerHealth.CurrentArmor < 100f),
                _playerHealth != null && _playerHealth.CurrentArmor >= 100f && !_playerHealth.HasHelmet, "OWNED"))
            {
                eco.TryBuyKevlarVest();
            }

            if (DrawBuyItemButton(e, isRepaint, 1, startX, startY + 108f, colW, 70f, "KEVLAR + HELMET", "$1,000", "65% body / 70% helmet mitigation",
                eco.CurrentCash >= FPSEconomyManager.CostFullKevlarHelmet && (_playerHealth == null || !_playerHealth.HasHelmet || _playerHealth.CurrentArmor < 100f),
                _playerHealth != null && _playerHealth.HasHelmet && _playerHealth.CurrentArmor >= 100f, "OWNED"))
            {
                eco.TryBuyFullKevlarAndHelmet();
            }

            if (DrawBuyItemButton(e, isRepaint, 2, startX, startY + 186f, colW, 70f, "HELMET UPGRADE", "$350", "Upgrade existing Kevlar with Helmet",
                eco.CurrentCash >= FPSEconomyManager.CostHelmet && (_playerHealth != null && _playerHealth.CurrentArmor > 0f && !_playerHealth.HasHelmet),
                _playerHealth != null && _playerHealth.HasHelmet, "OWNED"))
            {
                eco.TryBuyHelmetOnly();
            }

            if (DrawBuyItemButton(e, isRepaint, 3, startX, startY + 264f, colW, 70f, "DEFUSE KIT", "$400", "Cuts bomb defuse time 10s -> 5s",
                eco.CurrentCash >= FPSEconomyManager.CostDefuseKit && !eco.HasDefuseKit,
                eco.HasDefuseKit, "OWNED"))
            {
                eco.TryBuyDefuseKit();
            }

            // Kolom 2: WEAPONS (PRIMARY FIREARMS)
            float col2X = startX + colW + colGap;
            if (isRepaint) DrawBuyCategoryColumn(col2X, startY, colW, "PRIMARY FIREARMS");

            FPSWeaponManager wm = FPSWeaponManager.Instance;
            bool isHoldingSMG = wm != null && wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Rifle;
            bool isHoldingAWP = wm != null && wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Sniper;

            if (DrawBuyItemButton(e, isRepaint, 4, col2X, startY + 30f, colW, 70f, "SMG-K TACTICAL", "$1,500", "Full-auto Submachine Gun (30/90)",
                eco.CurrentCash >= FPSEconomyManager.CostSMGK && !isHoldingSMG,
                isHoldingSMG, "OWNED"))
            {
                eco.TryBuySMGK();
            }

            if (DrawBuyItemButton(e, isRepaint, 5, col2X, startY + 108f, colW, 70f, "AWP MAGNUM SNIPER", "$4,750", "1-Shot Fatal Bolt-Action (5/30)",
                eco.CurrentCash >= FPSEconomyManager.CostAWP && !isHoldingAWP,
                isHoldingAWP, "OWNED"))
            {
                eco.TryBuyAWP();
            }

            int ammoCost = isHoldingAWP ? FPSEconomyManager.CostAWPAmmo : FPSEconomyManager.CostSMGAmmo;
            string ammoName = isHoldingAWP ? "AWP AMMO REFILL" : "SMG AMMO REFILL";
            string ammoPriceText = isHoldingAWP ? "$300" : "$200";
            FPSWeapon primaryWeapon = wm != null ? (isHoldingAWP ? wm.SniperGun : wm.RifleGun) : null;
            bool primaryAmmoFull = primaryWeapon != null && primaryWeapon.IsAmmoFull();
            if (DrawBuyItemButton(e, isRepaint, 6, col2X, startY + 186f, colW, 70f, ammoName, ammoPriceText, "Refill primary reserve ammo",
                eco.CurrentCash >= ammoCost && !primaryAmmoFull,
                primaryAmmoFull, "FULL"))
            {
                if (isHoldingAWP) eco.TryBuyAWPAmmo();
                else eco.TryBuySMGAmmo();
            }

            // Kolom 3: GRENADES
            float col3X = col2X + colW + colGap;
            if (isRepaint) DrawBuyCategoryColumn(col3X, startY, colW, "TACTICAL GRENADES");
            int nadeCount = wm != null ? wm.GrenadeCount : 0;
            if (nadeCount != _cachedFragCount)
            {
                _cachedFragCount = nadeCount;
                _cachedFragDescText = $"High explosive blast radius ({nadeCount}/1)";
            }
            if (DrawBuyItemButton(e, isRepaint, 7, col3X, startY + 30f, colW, 70f, "FRAG GRENADE", "$300", _cachedFragDescText,
                eco.CurrentCash >= FPSEconomyManager.CostFragGrenade && nadeCount < 1,
                nadeCount >= 1, "OWNED"))
            {
                eco.TryBuyFragGrenade();
            }

            // Bersihkan pressed state bila MouseUp terjadi di luar tombol mana pun
            if (e.type == EventType.MouseUp && e.button == 0)
            {
                _pressedBuyButtonId = -1;
            }
        }

        private void DrawBuyCategoryColumn(float x, float y, float w, string title)
        {
            DrawSolidRect(new Rect(x, y, w, 22f), new Color(0.14f, 0.16f, 0.20f, 0.9f));
            GUI.Label(new Rect(x, y, w, 22f), title, _buyCatStyle);
        }

        private bool DrawBuyItemButton(Event e, bool isRepaint, int buttonId, float x, float y, float w, float h, string itemName, string price, string desc, bool canAfford, bool isOwned, string ownedLabel)
        {
            Rect btnRect = new Rect(x, y, w, h);
            bool hover = btnRect.Contains(e.mousePosition);

            if (isRepaint)
            {
                Color bgColor = isOwned ? new Color(0.08f, 0.14f, 0.12f, 0.9f) :
                                (canAfford ? (hover ? new Color(0.18f, 0.22f, 0.28f, 0.95f) : new Color(0.12f, 0.14f, 0.18f, 0.9f))
                                           : new Color(0.10f, 0.10f, 0.12f, 0.7f));

                DrawSolidRect(btnRect, bgColor);
                Color borderColor = isOwned ? new Color(0.2f, 0.8f, 0.4f, 0.8f) :
                                    (canAfford ? (hover ? new Color(0.25f, 0.75f, 0.95f, 1f) : new Color(0.3f, 0.35f, 0.42f, 0.7f))
                                               : new Color(0.2f, 0.22f, 0.25f, 0.5f));
                DrawBorder(btnRect, borderColor, hover ? 1.5f : 1f);

                _buyItemNameStyle.normal.textColor = canAfford || isOwned ? Color.white : new Color(0.5f, 0.55f, 0.6f);
                GUI.Label(new Rect(x + 10f, y + 8f, w - 80f, 18f), itemName, _buyItemNameStyle);

                _buyItemPriceStyle.normal.textColor = isOwned ? new Color(0.2f, 0.9f, 0.4f) : (canAfford ? new Color(0.25f, 0.95f, 0.45f) : new Color(0.9f, 0.3f, 0.3f));
                GUI.Label(new Rect(x + w - 75f, y + 8f, 65f, 18f), isOwned ? ownedLabel : price, _buyItemPriceStyle);

                GUI.Label(new Rect(x + 10f, y + 28f, w - 20f, 36f), desc, _buyItemDescStyle);
                return false;
            }

            if (e.type == EventType.MouseDown && e.button == 0 && hover)
            {
                _pressedBuyButtonId = (canAfford && !isOwned) ? buttonId : -1;
                e.Use();
                return false;
            }

            if (e.type == EventType.MouseUp && e.button == 0 && _pressedBuyButtonId == buttonId)
            {
                _pressedBuyButtonId = -1;
                e.Use();
                return hover && canAfford && !isOwned;
            }

            return false;
        }

        private void DrawDamageFlashVignette()
        {
            float alpha = Mathf.Clamp01(_damageFlashTimer / 0.35f) * 0.45f;
            Color flashCol = new Color(0.9f, 0.1f, 0.1f, alpha);

            float borderThick = 24f;
            // Top border
            DrawSolidRect(new Rect(0, 0, Screen.width, borderThick), flashCol);
            // Bottom border
            DrawSolidRect(new Rect(0, Screen.height - borderThick, Screen.width, borderThick), flashCol);
            // Left border
            DrawSolidRect(new Rect(0, 0, borderThick, Screen.height), flashCol);
            // Right border
            DrawSolidRect(new Rect(Screen.width - borderThick, 0, borderThick, Screen.height), flashCol);
        }

        private void DrawWeaponSlotsWidget()
        {
            if (FPSWeaponManager.Instance == null) return;

            FPSWeaponManager wm = FPSWeaponManager.Instance;
            float slotW = 54f;
            float slotH = 22f;
            float spacing = 6f;

            // Jika membawa C4 (T side), tampilkan 5 slot; untuk CT default 4 slot
            bool showC4 = wm.HasC4;
            bool isSniperPrimary = wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Sniper;
            int count = showC4 ? 5 : 4;
            float totalW = (slotW * count) + (spacing * (count - 1));
            float startX = Screen.width - totalW - 30f;
            float startY = Screen.height - 64f - 30f - slotH - 8f;

            string[] slotLabels = showC4
                ? (isSniperPrimary ? _slotLabels5Awp : _slotLabels5Rifle)
                : (isSniperPrimary ? _slotLabels4Awp : _slotLabels4Rifle);

            WeaponSlot[] slots = showC4 ? _slots5 : _slots4;

            for (int i = 0; i < count; i++)
            {
                bool isActive = wm.ActiveSlot == slots[i];
                float x = startX + i * (slotW + spacing);
                Rect slotRect = new Rect(x, startY, slotW, slotH);

                bool isOutOfGrenades = (slots[i] == WeaponSlot.Grenade && wm.FragGrenades <= 0);

                Color bgColor = isActive ? new Color(0.12f, 0.22f, 0.28f, 0.95f) : new Color(0.06f, 0.07f, 0.09f, 0.75f);
                Color borderColor = isActive ? new Color(0.0f, 0.95f, 1.0f, 0.9f) : new Color(0.25f, 0.3f, 0.35f, 0.45f);
                Color txtColor = isActive ? Color.white : new Color(0.6f, 0.65f, 0.7f, 0.8f);

                if (isOutOfGrenades && !isActive)
                {
                    txtColor = new Color(0.38f, 0.42f, 0.45f, 0.5f);
                    borderColor = new Color(0.18f, 0.2f, 0.22f, 0.35f);
                }

                DrawSolidRect(slotRect, bgColor);
                DrawBorder(slotRect, borderColor, isActive ? 1.5f : 1.0f);

                _hudTitleCenterStyle.normal.textColor = txtColor;
                GUI.Label(slotRect, slotLabels[i], _hudTitleCenterStyle);
            }
        }

        private void DrawAmmoWidget()
        {
            FPSWeaponManager wm = FPSWeaponManager.Instance;
            if (wm != null)
            {
                if (wm.ActiveSlot == WeaponSlot.Melee)
                {
                    float kw = 240f;
                    float kh = 64f;
                    float kx = Screen.width - kw - 30f;
                    float ky = Screen.height - kh - 30f;

                    DrawSolidRect(new Rect(kx, ky, kw, kh), new Color(0.08f, 0.09f, 0.11f, 0.85f));
                    DrawBorder(new Rect(kx, ky, kw, kh), new Color(0.2f, 0.8f, 1.0f, 0.6f), 1f);
                    DrawSolidRect(new Rect(kx + kw - 4f, ky, 4f, kh), new Color(0.2f, 0.85f, 1.0f, 1f));

                    _hudTitleStyle.normal.textColor = new Color(0.3f, 0.85f, 1.0f);
                    GUI.Label(new Rect(kx + 14f, ky + 8f, 180f, 20f), "COMBAT TACTICAL KNIFE", _hudTitleStyle);

                    _hudBigNumStyle.normal.textColor = Color.white;
                    GUI.Label(new Rect(kx + 14f, ky + 24f, 85f, 34f), "MELEE", _hudBigNumStyle);

                    _hudSubStyle.normal.textColor = new Color(0.75f, 0.85f, 0.95f);
                    GUI.Label(new Rect(kx + 104f, ky + 33f, 130f, 24f), "[LMB] SLASH / [RMB] STAB", _hudSubStyle);
                    return;
                }

                if (wm.ActiveSlot == WeaponSlot.Grenade)
                {
                    float gw = 240f;
                    float gh = 64f;
                    float gx = Screen.width - gw - 30f;
                    float gy = Screen.height - gh - 30f;

                    DrawSolidRect(new Rect(gx, gy, gw, gh), new Color(0.08f, 0.09f, 0.11f, 0.85f));
                    DrawBorder(new Rect(gx, gy, gw, gh), new Color(0.95f, 0.65f, 0.15f, 0.6f), 1f);
                    DrawSolidRect(new Rect(gx + gw - 4f, gy, 4f, gh), new Color(0.95f, 0.65f, 0.15f, 1f));

                    _hudTitleStyle.normal.textColor = new Color(0.95f, 0.75f, 0.2f);
                    GUI.Label(new Rect(gx + 14f, gy + 8f, 180f, 20f), "TACTICAL FRAG GRENADE", _hudTitleStyle);

                    int nades = wm.FragGrenades;
                    _hudBigNumStyle.normal.textColor = nades > 0 ? Color.white : new Color(1f, 0.3f, 0.3f);
                    GUI.Label(new Rect(gx + 14f, gy + 24f, 40f, 34f), GetIntString(nades), _hudBigNumStyle);

                    _hudSubStyle.normal.textColor = new Color(0.6f, 0.65f, 0.7f);
                    GUI.Label(new Rect(gx + 54f, gy + 33f, 40f, 24f), "/ 1", _hudSubStyle);

                    _hudSubStyle.normal.textColor = nades > 0 ? new Color(0.85f, 0.85f, 0.85f) : new Color(1f, 0.35f, 0.35f);
                    GUI.Label(new Rect(gx + 95f, gy + 33f, 135f, 24f), nades > 0 ? "[LMB/RMB] THROW" : "OUT OF GRENADES", _hudSubStyle);
                    return;
                }

                if (wm.ActiveSlot == WeaponSlot.C4)
                {
                    float cw = 240f;
                    float ch = 64f;
                    float cx = Screen.width - cw - 30f;
                    float cy = Screen.height - ch - 30f;

                    DrawSolidRect(new Rect(cx, cy, cw, ch), new Color(0.08f, 0.09f, 0.11f, 0.85f));
                    DrawBorder(new Rect(cx, cy, cw, ch), new Color(1.0f, 0.3f, 0.25f, 0.6f), 1f);
                    DrawSolidRect(new Rect(cx + cw - 4f, cy, 4f, ch), new Color(1.0f, 0.25f, 0.25f, 1f));

                    _hudTitleStyle.normal.textColor = new Color(1.0f, 0.35f, 0.35f);
                    GUI.Label(new Rect(cx + 14f, cy + 8f, 180f, 20f), "C4 EXPLOSIVE DYNAMITE", _hudTitleStyle);

                    _hudBigNumStyle.normal.textColor = Color.white;
                    GUI.Label(new Rect(cx + 14f, cy + 24f, 40f, 34f), "1", _hudBigNumStyle);

                    _hudSubStyle.normal.textColor = new Color(1.0f, 0.75f, 0.2f);
                    GUI.Label(new Rect(cx + 60f, cy + 33f, 170f, 24f), "HOLD [LMB] IN SITE", _hudSubStyle);
                    return;
                }
            }

            FPSWeapon curWeapon = (wm != null && wm.ActiveGun != null) ? wm.ActiveGun : weapon;
            if (curWeapon == null) return;

            float w = 240f;
            float h = 64f;
            float x = Screen.width - w - 30f;
            float y = Screen.height - h - 30f;

            // Background panel
            DrawSolidRect(new Rect(x, y, w, h), new Color(0.08f, 0.09f, 0.11f, 0.85f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.25f, 0.28f, 0.32f, 0.6f), 1f);

            // Right accent bar
            DrawSolidRect(new Rect(x + w - 4f, y, 4f, h), new Color(0.25f, 0.65f, 1f, 1f));

            // Weapon Name (cached uppercase)
            if (curWeapon.WeaponName != _cachedWeaponNameSource)
            {
                _cachedWeaponNameSource = curWeapon.WeaponName;
                _cachedWeaponNameUpper = string.IsNullOrEmpty(curWeapon.WeaponName) ? "" : curWeapon.WeaponName.ToUpper();
            }
            _hudTitleStyle.normal.textColor = new Color(0.7f, 0.75f, 0.8f);
            GUI.Label(new Rect(x + 14f, y + 8f, 180f, 20f), _cachedWeaponNameUpper, _hudTitleStyle);

            if (curWeapon.IsReloading)
            {
                // Reload Status & Progress Fill
                _hudTitleStyle.normal.textColor = new Color(1f, 0.8f, 0.2f);
                GUI.Label(new Rect(x + 14f, y + 26f, 120f, 20f), "RELOADING", _hudTitleStyle);

                float barX = x + 14f;
                float barY = y + 46f;
                float barW = 180f;
                float barH = 6f;

                DrawSolidRect(new Rect(barX, barY, barW, barH), new Color(0.2f, 0.22f, 0.26f, 1f));
                DrawSolidRect(new Rect(barX, barY, barW * curWeapon.ReloadProgress, barH), new Color(1f, 0.8f, 0.2f, 1f));
            }
            else if (curWeapon.IsBoltCycling)
            {
                // Bolt-Action Cycling Status
                _hudTitleStyle.normal.textColor = new Color(0.95f, 0.65f, 0.2f);
                GUI.Label(new Rect(x + 14f, y + 26f, 160f, 20f), "CYCLING BOLT...", _hudTitleStyle);
            }
            else
            {
                // Low-ammo warning dinamis mengikuti ukuran magazin (<= 25% mag, min 1)
                int lowAmmoThreshold = Mathf.Max(1, Mathf.CeilToInt(curWeapon.MagazineSize * 0.25f));
                bool isLowAmmo = curWeapon.CurrentAmmo <= lowAmmoThreshold;
                Color ammoColor = isLowAmmo ? new Color(1f, 0.3f, 0.3f) : Color.white;

                if (isLowAmmo && Mathf.PingPong(Time.time * 4f, 1f) > 0.5f)
                {
                    ammoColor = new Color(1f, 0.7f, 0.7f);
                }

                _hudBigNumStyle.normal.textColor = ammoColor;
                GUI.Label(new Rect(x + 14f, y + 24f, 60f, 34f), GetIntString(curWeapon.CurrentAmmo), _hudBigNumStyle);

                // Reserve Ammo
                if (curWeapon.ReserveAmmo != _cachedReserveAmmoValue)
                {
                    _cachedReserveAmmoValue = curWeapon.ReserveAmmo;
                    _cachedReserveAmmoText = $"/ {curWeapon.ReserveAmmo}";
                }
                _hudSubStyle.normal.textColor = new Color(0.6f, 0.65f, 0.7f);
                GUI.Label(new Rect(x + 76f, y + 33f, 70f, 24f), _cachedReserveAmmoText, _hudSubStyle);

                // Low Ammo Prompt
                if (isLowAmmo && curWeapon.CurrentAmmo > 0)
                {
                    _hudSubStyle.normal.textColor = new Color(1f, 0.35f, 0.35f);
                    GUI.Label(new Rect(x + 140f, y + 33f, 85f, 24f), "RELOAD [R]", _hudSubStyle);
                }
                else if (curWeapon.CurrentAmmo == 0)
                {
                    _hudSubStyle.normal.textColor = new Color(1f, 0.25f, 0.25f);
                    GUI.Label(new Rect(x + 140f, y + 33f, 85f, 24f), "EMPTY [R]", _hudSubStyle);
                }
            }
        }

        private void DrawBombDefusalWidget()
        {
            if (PlantedC4.ActiveC4 == null)
            {
                // Referensi statik dari EnemyHumanoidAI (tanpa GameObject.Find) & jarak ter-cache di Update()
                if (_isNearDroppedC4)
                {
                    float pw = 300f;
                    float ph = 28f;
                    float px = (Screen.width - pw) * 0.5f;
                    float py = Screen.height * 0.65f;

                    DrawSolidRect(new Rect(px, py, pw, ph), new Color(0.15f, 0.05f, 0.05f, 0.85f));
                    DrawBorder(new Rect(px, py, pw, ph), new Color(1.0f, 0.3f, 0.3f, 0.8f), 1.0f);

                    _hudTitleCenterStyle.normal.textColor = new Color(1.0f, 0.4f, 0.4f);
                    GUI.Label(new Rect(px, py, pw, ph), "[!] BOMB DROPPED - GUARD THE C4", _hudTitleCenterStyle);
                }
                return;
            }

            PlantedC4 c4 = PlantedC4.ActiveC4;

            if (c4.IsBeingDefused)
            {
                // Banner Progress Defuse di tengah layar
                float bw = 320f;
                float bh = 54f;
                float bx = (Screen.width - bw) * 0.5f;
                float by = Screen.height * 0.62f;

                DrawSolidRect(new Rect(bx, by, bw, bh), new Color(0.04f, 0.08f, 0.12f, 0.92f));
                DrawBorder(new Rect(bx, by, bw, bh), new Color(0.0f, 0.95f, 1.0f, 0.85f), 1.5f);

                _hudTitleStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
                float targetTime = c4.RequiredDefuseTime;
                float progressRatio = Mathf.Clamp01(c4.CurrentDefuseProgress / Mathf.Max(0.1f, targetTime));
                float timeLeft = Mathf.Max(0f, targetTime - c4.CurrentDefuseProgress);
                int tenths = Mathf.RoundToInt(timeLeft * 10f);
                if (tenths != _cachedDefuseTenths)
                {
                    _cachedDefuseTenths = tenths;
                    _cachedDefuseTimeText = $"{tenths * 0.1f:F1}s";
                }

                bool hasKit = (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.HasDefuseKit);
                string defuseLabel = hasKit ? "DEFUSING WITH KIT [E] ..." : "DEFUSING WITHOUT KIT [E] ...";

                GUI.Label(new Rect(bx + 14f, by + 6f, 230f, 18f), defuseLabel, _hudTitleStyle);
                _hudSubStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(bx + bw - 60f, by + 6f, 50f, 18f), _cachedDefuseTimeText, _hudSubStyle);

                // Progress Bar
                float barX = bx + 14f;
                float barY = by + 28f;
                float barW = bw - 28f;
                float barH = 14f;

                DrawSolidRect(new Rect(barX, barY, barW, barH), new Color(0.12f, 0.18f, 0.24f, 1f));
                DrawSolidRect(new Rect(barX, barY, barW * progressRatio, barH), new Color(0.0f, 0.95f, 1.0f, 1f));
            }
            else if (_plantedC4Distance <= 2.8f)
            {
                // Prompt Defuse jika pemain berada di dekat bom
                float pw = 240f;
                float ph = 32f;
                float px = (Screen.width - pw) * 0.5f;
                float py = Screen.height * 0.62f;

                DrawSolidRect(new Rect(px, py, pw, ph), new Color(0.06f, 0.08f, 0.1f, 0.88f));
                DrawBorder(new Rect(px, py, pw, ph), new Color(0.0f, 0.85f, 1.0f, 0.7f), 1.2f);

                _hudTitleCenterStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
                GUI.Label(new Rect(px, py, pw, ph), "[ HOLD E TO DEFUSE BOMB ]", _hudTitleCenterStyle);
            }
        }

        private void DrawEliminationBanner()
        {
            float alpha = Mathf.Clamp01(_bannerTimer / 0.5f);
            float w = 360f;
            float h = 42f;
            float x = (Screen.width - w) / 2f;

            // Posisikan di bawah Scoreboard (y=16..62) dan di bawah Banner FreezeTime jika aktif (y=74..124)
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            float y = (rm != null && rm.State == RoundState.FreezeTime) ? 132f : 74f;

            Color bgColor = new Color(0.08f, 0.09f, 0.12f, 0.9f * alpha);
            Color borderColor = _bannerIsHeadshot 
                ? new Color(1.0f, 0.25f, 0.25f, 0.9f * alpha) 
                : new Color(0.95f, 0.75f, 0.2f, 0.9f * alpha);

            DrawSolidRect(new Rect(x, y, w, h), bgColor);
            DrawBorder(new Rect(x, y, w, h), borderColor, 1.5f);

            _bannerStyle.normal.textColor = borderColor;
            GUI.Label(new Rect(x, y, w, h), _cachedBannerLabel, _bannerStyle);
        }

        private void DrawCrosshairAndHitmarker()
        {
            FPSWeapon curWeapon = (FPSWeaponManager.Instance != null && FPSWeaponManager.Instance.ActiveGun != null)
                ? FPSWeaponManager.Instance.ActiveGun
                : weapon;

            // Jika senjata adalah sniper dan sedang membidik teropong (scoped), gambar overlay khusus sniper
            if (curWeapon != null && curWeapon.IsScoped)
            {
                DrawSniperScopeOverlay(curWeapon);
                DrawHitmarker(Screen.width / 2f, Screen.height / 2f);
                return;
            }

            float totalSpread = _cachedCrosshairTotalSpread;
            float gap = _smoothCrosshairGap;
            float length = 10f;
            float thickness = 2f;

            float cx = _smoothCrosshairScreenPos.x;
            float cy = _smoothCrosshairScreenPos.y;

            Color curColor = totalSpread < 0.1f ? crosshairColor : (totalSpread < 0.5f ? Color.yellow : Color.red);
            GUI.color = curColor;

            // 4 lines
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy - gap - length, thickness, length), _pixelTex);
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy + gap, thickness, length), _pixelTex);
            GUI.DrawTexture(new Rect(cx - gap - length, cy - thickness / 2f, length, thickness), _pixelTex);
            GUI.DrawTexture(new Rect(cx + gap, cy - thickness / 2f, length, thickness), _pixelTex);

            // Center tiny dot
            float dotSize = 2f;
            GUI.DrawTexture(new Rect(cx - dotSize / 2f, cy - dotSize / 2f, dotSize, dotSize), _pixelTex);

            // Draw Hitmarker "X"
            DrawHitmarker(cx, cy);

            GUI.color = Color.white;
        }

        private void DrawHitmarker(float cx, float cy)
        {
            if (_hitmarkerTimer <= 0f) return;

            float alpha = Mathf.Clamp01(_hitmarkerTimer / 0.18f);
            Color hitColor = _hitmarkerIsHeadshot ? new Color(1f, 0.25f, 0.25f, alpha) : new Color(1f, 1f, 1f, alpha);
            GUI.color = hitColor;

            float hitGap = _hitmarkerIsHeadshot ? 7f : 5f;
            float hitLength = _hitmarkerIsHeadshot ? 9f : 6f;
            float thickness = 2.5f;

            Matrix4x4 matrixBackup = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));

            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy - hitGap - hitLength, thickness, hitLength), _pixelTex);
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy + hitGap, thickness, hitLength), _pixelTex);
            GUI.DrawTexture(new Rect(cx - hitGap - hitLength, cy - thickness / 2f, hitLength, thickness), _pixelTex);
            GUI.DrawTexture(new Rect(cx + hitGap, cy - thickness / 2f, hitLength, thickness), _pixelTex);

            GUI.matrix = matrixBackup;
        }

        private void EnsureScopeTexture()
        {
            if (_scopeApertureTexture != null) return;

            int size = 256;
            _scopeApertureTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _scopeApertureTexture.wrapMode = TextureWrapMode.Clamp;
            _scopeApertureTexture.filterMode = FilterMode.Bilinear;

            float center = size / 2f;
            float radius = (size / 2f) - 2f;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist < radius - 3f)
                    {
                        // Bagian dalam lensa teropong (transparan sempurna)
                        pixels[y * size + x] = new Color(0f, 0f, 0f, 0f);
                    }
                    else if (dist < radius)
                    {
                        // Pinggiran lingkaran lensa halus (anti-aliased rim)
                        float t = (dist - (radius - 3f)) / 3f;
                        pixels[y * size + x] = new Color(0.03f, 0.04f, 0.04f, t);
                    }
                    else
                    {
                        // Luar lingkaran lensa (hitam pekat)
                        pixels[y * size + x] = new Color(0.02f, 0.02f, 0.03f, 1f);
                    }
                }
            }

            _scopeApertureTexture.SetPixels(pixels);
            _scopeApertureTexture.Apply();
        }

        private void DrawSniperScopeOverlay(FPSWeapon sniper)
        {
            EnsureScopeTexture();

            float screenW = Screen.width;
            float screenH = Screen.height;
            float cx = screenW / 2f;
            float cy = screenH / 2f;

            // Ukuran diameter lensa lingkaran teropong (82% tinggi layar)
            float diameter = screenH * 0.82f;
            float radius = diameter / 2f;

            // 1. Gambar 4 panel penutup hitam di luar kotak lingkaran
            GUI.color = new Color(0.02f, 0.02f, 0.03f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, cx - radius, screenH), _pixelTex); // Kiri
            GUI.DrawTexture(new Rect(cx + radius, 0f, screenW - (cx + radius), screenH), _pixelTex); // Kanan
            GUI.DrawTexture(new Rect(cx - radius, 0f, diameter, cy - radius), _pixelTex); // Atas
            GUI.DrawTexture(new Rect(cx - radius, cy + radius, diameter, screenH - (cy + radius)), _pixelTex); // Bawah

            // 2. Gambar tekstur topeng aperture teropong (lingkaran tengah transparan)
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(cx - radius, cy - radius, diameter, diameter), _scopeApertureTexture);

            // Status gerak & jitter teropong dihitung di Update() agar OnGUI murni Repaint
            bool isMoving = _cachedScopeIsMoving;
            float jitter = _cachedScopeJitter;

            // 3. Gambar Garis Silang Crosshair Hitam Tipis Sniper ala CS2
            Color lineCol = isMoving ? new Color(0.12f, 0.12f, 0.12f, 0.75f) : new Color(0.04f, 0.04f, 0.04f, 0.95f);
            GUI.color = lineCol;

            float lineThickness = 1.5f;
            // Garis horizontal penuh melintasi lensa
            GUI.DrawTexture(new Rect(cx - radius, cy - lineThickness / 2f + jitter, diameter, lineThickness), _pixelTex);
            // Garis vertikal penuh melintasi lensa
            GUI.DrawTexture(new Rect(cx - lineThickness / 2f + jitter, cy - radius, lineThickness, diameter), _pixelTex);

            // Titik tengah bidik (Center Dot 2px)
            GUI.color = isMoving ? Color.red : Color.black;
            GUI.DrawTexture(new Rect(cx - 1.5f + jitter, cy - 1.5f + jitter, 3f, 3f), _pixelTex);

            // 4. Mil-dot Hash Marks (Tanda batas jarak taktis)
            GUI.color = new Color(0.08f, 0.08f, 0.08f, 0.85f);
            float tickLen = 6f;
            for (int i = 0; i < _scopeTickRatios.Length; i++)
            {
                float d = radius * _scopeTickRatios[i];
                // Horizontal ticks
                GUI.DrawTexture(new Rect(cx - d - 0.5f, cy - tickLen / 2f, 1f, tickLen), _pixelTex);
                GUI.DrawTexture(new Rect(cx + d - 0.5f, cy - tickLen / 2f, 1f, tickLen), _pixelTex);
                // Vertical ticks
                GUI.DrawTexture(new Rect(cx - tickLen / 2f, cy - d - 0.5f, tickLen, 1f), _pixelTex);
                GUI.DrawTexture(new Rect(cx - tickLen / 2f, cy + d - 0.5f, tickLen, 1f), _pixelTex);
            }

            // Pulihkan GUI.color ke putih sebelum menggambar teks telemetri agar tidak dikali warna gelap hash-mark
            GUI.color = Color.white;

            // 5. Telemetri Taktis di Dalam Teropong (Magnifikasi dinamis dari DefaultFov / activeFov)
            float actualMag = sniper.CurrentScopeMagnification;
            int magTenths = Mathf.RoundToInt(actualMag * 10f);
            if (sniper.CurrentScopeStage != _cachedScopeStage || magTenths != _cachedScopeMagTenths)
            {
                _cachedScopeStage = sniper.CurrentScopeStage;
                _cachedScopeMagTenths = magTenths;
                string stageTag = sniper.CurrentScopeStage == SniperScopeStage.Zoom2 ? "MAX" : "WIDE";
                _cachedScopeZoomText = $"MAG: {magTenths * 0.1f:F1}x [{stageTag}]";
            }

            GUI.Label(new Rect(cx - radius + 20f, cy - radius + 20f, 160f, 24f), _cachedScopeZoomText, _scopeInfoStyle);
            GUI.Label(new Rect(cx + radius - 150f, cy - radius + 20f, 140f, 24f), "CALIBER: .338 MAG", _scopeInfoStyle);

            if (isMoving)
            {
                _scopeStatusStyle.normal.textColor = new Color(1f, 0.25f, 0.25f, 0.9f);
                GUI.Label(new Rect(cx - 110f, cy + radius - 40f, 220f, 24f), "[MOVING - SPREAD ACTIVE]", _scopeStatusStyle);
            }
            else
            {
                _scopeStatusStyle.normal.textColor = new Color(0.3f, 0.9f, 0.3f, 0.75f);
                GUI.Label(new Rect(cx - 110f, cy + radius - 40f, 220f, 24f), "PIN-POINT READY", _scopeStatusStyle);
            }

            GUI.color = Color.white;
        }

        private void DrawDebugTelemetry()
        {
            if (movementController == null) return;

            // Posisikan tepat di bawah Radar (uGUI atau legacy) agar tidak pernah tumpang tindih
            UIRootController uiRoot = UIRootController.Instance;
            bool hasUguiRadar = uiRoot != null && uiRoot.RadarView != null && uiRoot.RadarView.isActiveAndEnabled;
            Rect rRect = hasUguiRadar
                ? uiRoot.RadarView.GetScreenRect()
                : (_radar != null ? _radar.RadarScreenRect : new Rect(22f, 22f, 150f, 150f));
            float boxX = rRect.x;
            float boxY = rRect.yMax + 14f;
            float boxW = 280f;
            float boxH = 152f;

            Rect boxRect = new Rect(boxX, boxY, boxW, boxH);
            DrawSolidRect(boxRect, new Color(0.05f, 0.05f, 0.07f, 0.88f));
            DrawBorder(boxRect, new Color(0.3f, 0.35f, 0.4f, 0.8f), 1f);

            float lx = boxX + 12f;
            float ly = boxY + 10f;
            float lw = boxW - 24f;

            _hudTitleStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f);
            GUI.Label(new Rect(lx, ly, lw, 18f), "PHYSICS TELEMETRY [F3 to Hide]", _hudTitleStyle);
            ly += 24f;

            int speedHundredths = Mathf.RoundToInt(movementController.CurrentHorizontalSpeed * 100f);
            int maxSpeedTenths = Mathf.RoundToInt(movementController.TargetMaxSpeed * 10f);
            if (speedHundredths != _cachedTelSpeedHundredths || maxSpeedTenths != _cachedTelMaxSpeedTenths)
            {
                _cachedTelSpeedHundredths = speedHundredths;
                _cachedTelMaxSpeedTenths = maxSpeedTenths;
                _cachedTelSpeedText = $"Speed: {speedHundredths * 0.01f:F2} m/s (Max: {maxSpeedTenths * 0.1f:F1})";
            }
            GUI.Label(new Rect(lx, ly, lw, 18f), _cachedTelSpeedText, _debugStyle); ly += 20f;
            GUI.Label(new Rect(lx, ly, lw, 18f), movementController.IsGrounded ? "Grounded: YES" : "Grounded: NO", _debugStyle); ly += 20f;
            GUI.Label(new Rect(lx, ly, lw, 18f), movementController.IsCrouching ? "Crouching: YES" : "Crouching: NO", _debugStyle); ly += 20f;
            GUI.Label(new Rect(lx, ly, lw, 18f), movementController.IsWalking ? "Walking (Shift): YES" : "Walking (Shift): NO", _debugStyle); ly += 20f;

            int inaccHundredths = Mathf.RoundToInt(movementController.InaccuracyModifier * 100f);
            if (inaccHundredths != _cachedTelInaccHundredths)
            {
                _cachedTelInaccHundredths = inaccHundredths;
                _cachedTelInaccText = $"Inaccuracy Mod: {inaccHundredths * 0.01f:F2}x";
            }
            GUI.Label(new Rect(lx, ly, lw, 18f), _cachedTelInaccText, _debugStyle);
        }

        private float GetScoreboardRightEdge()
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            int targetWins = rm != null ? Mathf.Max(1, rm.TargetRoundWins) : 3;
            float panelWidth = Mathf.Max(380f, 332f + targetWins * 22f);
            return (Screen.width + panelWidth) * 0.5f;
        }

        private void DrawTacticalKillfeed()
        {
            if (_activeKillfeed.Count == 0) return;

            if (!_hsBadgeMeasured)
            {
                _measureContent.text = "[HS]";
                _cachedHsBadgeWidth = _hudTitleStyle.CalcSize(_measureContent).x + 2f;
                _hsBadgeMeasured = true;
            }

            const float h = 26f;
            const float margin = 20f;
            const float padX = 10f;
            const float gap = 6f;

            float maxCardW = 0f;
            for (int i = 0; i < _activeKillfeed.Count; i++)
            {
                KillfeedEntry entry = _activeKillfeed[i];
                if (!entry.SizesMeasured)
                {
                    _measureContent.text = entry.Attacker;
                    entry.AttackerWidth = _hudTitleStyle.CalcSize(_measureContent).x + 2f;
                    _measureContent.text = entry.WeaponTag;
                    entry.WeaponWidth = _hudTitleStyle.CalcSize(_measureContent).x + 2f;
                    _measureContent.text = entry.Victim;
                    entry.VictimWidth = _hudTitleStyle.CalcSize(_measureContent).x + 2f;

                    float hsBlock = entry.WasHeadshot ? (_cachedHsBadgeWidth + gap) : 0f;
                    entry.TotalWidth = padX + entry.AttackerWidth + gap + entry.WeaponWidth + gap + hsBlock + entry.VictimWidth + padX;
                    entry.SizesMeasured = true;
                }
                if (entry.TotalWidth > maxCardW) maxCardW = entry.TotalWidth;
            }

            // Jika layar sempit dan baris terlebar akan menyentuh Scoreboard tengah, turunkan killfeed ke bawahnya
            float scoreboardRight = GetScoreboardRightEdge();
            bool wouldOverlapScoreboard = (Screen.width - margin - maxCardW) < (scoreboardRight + 12f);
            float startY = wouldOverlapScoreboard ? 72f : 16f;

            for (int i = 0; i < _activeKillfeed.Count; i++)
            {
                KillfeedEntry entry = _activeKillfeed[i];
                float cardW = entry.TotalWidth;
                float y = startY + (i * 32f);

                // Slide-in animasi dari kanan
                float slideOffset = 0f;
                if (entry.SlideTimer > 0f)
                {
                    slideOffset = (entry.SlideTimer / 0.22f) * 60f;
                }
                float x = Screen.width - cardW - margin + slideOffset;

                // Alpha fade out saat sisa waktu < 0.6 detik
                float alpha = 1f;
                if (entry.RemainingTime < 0.6f)
                {
                    alpha = Mathf.Clamp01(entry.RemainingTime / 0.6f);
                }

                Rect cardRect = new Rect(x, y, cardW, h);

                // Solid dark background
                DrawSolidRect(cardRect, new Color(0.07f, 0.08f, 0.11f, 0.88f * alpha));
                DrawBorder(cardRect, new Color(0.22f, 0.25f, 0.30f, 0.65f * alpha), 1f);

                // Left accent bar
                DrawSolidRect(new Rect(x, y, 3.5f, h), new Color(0.25f, 0.85f, 0.95f, alpha));

                float cursorX = x + padX;

                // Attacker (CT (YOU))
                _hudTitleStyle.normal.textColor = new Color(0.35f, 0.90f, 0.98f, alpha);
                GUI.Label(new Rect(cursorX, y + 4f, entry.AttackerWidth, 18f), entry.Attacker, _hudTitleStyle);
                cursorX += entry.AttackerWidth + gap;

                // Weapon badge (dinamis lebar penuh agar nama panjang seperti AWP MAGNUM SNIPER tidak terpotong)
                _hudTitleStyle.normal.textColor = new Color(0.85f, 0.88f, 0.92f, 0.85f * alpha);
                GUI.Label(new Rect(cursorX, y + 4f, entry.WeaponWidth, 18f), entry.WeaponTag, _hudTitleStyle);
                cursorX += entry.WeaponWidth + gap;

                // Headshot badge jika headshot
                if (entry.WasHeadshot)
                {
                    _hudTitleStyle.normal.textColor = new Color(1.0f, 0.25f, 0.25f, alpha);
                    GUI.Label(new Rect(cursorX, y + 4f, _cachedHsBadgeWidth, 18f), "[HS]", _hudTitleStyle);
                    cursorX += _cachedHsBadgeWidth + gap;
                }

                // Victim
                _hudTitleStyle.normal.textColor = new Color(1.0f, 0.55f, 0.55f, alpha);
                GUI.Label(new Rect(cursorX, y + 4f, entry.VictimWidth, 18f), entry.Victim, _hudTitleStyle);
            }
        }

        private void DrawTopCenterScoreboard()
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            if (rm == null) return;

            int targetWins = Mathf.Max(1, rm.TargetRoundWins);
            float pipWidthTotal = targetWins * 11f;

            // Lebar panel dinamis beradaptasi simetris sesuai jumlah ronde kemenangan (FT3 / FT5 / FT9)
            float panelWidth = Mathf.Max(380f, 332f + targetWins * 22f);
            float panelHeight = 46f;
            float panelX = (Screen.width - panelWidth) * 0.5f;
            float panelY = 16f;

            // Background panel glassmorphic
            Rect panelRect = new Rect(panelX, panelY, panelWidth, panelHeight);
            DrawSolidRect(panelRect, new Color(0.04f, 0.06f, 0.09f, 0.88f));
            DrawBorder(panelRect, new Color(0.0f, 0.85f, 1.0f, 0.35f), 1.2f);

            // Garis pembatas bawah panel
            DrawSolidRect(new Rect(panelX, panelY + panelHeight - 2f, panelWidth, 2f), new Color(0.0f, 0.85f, 1.0f, 0.7f));

            // SISI KIRI: CT (YOU)
            float leftSectionX = panelX + 10f;
            _scoreboardTeamStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f, 1.0f);
            GUI.Label(new Rect(leftSectionX, panelY + 6f, 66f, 16f), "CT (YOU)", _scoreboardTeamStyle);

            _scoreboardScoreStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(leftSectionX + 66f, panelY + 8f, 24f, 26f), GetIntString(rm.PlayerScore), _scoreboardScoreStyle);

            // Kotak Pip Kemenangan Player Sesuai Target Match
            float pipX = leftSectionX + 96f;
            float pipY = panelY + 18f;
            for (int i = 0; i < targetWins; i++)
            {
                Rect pipRect = new Rect(pipX + i * 11f, pipY, 8f, 10f);
                if (i < rm.PlayerScore)
                {
                    DrawSolidRect(pipRect, new Color(0.0f, 0.95f, 1.0f, 1.0f));
                }
                else
                {
                    DrawSolidRect(pipRect, new Color(0.2f, 0.25f, 0.3f, 0.45f));
                    DrawBorder(pipRect, new Color(0.4f, 0.5f, 0.6f, 0.4f), 1.0f);
                }
            }

            // BAGIAN TENGAH: TIMER & RONDE
            float centerSectionW = 96f;
            float centerSectionX = panelX + (panelWidth - centerSectionW) * 0.5f;

            float timeSec = Mathf.Max(0f, rm.RemainingTime);
            Color timerColor = Color.white;
            bool isBombPlanted = PlantedC4.ActiveC4 != null;
            string currentSite = isBombPlanted ? PlantedC4.ActiveC4.SiteName : "";

            if (isBombPlanted)
            {
                int tenths = Mathf.RoundToInt(Mathf.Max(0f, PlantedC4.ActiveC4.RemainingTime) * 10f);
                if (!_cachedTimerWasBomb || tenths != _cachedTimerKey)
                {
                    _cachedTimerWasBomb = true;
                    _cachedTimerKey = tenths;
                    _cachedTimerText = $"{tenths * 0.1f:F1}s";
                }
                bool blink = Mathf.PingPong(Time.time * 6f, 1f) > 0.4f;
                timerColor = blink ? new Color(1.0f, 0.2f, 0.2f, 1.0f) : new Color(1.0f, 0.85f, 0.2f, 1.0f);
            }
            else if (rm.State == RoundState.FreezeTime)
            {
                timerColor = new Color(0.0f, 0.95f, 1.0f, 1.0f);
                int ceilSec = Mathf.CeilToInt(timeSec);
                if (_cachedTimerWasBomb || ceilSec != _cachedTimerKey)
                {
                    _cachedTimerWasBomb = false;
                    _cachedTimerKey = ceilSec;
                    _cachedTimerText = $"00:{ceilSec:00}";
                }
            }
            else
            {
                int floorSec = Mathf.FloorToInt(timeSec);
                if (_cachedTimerWasBomb || floorSec != _cachedTimerKey)
                {
                    _cachedTimerWasBomb = false;
                    _cachedTimerKey = floorSec;
                    int minutes = floorSec / 60;
                    int seconds = floorSec % 60;
                    _cachedTimerText = $"{minutes:00}:{seconds:00}";
                }
                if (timeSec <= 15f)
                {
                    timerColor = new Color(1.0f, 0.3f, 0.25f, 1.0f);
                }
            }

            if (rm.State != _cachedRoundState || rm.CurrentRound != _cachedRoundNumber || currentSite != _cachedRoundSiteName)
            {
                _cachedRoundState = rm.State;
                _cachedRoundNumber = rm.CurrentRound;
                _cachedRoundSiteName = currentSite;
                _cachedRoundLabel = isBombPlanted
                    ? $"BOMB {currentSite.ToUpper()}"
                    : (rm.State == RoundState.FreezeTime ? "PREPARATION" : $"ROUND {rm.CurrentRound}");
            }

            _scoreboardTimerStyle.normal.textColor = timerColor;
            GUI.Label(new Rect(centerSectionX, panelY + 4f, centerSectionW, 22f), _cachedTimerText, _scoreboardTimerStyle);

            _scoreboardSubStyle.normal.textColor = new Color(0.7f, 0.8f, 0.9f, 0.8f);
            GUI.Label(new Rect(centerSectionX, panelY + 26f, centerSectionW, 16f), _cachedRoundLabel, _scoreboardSubStyle);

            // SISI KANAN: T (BOTS)
            float rightSectionX = panelX + panelWidth - 10f;

            // Kotak Pip Kemenangan T (BOTS) Sesuai Target Match
            float rPipX = rightSectionX - 98f - pipWidthTotal;
            for (int i = 0; i < targetWins; i++)
            {
                Rect pipRect = new Rect(rPipX + i * 11f, pipY, 8f, 10f);
                if (i < rm.BotScore)
                {
                    DrawSolidRect(pipRect, new Color(1.0f, 0.3f, 0.25f, 1.0f));
                }
                else
                {
                    DrawSolidRect(pipRect, new Color(0.2f, 0.25f, 0.3f, 0.45f));
                    DrawBorder(pipRect, new Color(0.4f, 0.5f, 0.6f, 0.4f), 1.0f);
                }
            }

            // Skor T (BOTS)
            _scoreboardScoreStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(rightSectionX - 92f, panelY + 8f, 24f, 26f), GetIntString(rm.BotScore), _scoreboardScoreStyle);

            // Label T (BOTS)
            _scoreboardTeamStyle.normal.textColor = new Color(1.0f, 0.35f, 0.25f, 1.0f);
            GUI.Label(new Rect(rightSectionX - 66f, panelY + 6f, 66f, 16f), "T (BOTS)", _scoreboardTeamStyle);
        }

        private void EnsureScoreSummaryStrings(int playerScore, int botScore)
        {
            if (playerScore == _cachedLastScoreP && botScore == _cachedLastScoreB) return;
            _cachedLastScoreP = playerScore;
            _cachedLastScoreB = botScore;
            _cachedRoundEndScoreText = $"SCORE: CT (YOU) {playerScore} - {botScore} T (BOTS)";
            _cachedMatchFinalScoreText = $"FINAL SCORE: CT (YOU) {playerScore} - {botScore} T (BOTS)";
        }

        private void DrawRoundStateBanner()
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            if (rm == null) return;

            if (rm.State == RoundState.FreezeTime)
            {
                // Banner Persiapan 4 Detik
                float bannerW = 320f;
                float bannerH = 50f;
                float bannerX = (Screen.width - bannerW) * 0.5f;
                float bannerY = 74f;

                DrawSolidRect(new Rect(bannerX, bannerY, bannerW, bannerH), new Color(0.04f, 0.08f, 0.12f, 0.88f));
                DrawBorder(new Rect(bannerX, bannerY, bannerW, bannerH), new Color(0.0f, 0.85f, 1.0f, 0.6f), 1.2f);

                int sec = Mathf.CeilToInt(rm.RemainingTime);
                _roundBannerBigStyle.normal.textColor = new Color(0.0f, 0.95f, 1.0f, 1.0f);
                GUI.Label(new Rect(bannerX, bannerY + 6f, bannerW, 24f), $"ROUND {rm.CurrentRound} - PREPARE", _roundBannerBigStyle);

                _roundBannerSubStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(bannerX, bannerY + 28f, bannerW, 18f), $"COMBAT STARTS IN {sec} SECONDS", _roundBannerSubStyle);
            }
            else if (rm.State == RoundState.RoundEnd)
            {
                EnsureScoreSummaryStrings(rm.PlayerScore, rm.BotScore);

                // Banner Kemenangan / Kekalahan Ronde
                float bannerW = 440f;
                float bannerH = 58f;
                float bannerX = (Screen.width - bannerW) * 0.5f;
                float bannerY = Screen.height * 0.28f;

                bool playerWon = rm.DidPlayerWinLastRound;
                Color boxColor = playerWon ? new Color(0.02f, 0.12f, 0.08f, 0.92f) : new Color(0.14f, 0.03f, 0.03f, 0.92f);
                Color borderColor = playerWon ? new Color(0.0f, 0.95f, 0.6f, 0.85f) : new Color(1.0f, 0.25f, 0.25f, 0.85f);
                Color textColor = playerWon ? new Color(0.2f, 1.0f, 0.7f, 1.0f) : new Color(1.0f, 0.35f, 0.35f, 1.0f);

                DrawSolidRect(new Rect(bannerX, bannerY, bannerW, bannerH), boxColor);
                DrawBorder(new Rect(bannerX, bannerY, bannerW, bannerH), borderColor, 1.5f);

                _roundBannerBigStyle.normal.textColor = textColor;
                GUI.Label(new Rect(bannerX, bannerY + 8f, bannerW, 26f), rm.LastRoundWinnerMessage, _roundBannerBigStyle);

                _roundBannerSubStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(bannerX, bannerY + 34f, bannerW, 18f), _cachedRoundEndScoreText, _roundBannerSubStyle);
            }
            else if (rm.State == RoundState.MatchOver)
            {
                EnsureScoreSummaryStrings(rm.PlayerScore, rm.BotScore);

                // Banner Akhir Pertandingan
                float bannerW = 520f;
                float bannerH = 120f;
                float bannerX = (Screen.width - bannerW) * 0.5f;
                float bannerY = Screen.height * 0.35f;

                bool playerWonMatch = rm.PlayerScore >= rm.TargetRoundWins;
                Color boxColor = playerWonMatch ? new Color(0.02f, 0.12f, 0.10f, 0.95f) : new Color(0.16f, 0.04f, 0.04f, 0.95f);
                Color borderColor = playerWonMatch ? new Color(0.0f, 0.95f, 1.0f, 0.9f) : new Color(1.0f, 0.25f, 0.25f, 0.9f);
                Color titleColor = playerWonMatch ? new Color(0.0f, 0.95f, 1.0f, 1.0f) : new Color(1.0f, 0.3f, 0.3f, 1.0f);

                DrawSolidRect(new Rect(bannerX, bannerY, bannerW, bannerH), boxColor);
                DrawBorder(new Rect(bannerX, bannerY, bannerW, bannerH), borderColor, 2.0f);

                _roundBannerBigStyle.normal.textColor = titleColor;
                string title = playerWonMatch ? "MATCH VICTORY" : "MATCH DEFEATED";
                GUI.Label(new Rect(bannerX, bannerY + 14f, bannerW, 34f), title, _roundBannerBigStyle);

                _roundBannerSubStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(bannerX, bannerY + 54f, bannerW, 20f), _cachedMatchFinalScoreText, _roundBannerSubStyle);

                _roundBannerSubStyle.normal.textColor = new Color(0.0f, 0.85f, 1.0f, 0.9f);
                GUI.Label(new Rect(bannerX, bannerY + 82f, bannerW, 20f), "[ PRESS SPACE OR CLICK TO RESTART MATCH ]", _roundBannerSubStyle);
            }
        }

        #endregion

        #region Helper Drawing & Audio Generation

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
            // Top
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), _pixelTex);
            // Bottom
            GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height - thickness, rect.width, thickness), _pixelTex);
            // Left
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), _pixelTex);
            // Right
            GUI.DrawTexture(new Rect(rect.x + rect.width - thickness, rect.y, thickness, rect.height), _pixelTex);
            GUI.color = old;
        }

        private void DrawOutlineText(Rect rect, string text, GUIStyle style, Color textColor, Color outlineColor, float offset)
        {
            style.normal.textColor = outlineColor;
            GUI.Label(new Rect(rect.x - offset, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x + offset, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y - offset, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y + offset, rect.width, rect.height), text, style);

            style.normal.textColor = textColor;
            GUI.Label(rect, text, style);
        }

        private static void EnsureIntStringCache()
        {
            if (_intStrings != null) return;
            _intStrings = new string[151];
            for (int i = 0; i < _intStrings.Length; i++)
            {
                _intStrings[i] = i.ToString();
            }
        }

        private static string GetIntString(int value)
        {
            if (_intStrings != null && value >= 0 && value < _intStrings.Length)
            {
                return _intStrings[value];
            }
            return value.ToString();
        }

        private void InitStyles()
        {
            if (_stylesInitialized && _hudTitleStyle != null && _cashStyle != null && _roundBannerSubStyle != null) return;

            _hudTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _hudTitleCenterStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _hudBigNumStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _hudSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft
            };

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.black }
            };

            _cashStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.25f, 0.95f, 0.45f) }
            };

            _buyHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.7f, 0.75f, 0.8f) }
            };

            _buyTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                normal = { textColor = Color.white }
            };

            _buyInfoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                wordWrap = false,
                normal = { textColor = new Color(0.25f, 0.95f, 0.45f) }
            };

            _buyFooterStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.6f, 0.65f, 0.7f) }
            };

            _buyCatStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.25f, 0.75f, 0.95f) }
            };

            _buyItemNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _buyItemPriceStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };

            _buyItemDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(0.6f, 0.65f, 0.72f) }
            };

            _scopeInfoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.2f, 0.75f, 0.9f, 0.8f) }
            };

            _scopeStatusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _damageTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter
            };

            _bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _debugStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = new Color(0.85f, 0.88f, 0.92f) }
            };

            _scoreboardTimerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _scoreboardTeamStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _scoreboardScoreStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _scoreboardSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };

            _roundBannerBigStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _roundBannerSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            _stylesInitialized = true;
        }

        private void GenerateKillChimeAudio()
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.RoundToInt(sampleRate * 0.16f);
            float[] data = new float[sampleCount];

            for (int s = 0; s < sampleCount; s++)
            {
                float t = (float)s / sampleRate;
                float decay = Mathf.Exp(-24f * t);

                // Two-tone bell ping (660Hz harmonic)
                float tone1 = Mathf.Sin(2f * Mathf.PI * 660f * t);
                float tone2 = Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.4f;
                float fadeOut = Mathf.Clamp01((sampleCount - s) / 200f);

                data[s] = (tone1 + tone2) * decay * fadeOut * 0.5f;
            }

            _procKillChime = AudioClip.Create("Procedural_KillChime", sampleCount, 1, sampleRate, false);
            _procKillChime.SetData(data, 0);
        }

        private void GenerateHitAudio()
        {
            const int sampleRate = 44100;

            // 1. Procedural Headshot Ping (2200Hz metallic bell ping)
            int hsCount = Mathf.RoundToInt(sampleRate * 0.12f);
            float[] hsData = new float[hsCount];
            for (int s = 0; s < hsCount; s++)
            {
                float t = (float)s / sampleRate;
                float decay = Mathf.Exp(-32f * t);
                float tone1 = Mathf.Sin(2f * Mathf.PI * 2200f * t);
                float tone2 = Mathf.Sin(2f * Mathf.PI * 4400f * t) * 0.35f;
                hsData[s] = (tone1 + tone2) * decay * 0.45f;
            }
            _procHeadshotClip = AudioClip.Create("Procedural_HeadshotPing", hsCount, 1, sampleRate, false);
            _procHeadshotClip.SetData(hsData, 0);

            // 2. Procedural Bodyshot Thud (160Hz punchy flesh thud)
            int bsCount = Mathf.RoundToInt(sampleRate * 0.08f);
            float[] bsData = new float[bsCount];
            for (int s = 0; s < bsCount; s++)
            {
                float t = (float)s / sampleRate;
                float decay = Mathf.Exp(-45f * t);
                float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 60f, t * 15f) * t);
                float noise = (Random.value * 2f - 1f) * 0.25f;
                bsData[s] = (tone * 0.7f + noise) * decay * 0.45f;
            }
            _procBodyshotClip = AudioClip.Create("Procedural_BodyshotThud", bsCount, 1, sampleRate, false);
            _procBodyshotClip.SetData(bsData, 0);
        }

        #endregion
    }
}
