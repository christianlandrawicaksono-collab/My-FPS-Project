using UnityEngine;
using FPSFramework.Combat;

namespace FPSFramework.Player
{
    /// <summary>
    /// Mengatur kontrol kamera First-Person:
    /// - Mouse look tanpa gimbal lock (Yaw pada player body, Pitch clamped pada camera).
    /// - Transisi ketinggian mata yang mulus saat berdiri vs jongkok.
    /// - Head bobbing taktis yang halus saat berjalan/berlari.
    /// - Penguncian kursor mouse (Cursor lock & unlock).
    /// </summary>
    public class FPSCameraController : MonoBehaviour
    {
        public static FPSCameraController Instance { get; private set; }

        [Header("Referensi Objek")]
        [Tooltip("Transform dari root badan player (Capsule) yang akan berotasi secara horizontal (Yaw).")]
        [SerializeField] private Transform playerBody;

        [Tooltip("Transform pivot kamera yang posisinya akan dinaik-turunkan saat crouch.")]
        [SerializeField] private Transform cameraPivot;

        [Tooltip("Referensi input reader. Jika kosong, akan dicari di komponen bodi pemain.")]
        [SerializeField] private FPSInputReader inputReader;

        [Header("Sensitivitas Mouse")]
        [Range(0.1f, 10f)]
        [SerializeField] private float mouseSensitivityX = 1.5f;

        [Range(0.1f, 10f)]
        [SerializeField] private float mouseSensitivityY = 1.5f;

        [Tooltip("Balikkan sumbu Y (vertikal).")]
        [SerializeField] private bool invertY = false;

        public float MouseSensitivity
        {
            get => mouseSensitivityX;
            set
            {
                mouseSensitivityX = value;
                mouseSensitivityY = value;
            }
        }

        public bool InvertY
        {
            get => invertY;
            set => invertY = value;
        }

        [Header("Batas Sudut Vertikal (Pitch Clamp)")]
        [SerializeField] private float minPitchAngle = -75f;
        [SerializeField] private float maxPitchAngle = 70f;

        [Header("Ketinggian Mata (Eye Heights)")]
        [Tooltip("Posisi lokal Y kamera saat berdiri normal.")]
        [SerializeField] private float standingEyeHeight = 1.65f;

        [Tooltip("Posisi lokal Y kamera saat jongkok (crouch).")]
        [SerializeField] private float crouchingEyeHeight = 1.05f;

        [Tooltip("Offset maju kamera (Z) agar pas berada di depan mata/visor helm karakter.")]
        [SerializeField] private float forwardEyeOffset = 0.22f;

        [Tooltip("Kecepatan transisi tinggi kamera (semakin tinggi semakin responsif).")]
        [SerializeField] private float heightTransitionSpeed = 12f;

        [Header("Head Bobbing (Opsional)")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float bobWalkSpeed = 8f;
        [SerializeField] private float bobRunSpeed = 12f;
        [SerializeField] private float bobWalkAmount = 0.02f;
        [SerializeField] private float bobRunAmount = 0.04f;

        [Header("Camera Recoil Punch (CS/Valorant)")]
        [Tooltip("Kecepatan kamera menghentak saat menerima recoil.")]
        [SerializeField] private float recoilSnappiness = 18f;

        [Tooltip("Kecepatan kamera pulih kembali ke titik bidik awal.")]
        [SerializeField] private float recoilRecoverySpeed = 10f;

        [Header("Kursor")]
        [SerializeField] private bool lockCursorOnStart = true;

        public bool CameraLookLocked { get; set; } = false;

        // State internal
        private float _currentPitch = 0f;
        private float _currentEyeHeight;
        private float _targetEyeHeight;
        private float _bobTimer = 0f;
        private Vector3 _originalCameraLocalPos;
        private Vector3 _currentBobOffset = Vector3.zero;
        private IFPSMovementState _movementState;
        private bool _hasSeparatePivot = false;

        private Vector2 _targetRecoil = Vector2.zero;
        private Vector2 _currentRecoil = Vector2.zero;

        // Micro-Juice (View Punch, Explosion Shake, FOV Punch)
        private Vector3 _targetViewPunch = Vector3.zero;
        private Vector3 _currentViewPunch = Vector3.zero;
        private float _shakeTimer = 0f;
        private float _shakeDuration = 0f;
        private float _shakeIntensity = 0f;
        private Vector3 _currentShakeOffset = Vector3.zero;
        private float _currentFovPunch = 0f;
        private float _baseFov = 75f;
        private Camera _mainCam;

        public float CurrentFovPunch => _currentFovPunch;
        public float BaseFov => _baseFov;

        private void Awake()
        {
            Instance = this;

            if (playerBody == null && transform.parent != null)
            {
                playerBody = transform.root;
            }

            // Jangan paksa cameraPivot = transform; bedakan dengan jelas agar crouch eye height tidak tertimpa bob
            _hasSeparatePivot = cameraPivot != null && cameraPivot != transform;

            if (inputReader == null && playerBody != null)
            {
                inputReader = playerBody.GetComponent<FPSInputReader>();
            }

            if (playerBody != null)
            {
                _movementState = playerBody.GetComponent<IFPSMovementState>();
            }

            _mainCam = GetComponentInChildren<Camera>();
            if (_mainCam == null && Camera.main != null) _mainCam = Camera.main;
            if (_mainCam != null)
            {
                if (_mainCam.nearClipPlane > 0.03f) _mainCam.nearClipPlane = 0.03f;
                _baseFov = _mainCam.fieldOfView;
            }

            _originalCameraLocalPos = transform.localPosition;
            _currentEyeHeight = standingEyeHeight;
            _targetEyeHeight = standingEyeHeight;

            if (_hasSeparatePivot)
            {
                Vector3 initPos = cameraPivot.localPosition;
                initPos.y = standingEyeHeight;
                initPos.z = forwardEyeOffset;
                cameraPivot.localPosition = initPos;
            }
            else
            {
                Vector3 initPos = transform.localPosition;
                initPos.y = standingEyeHeight;
                initPos.z = forwardEyeOffset;
                transform.localPosition = initPos;
            }
        }

        private void Start()
        {
            GameStateCoordinator coord = GameStateCoordinator.ExistingInstance;
            if (coord != null)
            {
                coord.ReapplyLocks();
            }
            else if (lockCursorOnStart)
            {
                GameStateCoordinator.Instance?.RequestCursorRelock();
            }
        }

        private void Update()
        {
            HandleCursorToggle();

            if (FPSFramework.UI.FPSMenuManager.Instance != null && 
                (FPSFramework.UI.FPSMenuManager.Instance.IsMainMenuActive || FPSFramework.UI.FPSMenuManager.Instance.IsTransitioningFlyIn))
            {
                return;
            }

            UpdateMicroJuice();
            HandleLookRotation();
            HandleEyeHeightTransition();
            HandleHeadBobbing();
            ApplyCameraLocalPosition();
        }

        /// <summary>
        /// Mendapatkan posisi dan rotasi mata bodi pemain di dunia (World Space).
        /// Digunakan oleh sistem kamera sinematik untuk target transisi Fly-In.
        /// </summary>
        public void GetEyeWorldTransform(out Vector3 eyePos, out Quaternion eyeRot)
        {
            if (playerBody != null)
            {
                eyePos = playerBody.position + Vector3.up * standingEyeHeight + playerBody.forward * forwardEyeOffset;
                eyeRot = Quaternion.Euler(0f, playerBody.eulerAngles.y, 0f);
            }
            else
            {
                eyePos = transform.position;
                eyeRot = transform.rotation;
            }
        }

        /// <summary>
        /// Menerima sentakan recoil dari senjata (kickAngle.y = pitch angkat atas, kickAngle.x = yaw geser samping).
        /// </summary>
        public void AddRecoilKick(Vector2 kickAngle)
        {
            _targetRecoil += kickAngle;
        }

        /// <summary>
        /// Sentakan mikro kamera (pitch/yaw/roll) saat terkena damage.
        /// </summary>
        public void AddViewPunch(Vector3 eulerPunch)
        {
            _targetViewPunch += eulerPunch;
            _targetViewPunch.x = Mathf.Clamp(_targetViewPunch.x, -8f, 8f);
            _targetViewPunch.y = Mathf.Clamp(_targetViewPunch.y, -6f, 6f);
            _targetViewPunch.z = Mathf.Clamp(_targetViewPunch.z, -8f, 8f);
        }

        /// <summary>
        /// Guncangan kamera ringan untuk ledakan C4 / granat.
        /// </summary>
        public void AddCameraShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;
            if (intensity >= _shakeIntensity || _shakeTimer <= 0f)
            {
                _shakeIntensity = intensity;
                _shakeDuration = duration;
                _shakeTimer = duration;
            }
        }

        /// <summary>
        /// Hentakan FOV singkat (misal saat menembak AWP atau tusukan pisau).
        /// </summary>
        public void AddFovPunch(float deltaFov)
        {
            _currentFovPunch = Mathf.Clamp(_currentFovPunch + deltaFov, -6f, 8f);
        }

        /// <summary>
        /// Menyinkronkan FOV dasar dari menu Settings agar FOV punch non-sniper kembali ke nilai terbaru.
        /// </summary>
        public void SetBaseFov(float fov)
        {
            _baseFov = fov;
            if (_mainCam == null) _mainCam = GetComponentInChildren<Camera>() ?? Camera.main;
            FPSWeapon activeGun = FPSWeaponManager.Instance != null ? FPSWeaponManager.Instance.ActiveGun : null;
            if (_mainCam != null && (activeGun == null || !activeGun.IsScoped))
            {
                _mainCam.fieldOfView = _baseFov + _currentFovPunch;
            }
        }

        private void UpdateMicroJuice()
        {
            float dt = Time.deltaTime;
            float punchRecover = 1f - Mathf.Exp(-14f * dt);
            float punchFollow = 1f - Mathf.Exp(-24f * dt);
            _targetViewPunch = Vector3.Lerp(_targetViewPunch, Vector3.zero, punchRecover);
            _currentViewPunch = Vector3.Lerp(_currentViewPunch, _targetViewPunch, punchFollow);

            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                float ratio = _shakeDuration > 0.001f ? (_shakeTimer / _shakeDuration) : 0f;
                float amp = _shakeIntensity * ratio * ratio;
                _currentShakeOffset = new Vector3(
                    Random.Range(-amp, amp),
                    Random.Range(-amp, amp),
                    0f);
            }
            else
            {
                _currentShakeOffset = Vector3.Lerp(_currentShakeOffset, Vector3.zero, 1f - Mathf.Exp(-18f * dt));
            }

            _currentFovPunch = Mathf.Lerp(_currentFovPunch, 0f, 1f - Mathf.Exp(-16f * dt));
            if (Mathf.Abs(_currentFovPunch) < 0.01f) _currentFovPunch = 0f;

            // Terapkan FOV punch untuk senjata non-sniper; sniper mengelola transisi zoom + punch di FPSWeapon.Update()
            FPSWeapon activeGun = FPSWeaponManager.Instance != null ? FPSWeaponManager.Instance.ActiveGun : null;
            if (activeGun == null || !activeGun.IsSniper)
            {
                if (_mainCam == null) _mainCam = GetComponentInChildren<Camera>() ?? Camera.main;
                if (_mainCam != null)
                {
                    _mainCam.fieldOfView = Mathf.Lerp(_mainCam.fieldOfView, _baseFov + _currentFovPunch, 1f - Mathf.Exp(-24f * dt));
                }
            }
        }

        /// <summary>
        /// Mengatur rotasi mouse: horizontal memutar badan, vertikal memutar pivot kamera.
        /// Menggabungkan sentakan kamera recoil dengan pemulihan elastis (spring recovery, exponential damping).
        /// </summary>
        private void HandleLookRotation()
        {
            float dt = Time.deltaTime;
            // Selalu pulihkan recoil spring agar tidak membeku saat terkunci mid-spray
            _targetRecoil = Vector2.Lerp(_targetRecoil, Vector2.zero, 1f - Mathf.Exp(-recoilRecoverySpeed * dt));
            _currentRecoil = Vector2.Lerp(_currentRecoil, _targetRecoil, 1f - Mathf.Exp(-recoilSnappiness * dt));

            if (CameraLookLocked || Cursor.lockState != CursorLockMode.Locked)
            {
                float lockedPitch = Mathf.Clamp(_currentPitch + _currentRecoil.y + _currentViewPunch.x, minPitchAngle, maxPitchAngle);
                transform.localRotation = Quaternion.Euler(lockedPitch, _currentRecoil.x + _currentViewPunch.y, _currentViewPunch.z);
                return;
            }

            Vector2 lookInput = inputReader != null ? inputReader.LookInput : Vector2.zero;

            // Faktor pengali konstanta agar sensitivitas terasa alami
            float sensitivityMultiplier = 0.1f;
            float mouseX = lookInput.x * mouseSensitivityX * sensitivityMultiplier;
            float mouseY = lookInput.y * mouseSensitivityY * sensitivityMultiplier * (invertY ? 1f : -1f);

            // Vertikal (Pitch) pada kamera + Recoil Pitch + View Punch
            _currentPitch = Mathf.Clamp(_currentPitch + mouseY, minPitchAngle, maxPitchAngle);
            float finalPitch = Mathf.Clamp(_currentPitch + _currentRecoil.y + _currentViewPunch.x, minPitchAngle, maxPitchAngle);
            float finalYawRecoil = _currentRecoil.x + _currentViewPunch.y;

            transform.localRotation = Quaternion.Euler(finalPitch, finalYawRecoil, _currentViewPunch.z);

            // Horizontal (Yaw) pada badan karakter
            if (playerBody != null)
            {
                playerBody.Rotate(Vector3.up * mouseX);
            }
        }

        /// <summary>
        /// Melakukan interpolasi halus posisi Y kamera antara berdiri dan jongkok (exponential damping).
        /// </summary>
        private void HandleEyeHeightTransition()
        {
            bool isCrouching = _movementState != null ? _movementState.IsCrouching : (inputReader != null && inputReader.IsCrouchActive);

            _targetEyeHeight = isCrouching ? crouchingEyeHeight : standingEyeHeight;
            _currentEyeHeight = Mathf.Lerp(_currentEyeHeight, _targetEyeHeight, 1f - Mathf.Exp(-heightTransitionSpeed * Time.deltaTime));

            if (_hasSeparatePivot && cameraPivot != null)
            {
                Vector3 pos = cameraPivot.localPosition;
                pos.y = _currentEyeHeight;
                pos.z = forwardEyeOffset;
                cameraPivot.localPosition = pos;
            }
        }

        /// <summary>
        /// Efek head bobbing halus saat bergerak di atas tanah.
        /// </summary>
        private void HandleHeadBobbing()
        {
            if (!enableHeadBob)
            {
                _currentBobOffset = Vector3.zero;
                return;
            }

            bool isGrounded = _movementState == null || _movementState.IsGrounded;
            float speed = _movementState != null ? _movementState.CurrentHorizontalSpeed : 0f;

            if (isGrounded && speed > 0.5f)
            {
                bool isWalking = _movementState != null && _movementState.IsWalking;
                float bobFreq = isWalking ? bobWalkSpeed : bobRunSpeed;
                float bobAmount = isWalking ? bobWalkAmount : bobRunAmount;

                _bobTimer = (_bobTimer + Time.deltaTime * bobFreq) % (Mathf.PI * 4f);
                float bobOffsetY = Mathf.Sin(_bobTimer) * bobAmount;
                float bobOffsetX = Mathf.Cos(_bobTimer * 0.5f) * (bobAmount * 0.5f);

                _currentBobOffset = new Vector3(bobOffsetX, bobOffsetY, 0f);
            }
            else
            {
                _bobTimer = 0f;
                _currentBobOffset = Vector3.Lerp(_currentBobOffset, Vector3.zero, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
        }

        private void ApplyCameraLocalPosition()
        {
            Vector3 basePos = _hasSeparatePivot
                ? _originalCameraLocalPos
                : new Vector3(_originalCameraLocalPos.x, _currentEyeHeight, forwardEyeOffset);
            transform.localPosition = basePos + _currentBobOffset + _currentShakeOffset;
        }

        /// <summary>
        /// Penguncian kursor dimiliki GameStateCoordinator; fungsi ini hanya meminta relock
        /// jika kursor lepas secara eksternal (mis. Alt-Tab) pada state yang mensyaratkan cursor terkunci.
        /// </summary>
        private void HandleCursorToggle()
        {
            GameStateCoordinator coord = GameStateCoordinator.ExistingInstance;
            if (coord == null || !coord.ShouldLockCursor) return;

            if (Cursor.lockState != CursorLockMode.Locked && inputReader != null && inputReader.ConsumeLeftClickTriggered())
            {
                coord.RequestCursorRelock();
            }
        }

        public void SetCursorLocked(bool locked)
        {
            // Pertahankan API publik lama, namun arahkan ke pemilik state tunggal
            GameStateCoordinator coord = GameStateCoordinator.ExistingInstance;
            if (coord != null)
            {
                if (locked) coord.RequestCursorRelock();
                return;
            }

            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void SetPitch(float pitch)
        {
            _currentPitch = Mathf.Clamp(pitch, minPitchAngle, maxPitchAngle);
            _targetRecoil = Vector2.zero;
            _currentRecoil = Vector2.zero;
            _targetViewPunch = Vector3.zero;
            _currentViewPunch = Vector3.zero;
            _currentFovPunch = 0f;
            transform.localRotation = Quaternion.Euler(_currentPitch, 0f, 0f);
        }
    }
}
