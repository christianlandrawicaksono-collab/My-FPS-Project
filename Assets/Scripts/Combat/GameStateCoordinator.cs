using System;
using UnityEngine;
using FPSFramework.Player;

namespace FPSFramework.Combat
{
    public enum GameState
    {
        MainMenu,
        Paused,
        BuyMenu,
        FreezeTime,
        Active,
        RoundEnd,
        MatchOver,
        Dead
    }

    /// <summary>
    /// Pemilik tunggal (Single Source of Truth) untuk state permainan dan lock sistem:
    /// Time.timeScale, Cursor.lockState/visible, CameraLookLocked, WeaponsLocked, dan MovementLocked.
    /// Menghindari konflik toggle manual antar FPSMenuManager, FPSEconomyManager, TacticalRoundManager,
    /// PlantedC4, dan FPSCameraController.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class GameStateCoordinator : MonoBehaviour
    {
        private static GameStateCoordinator _instance;
        private static bool _isQuitting;

        public static GameStateCoordinator ExistingInstance => _instance;

        public static GameStateCoordinator Instance
        {
            get
            {
                if (_isQuitting) return null;
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<GameStateCoordinator>();
                    if (_instance == null && Application.isPlaying)
                    {
                        GameObject go = new GameObject("GameStateCoordinator");
                        _instance = go.AddComponent<GameStateCoordinator>();
                    }
                }
                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _isQuitting = false;
            OnGameStateChanged = null;
        }

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public RoundState UnderlyingRoundState => _hasRoundManager ? _roundState : RoundState.RoundActive;

        public bool IsMatchStarted => _isMatchStarted;
        public bool IsTransitioningFlyIn => _isTransitioningFlyIn;
        public bool IsPaused => _isPaused;
        public bool IsBuyMenuOpen => _isBuyMenuOpen;
        public bool IsPlayerDead => _isPlayerDead;
        public bool IsDefuseLockActive => _isDefuseLockActive;

        /// <summary>
        /// True ketika tampilan gameplay aktif (HUD & Radar ditampilkan; bukan MainMenu, FlyIn, atau Pause/Submenu).
        /// Mempertahankan semantik lama FPSMenuManager.IsCombatAllowed.
        /// </summary>
        public bool IsInMatchView => _isMatchStarted && !_isTransitioningFlyIn && !_isPaused;

        /// <summary>
        /// True hanya saat pemain benar-benar boleh menembak, menyerang, atau melempar granat.
        /// </summary>
        public bool IsCombatAllowed => CurrentState == GameState.Active && !_isDefuseLockActive;

        /// <summary>
        /// True saat pemain boleh mengganti slot senjata.
        /// </summary>
        public bool CanSwitchWeapons => CurrentState == GameState.Active && !_isDefuseLockActive;

        /// <summary>
        /// True saat Buy Menu boleh dibuka (fase FreezeTime atau RoundActive ketika tidak Pause/Mati/MainMenu).
        /// </summary>
        public bool CanOpenBuyMenu =>
            _isMatchStarted &&
            !_isTransitioningFlyIn &&
            !_isPaused &&
            !_isPlayerDead &&
            (UnderlyingRoundState == RoundState.FreezeTime || UnderlyingRoundState == RoundState.RoundActive);

        /// <summary>
        /// True saat pemain boleh berinteraksi dengan objek dunia seperti defuse C4.
        /// </summary>
        public bool CanPerformWorldInteraction => CurrentState == GameState.Active;

        public bool ShouldLockCursor { get; private set; } = false;
        public bool IsCameraLookLocked { get; private set; } = true;
        public bool IsWeaponsLocked { get; private set; } = true;
        public bool IsMovementLocked { get; private set; } = true;

        /// <summary>
        /// Event saat state efektif berubah: (previousState, newState).
        /// </summary>
        public static event Action<GameState, GameState> OnGameStateChanged;

        // Domain truth flags (diisi oleh masing-masing subsystem)
        private bool _isMatchStarted = false;
        private bool _isTransitioningFlyIn = false;
        private bool _isPaused = false;
        private bool _isBuyMenuOpen = false;
        private bool _hasRoundManager = false;
        private RoundState _roundState = RoundState.FreezeTime;
        private bool _isPlayerDead = false;
        private bool _isDefuseLockActive = false;
        private bool _hasAppliedOnce = false;

        // Cached player references
        private FPSCameraController _cachedCamera;
        private FPSWeaponManager _cachedWeaponManager;
        private FPSMovementController _cachedMovement;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            SyncFromExistingSystems();
            RefreshState();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                Time.timeScale = 1.0f;
                _instance = null;
            }
        }

        private void SyncFromExistingSystems()
        {
            if (TacticalRoundManager.Instance != null)
            {
                _hasRoundManager = true;
                _roundState = TacticalRoundManager.Instance.State;
            }
            if (FPSEconomyManager.Instance != null)
            {
                _isBuyMenuOpen = FPSEconomyManager.Instance.IsBuyMenuOpen;
            }
        }

        public void SetMenuState(bool isMatchStarted, bool isPaused, bool isTransitioningFlyIn)
        {
            _isMatchStarted = isMatchStarted;
            _isPaused = isPaused;
            _isTransitioningFlyIn = isTransitioningFlyIn;

            if (!isMatchStarted || isPaused || isTransitioningFlyIn)
            {
                _isBuyMenuOpen = false;
            }

            RefreshState();
        }

        public void SetBuyMenuOpen(bool isOpen)
        {
            _isBuyMenuOpen = isOpen && CanOpenBuyMenu;
            RefreshState();
        }

        public void SetRoundState(RoundState roundState)
        {
            _hasRoundManager = true;
            _roundState = roundState;

            if (roundState == RoundState.RoundEnd || roundState == RoundState.MatchOver)
            {
                _isBuyMenuOpen = false;
                _isDefuseLockActive = false;
            }
            else if (roundState == RoundState.FreezeTime)
            {
                _isDefuseLockActive = false;
            }

            RefreshState();
        }

        public void ClearRoundManager()
        {
            _hasRoundManager = false;
            _roundState = RoundState.RoundActive;
            RefreshState();
        }

        public void SetPlayerDead(bool isDead)
        {
            _isPlayerDead = isDead;
            if (isDead)
            {
                _isBuyMenuOpen = false;
                _isDefuseLockActive = false;
            }
            RefreshState();
        }

        public void SetDefuseWeaponLock(bool locked)
        {
            if (_isDefuseLockActive == locked) return;
            _isDefuseLockActive = locked;
            RefreshState();
        }

        /// <summary>
        /// Mengunci ulang kursor jika state saat ini memang mensyaratkan kursor terkunci
        /// (contoh: klik jendela game setelah Alt-Tab).
        /// </summary>
        public void RequestCursorRelock()
        {
            if (ShouldLockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        /// <summary>
        /// Menerapkan ulang lock & cursor untuk sistem pemain yang baru aktif/inisialisasi (mis. di Start()).
        /// </summary>
        public void ReapplyLocks()
        {
            ApplyState(CurrentState);
        }

        public void RefreshState()
        {
            GameState previous = CurrentState;
            GameState resolved = ResolveState();
            CurrentState = resolved;

            ApplyState(resolved);

            if (!_hasAppliedOnce || previous != resolved)
            {
                _hasAppliedOnce = true;
                OnGameStateChanged?.Invoke(previous, resolved);
            }
        }

        private GameState ResolveState()
        {
            if (!_isMatchStarted || _isTransitioningFlyIn)
            {
                return GameState.MainMenu;
            }

            if (_isPaused)
            {
                return GameState.Paused;
            }

            RoundState effectiveRound = UnderlyingRoundState;

            if (effectiveRound == RoundState.MatchOver)
            {
                return GameState.MatchOver;
            }

            if (effectiveRound == RoundState.RoundEnd)
            {
                return GameState.RoundEnd;
            }

            if (_isPlayerDead)
            {
                return GameState.Dead;
            }

            if (_isBuyMenuOpen)
            {
                return GameState.BuyMenu;
            }

            if (effectiveRound == RoundState.FreezeTime)
            {
                return GameState.FreezeTime;
            }

            return GameState.Active;
        }

        private void ApplyState(GameState state)
        {
            float targetTimeScale = 1.0f;
            bool lockCursor = true;
            bool lockLook = false;
            bool lockWeapons = false;
            bool lockMovement = false;

            RoundState effectiveRound = UnderlyingRoundState;

            switch (state)
            {
                case GameState.MainMenu:
                    targetTimeScale = 1.0f;
                    lockCursor = _isTransitioningFlyIn;
                    lockLook = true;
                    lockWeapons = true;
                    lockMovement = true;
                    break;

                case GameState.Paused:
                    targetTimeScale = 0.0f;
                    lockCursor = false;
                    lockLook = true;
                    lockWeapons = true;
                    lockMovement = true;
                    break;

                case GameState.BuyMenu:
                    targetTimeScale = 1.0f;
                    lockCursor = false;
                    lockLook = true;
                    lockWeapons = true;
                    lockMovement = effectiveRound != RoundState.RoundActive;
                    break;

                case GameState.FreezeTime:
                    targetTimeScale = 1.0f;
                    lockCursor = true;
                    lockLook = false;
                    lockWeapons = true;
                    lockMovement = true;
                    break;

                case GameState.Active:
                    targetTimeScale = 1.0f;
                    lockCursor = true;
                    lockLook = false;
                    lockWeapons = _isDefuseLockActive;
                    lockMovement = false;
                    break;

                case GameState.RoundEnd:
                case GameState.MatchOver:
                    targetTimeScale = 1.0f;
                    lockCursor = true;
                    lockLook = false;
                    lockWeapons = true;
                    lockMovement = true;
                    break;

                case GameState.Dead:
                    targetTimeScale = 1.0f;
                    lockCursor = true;
                    lockLook = true;
                    lockWeapons = true;
                    lockMovement = true;
                    break;
            }

            Time.timeScale = targetTimeScale;
            ShouldLockCursor = lockCursor;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;

            IsCameraLookLocked = lockLook;
            IsWeaponsLocked = lockWeapons;
            IsMovementLocked = lockMovement;

            ApplyLocksToPlayerSystems(lockLook, lockWeapons, lockMovement);

            FPSInputReader input = FPSInputReader.Instance;
            if (input != null)
            {
                if (lockMovement) input.ClearMovementTriggers();
                if (lockWeapons) input.ClearCombatTriggers();
            }
        }

        private void ApplyLocksToPlayerSystems(bool lockLook, bool lockWeapons, bool lockMovement)
        {
            if (_cachedCamera == null) _cachedCamera = FPSCameraController.Instance;
            if (_cachedCamera != null)
            {
                _cachedCamera.CameraLookLocked = lockLook;
            }

            if (_cachedWeaponManager == null) _cachedWeaponManager = FPSWeaponManager.Instance;
            if (_cachedWeaponManager != null)
            {
                _cachedWeaponManager.SetWeaponsLocked(lockWeapons);
            }

            if (_cachedMovement == null) _cachedMovement = FindAnyObjectByType<FPSMovementController>();
            if (_cachedMovement != null)
            {
                _cachedMovement.MovementLocked = lockMovement;
            }
        }
    }
}
