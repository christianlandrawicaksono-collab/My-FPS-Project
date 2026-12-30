using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FPSFramework.Combat;

namespace FPSFramework.Player
{
    /// <summary>
    /// Tingkat perbesaran teropong sniper taktis (AWP / Recon).
    /// </summary>
    public enum SniperScopeStage
    {
        Unscoped = 0,
        Zoom1 = 1,
        Zoom2 = 2
    }

    /// <summary>
    /// Sistem Penembakan Senjata FPS bernuansa Tactical Shooter (CS / Valorant).
    /// Mengintegrasikan:
    /// 1. Hitscan Raycast presisi tinggi.
    /// 2. Inakurasi dinamis berbasis pergerakan (IFPSMovementState).
    /// 3. Recoil spread & Viewmodel Kickback fisik.
    /// 4. Audio Feedback (Shoot, Reload, 3D Bullet Impact, Headshot, Bodyshot).
    /// 5. Visual Tracer Peluru.
    /// 6. VFX Muzzle Flash (Dynamic Light + Flash Quad).
    /// 7. VFX Impact Sparks (Percikan api pantulan di dinding/lantai).
    /// 8. VFX Bullet Hole Decal (Bekas lubang peluru bertekstur hangus di permukaan).
    /// 9. VFX Casing Ejection (Selongsong peluru terlempar dengan fisika).
    /// 10. Combat Hitbox Integration (Headshot vs Bodyshot damage).
    /// </summary>
    public class FPSWeapon : MonoBehaviour
    {
        [Header("Referensi Komponen")]
        [Tooltip("Kamera utama player. Jika kosong, akan mencari Camera.main.")]
        [SerializeField] private Camera playerCamera;

        [Tooltip("Transform moncong senjata tempat keluarnya peluru/tracer. Jika kosong, otomatis mendeteksi child 'SMG_K_Barrel'.")]
        [SerializeField] private Transform muzzleTransform;

        [Tooltip("Transform lubang selongsong keluar. Jika kosong, otomatis mendeteksi child 'SMG_K_Ejection Port'.")]
        [SerializeField] private Transform ejectionPortTransform;

        [Header("Combat & Damage Stats (SMG_K)")]
        [Tooltip("Damage dasar untuk tembakan badan.")]
        [SerializeField] private float baseDamage = 26f;

        [Tooltip("Jeda antar tembakan dalam detik (0.1s = 600 RPM).")]
        [SerializeField] private float fireRate = 0.1f;

        [Tooltip("Jarak maksimal peluru (meter).")]
        [SerializeField] private float range = 100f;

        [Tooltip("Kapasitas peluru satu magasin.")]
        [SerializeField] private int magazineSize = 30;

        [Tooltip("Waktu durasi reload dalam detik.")]
        [SerializeField] private float reloadDuration = 2.0f;

        [Header("Tactical Accuracy & Spread (CS / Valorant)")]
        [Tooltip("Inakurasi dasar saat berdiri diam (0 = laser pin-point).")]
        [SerializeField] private float baseSpread = 0.003f;

        [Tooltip("Inakurasi saat menembak terus menerus (spray bloom).")]
        [SerializeField] private float maxSpraySpread = 0.075f;

        [Tooltip("Pertambahan spread setiap 1 peluru ditembakkan.")]
        [SerializeField] private float sprayIncreasePerShot = 0.009f;

        [Tooltip("Kecepatan spread kembali stabil setelah berhenti menembak.")]
        [SerializeField] private float sprayRecoverySpeed = 7.5f;

        [Tooltip("Pengali inakurasi gerakan dari IFPSMovementState.")]
        [SerializeField] private float movementInaccuracyMultiplier = 0.07f;

        [Header("Tactical Camera Recoil & Spray Pattern")]
        [Tooltip("Hentakan sudut pitch kamera ke atas per peluru (derajat).")]
        [SerializeField] private float cameraPitchKick = 2.1f;

        [Tooltip("Goyangan sudut yaw kamera (kiri/kanan) per peluru (derajat).")]
        [SerializeField] private float cameraYawKick = 0.75f;

        [Tooltip("Waktu henti menembak agar recoil kembali ke peluru pertama (detik).")]
        [SerializeField] private float recoilResetDelay = 0.35f;

        [Header("Viewmodel Recoil Animation")]
        [Tooltip("Dorongan mundur senjata ke belakang saat menembak.")]
        [SerializeField] private float kickbackDistance = 0.065f;

        [Tooltip("Sentakan ke atas saat menembak.")]
        [SerializeField] private float kickbackUp = 0.028f;

        [Tooltip("Kecepatan posisi senjata kembali semula.")]
        [SerializeField] private float kickbackReturnSpeed = 18f;

        [Header("Audio SFX")]
        [SerializeField] private AudioClip shootSound;
        [Tooltip("Variasi suara tembakan acak agar tidak monoton.")]
        [SerializeField] private AudioClip[] shootSoundVariations;
        [SerializeField] private AudioClip reloadSound;
        [Tooltip("Suara saat senjata di-draw / di-equip.")]
        [SerializeField] private AudioClip equipSound;
        [SerializeField] private AudioClip bulletImpactSound;
        [Tooltip("Suara headshot khas (DING/helm pecah).")]
        [SerializeField] private AudioClip headshotSound;
        [Tooltip("Suara benturan peluru pada badan/target.")]
        [SerializeField] private AudioClip fleshHitSound;

        [Header("Sniper & Telescopic Scope System (AWP)")]
        [Tooltip("Apakah senjata ini adalah Sniper berteropong (AWP / Recon)?")]
        [SerializeField] private bool isSniper = false;

        [Tooltip("Apakah senjata memiliki mekanisme kokang manual bolt-action (tembak per peluru)?")]
        [SerializeField] private bool isBoltAction = false;

        [Tooltip("FOV kamera pada zoom tahap 1 (sekitar 40 derajat).")]
        [SerializeField] private float scopeZoomFov1 = 40f;

        [Tooltip("FOV kamera pada zoom tahap 2 (sekitar 15 derajat).")]
        [SerializeField] private float scopeZoomFov2 = 15f;

        [Tooltip("Inakurasi besar saat menembak tanpa membidik (noscope spread).")]
        [SerializeField] private float noscopeInaccuracy = 0.16f;

        [Tooltip("Inakurasi saat membidik teropong sambil bergerak/lari.")]
        [SerializeField] private float scopedMoveInaccuracy = 0.08f;

        [Tooltip("Durasi animasi siklus kokang bolt-action (detik).")]
        [SerializeField] private float boltCycleDuration = 1.45f;

        [Tooltip("Audio klik saat membuka/mengganti perbesaran teropong.")]
        [SerializeField] private AudioClip scopeInSound;

        [Tooltip("Audio kokang tuas bolt setelah menembak.")]
        [SerializeField] private AudioClip boltCycleSound;

        public bool IsSniper => isSniper;
        public bool IsBoltAction => isBoltAction;
        public SniperScopeStage CurrentScopeStage { get; private set; } = SniperScopeStage.Unscoped;
        public bool IsScoped => isSniper && CurrentScopeStage != SniperScopeStage.Unscoped;
        public bool IsBoltCycling { get; private set; } = false;

        public static event System.Action<SniperScopeStage> OnSniperScopeChanged;

        private float _defaultFov = 75f;
        private Coroutine _boltRoutine;
        private Renderer[] _cachedWeaponRenderers;
        public float EquipSlideOffsetY { get; set; } = 0f;
        public float DefaultFov => _defaultFov;
        public float ScopeZoomFov1 => scopeZoomFov1;
        public float ScopeZoomFov2 => scopeZoomFov2;
        public float ActiveScopeFov => CurrentScopeStage == SniperScopeStage.Zoom2
            ? scopeZoomFov2
            : (CurrentScopeStage == SniperScopeStage.Zoom1 ? scopeZoomFov1 : _defaultFov);
        public float CurrentScopeMagnification => IsScoped ? (_defaultFov / Mathf.Max(1f, ActiveScopeFov)) : 1f;

        public AudioClip ShootSound => shootSound;
        public AudioClip ReloadSound => reloadSound;
        public AudioClip EquipSound => equipSound;
        public AudioClip BulletImpactSound => bulletImpactSound;
        public AudioClip HeadshotSound => headshotSound;
        public AudioClip FleshHitSound => fleshHitSound;

        /// <summary>
        /// Event yang dipanggil saat tembakan mengenai target damageable (bool isHeadshot).
        /// </summary>
        public event System.Action<bool> OnTargetHitEvent;

        /// <summary>
        /// Event yang dipanggil saat tembakan memberikan damage (damage, isHeadshot, hitPoint).
        /// </summary>
        public event System.Action<float, bool, Vector3> OnDamageDealtEvent;

        /// <summary>
        /// Event static global saat peluru mengenai target (bool isHeadshot).
        /// </summary>
        public static event System.Action<bool> OnAnyTargetHit;

        /// <summary>
        /// Event static global saat peluru memberikan damage (damage, isHeadshot, hitPoint).
        /// </summary>
        public static event System.Action<float, bool, Vector3> OnAnyDamageDealt;

        /// <summary>
        /// Memicu event feedback hitmarker dan floating damage global (dapat dipanggil oleh senjata melee / pisau).
        /// </summary>
        public static void TriggerGlobalDamageFeedback(float damage, bool isHeadshot, Vector3 hitPoint)
        {
            OnAnyTargetHit?.Invoke(isHeadshot);
            OnAnyDamageDealt?.Invoke(damage, isHeadshot, hitPoint);
        }

        [Header("Tactical HUD & Inventory Info")]
        [SerializeField] private string weaponName = "SMG-K TACTICAL";
        [SerializeField] private int maxReserveAmmo = 90;

        [Header("Visual Effects - Tracer")]
        [Tooltip("Material untuk garis tracer peluru.")]
        [SerializeField] private Material tracerMaterial;
        [SerializeField] private float tracerDuration = 0.04f;

        [Header("Visual Effects - Muzzle Flash")]
        [SerializeField] private bool enableMuzzleFlash = true;
        [SerializeField] private Color muzzleFlashColor = new Color(1f, 0.75f, 0.25f);
        [SerializeField] private float muzzleFlashRange = 4.0f;

        [Header("Visual Effects - Casing Ejection")]
        [Tooltip("Prefab selongsong peluru (opsional, misal Bullet_SMG_A). Jika kosong, menggunakan procedural casing.")]
        [SerializeField] private GameObject casingPrefab;
        [SerializeField] private bool enableCasingEjection = true;
        [Tooltip("Berapa detik selongsong bertahan di lantai sebelum hilang.")]
        [SerializeField] private float casingLifetime = 5.0f;

        [Header("Visual Effects - Bullet Holes & Sparks")]
        [SerializeField] private bool enableBulletHoles = true;
        [SerializeField] private bool enableImpactSparks = true;

        // Runtime State
        public string WeaponName => weaponName;
        public int MagazineSize => magazineSize;
        public int CurrentAmmo { get; private set; }
        public int ReserveAmmo { get; private set; }
        public bool IsReloading { get; private set; }
        public float ReloadProgress => IsReloading && reloadDuration > 0f ? Mathf.Clamp01(_reloadTimer / reloadDuration) : 0f;
        public float CurrentSpread { get; private set; }
        public int BurstBulletIndex { get; private set; }
        public Vector2 CurrentSprayOffset { get; private set; }
        public bool FiringLocked { get; set; } = false;

        private float _reloadTimer;
        private Coroutine _reloadRoutine;

        // Pola Semprotan Taktikal SMG_K (30 Peluru) - Kurva Tajam & Menantang
        private static readonly Vector2[] SprayPattern = new Vector2[]
        {
            new Vector2(0.000f, 0.000f), // Peluru 1: 100% pin-point (reward tap-fire)
            new Vector2(0.001f, 0.012f), // Peluru 2: Mulai naik vertikal
            new Vector2(0.002f, 0.025f), // Peluru 3: Vertikal menanjak
            new Vector2(0.004f, 0.039f), // Peluru 4: Vertikal deras
            new Vector2(0.008f, 0.053f), // Peluru 5: Tarik mouse kuat ke bawah
            new Vector2(0.015f, 0.066f), // Peluru 6: Mulai belok kanan
            new Vector2(0.025f, 0.076f), // Peluru 7: Kanan atas
            new Vector2(0.035f, 0.083f), // Peluru 8: Kanan
            new Vector2(0.044f, 0.086f), // Peluru 9: Max Kanan Atas
            new Vector2(0.048f, 0.085f), // Peluru 10: Max Kanan
            new Vector2(0.045f, 0.083f), // Peluru 11: Berhenti di kanan
            new Vector2(0.036f, 0.081f), // Peluru 12: Banting balik ke kiri
            new Vector2(0.022f, 0.079f), // Peluru 13: Menuju tengah
            new Vector2(0.007f, 0.078f), // Peluru 14: Tengah
            new Vector2(-0.010f, 0.078f), // Peluru 15: Mulai memanjat ke kiri
            new Vector2(-0.026f, 0.080f), // Peluru 16: Kiri
            new Vector2(-0.039f, 0.082f), // Peluru 17: Kiri tajam
            new Vector2(-0.048f, 0.084f), // Peluru 18: Max Kiri
            new Vector2(-0.049f, 0.082f), // Peluru 19: Max Kiri
            new Vector2(-0.042f, 0.080f), // Peluru 20: Mulai belok balik
            new Vector2(-0.028f, 0.078f), // Peluru 21: Menuju tengah
            new Vector2(-0.010f, 0.077f), // Peluru 22: Tengah
            new Vector2(0.012f, 0.078f),  // Peluru 23: Ayunan kanan ke-2
            new Vector2(0.028f, 0.080f),  // Peluru 24: Kanan
            new Vector2(0.036f, 0.081f),  // Peluru 25: Kanan
            new Vector2(0.029f, 0.079f),  // Peluru 26: Stabilisasi
            new Vector2(0.014f, 0.078f),  // Peluru 27
            new Vector2(-0.006f, 0.077f), // Peluru 28
            new Vector2(-0.022f, 0.079f), // Peluru 29
            new Vector2(-0.012f, 0.078f)  // Peluru 30: Akhir magasin
        };

        private float _nextFireTime;
        private float _currentSprayBloom;
        private Vector3 _originalLocalPos;
        private Quaternion _originalLocalRot;
        private Vector3 _kickbackOffset;
        private Vector3 _kickbackRotEuler;
        private Vector3 _reloadOffsetPos;
        private Vector3 _reloadOffsetRotEuler;

        private AudioSource _audioSource;
        private FPSInputReader _inputReader;
        private IFPSMovementState _movementState;
        private FPSCameraController _cameraController;
        private CharacterController _playerCC;
        private LayerMask _hitLayers;

        // VFX Objects (owned instance material cleaned up in OnDestroy; tracers/casings/decals/sparks pooled in FPSWeaponVFXPool)
        private Light _muzzleLight;
        private GameObject _muzzleFlashQuad;
        private Material _muzzleFlashMat;
        private bool _ownsMuzzleFlashMat;
        private Coroutine _muzzleFlashRoutine;

        private void Awake()
        {
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
                if (playerCamera == null)
                {
                    playerCamera = GetComponentInParent<Camera>();
                }
            }

            if (playerCamera != null)
            {
                _cameraController = playerCamera.GetComponent<FPSCameraController>();
            }
            if (_cameraController == null)
            {
                _cameraController = GetComponentInParent<FPSCameraController>();
            }

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f; // 2D sound for weapon viewmodel
            RuntimeAssetCatalog.AssignMixerGroup(_audioSource, RuntimeAssetCatalog.SFXGroup);

            _inputReader = GetComponentInParent<FPSInputReader>();
            _movementState = GetComponentInParent<IFPSMovementState>();
            _playerCC = GetComponentInParent<CharacterController>();

            // Zero-Damage Guard: Kecualikan layer Ignore Raycast dan layer Viewmodel agar tembakan tidak membentur senjata sendiri
            int vmLayer = LayerMask.NameToLayer("Viewmodel");
            if (vmLayer != -1)
            {
                _hitLayers = ~(LayerMask.GetMask("Ignore Raycast") | (1 << vmLayer));
            }
            else
            {
                _hitLayers = ~LayerMask.GetMask("Ignore Raycast");
            }

            CurrentAmmo = magazineSize;
            ReserveAmmo = maxReserveAmmo;
            CurrentSpread = baseSpread;
            _originalLocalPos = transform.localPosition;
            _originalLocalRot = transform.localRotation;

            // Auto-detect barrel and ejection port jika belum diisi
            if (muzzleTransform == null)
            {
                Transform barrelChild = transform.Find("SMG_K_Barrel");
                if (barrelChild != null) muzzleTransform = barrelChild;
            }

            if (ejectionPortTransform == null)
            {
                Transform ejectChild = transform.Find("SMG_K_Ejection Port");
                if (ejectChild != null) ejectionPortTransform = ejectChild;
            }

            SetupMuzzleFlash();
            FixWeaponMaterials();

            if (playerCamera == null) playerCamera = Camera.main;
            if (FPSFramework.UI.FPSMenuManager.Instance != null)
            {
                _defaultFov = FPSFramework.UI.FPSMenuManager.Instance.FieldOfView;
            }
            else if (playerCamera != null)
            {
                _defaultFov = playerCamera.fieldOfView;
            }
            _cachedWeaponRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private void Start()
        {
            // Auto-load audio dari RuntimeAssetCatalog jika belum di-assign di Inspector
            RuntimeAssetCatalog cat = RuntimeAssetCatalog.Current;
            if (cat != null)
            {
                RuntimeAssetCatalog.AssignMixerGroup(_audioSource, cat.sfxMixerGroup);
                if (shootSound == null) shootSound = cat.rifleShootSound;
                if (reloadSound == null) reloadSound = cat.rifleReloadSound;
                if (bulletImpactSound == null) bulletImpactSound = cat.bulletImpactSound;
                if (headshotSound == null) headshotSound = cat.headshotSound;
                if (fleshHitSound == null) fleshHitSound = cat.fleshHitSound;
                if (equipSound == null) equipSound = cat.rifleEquipSound;
            }

            if (FPSFramework.UI.FPSMenuManager.Instance != null)
            {
                _defaultFov = FPSFramework.UI.FPSMenuManager.Instance.FieldOfView;
            }
        }

        private void OnEnable()
        {
            CancelReload();
            ResetMuzzleFlash();
            _kickbackOffset = Vector3.zero;
            _kickbackRotEuler = Vector3.zero;
            _reloadOffsetPos = Vector3.zero;
            _reloadOffsetRotEuler = Vector3.zero;
            EquipSlideOffsetY = 0f;
            if (_originalLocalPos != Vector3.zero)
            {
                transform.localPosition = _originalLocalPos;
                transform.localRotation = _originalLocalRot;
            }
        }

        private void OnDisable()
        {
            ResetScope();
            CancelReload();
            ResetMuzzleFlash();
            _kickbackOffset = Vector3.zero;
            _kickbackRotEuler = Vector3.zero;
            _reloadOffsetPos = Vector3.zero;
            _reloadOffsetRotEuler = Vector3.zero;
            EquipSlideOffsetY = 0f;
            if (_originalLocalPos != Vector3.zero)
            {
                transform.localPosition = _originalLocalPos;
                transform.localRotation = _originalLocalRot;
            }
            if (_boltRoutine != null)
            {
                StopCoroutine(_boltRoutine);
                _boltRoutine = null;
                IsBoltCycling = false;
            }
            _currentSprayBloom = 0f;
            BurstBulletIndex = 0;
            CurrentSprayOffset = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (_ownsMuzzleFlashMat && _muzzleFlashMat != null)
            {
                Destroy(_muzzleFlashMat);
            }
            _muzzleFlashMat = null;
            _ownsMuzzleFlashMat = false;
        }

        /// <summary>
        /// Membatalkan proses reload yang sedang berlangsung seketika (contoh: quick-switch senjata).
        /// Mereset flag IsReloading dan menghentikan coroutine reload tanpa memotong ekor suara tembakan.
        /// </summary>
        public void CancelReload()
        {
            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
            }

            IsReloading = false;
            _reloadTimer = 0f;
            _reloadOffsetPos = Vector3.zero;
            _reloadOffsetRotEuler = Vector3.zero;
        }

        private void Update()
        {
            // Transisi FOV kamera teropong sniper taktis (exponential damping + FOV punch)
            if (isSniper && playerCamera != null)
            {
                float targetFov = _defaultFov;
                if (CurrentScopeStage == SniperScopeStage.Zoom1) targetFov = scopeZoomFov1;
                else if (CurrentScopeStage == SniperScopeStage.Zoom2) targetFov = scopeZoomFov2;

                float fovPunch = _cameraController != null ? _cameraController.CurrentFovPunch : 0f;
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov + fovPunch, 1f - Mathf.Exp(-24f * Time.deltaTime));
            }

            HandleRecovery();
            HandleInput();
            UpdateViewmodelAnimation();
        }

        private void HandleInput()
        {
            if (FiringLocked) return;
            if (_inputReader == null) return;

            // Trigger Scope Teropong (Klik Kanan RMB) untuk Sniper AWP
            if (isSniper && _inputReader.ConsumeScopeTriggered() && !IsReloading && !IsBoltCycling)
            {
                CycleSniperScope();
            }

            // Trigger Reload
            if (_inputReader.ConsumeReloadTriggered() && !IsReloading && CurrentAmmo < magazineSize && !IsBoltCycling)
            {
                if (_reloadRoutine != null) StopCoroutine(_reloadRoutine);
                _reloadRoutine = StartCoroutine(ReloadRoutine());
                return;
            }

            // Fire Tembakan (Bolt-Action menggunakan Single Press, Otomatis menggunakan Hold)
            bool fireRequested = isBoltAction ? _inputReader.ConsumeFireTriggered() : _inputReader.IsFireHeld;

            if (fireRequested && Time.time >= _nextFireTime && !IsReloading && !IsBoltCycling)
            {
                if (CurrentAmmo > 0)
                {
                    Shoot();
                }
                else
                {
                    // Auto reload jika peluru habis
                    if (_reloadRoutine != null) StopCoroutine(_reloadRoutine);
                    _reloadRoutine = StartCoroutine(ReloadRoutine());
                }
            }
        }

        private void Shoot()
        {
            _nextFireTime = Time.time + fireRate;
            CurrentAmmo--;
            BurstBulletIndex++;

            // Hitung indeks pola semprotan
            int patternIdx = Mathf.Clamp(BurstBulletIndex - 1, 0, SprayPattern.Length - 1);
            Vector2 sprayOffset = SprayPattern[patternIdx];
            CurrentSprayOffset = sprayOffset;

            // Hitung total spread: Base + Spray Bloom + Gerakan (Counter-strafe = 0 movement penalty)
            float movePenalty = 0f;
            if (_movementState != null)
            {
                movePenalty = _movementState.InaccuracyModifier * movementInaccuracyMultiplier;
            }

            CurrentSpread = ComputeCurrentSpread(movePenalty);
            if (!isSniper)
            {
                _currentSprayBloom = Mathf.Min(_currentSprayBloom + sprayIncreasePerShot, maxSpraySpread);
            }

            // Play shoot audio (dengan variasi klip jika tersedia)
            AudioClip clipToPlay = shootSound;
            if (shootSoundVariations != null && shootSoundVariations.Length > 0)
            {
                clipToPlay = shootSoundVariations[Random.Range(0, shootSoundVariations.Length)];
            }

            if (clipToPlay != null)
            {
                _audioSource.pitch = Random.Range(0.96f, 1.04f); // Subtle pitch variation
                _audioSource.PlayOneShot(clipToPlay, 0.95f);
            }

            // Lapisan 1: Sentakan Camera Recoil Punch ke FPSCameraController
            if (_cameraController != null)
            {
                float pitchKick = -cameraPitchKick * Random.Range(0.85f, 1.15f);
                float yawKick = Random.Range(-cameraYawKick, cameraYawKick);
                _cameraController.AddRecoilKick(new Vector2(yawKick, pitchKick));
                if (isSniper)
                {
                    _cameraController.AddFovPunch(3.2f);
                }
            }

            // Terapkan viewmodel kickback (posisi + rotasi hentakan halus)
            _kickbackOffset += new Vector3(
                Random.Range(-0.005f, 0.005f),
                kickbackUp,
                -kickbackDistance
            );
            float rotPitch = isSniper ? 4.8f : 2.2f;
            _kickbackRotEuler = new Vector3(
                Mathf.Clamp(_kickbackRotEuler.x - rotPitch, -8.5f, 0f),
                _kickbackRotEuler.y + Random.Range(-0.6f, 0.6f),
                Mathf.Clamp(_kickbackRotEuler.z + Random.Range(-1.4f, 1.4f), -3.5f, 3.5f)
            );

            // Trigger Muzzle Flash VFX
            if (enableMuzzleFlash)
            {
                if (_muzzleFlashRoutine != null) StopCoroutine(_muzzleFlashRoutine);
                _muzzleFlashRoutine = StartCoroutine(MuzzleFlashRoutine());
            }

            // Trigger Casing Ejection VFX
            if (enableCasingEjection)
            {
                EjectCasing();
            }

            // Lapisan 2: Lakukan Raycast dengan offset Spray Pattern kurva
            ExecuteRaycast(CurrentSpread, sprayOffset);

            // Memicu siklus kokang bolt-action untuk Sniper Rifle
            if (isBoltAction)
            {
                if (_boltRoutine != null) StopCoroutine(_boltRoutine);
                _boltRoutine = StartCoroutine(BoltActionRoutine());
            }
        }

        private void ExecuteRaycast(float spreadAngle, Vector2 sprayOffset)
        {
            if (playerCamera == null) return;

            // Titik tengah layar (0.5, 0.5)
            Ray centerRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            // Tambahkan deviasi acak berdasarkan spread + pergeseran Spray Pattern khas CS/Valorant
            Vector2 randomCircle = Random.insideUnitCircle * spreadAngle;
            Vector3 shootDirection = centerRay.direction 
                + (playerCamera.transform.right * (sprayOffset.x + randomCircle.x)) 
                + (playerCamera.transform.up * (sprayOffset.y + randomCircle.y));
            shootDirection.Normalize();

            Vector3 startPos = muzzleTransform != null ? muzzleTransform.position : transform.position + transform.forward * 0.3f;
            Vector3 targetPoint = centerRay.origin + (shootDirection * range);

            Transform playerRoot = playerCamera.transform.root;
            RaycastHit[] hits = Physics.RaycastAll(centerRay.origin, shootDirection, range, _hitLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            RaycastHit hit = default;
            bool hasHit = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                if (playerRoot != null && hits[i].transform.IsChildOf(playerRoot)) continue;
                hit = hits[i];
                hasHit = true;
                break;
            }

            if (hasHit)
            {
                targetPoint = hit.point;

                // Push Rigidbody jika objek memiliki fisika
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                {
                    hit.rigidbody.AddForceAtPosition(shootDirection * 250f, hit.point);
                }

                // Cek apakah mengenai Hitbox Combat (Target Dummy / Karakter)
                FPSHitbox hitbox = hit.collider.GetComponent<FPSHitbox>();
                if (hitbox == null) hitbox = hit.collider.GetComponentInParent<FPSHitbox>();

                IDamageable damageable = hitbox != null ? null : hit.collider.GetComponentInParent<IDamageable>();

                EnemyHumanoidAI hitBot = hit.collider.GetComponentInParent<EnemyHumanoidAI>();
                if (hitBot != null) hitBot.RegisterDamageCause(KillCause.Weapon);

                if (hitbox != null)
                {
                    bool isHeadshot = hitbox.HitboxType == HitboxType.Head;
                    float finalDamage = baseDamage * hitbox.DamageMultiplier;
                    hitbox.ReceiveHit(baseDamage, hit.point, shootDirection);

                    // Audio feedback
                    if (isHeadshot && headshotSound != null)
                    {
                        _audioSource.PlayOneShot(headshotSound, 1.0f);
                    }
                    else if (fleshHitSound != null)
                    {
                        _audioSource.PlayOneShot(fleshHitSound, 0.9f);
                    }

                    // Picu event hitmarker & damage
                    OnTargetHitEvent?.Invoke(isHeadshot);
                    OnDamageDealtEvent?.Invoke(finalDamage, isHeadshot, hit.point);
                    OnAnyTargetHit?.Invoke(isHeadshot);
                    OnAnyDamageDealt?.Invoke(finalDamage, isHeadshot, hit.point);
                }
                else if (damageable != null)
                {
                    damageable.TakeDamage(baseDamage, HitboxType.Body, hit.point, shootDirection);
                    if (fleshHitSound != null)
                    {
                        _audioSource.PlayOneShot(fleshHitSound, 0.9f);
                    }

                    OnTargetHitEvent?.Invoke(false);
                    OnDamageDealtEvent?.Invoke(baseDamage, false, hit.point);
                    OnAnyTargetHit?.Invoke(false);
                    OnAnyDamageDealt?.Invoke(baseDamage, false, hit.point);
                }
                else
                {
                    // Tumbukan dinding / lantai / lingkungan umum
                    if (bulletImpactSound != null)
                    {
                        RuntimeAssetCatalog.PlayClipAtPoint(bulletImpactSound, hit.point, 0.8f, RuntimeAssetCatalog.SFXGroup);
                    }

                    // Spawn Impact Sparks (pooled)
                    if (enableImpactSparks)
                    {
                        FPSWeaponVFXPool.Instance?.EmitImpactSparks(hit.point, hit.normal);
                    }

                    // Spawn Bullet Hole Decal (pooled, world-space scale)
                    if (enableBulletHoles)
                    {
                        FPSWeaponVFXPool.Instance?.SpawnBulletHole(hit);
                    }
                }
            }

            // Spawn Tracer line (pooled, tidak membeku saat quick-switch)
            FPSWeaponVFXPool.Instance?.SpawnTracer(startPos, targetPoint, tracerMaterial, tracerDuration);
        }

        #region VFX Implementations (Muzzle Flash + Pooled Sparks/Decals/Casings/Tracers)

        private void SetupMuzzleFlash()
        {
            Transform muzzle = muzzleTransform != null ? muzzleTransform : transform;

            // Point Light untuk kilatan cahaya
            GameObject lightObj = new GameObject("MuzzleFlashLight");
            lightObj.transform.SetParent(muzzle, false);
            lightObj.transform.localPosition = Vector3.forward * 0.2f;

            _muzzleLight = lightObj.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.color = muzzleFlashColor;
            _muzzleLight.range = muzzleFlashRange;
            _muzzleLight.intensity = 2.5f;
            _muzzleLight.enabled = false;

            // Quad mesh untuk visual kilatan api (Additive starburst texture dari RuntimeAssetCatalog)
            _muzzleFlashQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _muzzleFlashQuad.name = "MuzzleFlashSprite";
            _muzzleFlashQuad.transform.SetParent(muzzle, false);
            _muzzleFlashQuad.transform.localPosition = Vector3.forward * 0.22f;
            _muzzleFlashQuad.transform.localScale = Vector3.one * 0.22f;
            Destroy(_muzzleFlashQuad.GetComponent<Collider>());

            Material catalogFlash = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.muzzleFlashMat : null;
            if (catalogFlash != null)
            {
                _muzzleFlashMat = catalogFlash;
                _ownsMuzzleFlashMat = false;
            }
            else
            {
                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _muzzleFlashMat = new Material(unlitShader) { name = "Mat_MuzzleFlash_Instance" };
                _muzzleFlashMat.color = new Color(1f, 0.9f, 0.45f, 0.95f);
                _ownsMuzzleFlashMat = true;
            }
            MeshRenderer mr = _muzzleFlashQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _muzzleFlashMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _muzzleFlashQuad.SetActive(false);
        }

        private void ResetMuzzleFlash()
        {
            if (_muzzleFlashRoutine != null)
            {
                StopCoroutine(_muzzleFlashRoutine);
                _muzzleFlashRoutine = null;
            }
            if (_muzzleLight != null) _muzzleLight.enabled = false;
            if (_muzzleFlashQuad != null) _muzzleFlashQuad.SetActive(false);
        }

        private IEnumerator MuzzleFlashRoutine()
        {
            if (_muzzleLight != null) _muzzleLight.enabled = true;
            if (_muzzleFlashQuad != null)
            {
                _muzzleFlashQuad.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                _muzzleFlashQuad.transform.localScale = Vector3.one * Random.Range(0.16f, 0.25f);
                _muzzleFlashQuad.SetActive(true);
            }

            yield return new WaitForSeconds(0.04f);

            if (_muzzleLight != null) _muzzleLight.enabled = false;
            if (_muzzleFlashQuad != null) _muzzleFlashQuad.SetActive(false);
            _muzzleFlashRoutine = null;
        }

        private void EjectCasing()
        {
            FPSWeaponVFXPool pool = FPSWeaponVFXPool.Instance;
            if (pool == null) return;

            Transform spawnPoint = ejectionPortTransform != null ? ejectionPortTransform : transform;
            Vector3 spawnPos = spawnPoint.position;

            // Dorongan selongsong ke kanan atas dan sedikit ke belakang
            Vector3 velocity = (transform.right * Random.Range(2.0f, 3.0f)) +
                               (transform.up * Random.Range(1.2f, 2.0f)) +
                               (-transform.forward * Random.Range(0.2f, 0.6f));
            Vector3 angularVelocity = Random.insideUnitSphere * 25f;

            pool.EjectCasing(casingPrefab, spawnPos, transform.rotation, velocity, angularVelocity, casingLifetime, _playerCC);
        }

        #endregion

        private IEnumerator ReloadRoutine()
        {
            if (ReserveAmmo <= 0 || CurrentAmmo >= magazineSize)
            {
                _reloadRoutine = null;
                yield break;
            }

            if (isSniper) ResetScope();

            IsReloading = true;
            _reloadTimer = 0f;
            BurstBulletIndex = 0;
            CurrentSprayOffset = Vector2.zero;

            if (reloadSound != null)
            {
                _audioSource.pitch = 1.0f;
                _audioSource.PlayOneShot(reloadSound, 0.9f);
            }

            while (_reloadTimer < reloadDuration)
            {
                _reloadTimer += Time.deltaTime;
                yield return null;
            }

            int needed = magazineSize - CurrentAmmo;
            int amountToLoad = Mathf.Min(needed, ReserveAmmo);
            CurrentAmmo += amountToLoad;
            ReserveAmmo -= amountToLoad;

            IsReloading = false;
            _reloadTimer = 0f;
            _reloadRoutine = null;
        }

        private float ComputeCurrentSpread(float movePenalty)
        {
            if (isSniper)
            {
                if (!IsScoped)
                {
                    // Noscope: Inakurasi masif ala CS2
                    return noscopeInaccuracy + movePenalty * 1.5f;
                }

                // Scoped: Jika bergerak, ada penalty. Jika diam (counter-strafe), laser pin-point (baseSpread)
                bool isMoving = _movementState != null && _movementState.InaccuracyModifier > 0.04f;
                return isMoving ? (scopedMoveInaccuracy + movePenalty) : baseSpread;
            }

            return baseSpread + _currentSprayBloom + movePenalty;
        }

        public void SetDefaultFov(float fov)
        {
            _defaultFov = fov;
            if (isSniper && !IsScoped && playerCamera != null)
            {
                playerCamera.fieldOfView = _defaultFov;
            }
        }

        private void HandleRecovery()
        {
            // Reset recoil spray pattern kembali ke peluru pertama jika pemain menjeda tembakan
            if (Time.time > _nextFireTime + recoilResetDelay)
            {
                BurstBulletIndex = 0;
            }

            // Pulihkan spray offset & bloom secara bertahap saat tidak menembak (exponential damping)
            if (Time.time > _nextFireTime)
            {
                CurrentSprayOffset = Vector2.Lerp(CurrentSprayOffset, Vector2.zero, 1f - Mathf.Exp(-sprayRecoverySpeed * Time.deltaTime));
                _currentSprayBloom = Mathf.MoveTowards(_currentSprayBloom, 0f, sprayRecoverySpeed * Time.deltaTime);
            }

            // Selalu perbarui CurrentSpread secara real-time tanpa menimpa aturan AWP
            float movePenalty = (_movementState != null) ? _movementState.InaccuracyModifier * movementInaccuracyMultiplier : 0f;
            CurrentSpread = ComputeCurrentSpread(movePenalty);
        }

        private void UpdateViewmodelAnimation()
        {
            // Kembalikan sentakan recoil kembali ke posisi & rotasi default (exponential damping)
            // serta tambahkan pose prosedural reload & offset slide holster/equip agar tidak saling menimpa.
            float kickLerp = 1f - Mathf.Exp(-kickbackReturnSpeed * Time.deltaTime);
            _kickbackOffset = Vector3.Lerp(_kickbackOffset, Vector3.zero, kickLerp);
            _kickbackRotEuler = Vector3.Lerp(_kickbackRotEuler, Vector3.zero, kickLerp);

            Vector3 targetReloadPos = Vector3.zero;
            Vector3 targetReloadRot = Vector3.zero;
            if (IsReloading && reloadDuration > 0.05f)
            {
                float progress = Mathf.Clamp01(_reloadTimer / reloadDuration);
                // Smooth envelope naik di 18% awal, tahan saat ganti mag, lalu turun di 22% akhir
                float weight = progress < 0.18f
                    ? Mathf.SmoothStep(0f, 1f, progress / 0.18f)
                    : (progress > 0.78f ? Mathf.SmoothStep(1f, 0f, (progress - 0.78f) / 0.22f) : 1f);
                targetReloadPos = new Vector3(-0.03f, -0.075f, -0.02f) * weight;
                targetReloadRot = new Vector3(14f, -8f, 20f) * weight;
            }

            float reloadLerp = 1f - Mathf.Exp(-12f * Time.deltaTime);
            _reloadOffsetPos = Vector3.Lerp(_reloadOffsetPos, targetReloadPos, reloadLerp);
            _reloadOffsetRotEuler = Vector3.Lerp(_reloadOffsetRotEuler, targetReloadRot, reloadLerp);

            transform.localPosition = _originalLocalPos + _kickbackOffset + _reloadOffsetPos + new Vector3(0f, EquipSlideOffsetY, 0f);
            transform.localRotation = _originalLocalRot * Quaternion.Euler(_kickbackRotEuler + _reloadOffsetRotEuler);
        }

        public bool IsAmmoFull() => CurrentAmmo >= magazineSize && ReserveAmmo >= maxReserveAmmo;

        /// <summary>
        /// Mengisi ulang amunisi magazin dan cadangan tanpa memutus coroutine VFX yang sedang berjalan.
        /// </summary>
        public void RefillAmmoOnly()
        {
            CurrentAmmo = magazineSize;
            ReserveAmmo = maxReserveAmmo;
        }

        /// <summary>
        /// Mengatur ulang amunisi dan recoil saat pergantian ronde.
        /// </summary>
        public void ResetAmmoAndRecoil()
        {
            CancelReload();
            ResetMuzzleFlash();
            if (_boltRoutine != null)
            {
                StopCoroutine(_boltRoutine);
                _boltRoutine = null;
            }
            if (isSniper) ResetScope();
            IsBoltCycling = false;
            CurrentAmmo = magazineSize;
            ReserveAmmo = maxReserveAmmo;
            BurstBulletIndex = 0;
            _currentSprayBloom = 0f;
            CurrentSprayOffset = Vector2.zero;
            CurrentSpread = baseSpread;
            _kickbackOffset = Vector3.zero;
            _kickbackRotEuler = Vector3.zero;
            _reloadOffsetPos = Vector3.zero;
            _reloadOffsetRotEuler = Vector3.zero;
            EquipSlideOffsetY = 0f;
        }

        /// <summary>
        /// Membersihkan seluruh bekas lubang peluru, tracer, dan selongsong di arena saat pergantian ronde.
        /// </summary>
        public static void ClearAllBulletHoles()
        {
            FPSWeaponVFXPool.ClearAllActiveVFX();
        }
        /// <summary>
        /// Mengonfigurasi parameter persenjataan secara dinamis (misal untuk pistol).
        /// </summary>
        public void ConfigureWeaponStats(
            string name,
            float damage,
            float rateOfFire,
            int magSize,
            int reserveAmmo,
            float reloadDur,
            float spread,
            float maxSpread,
            float pitchKick,
            float yawKick,
            float kickbackDist,
            float kickbackUpDist)
        {
            weaponName = name;
            baseDamage = damage;
            fireRate = rateOfFire;
            magazineSize = magSize;
            maxReserveAmmo = reserveAmmo;
            reloadDuration = reloadDur;
            baseSpread = spread;
            maxSpraySpread = maxSpread;
            cameraPitchKick = pitchKick;
            cameraYawKick = yawKick;
            kickbackDistance = kickbackDist;
            kickbackUp = kickbackUpDist;

            CurrentAmmo = magazineSize;
            ReserveAmmo = maxReserveAmmo;
            CurrentSpread = baseSpread;
        }

        /// <summary>
        /// Mengatur ulang posisi dasar viewmodel jika dipindahkan secara manual.
        /// </summary>
        public void SetDefaultPosition(Vector3 newLocalPos)
        {
            _originalLocalPos = newLocalPos;
        }

        /// <summary>
        /// Memutar audio efek suara saat senjata di-draw / di-equip.
        /// </summary>
        public void PlayEquipSound()
        {
            if (equipSound != null && _audioSource != null)
            {
                _audioSource.pitch = Random.Range(0.97f, 1.03f);
                _audioSource.PlayOneShot(equipSound, 0.85f);
            }
        }

        /// <summary>
        /// Mengatur klip audio senjata secara dinamis (misal untuk Pistol atau senjata kustom).
        /// </summary>
        public void SetWeaponAudio(AudioClip customShootSound, AudioClip customReloadSound = null, AudioClip[] customShootVariations = null, AudioClip customEquipSound = null)
        {
            if (customShootSound != null) shootSound = customShootSound;
            if (customReloadSound != null) reloadSound = customReloadSound;
            if (customShootVariations != null && customShootVariations.Length > 0) shootSoundVariations = customShootVariations;
            if (customEquipSound != null) equipSound = customEquipSound;
        }

        /// <summary>
        /// Mewarisi audio feedback tumbukan/hitmarker dari senjata utama (headshot DING, impact, flesh hit).
        /// </summary>
        public void InheritHitFeedbackAudio(FPSWeapon source)
        {
            if (source == null) return;
            if (bulletImpactSound == null) bulletImpactSound = source.bulletImpactSound;
            if (headshotSound == null) headshotSound = source.headshotSound;
            if (fleshHitSound == null) fleshHitSound = source.fleshHitSound;
        }

        /// <summary>
        /// Mengambil titik 3D world space arah semprotan recoil saat ini.
        /// Memungkinkan Crosshair Follow Recoil dihitung menggunakan Camera.WorldToScreenPoint
        /// sehingga posisi crosshair 100% presisi matematis dengan arah peluru.
        /// </summary>
        public Vector3 GetCurrentRecoilAimPoint(float distance = 40f)
        {
            Camera cam = playerCamera != null ? playerCamera : Camera.main;
            if (cam == null) return transform.position + transform.forward * distance;

            Ray centerRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 recoilDir = centerRay.direction 
                + (cam.transform.right * CurrentSprayOffset.x) 
                + (cam.transform.up * CurrentSprayOffset.y);
            recoilDir.Normalize();

            return centerRay.origin + (recoilDir * distance);
        }

        public void FixWeaponMaterials()
        {
            FPSWeaponManager.FixRenderersMaterials(gameObject);
        }

        #region Sniper & Scope Methods

        /// <summary>
        /// Mengganti perbesaran teropong sniper bertahap (Unscoped -> Zoom 1x -> Zoom 2x -> Unscoped).
        /// </summary>
        public void CycleSniperScope()
        {
            if (!isSniper) return;

            if (CurrentScopeStage == SniperScopeStage.Unscoped)
            {
                SetScopeStage(SniperScopeStage.Zoom1);
            }
            else if (CurrentScopeStage == SniperScopeStage.Zoom1)
            {
                SetScopeStage(SniperScopeStage.Zoom2);
            }
            else
            {
                SetScopeStage(SniperScopeStage.Unscoped);
            }
        }

        /// <summary>
        /// Mengatur tahap zoom sniper secara eksplisit.
        /// </summary>
        public void SetScopeStage(SniperScopeStage stage)
        {
            if (!isSniper) return;
            CurrentScopeStage = stage;

            if (scopeInSound != null && stage != SniperScopeStage.Unscoped && _audioSource != null)
            {
                _audioSource.pitch = 1.0f;
                _audioSource.PlayOneShot(scopeInSound, 0.95f);
            }

            UpdateViewmodelVisibilityForScope();
            OnSniperScopeChanged?.Invoke(CurrentScopeStage);
        }

        /// <summary>
        /// Melepas bidikan zoom teropong kembali ke tampilan normal senjata di tangan.
        /// </summary>
        public void ResetScope()
        {
            if (!isSniper) return;
            CurrentScopeStage = SniperScopeStage.Unscoped;
            if (playerCamera != null) playerCamera.fieldOfView = _defaultFov;
            UpdateViewmodelVisibilityForScope();
            OnSniperScopeChanged?.Invoke(SniperScopeStage.Unscoped);
        }

        /// <summary>
        /// Mengatur visibilitas viewmodel senjata saat teropong aktif (agar tidak menutupi lensa teropong).
        /// </summary>
        private void UpdateViewmodelVisibilityForScope()
        {
            if (_cachedWeaponRenderers == null || _cachedWeaponRenderers.Length == 0)
            {
                _cachedWeaponRenderers = GetComponentsInChildren<Renderer>(true);
            }

            bool showViewmodel = (CurrentScopeStage == SniperScopeStage.Unscoped);
            for (int i = 0; i < _cachedWeaponRenderers.Length; i++)
            {
                if (_cachedWeaponRenderers[i] != null)
                {
                    _cachedWeaponRenderers[i].enabled = showViewmodel;
                }
            }
        }

        /// <summary>
        /// Siklus kokang tuas bolt-action setelah menembakkan 1 peluru kaliber berat.
        /// </summary>
        private IEnumerator BoltActionRoutine()
        {
            IsBoltCycling = true;
            SniperScopeStage prevScope = CurrentScopeStage;

            // Sesaat unscope saat recoil hentakan berat dan kokang tuas bolt
            if (prevScope != SniperScopeStage.Unscoped)
            {
                CurrentScopeStage = SniperScopeStage.Unscoped;
                UpdateViewmodelVisibilityForScope();
                OnSniperScopeChanged?.Invoke(SniperScopeStage.Unscoped);
            }

            yield return new WaitForSeconds(boltCycleDuration * 0.35f);

            if (boltCycleSound != null && _audioSource != null)
            {
                _audioSource.pitch = Random.Range(0.97f, 1.03f);
                _audioSource.PlayOneShot(boltCycleSound, 0.85f);
            }

            yield return new WaitForSeconds(boltCycleDuration * 0.65f);

            // Re-scope otomatis jika pemain masih memegang senjata dan tidak sedang reload
            if (prevScope != SniperScopeStage.Unscoped && !IsReloading && this.gameObject.activeInHierarchy)
            {
                SetScopeStage(prevScope);
            }

            IsBoltCycling = false;
            _boltRoutine = null;
        }

        /// <summary>
        /// Mengonfigurasi persenjataan sebagai Sniper Rifle taktis berteropong (AWP / Recon).
        /// </summary>
        public void ConfigureAsSniper(
            string name,
            float damage,
            float fireInterval,
            int magSize,
            int reserveAmmo,
            float reloadDur,
            AudioClip shootClip,
            AudioClip reloadClip,
            AudioClip scopeClip,
            AudioClip boltClip = null)
        {
            weaponName = name;
            baseDamage = damage;
            fireRate = fireInterval;
            magazineSize = magSize;
            maxReserveAmmo = reserveAmmo;
            reloadDuration = reloadDur;
            shootSound = shootClip;
            reloadSound = reloadClip;
            scopeInSound = scopeClip;
            boltCycleSound = boltClip;

            isSniper = true;
            isBoltAction = true;
            baseSpread = 0.0001f;
            noscopeInaccuracy = 0.16f;
            scopedMoveInaccuracy = 0.08f;
            boltCycleDuration = 1.35f;

            // Recoil kickback sniper berat
            cameraPitchKick = 4.2f;
            cameraYawKick = 1.2f;
            kickbackDistance = 0.12f;
            kickbackUp = 0.05f;

            CurrentAmmo = magazineSize;
            ReserveAmmo = maxReserveAmmo;
            CurrentSpread = baseSpread;

            if (playerCamera == null) playerCamera = Camera.main;
            if (FPSFramework.UI.FPSMenuManager.Instance != null)
            {
                _defaultFov = FPSFramework.UI.FPSMenuManager.Instance.FieldOfView;
            }
            else if (playerCamera != null)
            {
                _defaultFov = playerCamera.fieldOfView;
            }
            _cachedWeaponRenderers = GetComponentsInChildren<Renderer>(true);
        }

        #endregion
    }
}
