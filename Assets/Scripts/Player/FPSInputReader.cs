using System;
using UnityEngine;
using UnityEngine.InputSystem;
using FPSFramework.Combat;

namespace FPSFramework.Player
{
    /// <summary>
    /// Membaca seluruh input pemain dari Unity New Input System dan mengeksposnya secara terstruktur.
    /// Berjalan lebih awal (-100) agar seluruh konsumen membaca snapshot frame yang sama,
    /// dan membersihkan seluruh trigger edge-triggered di LateUpdate() agar tidak ada input nyangkut
    /// lintas FreezeTime / Pause / BuyMenu / RoundEnd / MatchOver.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FPSInputReader : MonoBehaviour
    {
        public static FPSInputReader Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [Header("Input Asset (Optional - Akan auto load jika kosong)")]
        [Tooltip("Asset Input Actions. Jika kosong, akan otomatis dicari di Resources atau memakai fallback Keyboard/Mouse.")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Mode Pengaturan")]
        [Tooltip("Jika dicentang, menekan tombol Crouch akan toggle (klik sekali jongkok, klik lagi berdiri). Jika tidak, harus ditahan (hold).")]
        [SerializeField] private bool toggleCrouch = false;

        [Tooltip("Jika dicentang, menekan tombol Walk (Shift) akan toggle.")]
        [SerializeField] private bool toggleWalk = false;

        // Movement & Camera Input Values
        public Vector2 MoveInput { get; private set; }
        public Vector2 LookInput { get; private set; }
        public bool JumpTriggered { get; private set; }
        public bool IsCrouchActive { get; private set; }
        public bool IsWalkActive { get; private set; }

        // Combat Input Values
        public bool IsFireHeld { get; private set; }
        public bool FireTriggered { get; private set; }
        public bool IsScopeHeld { get; private set; }
        public bool ScopeTriggered { get; private set; }
        public bool ReloadTriggered { get; private set; }
        public int RequestedSlot { get; private set; } // 0 = none, 1..5 = slot number
        public float WeaponScrollDelta { get; private set; }

        // World Interaction & UI / System Input Values
        public bool IsInteractHeld { get; private set; }
        public bool IsScoreboardHeld { get; private set; }
        public bool BuyMenuTriggered { get; private set; }
        public bool CancelTriggered { get; private set; }
        public bool DebugTelemetryTriggered { get; private set; }
        public bool LeftClickTriggered { get; private set; }
        public bool RestartOrSkipTriggered { get; private set; }

        // Action references
        private InputActionMap _playerMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _crouchAction;
        private InputAction _sprintAction; // Digunakan sebagai Walk/Silent di tactical shooter
        private InputAction _attackAction;
        private InputAction _scopeAction;
        private InputAction _reloadAction;
        private InputAction _interactAction;
        private InputAction _cancelAction;

        private bool _crouchToggleState;
        private bool _walkToggleState;

        /// <summary>
        /// Event yang dipanggil sesaat ketika tombol Jump ditekan (saat movement tidak terkunci).
        /// </summary>
        public event Action OnJumpEvent;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            InitializeInputActions();
        }

        private void InitializeInputActions()
        {
            // Jika belum di-assign di Inspector, coba cari asset InputSystem_Actions di Resources
            if (inputActions == null)
            {
                inputActions = Resources.Load<InputActionAsset>("InputSystem_Actions");
            }

            if (inputActions != null)
            {
                _playerMap = inputActions.FindActionMap("Player", false);

                if (_playerMap != null)
                {
                    _moveAction = _playerMap.FindAction("Move", false);
                    _lookAction = _playerMap.FindAction("Look", false);
                    _jumpAction = _playerMap.FindAction("Jump", false);
                    _crouchAction = _playerMap.FindAction("Crouch", false);
                    _sprintAction = _playerMap.FindAction("Sprint", false);
                    _attackAction = _playerMap.FindAction("Attack", false);
                    _scopeAction = _playerMap.FindAction("Aim", false) ?? _playerMap.FindAction("Scope", false) ?? _playerMap.FindAction("Fire2", false);
                    _reloadAction = _playerMap.FindAction("Reload", false);
                    _interactAction = _playerMap.FindAction("Interact", false);
                    _cancelAction = _playerMap.FindAction("Cancel", false);

                    BindActionCallbacks();
                    _playerMap.Enable();
                }
                else
                {
                    Debug.LogWarning("[FPSInputReader] Action Map 'Player' tidak ditemukan di InputActionAsset.");
                }
            }
        }

        private void BindActionCallbacks()
        {
            if (_jumpAction != null)
            {
                _jumpAction.performed += OnJumpPerformed;
            }

            if (_crouchAction != null)
            {
                _crouchAction.performed += OnCrouchPerformed;
                _crouchAction.canceled += OnCrouchCanceled;
            }

            if (_sprintAction != null)
            {
                _sprintAction.performed += OnWalkPerformed;
                _sprintAction.canceled += OnWalkCanceled;
            }
        }

        private void UnbindActionCallbacks()
        {
            if (_jumpAction != null)
            {
                _jumpAction.performed -= OnJumpPerformed;
            }

            if (_crouchAction != null)
            {
                _crouchAction.performed -= OnCrouchPerformed;
                _crouchAction.canceled -= OnCrouchCanceled;
            }

            if (_sprintAction != null)
            {
                _sprintAction.performed -= OnWalkPerformed;
                _sprintAction.canceled -= OnWalkCanceled;
            }
        }

        private void OnEnable()
        {
            if (_playerMap != null && !_playerMap.enabled)
            {
                _playerMap.Enable();
            }
        }

        private void OnDisable()
        {
            if (_playerMap != null && _playerMap.enabled)
            {
                _playerMap.Disable();
            }
            ClearAllTransientTriggers();
            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            IsFireHeld = false;
            IsScopeHeld = false;
            IsInteractHeld = false;
            IsScoreboardHeld = false;
            _crouchToggleState = false;
            _walkToggleState = false;
            IsCrouchActive = false;
            IsWalkActive = false;
        }

        private void OnDestroy()
        {
            UnbindActionCallbacks();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            GameStateCoordinator coord = GameStateCoordinator.ExistingInstance;
            bool isTimeRunning = Time.timeScale > 0f;
            bool movementLocked = !isTimeRunning || (coord != null && coord.IsMovementLocked);
            bool lookLocked = !isTimeRunning || (coord != null && coord.IsCameraLookLocked);
            bool weaponsLocked = !isTimeRunning || (coord != null && coord.IsWeaponsLocked);
            bool canInteract = isTimeRunning && (coord == null || coord.CanPerformWorldInteraction);
            bool isInMatchView = isTimeRunning && (coord == null || coord.IsInMatchView);

            // 1. System / UI inputs (selalu dibaca walau timeScale = 0 atau controls locked)
            CancelTriggered = (_cancelAction != null && _cancelAction.WasPressedThisFrame()) ||
                              (kb != null && kb.escapeKey.wasPressedThisFrame);
            DebugTelemetryTriggered = kb != null && kb.f3Key.wasPressedThisFrame;
            LeftClickTriggered = mouse != null && mouse.leftButton.wasPressedThisFrame;
            RestartOrSkipTriggered = LeftClickTriggered || (kb != null && kb.spaceKey.wasPressedThisFrame);

            // Buy Menu toggle ('B') aktif saat match view & waktu berjalan
            BuyMenuTriggered = isInMatchView && kb != null && kb.bKey.wasPressedThisFrame;

            // Tab Scoreboard (hold TAB): tidak memblokir gerak/tembak, otomatis mati saat Pause/MainMenu/BuyMenu
            bool canShowScoreboard = coord == null
                ? isInMatchView
                : (coord.IsInMatchView &&
                   (coord.CurrentState == GameState.FreezeTime ||
                    coord.CurrentState == GameState.Active ||
                    coord.CurrentState == GameState.RoundEnd ||
                    coord.CurrentState == GameState.Dead ||
                    coord.CurrentState == GameState.MatchOver));
            IsScoreboardHeld = canShowScoreboard && kb != null && kb.tabKey.isPressed;

            // 2. Movement Inputs
            if (movementLocked)
            {
                MoveInput = Vector2.zero;
                JumpTriggered = false;
                if (!toggleCrouch) IsCrouchActive = false;
                if (!toggleWalk) IsWalkActive = false;
            }
            else
            {
                MoveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : ReadKeyboardFallbackMove(kb);

                // Fallback Jump ketika InputAction tidak terikat
                if (_jumpAction == null && kb != null && kb.spaceKey.wasPressedThisFrame)
                {
                    JumpTriggered = true;
                    OnJumpEvent?.Invoke();
                }

                // Fallback Crouch (perbaikan toggle vs hold)
                if (_crouchAction == null && kb != null)
                {
                    if (toggleCrouch)
                    {
                        if (kb.leftCtrlKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame)
                        {
                            _crouchToggleState = !_crouchToggleState;
                            IsCrouchActive = _crouchToggleState;
                        }
                    }
                    else
                    {
                        IsCrouchActive = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
                    }
                }

                // Fallback Walk (perbaikan toggle vs hold)
                if (_sprintAction == null && kb != null)
                {
                    if (toggleWalk)
                    {
                        if (kb.leftShiftKey.wasPressedThisFrame)
                        {
                            _walkToggleState = !_walkToggleState;
                            IsWalkActive = _walkToggleState;
                        }
                    }
                    else
                    {
                        IsWalkActive = kb.leftShiftKey.isPressed;
                    }
                }
            }

            // 3. Look Input
            if (lookLocked)
            {
                LookInput = Vector2.zero;
            }
            else
            {
                LookInput = _lookAction != null ? _lookAction.ReadValue<Vector2>() : ReadMouseFallbackLook(mouse);
            }

            // 4. Combat Inputs (Fire, Scope/RMB, Reload, Slot Switch, Scroll)
            if (weaponsLocked)
            {
                ClearCombatTriggers();
                IsFireHeld = false;
                IsScopeHeld = false;
            }
            else
            {
                if (_attackAction != null)
                {
                    IsFireHeld = _attackAction.IsPressed();
                    FireTriggered = _attackAction.WasPressedThisFrame();
                }
                else if (mouse != null)
                {
                    IsFireHeld = mouse.leftButton.isPressed;
                    FireTriggered = mouse.leftButton.wasPressedThisFrame;
                }
                else
                {
                    IsFireHeld = false;
                    FireTriggered = false;
                }

                if (_scopeAction != null)
                {
                    IsScopeHeld = _scopeAction.IsPressed();
                    ScopeTriggered = _scopeAction.WasPressedThisFrame();
                }
                else if (mouse != null)
                {
                    IsScopeHeld = mouse.rightButton.isPressed;
                    ScopeTriggered = mouse.rightButton.wasPressedThisFrame;
                }
                else
                {
                    IsScopeHeld = false;
                    ScopeTriggered = false;
                }

                ReloadTriggered = (_reloadAction != null && _reloadAction.WasPressedThisFrame()) ||
                                  (kb != null && kb.rKey.wasPressedThisFrame);

                RequestedSlot = ReadRequestedSlot(kb);
                WeaponScrollDelta = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            }

            // 5. World Interaction Input (Defuse C4 - Hold E)
            if (!canInteract)
            {
                IsInteractHeld = false;
            }
            else if (_interactAction != null)
            {
                IsInteractHeld = _interactAction.IsPressed();
            }
            else
            {
                IsInteractHeld = kb != null && kb.eKey.isPressed;
            }
        }

        private void LateUpdate()
        {
            // Bersihkan seluruh input edge-triggered di akhir frame agar tidak pernah melompat ke frame berikutnya
            ClearAllTransientTriggers();
        }

        #region Consume & Clear Helpers

        public bool ConsumeFireTriggered()
        {
            if (FireTriggered)
            {
                FireTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeScopeTriggered()
        {
            if (ScopeTriggered)
            {
                ScopeTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeReloadTriggered()
        {
            if (ReloadTriggered)
            {
                ReloadTriggered = false;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Mengambil status JumpTriggered dan langsung me-reset-nya agar tidak dieksekusi ganda.
        /// </summary>
        public bool ConsumeJumpTriggered()
        {
            if (JumpTriggered)
            {
                JumpTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeSlotSwitchRequest(out int slotNumber)
        {
            if (RequestedSlot > 0)
            {
                slotNumber = RequestedSlot;
                RequestedSlot = 0;
                return true;
            }
            slotNumber = 0;
            return false;
        }

        public float ConsumeWeaponScrollDelta()
        {
            float delta = WeaponScrollDelta;
            WeaponScrollDelta = 0f;
            return delta;
        }

        public bool ConsumeBuyMenuTriggered()
        {
            if (BuyMenuTriggered)
            {
                BuyMenuTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeCancelTriggered()
        {
            if (CancelTriggered)
            {
                CancelTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeDebugTelemetryTriggered()
        {
            if (DebugTelemetryTriggered)
            {
                DebugTelemetryTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeLeftClickTriggered()
        {
            if (LeftClickTriggered)
            {
                LeftClickTriggered = false;
                return true;
            }
            return false;
        }

        public bool ConsumeRestartOrSkipTriggered()
        {
            if (RestartOrSkipTriggered)
            {
                RestartOrSkipTriggered = false;
                return true;
            }
            return false;
        }

        public void ClearMovementTriggers()
        {
            JumpTriggered = false;
            MoveInput = Vector2.zero;
        }

        public void ClearCombatTriggers()
        {
            FireTriggered = false;
            ScopeTriggered = false;
            ReloadTriggered = false;
            RequestedSlot = 0;
            WeaponScrollDelta = 0f;
        }

        public void ClearAllTransientTriggers()
        {
            JumpTriggered = false;
            FireTriggered = false;
            ScopeTriggered = false;
            ReloadTriggered = false;
            RequestedSlot = 0;
            WeaponScrollDelta = 0f;
            BuyMenuTriggered = false;
            CancelTriggered = false;
            DebugTelemetryTriggered = false;
            LeftClickTriggered = false;
            RestartOrSkipTriggered = false;
        }

        /// <summary>
        /// Paksa nonaktifkan status crouch jika dibutuhkan (misal saat dipaksa berdiri).
        /// </summary>
        public void ResetCrouch()
        {
            _crouchToggleState = false;
            IsCrouchActive = false;
        }

        #endregion

        #region Action Callbacks

        private bool IsMovementInputBlocked()
        {
            if (Time.timeScale <= 0f) return true;
            GameStateCoordinator coord = GameStateCoordinator.ExistingInstance;
            return coord != null && coord.IsMovementLocked;
        }

        private void OnJumpPerformed(InputAction.CallbackContext ctx)
        {
            if (IsMovementInputBlocked()) return;
            JumpTriggered = true;
            OnJumpEvent?.Invoke();
        }

        private void OnCrouchPerformed(InputAction.CallbackContext ctx)
        {
            if (IsMovementInputBlocked()) return;
            if (toggleCrouch)
            {
                _crouchToggleState = !_crouchToggleState;
                IsCrouchActive = _crouchToggleState;
            }
            else
            {
                IsCrouchActive = true;
            }
        }

        private void OnCrouchCanceled(InputAction.CallbackContext ctx)
        {
            if (!toggleCrouch)
            {
                IsCrouchActive = false;
            }
        }

        private void OnWalkPerformed(InputAction.CallbackContext ctx)
        {
            if (IsMovementInputBlocked()) return;
            if (toggleWalk)
            {
                _walkToggleState = !_walkToggleState;
                IsWalkActive = _walkToggleState;
            }
            else
            {
                IsWalkActive = true;
            }
        }

        private void OnWalkCanceled(InputAction.CallbackContext ctx)
        {
            if (!toggleWalk)
            {
                IsWalkActive = false;
            }
        }

        #endregion

        #region Fallback Helpers

        private static Vector2 ReadKeyboardFallbackMove(Keyboard kb)
        {
            if (kb == null) return Vector2.zero;
            float x = 0f;
            float y = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            return new Vector2(x, y).normalized;
        }

        private static Vector2 ReadMouseFallbackLook(Mouse mouse)
        {
            return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
        }

        private static int ReadRequestedSlot(Keyboard kb)
        {
            if (kb == null) return 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 5;
            return 0;
        }

        #endregion
    }
}
