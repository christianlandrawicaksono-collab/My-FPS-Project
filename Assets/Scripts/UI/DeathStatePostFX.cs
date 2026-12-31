using FPSFramework.Combat;
using FPSFramework.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FPSFramework.UI
{
    /// <summary>
    /// Mengendalikan efek post-processing URP saat pemain tewas (Death State):
    /// - Membuat Global Volume prioritas tinggi (priority=10) dengan VolumeProfile runtime (tidak menyentuh CS2_TrainingProfile.asset).
    /// - Blend halus ColorAdjustments.saturation (4 -> -100) + vignette crimson gelap saat mati.
    /// - Selalu memulihkan weight = 0 saat respawn, FreezeTime, MainMenu, Restart, atau OnDestroy.
    /// </summary>
    [DisallowMultipleComponent]
    public class DeathStatePostFX : MonoBehaviour
    {
        public static DeathStatePostFX Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        [Header("Blend Settings")]
        [SerializeField] private float blendInSpeed = 3.2f;
        [SerializeField] private float blendOutSpeed = 6.0f;
        [SerializeField] private float targetSaturation = -100f;
        [SerializeField] private float targetContrast = 14f;
        [SerializeField] private float targetPostExposure = -0.25f;
        [SerializeField] private float targetVignetteIntensity = 0.42f;
        [SerializeField] private Color targetVignetteColor = new Color32(46, 8, 8, 255);

        private Volume _deathVolume;
        private VolumeProfile _runtimeProfile;
        private PlayerHealth _playerHealth;
        private float _targetWeight;
        private float _currentWeight;
        private bool _isPlayerDeadVisual;

        public float CurrentWeight => _currentWeight;
        public float TargetWeight => _targetWeight;
        public Volume DeathVolume => _deathVolume;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            EnsureRuntimeVolume();
        }

        private void OnEnable()
        {
            EnsureRuntimeVolume();
            BindEvents();
        }

        private void Start()
        {
            FindPlayerHealth();
        }

        private void OnDisable()
        {
            UnbindEvents();
            SetWeightImmediate(0f);
        }

        private void OnDestroy()
        {
            UnbindEvents();
            if (_runtimeProfile != null)
            {
                Destroy(_runtimeProfile);
                _runtimeProfile = null;
            }
            if (_deathVolume != null)
            {
                Destroy(_deathVolume.gameObject);
                _deathVolume = null;
            }
            if (Instance == this) Instance = null;
        }

        private void EnsureRuntimeVolume()
        {
            if (_deathVolume != null && _runtimeProfile != null) return;

            GameObject volGo = new GameObject("DeathState_Volume");
            volGo.layer = 0; // Default layer (included in Main Camera volumeLayerMask)
            volGo.transform.SetParent(transform, false);

            _deathVolume = volGo.AddComponent<Volume>();
            _deathVolume.isGlobal = true;
            _deathVolume.priority = 10f;
            _deathVolume.weight = 0f;

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _runtimeProfile.name = "DeathState_RuntimeProfile";

            ColorAdjustments colorAdj = _runtimeProfile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = targetSaturation;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = targetContrast;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = targetPostExposure;
            // Keep hueShift and colorFilter un-overridden so base profile passes through cleanly
            colorAdj.hueShift.overrideState = false;
            colorAdj.colorFilter.overrideState = false;

            Vignette vignette = _runtimeProfile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = targetVignetteIntensity;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.55f;
            vignette.color.overrideState = true;
            vignette.color.value = targetVignetteColor;
            vignette.center.overrideState = false;
            vignette.rounded.overrideState = false;

            _deathVolume.profile = _runtimeProfile;
            _deathVolume.weight = 0f;
            _currentWeight = 0f;
            _targetWeight = 0f;
        }

        private void FindPlayerHealth()
        {
            if (_playerHealth != null) return;
            _playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (_playerHealth != null)
            {
                _playerHealth.OnDied -= HandlePlayerDied;
                _playerHealth.OnRespawned -= HandlePlayerRespawned;
                _playerHealth.OnDied += HandlePlayerDied;
                _playerHealth.OnRespawned += HandlePlayerRespawned;
            }
        }

        private void BindEvents()
        {
            FindPlayerHealth();
            GameStateCoordinator.OnGameStateChanged += HandleGameStateChanged;
            TacticalRoundManager.OnRoundStateChanged += HandleRoundStateChanged;
        }

        private void UnbindEvents()
        {
            if (_playerHealth != null)
            {
                _playerHealth.OnDied -= HandlePlayerDied;
                _playerHealth.OnRespawned -= HandlePlayerRespawned;
            }
            GameStateCoordinator.OnGameStateChanged -= HandleGameStateChanged;
            TacticalRoundManager.OnRoundStateChanged -= HandleRoundStateChanged;
        }

        private void HandlePlayerDied()
        {
            _isPlayerDeadVisual = true;
            _targetWeight = 1f;
        }

        private void HandlePlayerRespawned()
        {
            _isPlayerDeadVisual = false;
            _targetWeight = 0f;
        }

        private void HandleGameStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.MainMenu)
            {
                _isPlayerDeadVisual = false;
                SetWeightImmediate(0f);
                return;
            }

            if (next == GameState.FreezeTime || next == GameState.Active || next == GameState.BuyMenu)
            {
                _isPlayerDeadVisual = false;
                _targetWeight = 0f;
                return;
            }

            if (next == GameState.Dead)
            {
                _isPlayerDeadVisual = true;
                _targetWeight = 1f;
            }
        }

        private void HandleRoundStateChanged(RoundState state)
        {
            if (state == RoundState.FreezeTime)
            {
                _isPlayerDeadVisual = false;
                SetWeightImmediate(0f);
            }
        }

        private void Update()
        {
            if (_deathVolume == null) return;

            if (_playerHealth == null) FindPlayerHealth();

            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm != null && !mm.IsMatchStarted)
            {
                if (_currentWeight > 0f || _targetWeight > 0f)
                {
                    _isPlayerDeadVisual = false;
                    SetWeightImmediate(0f);
                }
                return;
            }

            // Reconcile state cleanly if player is alive again without having missed respawn event
            if (_playerHealth != null && _playerHealth.IsDead)
            {
                _isPlayerDeadVisual = true;
            }
            else if (_playerHealth != null && !_playerHealth.IsDead && !_isPlayerDeadVisual)
            {
                _targetWeight = 0f;
            }

            // Keep visual gray during RoundEnd if player died that round; restore cleanly when next FreezeTime starts
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            if (_isPlayerDeadVisual && rm != null && rm.State == RoundState.FreezeTime)
            {
                _isPlayerDeadVisual = false;
                _targetWeight = 0f;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            float speed = _targetWeight > _currentWeight ? blendInSpeed : blendOutSpeed;
            if (!Mathf.Approximately(_currentWeight, _targetWeight))
            {
                _currentWeight = Mathf.MoveTowards(_currentWeight, _targetWeight, speed * dt);
                _deathVolume.weight = _currentWeight;
            }
        }

        public void SetWeightImmediate(float weight)
        {
            _targetWeight = Mathf.Clamp01(weight);
            _currentWeight = _targetWeight;
            if (_deathVolume != null)
            {
                _deathVolume.weight = _currentWeight;
            }
        }
    }
}
