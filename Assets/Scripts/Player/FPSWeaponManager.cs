using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using FPSFramework.Combat;

namespace FPSFramework.Player
{
    public enum WeaponSlot
    {
        Primary = 1,   // SMG-K (Rifle)
        Secondary = 2, // Pistol-A (Handgun)
        Melee = 3,     // Combat Knife (Pisau Taktis)
        Grenade = 4,   // Frag Grenade (Granat)
        C4 = 5         // Dynamite Multi (Khusus Terrorist / Bom yang dipungut)
    }

    /// <summary>
    /// Pengelola Multi-Weapon Inventory & Weapon Switching:
    /// - Slot 1: Primary SMG-K (Otomatis, 30/90 peluru)
    /// - Slot 2: Secondary Pistol-A (Semi-otomatis, 12/36 peluru, 38 dmg)
    /// - Slot 3: Melee Combat Knife (Serangan cepat / tusuk berat, +12% sprint speed)
    /// - Slot 4: Frag Grenade (Granat taktis lempar jauh/dekat)
    /// - Slot 5: C4 Dynamite Multi (Khusus mode Terrorist jika membawa bom)
    /// - Input: Tombol 1-4 dan Mouse ScrollWheel (seamless cycling).
    /// - Transisi: Animasi holster & equip halus dengan jeda tembak 0.22s.
    /// </summary>
    public class FPSWeaponManager : MonoBehaviour
    {
        public static FPSWeaponManager Instance { get; private set; }

        [Header("Slot Senjata 3D")]
        [SerializeField] private GameObject primaryWeaponObj;
        [SerializeField] private GameObject primaryRifleObj;
        [SerializeField] private GameObject primarySniperObj;
        [SerializeField] private GameObject secondaryWeaponObj;
        [SerializeField] private GameObject knifeViewmodelObj;
        [SerializeField] private GameObject grenadeViewmodelObj;
        [SerializeField] private GameObject c4ViewmodelObj;

        [Header("Prefab Proyektil Granat")]
        [SerializeField] private GameObject grenadeProjectilePrefab;

        [Header("Audio SFX Secondary (Pistol)")]
        [SerializeField] private AudioClip pistolShootSound;
        [SerializeField] private AudioClip[] pistolShootVariations;
        [SerializeField] private AudioClip pistolReloadSound;
        [SerializeField] private AudioClip pistolEquipSound;

        [Header("Audio SFX AWP Magnum Sniper")]
        [SerializeField] private AudioClip awpShootSound;
        [SerializeField] private AudioClip awpReloadSound;
        [SerializeField] private AudioClip awpScopeSound;

        [Header("Audio SFX Grenade")]
        [SerializeField] private AudioClip grenadeThrowSound;
        [SerializeField] private AudioClip grenadeExplosionSound;
        [SerializeField] private AudioClip grenadeEquipSound;

        [Header("Pengaturan Amunisi & Kuota")]
        [SerializeField] private int startingGrenadeCount = 1;
        [SerializeField] private float switchDuration = 0.22f;

        public enum PrimaryWeaponType
        {
            Rifle = 1,
            Sniper = 2
        }

        // State Inventory
        public WeaponSlot CurrentSlot { get; private set; } = WeaponSlot.Primary;
        public WeaponSlot ActiveSlot => CurrentSlot;
        public PrimaryWeaponType CurrentPrimaryType { get; private set; } = PrimaryWeaponType.Rifle;
        public FPSWeapon ActiveGun { get; private set; }
        public FPSWeapon PrimaryGun => _primaryGun;
        public FPSWeapon SniperGun => _sniperGun;
        public FPSWeapon RifleGun => _rifleGun;
        public FPSWeapon SecondaryGun => _secondaryGun;
        public int GrenadeCount { get; private set; } = 1;
        public int FragGrenades => GrenadeCount;
        public bool HasC4 { get; set; } = false;
        public bool IsSwitching { get; private set; } = false;
        public bool WeaponsLocked { get; private set; } = false;

        // Static Events
        public static event System.Action<WeaponSlot> OnWeaponSwitched;
        public static event System.Action<int> OnGrenadeCountChanged;
        public static event System.Action OnAnyGrenadeThrown;

        private FPSWeapon _primaryGun;
        private FPSWeapon _rifleGun;
        private FPSWeapon _sniperGun;
        private FPSWeapon _secondaryGun;
        private FPSKnife _knifeWeapon;
        private Camera _mainCamera;
        private Transform _weaponSwayTransform;
        private Coroutine _switchRoutine;
        private Coroutine _autoSwitchRoutine;
        private float _nextThrowTime;
        private float _nextScrollSwitchTime;
        private AudioSource _managerAudioSource;

        public FPSKnife ActiveKnife => _knifeWeapon;

        /// <summary>
        /// Mengunci atau membuka akses tembakan dan serangan untuk semua senjata di inventory.
        /// </summary>
        public void SetWeaponsLocked(bool locked)
        {
            WeaponsLocked = locked;
            if (_primaryGun != null)
            {
                _primaryGun.FiringLocked = locked;
                if (locked) _primaryGun.CancelReload();
            }
            if (_sniperGun != null && _sniperGun != _primaryGun)
            {
                _sniperGun.FiringLocked = locked;
                if (locked) _sniperGun.CancelReload();
            }
            if (_secondaryGun != null)
            {
                _secondaryGun.FiringLocked = locked;
                if (locked) _secondaryGun.CancelReload();
            }
            if (_knifeWeapon != null) _knifeWeapon.AttackLocked = locked;
        }

        /// <summary>
        /// Mengecek apakah aksi kombat (tembak, serang, lempar) sedang diblokir oleh sistem round atau buy menu.
        /// </summary>
        public bool IsCombatActionBlocked()
        {
            if (WeaponsLocked) return true;
            if (FPSFramework.UI.FPSMenuManager.Instance != null && !FPSFramework.UI.FPSMenuManager.Instance.IsCombatAllowed) return true;
            if (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.IsBuyMenuOpen) return true;
            if (TacticalRoundManager.Instance != null && TacticalRoundManager.Instance.State == RoundState.FreezeTime) return true;
            return false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            _mainCamera = Camera.main;
            if (_mainCamera == null) _mainCamera = GetComponentInChildren<Camera>();

            _managerAudioSource = GetComponent<AudioSource>();
            if (_managerAudioSource == null)
            {
                _managerAudioSource = gameObject.AddComponent<AudioSource>();
            }
            _managerAudioSource.playOnAwake = false;
            _managerAudioSource.spatialBlend = 0f;

            GrenadeCount = startingGrenadeCount;
        }

        private void Start()
        {
            SetupWeaponSlots();
            SelectSlotImmediate(WeaponSlot.Primary);
        }

        private void Update()
        {
            HandleSlotSwitchInput();
            HandleGrenadeInput();
        }

        private void SetupWeaponSlots()
        {
#if UNITY_EDITOR
            LoadDefaultAudioAssets();
#endif
            // Temukan Weapon_Sway Transform
            FPSWeaponSway swayComp = GetComponentInChildren<FPSWeaponSway>();
            if (swayComp != null) _weaponSwayTransform = swayComp.transform;
            else if (_mainCamera != null) _weaponSwayTransform = _mainCamera.transform.Find("Weapon_Sway");
            if (_weaponSwayTransform == null) _weaponSwayTransform = transform;

            // 1. Setup Primary Rifle (SMG_K)
            if (primaryRifleObj == null)
            {
                if (primaryWeaponObj != null)
                {
                    primaryRifleObj = primaryWeaponObj;
                    _rifleGun = primaryRifleObj.GetComponent<FPSWeapon>();
                }
                else
                {
                    FPSWeapon existingWeapon = GetComponentInChildren<FPSWeapon>();
                    if (existingWeapon != null)
                    {
                        primaryRifleObj = existingWeapon.gameObject;
                        _rifleGun = existingWeapon;
                    }
                }
            }
            else
            {
                _rifleGun = primaryRifleObj.GetComponent<FPSWeapon>();
            }

            // 1b. Setup Primary Sniper (AWP)
            if (primarySniperObj == null)
            {
                primarySniperObj = SpawnSniperPrimary();
                if (primarySniperObj != null)
                {
                    _sniperGun = primarySniperObj.GetComponent<FPSWeapon>();
                }
            }
            else
            {
                _sniperGun = primarySniperObj.GetComponent<FPSWeapon>();
            }

            // Atur senjata primary aktif
            if (CurrentPrimaryType == PrimaryWeaponType.Sniper && primarySniperObj != null)
            {
                primaryWeaponObj = primarySniperObj;
                _primaryGun = _sniperGun;
                if (primaryRifleObj != null) primaryRifleObj.SetActive(false);
            }
            else
            {
                CurrentPrimaryType = PrimaryWeaponType.Rifle;
                primaryWeaponObj = primaryRifleObj;
                _primaryGun = _rifleGun;
                if (primarySniperObj != null) primarySniperObj.SetActive(false);
            }

            // 2. Setup Secondary (Pistol_A)
            if (secondaryWeaponObj == null)
            {
                secondaryWeaponObj = SpawnPistolSecondary();
                if (secondaryWeaponObj != null)
                {
                    _secondaryGun = secondaryWeaponObj.GetComponent<FPSWeapon>();
                }
            }
            else
            {
                _secondaryGun = secondaryWeaponObj.GetComponent<FPSWeapon>();
            }

            if (_primaryGun != null && _secondaryGun != null)
            {
                _secondaryGun.InheritHitFeedbackAudio(_primaryGun);
            }

            // 3. Setup Melee (Combat Knife)
            if (knifeViewmodelObj == null)
            {
                knifeViewmodelObj = SpawnKnifeViewmodel();
                if (knifeViewmodelObj != null)
                {
                    _knifeWeapon = knifeViewmodelObj.GetComponent<FPSKnife>();
                }
            }
            else
            {
                _knifeWeapon = knifeViewmodelObj.GetComponent<FPSKnife>();
            }

            // 4. Setup Grenade Viewmodel
            if (grenadeViewmodelObj == null)
            {
                grenadeViewmodelObj = SpawnGrenadeViewmodel();
            }

            // 5. Setup C4 Viewmodel
            if (c4ViewmodelObj == null)
            {
                c4ViewmodelObj = SpawnC4Viewmodel();
            }

            // 6. Inisialisasi URP Weapon Overlay Camera pada kamera utama
            if (_mainCamera != null && _mainCamera.GetComponent<FPSWeaponOverlayCamera>() == null)
            {
                _mainCamera.gameObject.AddComponent<FPSWeaponOverlayCamera>();
            }

            int vmLayer = LayerMask.NameToLayer("Viewmodel");
            if (vmLayer == -1) vmLayer = 6;

            // Set seluruh hierarki viewmodel ke layer Viewmodel (Anti-Clipping)
            SetLayerRecursively(primaryRifleObj, vmLayer);
            SetLayerRecursively(primarySniperObj, vmLayer);
            SetLayerRecursively(secondaryWeaponObj, vmLayer);
            SetLayerRecursively(knifeViewmodelObj, vmLayer);
            SetLayerRecursively(grenadeViewmodelObj, vmLayer);
            SetLayerRecursively(c4ViewmodelObj, vmLayer);

            // Bersihkan seluruh collider viewmodel agar tidak memblokir raycast tembakan (Zero-Damage Guard)
            StripAllColliders(primaryRifleObj);
            StripAllColliders(primarySniperObj);
            StripAllColliders(secondaryWeaponObj);
            StripAllColliders(knifeViewmodelObj);
            StripAllColliders(grenadeViewmodelObj);
            StripAllColliders(c4ViewmodelObj);

            // Perbaiki material seluruh viewmodel ke URP Lit agar tidak berwarna pink
            FixRenderersMaterials(primaryRifleObj);
            FixRenderersMaterials(primarySniperObj);
            FixRenderersMaterials(secondaryWeaponObj);
            FixRenderersMaterials(knifeViewmodelObj);
            FixRenderersMaterials(grenadeViewmodelObj);
            FixRenderersMaterials(c4ViewmodelObj);
        }

#if UNITY_EDITOR
        private void LoadDefaultAudioAssets()
        {
            if (awpShootSound == null)
            {
                awpShootSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/AWP Sound Effect.wav");
            }
            if (awpReloadSound == null)
            {
                awpReloadSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Csgo AWP Reload Sound effect.wav");
            }
            if (awpScopeSound == null)
            {
                awpScopeSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Csgo AWP Scope in Sound effect.wav");
            }
            if (pistolShootSound == null)
            {
                pistolShootSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav");
            }
            if (pistolShootVariations == null || pistolShootVariations.Length == 0)
            {
                pistolShootVariations = new AudioClip[]
                {
                    UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav"),
                    UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_02.wav"),
                    UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_03.wav")
                };
            }
            if (pistolReloadSound == null)
            {
                pistolReloadSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_04_magIn.wav");
            }
            if (pistolEquipSound == null)
            {
                pistolEquipSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_01.wav");
            }
            if (grenadeThrowSound == null)
            {
                grenadeThrowSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/GrenadeLauncher/sfx_wpn_gl_fire.wav");
            }
            if (grenadeExplosionSound == null)
            {
                grenadeExplosionSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/GrenadeLauncher/sfx_wpn_gl_explosion.wav");
            }
            if (grenadeEquipSound == null)
            {
                grenadeEquipSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_02.wav");
            }
        }
#endif

        private GameObject SpawnSniperPrimary()
        {
            GameObject sniperPrefab = null;
#if UNITY_EDITOR
            sniperPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapons/Sniper_AWP/Prefabs/Weapons/Weapons_PreSet/Recon_P_PreSet.prefab");
#endif
            if (sniperPrefab == null && _weaponSwayTransform != null)
            {
                Transform found = _weaponSwayTransform.Find("AWP_Magnum_Sniper");
                if (found != null) return found.gameObject;
            }

            GameObject sniperObj;
            if (sniperPrefab != null)
            {
                sniperObj = Instantiate(sniperPrefab, _weaponSwayTransform);
                sniperObj.name = "AWP_Magnum_Sniper";
            }
            else
            {
                sniperObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sniperObj.name = "AWP_Fallback_Sniper";
                sniperObj.transform.SetParent(_weaponSwayTransform, false);
                sniperObj.transform.localScale = new Vector3(0.08f, 0.12f, 0.95f);
                SafeDestroy(sniperObj.GetComponent<Collider>());
            }

            // Posisi, rotasi & skala ergonomis AWP di layar (relatif terhadap Weapon_Sway)
            sniperObj.transform.localPosition = new Vector3(-0.02f, 0.01f, 0.08f);
            sniperObj.transform.localRotation = Quaternion.identity;
            sniperObj.transform.localScale = Vector3.one * 0.92f;

            // Pasang Optic_Recon_T sebagai teleskop sniper
#if UNITY_EDITOR
            GameObject opticPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapons/Sniper_AWP/Prefabs/Attachments/Optics/Optics_Recon/Optic_Recon_T.prefab");
            if (opticPrefab != null)
            {
                Transform ironSight = sniperObj.transform.Find("Recon_P_Sight");
                if (ironSight != null) ironSight.gameObject.SetActive(false);

                GameObject opticObj = Instantiate(opticPrefab, sniperObj.transform);
                opticObj.name = "Mounted_Optic_Recon_T";
                opticObj.transform.localPosition = new Vector3(0f, 0.085f, 0.22f);
                opticObj.transform.localRotation = Quaternion.identity;
                opticObj.transform.localScale = Vector3.one;
            }

            GameObject muzzlePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapons/Sniper_AWP/Prefabs/Attachments/Barrels/Muzzles_Recon/Muzzle_Recon_Brake_D.prefab");
            if (muzzlePrefab != null)
            {
                GameObject muzzleObj = Instantiate(muzzlePrefab, sniperObj.transform);
                muzzleObj.name = "Mounted_Muzzle_Recon_Brake";
                muzzleObj.transform.localPosition = new Vector3(0f, 0.0645f, 0.92f);
                muzzleObj.transform.localRotation = Quaternion.identity;
                muzzleObj.transform.localScale = Vector3.one;
            }
#endif

            // Pasang atau ambil komponen FPSWeapon
            FPSWeapon sniperWeapon = sniperObj.GetComponent<FPSWeapon>();
            if (sniperWeapon == null)
            {
                sniperWeapon = sniperObj.AddComponent<FPSWeapon>();
            }

            // Auto-load audio jika belum di-assign
#if UNITY_EDITOR
            if (awpShootSound == null)
            {
                awpShootSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/AWP Sound Effect.wav");
            }
            if (awpReloadSound == null)
            {
                awpReloadSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Csgo AWP Reload Sound effect.wav");
            }
            if (awpScopeSound == null)
            {
                awpScopeSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Csgo AWP Scope in Sound effect.wav");
            }
#endif

            // Konfigurasi AWP: 115 damage, 1.45s cycle, 5 mag, 30 reserve, 3.6s reload
            sniperWeapon.ConfigureAsSniper(
                name: "AWP MAGNUM SNIPER",
                damage: 115f,
                fireInterval: 1.45f,
                magSize: 5,
                reserveAmmo: 30,
                reloadDur: 3.6f,
                shootClip: awpShootSound,
                reloadClip: awpReloadSound,
                scopeClip: awpScopeSound
            );

            if (_rifleGun != null)
            {
                sniperWeapon.InheritHitFeedbackAudio(_rifleGun);
            }

            int vmLayer = LayerMask.NameToLayer("Viewmodel");
            if (vmLayer == -1) vmLayer = 6;
            SetLayerRecursively(sniperObj, vmLayer);
            StripAllColliders(sniperObj);
            FixRenderersMaterials(sniperObj);

            sniperObj.SetActive(false);
            return sniperObj;
        }

        /// <summary>
        /// Mengganti persenjataan slot Primary ke Sniper Rifle AWP.
        /// </summary>
        public void EquipSniperPrimary()
        {
            if (primarySniperObj == null)
            {
                primarySniperObj = SpawnSniperPrimary();
                if (primarySniperObj != null)
                {
                    _sniperGun = primarySniperObj.GetComponent<FPSWeapon>();
                }
            }

            if (primarySniperObj == null) return;

            CurrentPrimaryType = PrimaryWeaponType.Sniper;
            primaryWeaponObj = primarySniperObj;
            _primaryGun = _sniperGun;

            if (primaryRifleObj != null) primaryRifleObj.SetActive(false);

            if (CurrentSlot == WeaponSlot.Primary || IsSwitching)
            {
                if (_switchRoutine != null) { StopCoroutine(_switchRoutine); _switchRoutine = null; IsSwitching = false; }
                SelectSlotImmediate(WeaponSlot.Primary);
            }
            else
            {
                SwitchToSlot(WeaponSlot.Primary);
            }
        }

        /// <summary>
        /// Mengganti persenjataan slot Primary kembali ke Senapan Serbu SMG-K.
        /// </summary>
        public void EquipRiflePrimary()
        {
            if (primaryRifleObj == null) return;

            CurrentPrimaryType = PrimaryWeaponType.Rifle;
            primaryWeaponObj = primaryRifleObj;
            _primaryGun = _rifleGun;

            if (primarySniperObj != null) primarySniperObj.SetActive(false);

            if (CurrentSlot == WeaponSlot.Primary || IsSwitching)
            {
                if (_switchRoutine != null) { StopCoroutine(_switchRoutine); _switchRoutine = null; IsSwitching = false; }
                SelectSlotImmediate(WeaponSlot.Primary);
            }
            else
            {
                SwitchToSlot(WeaponSlot.Primary);
            }
        }

        private GameObject SpawnPistolSecondary()
        {
            GameObject pistolPrefab = null;
#if UNITY_EDITOR
            pistolPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapons/Pistol/Prefabs/Weapons/Pistol_A.prefab");
#endif
            if (pistolPrefab == null && _weaponSwayTransform != null)
            {
                Transform foundPistol = _weaponSwayTransform.Find("Pistol_A");
                if (foundPistol != null) return foundPistol.gameObject;
            }

            GameObject pistolObj;
            if (pistolPrefab != null)
            {
                pistolObj = Instantiate(pistolPrefab, _weaponSwayTransform);
                pistolObj.name = "Pistol_A_Secondary";
            }
            else
            {
                // Fallback sederhana jika prefab tidak ditemukan
                pistolObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pistolObj.name = "Pistol_Fallback";
                pistolObj.transform.SetParent(_weaponSwayTransform, false);
                pistolObj.transform.localScale = new Vector3(0.08f, 0.14f, 0.28f);
                SafeDestroy(pistolObj.GetComponent<Collider>());
            }

            // Posisi, rotasi & skala ergonomis Pistol di layar (relatif terhadap Weapon_Holder)
            pistolObj.transform.localPosition = new Vector3(-0.02f, 0.02f, 0.06f);
            pistolObj.transform.localRotation = Quaternion.identity;
            pistolObj.transform.localScale = Vector3.one * 0.95f;

            // Pasang komponen FPSWeapon untuk pistol
            FPSWeapon pistolWeapon = pistolObj.GetComponent<FPSWeapon>();
            if (pistolWeapon == null)
            {
                pistolWeapon = pistolObj.AddComponent<FPSWeapon>();
            }

            // Konfigurasi statistik Pistol_A:
            // 38 damage, 0.22s fire rate (semi-auto), 12/36 ammo, 1.6s reload, akurasi tinggi
            pistolWeapon.ConfigureWeaponStats(
                name: "PISTOL-A",
                damage: 38f,
                rateOfFire: 0.22f,
                magSize: 12,
                reserveAmmo: 36,
                reloadDur: 1.6f,
                spread: 0.0018f,
                maxSpread: 0.038f,
                pitchKick: 1.8f,
                yawKick: 0.35f,
                kickbackDist: 0.045f,
                kickbackUpDist: 0.02f
            );

            // Integrasi SFX Handgun nyata & warisan hitmarker audio
            pistolWeapon.SetWeaponAudio(pistolShootSound, pistolReloadSound, pistolShootVariations, pistolEquipSound);
            if (_primaryGun != null)
            {
                pistolWeapon.InheritHitFeedbackAudio(_primaryGun);
            }

            return pistolObj;
        }

        private GameObject SpawnKnifeViewmodel()
        {
            GameObject knifePrefab = null;
#if UNITY_EDITOR
            knifePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapons/Knife/Prefabs/Knife_Blue/Knife_SciFi_Pack1_03_FREE.prefab");
#endif
            if (knifePrefab == null && _weaponSwayTransform != null)
            {
                Transform found = _weaponSwayTransform.Find("Combat_Knife_Viewmodel");
                if (found != null) return found.gameObject;
            }

            GameObject knifeObj;
            if (knifePrefab != null)
            {
                knifeObj = Instantiate(knifePrefab, _weaponSwayTransform);
                knifeObj.name = "Combat_Knife_Viewmodel";
            }
            else
            {
                knifeObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                knifeObj.name = "Knife_Fallback_Viewmodel";
                knifeObj.transform.SetParent(_weaponSwayTransform, false);
                knifeObj.transform.localScale = new Vector3(0.04f, 0.08f, 0.35f);
                SafeDestroy(knifeObj.GetComponent<Collider>());
            }

            // Posisi, rotasi & skala ergonomis pisau taktis di sudut kanan bawah pandangan (relatif terhadap Weapon_Holder)
            knifeObj.transform.localPosition = new Vector3(0.01f, 0.02f, 0.06f);
            knifeObj.transform.localRotation = Quaternion.Euler(-10f, 25f, -15f);
            knifeObj.transform.localScale = Vector3.one * 1.25f;

            // Hapus seluruh collider agar pisau tidak memblokir raycast tembakan senjata
            Collider[] cols = knifeObj.GetComponentsInChildren<Collider>();
            foreach (var c in cols) SafeDestroy(c);

            FPSKnife knifeComp = knifeObj.GetComponent<FPSKnife>();
            if (knifeComp == null)
            {
                knifeComp = knifeObj.AddComponent<FPSKnife>();
            }
            knifeComp.SetDefaultPosition(knifeObj.transform.localPosition);

            return knifeObj;
        }

        private GameObject SpawnGrenadeViewmodel()
        {
            GameObject nadePrefab = null;
#if UNITY_EDITOR
            nadePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/Grenades/Prefabs/Cosmic_Retro_Grenades_Pack_2.prefab");
#endif
            GameObject nadeObj;
            if (nadePrefab != null)
            {
                nadeObj = Instantiate(nadePrefab, _weaponSwayTransform);
                nadeObj.name = "Frag_Grenade_Viewmodel";
            }
            else
            {
                nadeObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                nadeObj.name = "Grenade_Fallback_Viewmodel";
                nadeObj.transform.SetParent(_weaponSwayTransform, false);
                nadeObj.transform.localScale = Vector3.one * 0.12f;
                SafeDestroy(nadeObj.GetComponent<Collider>());
            }

            nadeObj.transform.localPosition = new Vector3(-0.03f, 0.02f, 0.03f);
            nadeObj.transform.localRotation = Quaternion.Euler(15f, -30f, 0f);
            nadeObj.transform.localScale = Vector3.one * 1.0f;

            // Hapus collider bawaan viewmodel agar tidak mengganggu raycast
            Collider[] cols = nadeObj.GetComponentsInChildren<Collider>();
            foreach (var c in cols) SafeDestroy(c);

            return nadeObj;
        }

        private GameObject SpawnC4Viewmodel()
        {
            GameObject c4Prefab = null;
#if UNITY_EDITOR
            c4Prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/Explosives/Prefabs/Dynamite_Multi.prefab");
            if (c4Prefab == null)
            {
                c4Prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/Explosives/Models/Dynamite_Multi.fbx");
            }
#endif
            GameObject c4Obj;
            if (c4Prefab != null)
            {
                c4Obj = Instantiate(c4Prefab, _weaponSwayTransform);
                c4Obj.name = "C4_Dynamite_Viewmodel";
            }
            else
            {
                c4Obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c4Obj.name = "C4_Fallback_Viewmodel";
                c4Obj.transform.SetParent(_weaponSwayTransform, false);
                c4Obj.transform.localScale = new Vector3(0.2f, 0.08f, 0.2f);
                SafeDestroy(c4Obj.GetComponent<Collider>());
            }

            c4Obj.transform.localPosition = new Vector3(-0.04f, 0.01f, 0.02f);
            c4Obj.transform.localRotation = Quaternion.Euler(20f, -20f, 0f);
            c4Obj.transform.localScale = Vector3.one * 0.9f;

            Collider[] cols = c4Obj.GetComponentsInChildren<Collider>();
            foreach (var c in cols) SafeDestroy(c);

            return c4Obj;
        }

        private void HandleSlotSwitchInput()
        {
            if (IsSwitching || WeaponsLocked) return;
            if (FPSFramework.UI.FPSMenuManager.Instance != null && !FPSFramework.UI.FPSMenuManager.Instance.IsCombatAllowed) return;
            if (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.IsBuyMenuOpen) return;

            // Tombol angka 1, 2, 3, 4, 5 via New Input System
            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) SwitchToSlot(WeaponSlot.Primary);
                else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) SwitchToSlot(WeaponSlot.Secondary);
                else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame) SwitchToSlot(WeaponSlot.Melee);
                else if (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame) SwitchToSlot(WeaponSlot.Grenade);
                else if (Keyboard.current.digit5Key.wasPressedThisFrame || Keyboard.current.numpad5Key.wasPressedThisFrame) SwitchToSlot(WeaponSlot.C4);
            }

            // Mouse Scroll Wheel via New Input System (Rotasi slot mulus / seamless cycling)
            if (Mouse.current != null && Time.time >= _nextScrollSwitchTime)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f)
                {
                    _nextScrollSwitchTime = Time.time + 0.1f;

                    // Buat daftar slot yang valid dan tersedia saat ini
                    List<WeaponSlot> available = new List<WeaponSlot>(5)
                    {
                        WeaponSlot.Primary,
                        WeaponSlot.Secondary,
                        WeaponSlot.Melee
                    };

                    if (GrenadeCount > 0)
                    {
                        available.Add(WeaponSlot.Grenade);
                    }

                    if (HasC4)
                    {
                        available.Add(WeaponSlot.C4);
                    }

                    int currentIdx = available.IndexOf(CurrentSlot);
                    if (currentIdx < 0) currentIdx = 0;

                    int targetIdx;
                    if (scroll > 0f)
                    {
                        // Scroll Up: Senjata sebelumnya (wrap-around)
                        targetIdx = (currentIdx - 1 + available.Count) % available.Count;
                    }
                    else
                    {
                        // Scroll Down: Senjata berikutnya (wrap-around)
                        targetIdx = (currentIdx + 1) % available.Count;
                    }

                    SwitchToSlot(available[targetIdx]);
                }
            }
        }

        public void SwitchToSlot(WeaponSlot targetSlot)
        {
            if (targetSlot == CurrentSlot || IsSwitching) return;

            // Validasi slot granat & C4
            if (targetSlot == WeaponSlot.Grenade && GrenadeCount <= 0)
            {
                return; // Tidak punya granat
            }
            if (targetSlot == WeaponSlot.C4 && !HasC4)
            {
                // Pemain CT tidak membawa C4 secara default (hanya jika mengambil bom)
                return;
            }

            if (_switchRoutine != null) StopCoroutine(_switchRoutine);
            _switchRoutine = StartCoroutine(SwitchWeaponRoutine(targetSlot));
        }

        private IEnumerator SwitchWeaponRoutine(WeaponSlot targetSlot)
        {
            IsSwitching = true;
            GameObject currentObj = GetWeaponObject(CurrentSlot);
            GameObject nextObj = GetWeaponObject(targetSlot);

            // 1. Kunci penembakan senjata aktif dan batalkan proses reload jika sedang berlangsung
            if (ActiveGun != null)
            {
                ActiveGun.CancelReload();
                ActiveGun.FiringLocked = true;
            }
            if (_knifeWeapon != null) _knifeWeapon.AttackLocked = true;

            // 2. Animasi Holster (Turunkan senjata lama)
            if (currentObj != null)
            {
                FPSWeapon currentGun = currentObj.GetComponent<FPSWeapon>();
                if (currentGun != null) currentGun.CancelReload();

                Vector3 origPos = currentObj.transform.localPosition;
                Vector3 downPos = origPos + Vector3.down * 0.14f;
                float t = 0f;
                float halfDur = switchDuration * 0.45f;

                while (t < halfDur)
                {
                    t += Time.deltaTime;
                    currentObj.transform.localPosition = Vector3.Lerp(origPos, downPos, t / halfDur);
                    yield return null;
                }
                currentObj.transform.localPosition = origPos;
                currentObj.SetActive(false);
            }

            // 3. Aktifkan senjata baru
            CurrentSlot = targetSlot;
            UpdateActiveGunReference();

            if (nextObj != null)
            {
                nextObj.SetActive(true);
                Vector3 targetPos = nextObj.transform.localPosition;
                Vector3 startPos = targetPos + Vector3.down * 0.14f;
                nextObj.transform.localPosition = startPos;

                // Mainkan suara equip / foley senjata baru
                if (ActiveGun != null)
                {
                    ActiveGun.PlayEquipSound();
                }
                else if (targetSlot == WeaponSlot.Melee && _knifeWeapon != null)
                {
                    _knifeWeapon.PlayEquipSound();
                }
                else if (targetSlot == WeaponSlot.Grenade && grenadeEquipSound != null && _managerAudioSource != null)
                {
                    _managerAudioSource.pitch = Random.Range(0.97f, 1.03f);
                    _managerAudioSource.PlayOneShot(grenadeEquipSound, 0.75f);
                }

                float t = 0f;
                float halfDur = switchDuration * 0.55f;

                while (t < halfDur)
                {
                    t += Time.deltaTime;
                    nextObj.transform.localPosition = Vector3.Lerp(startPos, targetPos, t / halfDur);
                    yield return null;
                }
                nextObj.transform.localPosition = targetPos;
            }

            // 4. Buka kembali kunci penembakan HANYA jika aksi kombat tidak sedang diblokir
            bool blocked = IsCombatActionBlocked();
            if (ActiveGun != null) ActiveGun.FiringLocked = blocked;
            if (_knifeWeapon != null) _knifeWeapon.AttackLocked = blocked;

            IsSwitching = false;
            OnWeaponSwitched?.Invoke(CurrentSlot);
        }

        private void SelectSlotImmediate(WeaponSlot slot)
        {
            if (ActiveGun != null) ActiveGun.CancelReload();

            CurrentSlot = slot;

            if (primaryRifleObj != null) primaryRifleObj.SetActive(slot == WeaponSlot.Primary && CurrentPrimaryType == PrimaryWeaponType.Rifle);
            if (primarySniperObj != null) primarySniperObj.SetActive(slot == WeaponSlot.Primary && CurrentPrimaryType == PrimaryWeaponType.Sniper);
            if (secondaryWeaponObj != null) secondaryWeaponObj.SetActive(slot == WeaponSlot.Secondary);
            if (knifeViewmodelObj != null) knifeViewmodelObj.SetActive(slot == WeaponSlot.Melee);
            if (grenadeViewmodelObj != null) grenadeViewmodelObj.SetActive(slot == WeaponSlot.Grenade);
            if (c4ViewmodelObj != null) c4ViewmodelObj.SetActive(slot == WeaponSlot.C4);

            UpdateActiveGunReference();
            bool blocked = IsCombatActionBlocked();
            if (ActiveGun != null) ActiveGun.FiringLocked = blocked;
            if (_knifeWeapon != null) _knifeWeapon.AttackLocked = blocked;

            OnWeaponSwitched?.Invoke(CurrentSlot);
        }

        private void UpdateActiveGunReference()
        {
            if (CurrentSlot == WeaponSlot.Primary) ActiveGun = _primaryGun;
            else if (CurrentSlot == WeaponSlot.Secondary) ActiveGun = _secondaryGun;
            else ActiveGun = null;
        }

        private GameObject GetWeaponObject(WeaponSlot slot)
        {
            switch (slot)
            {
                case WeaponSlot.Primary:
                    return (CurrentPrimaryType == PrimaryWeaponType.Sniper && primarySniperObj != null) ? primarySniperObj : (primaryRifleObj != null ? primaryRifleObj : primaryWeaponObj);
                case WeaponSlot.Secondary: return secondaryWeaponObj;
                case WeaponSlot.Melee: return knifeViewmodelObj;
                case WeaponSlot.Grenade: return grenadeViewmodelObj;
                case WeaponSlot.C4: return c4ViewmodelObj;
                default: return primaryWeaponObj;
            }
        }

        private void HandleGrenadeInput()
        {
            if (CurrentSlot != WeaponSlot.Grenade || GrenadeCount <= 0 || IsSwitching) return;
            if (IsCombatActionBlocked()) return;

            if (Mouse.current == null) return;

            // Klik Kiri: Lempar Jauh (18 m/s)
            if (Mouse.current.leftButton.wasPressedThisFrame && Time.time >= _nextThrowTime)
            {
                ThrowGrenade(18.0f);
            }
            // Klik Kanan: Lambung Dekat (8 m/s)
            else if (Mouse.current.rightButton.wasPressedThisFrame && Time.time >= _nextThrowTime)
            {
                ThrowGrenade(8.0f);
            }
        }

        private void ThrowGrenade(float speed)
        {
            _nextThrowTime = Time.time + 0.8f;
            GrenadeCount--;
            OnGrenadeCountChanged?.Invoke(GrenadeCount);
            OnAnyGrenadeThrown?.Invoke();

            Camera cam = _mainCamera != null ? _mainCamera : Camera.main;
            if (cam == null) return;
            Vector3 spawnPos = cam.transform.position + cam.transform.forward * 0.5f + cam.transform.right * 0.15f;
            Vector3 throwDir = cam.transform.forward + cam.transform.up * 0.08f;
            throwDir.Normalize();

            // Spawn proyektil granat di dunia
            GameObject projectileObj;
            GameObject nadePrefab = null;
#if UNITY_EDITOR
            nadePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/Grenades/Prefabs/Cosmic_Retro_Grenades_Pack_2.prefab");
#endif
            if (nadePrefab != null)
            {
                projectileObj = Instantiate(nadePrefab, spawnPos, cam.transform.rotation);
                projectileObj.name = "Active_Thrown_Grenade";
            }
            else
            {
                projectileObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                projectileObj.name = "Active_Thrown_Grenade";
                projectileObj.transform.position = spawnPos;
                projectileObj.transform.localScale = Vector3.one * 0.22f;
            }

            // Audio suara lemparan granat
            if (grenadeThrowSound != null && _managerAudioSource != null)
            {
                _managerAudioSource.pitch = Random.Range(0.96f, 1.04f);
                _managerAudioSource.PlayOneShot(grenadeThrowSound, 0.9f);
            }

            ThrownGrenade nadeComp = projectileObj.GetComponent<ThrownGrenade>();
            if (nadeComp == null)
            {
                nadeComp = projectileObj.AddComponent<ThrownGrenade>();
            }

            if (grenadeExplosionSound != null)
            {
                nadeComp.SetExplosionSound(grenadeExplosionSound);
            }

            Vector3 velocity = throwDir * speed;
            Vector3 angularVelocity = new Vector3(Random.Range(-10f, 10f), Random.Range(-10f, 10f), Random.Range(-10f, 10f));
            nadeComp.InitializeVelocity(velocity, angularVelocity);

            // Sembunyikan viewmodel granat dan otomatis ganti ke senjata utama
            if (grenadeViewmodelObj != null) grenadeViewmodelObj.SetActive(false);
            if (_autoSwitchRoutine != null) StopCoroutine(_autoSwitchRoutine);
            _autoSwitchRoutine = StartCoroutine(AutoSwitchAfterThrowRoutine());
        }

        private IEnumerator AutoSwitchAfterThrowRoutine()
        {
            yield return new WaitForSeconds(0.35f);
            while (IsSwitching)
            {
                yield return null;
            }
            _autoSwitchRoutine = null;
            if (CurrentSlot == WeaponSlot.Grenade && GrenadeCount <= 0)
            {
                SwitchToSlot(WeaponSlot.Primary);
            }
        }

        /// <summary>
        /// Menambahkan amunisi granat tanpa mereset loadout atau memicu penggantian slot senjata aktif.
        /// </summary>
        public void AddGrenade(int amount = 1)
        {
            GrenadeCount = Mathf.Clamp(GrenadeCount + amount, 0, 1);
            OnGrenadeCountChanged?.Invoke(GrenadeCount);
        }

        /// <summary>
        /// Mengisi ulang amunisi seluruh senjata api (save-round) tanpa mengganggu coroutine VFX atau slot aktif.
        /// </summary>
        public void RefillAllFirearmsAmmo()
        {
            if (_rifleGun != null) _rifleGun.RefillAmmoOnly();
            if (_sniperGun != null) _sniperGun.RefillAmmoOnly();
            if (_secondaryGun != null) _secondaryGun.RefillAmmoOnly();
        }

        /// <summary>
        /// Mengatur ulang loadout senjata dan amunisi saat awal ronde baru (dipanggil saat gugur / restart).
        /// </summary>
        public void ResetRoundLoadout()
        {
            if (_switchRoutine != null) { StopCoroutine(_switchRoutine); _switchRoutine = null; }
            if (_autoSwitchRoutine != null) { StopCoroutine(_autoSwitchRoutine); _autoSwitchRoutine = null; }
            IsSwitching = false;

            GrenadeCount = startingGrenadeCount;
            OnGrenadeCountChanged?.Invoke(GrenadeCount);

            // Reset senjata utama kembali ke Rifle (cegah pemain mati menyimpan AWP gratis)
            if (primaryRifleObj != null)
            {
                CurrentPrimaryType = PrimaryWeaponType.Rifle;
                primaryWeaponObj = primaryRifleObj;
                _primaryGun = _rifleGun;
            }

            if (_rifleGun != null) _rifleGun.ResetAmmoAndRecoil();
            if (_sniperGun != null) _sniperGun.ResetAmmoAndRecoil();
            if (_secondaryGun != null) _secondaryGun.ResetAmmoAndRecoil();

            SelectSlotImmediate(WeaponSlot.Primary);
        }

        public static void FixRenderersMaterials(GameObject root)
        {
            if (root == null) return;
            Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null) return;

            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m != null && (m.shader == null || m.shader.name == "Standard" || m.shader.name.Contains("Error") || m.shader.name.Contains("InternalErrorShader") || !m.HasProperty("_BaseMap")))
                    {
                        Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                        Color col = m.HasProperty("_Color") ? m.color : Color.white;
                        m.shader = urpShader;
                        if (tex != null)
                        {
                            m.SetTexture("_BaseMap", tex);
                            m.SetTexture("_MainTex", tex);
                        }
                        m.SetColor("_BaseColor", col);
                        changed = true;
                    }
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        public static void SetLayerRecursively(GameObject obj, int newLayer)
        {
            if (obj == null) return;
            obj.layer = newLayer;
            foreach (Transform child in obj.transform)
            {
                if (child != null)
                {
                    SetLayerRecursively(child.gameObject, newLayer);
                }
            }
        }

        public static void StripAllColliders(GameObject obj)
        {
            if (obj == null) return;
            Collider[] cols = obj.GetComponentsInChildren<Collider>(true);
            foreach (var c in cols)
            {
                SafeDestroy(c);
            }
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
