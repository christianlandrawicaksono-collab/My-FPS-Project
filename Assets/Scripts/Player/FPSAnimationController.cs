using UnityEngine;

namespace FPSFramework.Player
{
    /// <summary>
    /// Menghubungkan data status pergerakan pemain (IFPSMovementState & FPSInputReader) 
    /// ke komponen Animator pada model karakter (Mixamo / 3rd Person / Full-body).
    /// Mengatur parameter Blend Tree: MoveX, MoveY, Speed, SpeedMultiplier, IsCrouching, IsGrounded, dan Die.
    /// </summary>
    public class FPSAnimationController : MonoBehaviour
    {
        [Header("Referensi Komponen")]
        [Tooltip("Komponen Animator pada model karakter. Jika kosong, akan dicari otomatis di child.")]
        [SerializeField] private Animator animator;

        [Tooltip("Pembaca input pemain. Jika kosong, dicari otomatis di GameObject ini.")]
        [SerializeField] private FPSInputReader inputReader;

        [Header("Pengaturan Damping Animasi")]
        [Tooltip("Waktu kehalusan transisi nilai float ke Animator (mencegah animasi patah-patah).")]
        [SerializeField] private float dampTime = 0.1f;

        [Tooltip("Kecepatan lari patokan untuk menghitung rasio kecepatan putar animasi lari vs jalan.")]
        [SerializeField] private float baseRunSpeed = 6.2f;

        // Hash ID parameter Animator untuk performa maksimal (tanpa alokasi string tiap frame)
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int SpeedMultiplierHash = Animator.StringToHash("SpeedMultiplier");
        private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int IsReloadingHash = Animator.StringToHash("IsReloading");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private bool _hasMoveX, _hasMoveY, _hasSpeed, _hasSpeedMult, _hasIsCrouching, _hasIsGrounded, _hasIsReloading, _hasDie;
        private RuntimeAnimatorController _cachedController;

        private IFPSMovementState _movementState;
        private FPSMovementController _movementController;

        private void Awake()
        {
            // Cari Animator jika belum di-assign
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            // Cari Input Reader jika belum di-assign
            if (inputReader == null)
            {
                inputReader = GetComponent<FPSInputReader>();
            }

            // Cari state movement & controller
            _movementController = GetComponent<FPSMovementController>() ?? GetComponentInParent<FPSMovementController>();
            _movementState = GetComponent<IFPSMovementState>();
            if (_movementState == null)
            {
                _movementState = GetComponentInParent<IFPSMovementState>();
            }
            CacheAnimatorParameters();
        }

        private void CacheAnimatorParameters()
        {
            _hasMoveX = _hasMoveY = _hasSpeed = _hasSpeedMult = _hasIsCrouching = _hasIsGrounded = _hasIsReloading = _hasDie = false;
            _cachedController = animator != null ? animator.runtimeAnimatorController : null;
            if (_cachedController == null) return;

            AnimatorControllerParameter[] pars = animator.parameters;
            for (int i = 0; i < pars.Length; i++)
            {
                int h = pars[i].nameHash;
                if (h == MoveXHash) _hasMoveX = true;
                else if (h == MoveYHash) _hasMoveY = true;
                else if (h == SpeedHash) _hasSpeed = true;
                else if (h == SpeedMultiplierHash) _hasSpeedMult = true;
                else if (h == IsCrouchingHash) _hasIsCrouching = true;
                else if (h == IsGroundedHash) _hasIsGrounded = true;
                else if (h == IsReloadingHash) _hasIsReloading = true;
                else if (h == DieHash) _hasDie = true;
            }
        }

        private void Update()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (animator.runtimeAnimatorController != _cachedController)
            {
                CacheAnimatorParameters();
            }

            UpdateLocomotionParameters();
        }

        /// <summary>
        /// Mengirimkan data input dan kecepatan horizontal lokal ke Animator.
        /// Ketika MovementLocked aktif, MoveX/MoveY tidak didrive dari input dan Speed diredam ke nol.
        /// </summary>
        private void UpdateLocomotionParameters()
        {
            bool isLocked = _movementController != null && _movementController.MovementLocked;
            Vector2 moveInput = (!isLocked && inputReader != null) ? inputReader.MoveInput : Vector2.zero;
            float currentSpeed = (!isLocked && _movementState != null) ? _movementState.CurrentHorizontalSpeed : 0f;
            bool isGrounded = _movementState == null || _movementState.IsGrounded;
            bool isCrouching = _movementState != null && _movementState.IsCrouching;

            // 1. Kirim input terarah ke 2D Blend Tree (MoveX = Strafe A/D, MoveY = Maju/Mundur W/S)
            // Jangan drive MoveX/MoveY saat MovementLocked (redam halus ke nol).
            if (_hasMoveX) animator.SetFloat(MoveXHash, moveInput.x, dampTime, Time.deltaTime);
            if (_hasMoveY) animator.SetFloat(MoveYHash, moveInput.y, dampTime, Time.deltaTime);

            // 2. Kecepatan horizontal riil (diredam ke nol saat MovementLocked)
            if (_hasSpeed) animator.SetFloat(SpeedHash, currentSpeed, dampTime, Time.deltaTime);

            // 3. Multiplier kecepatan putar animasi:
            float speedMultiplier = 1.0f;
            if (currentSpeed > 0.1f)
            {
                speedMultiplier = Mathf.Clamp(currentSpeed / baseRunSpeed, 0.35f, 1.25f);
            }
            if (_hasSpeedMult) animator.SetFloat(SpeedMultiplierHash, speedMultiplier);

            // 4. Status Crouch dan Grounded
            if (_hasIsCrouching) animator.SetBool(IsCrouchingHash, isCrouching);
            if (_hasIsGrounded) animator.SetBool(IsGroundedHash, isGrounded);
        }

        /// <summary>
        /// Mengatur status animasi reload pada UpperBody Layer (aman jika parameter belum ada).
        /// </summary>
        public void SetReloading(bool isReloading)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (animator.runtimeAnimatorController != _cachedController) CacheAnimatorParameters();
            if (_hasIsReloading) animator.SetBool(IsReloadingHash, isReloading);
        }

        /// <summary>
        /// Panggil fungsi ini saat pemain tereliminasi / mati (aman tanpa warning jika kematian ditangani ragdoll).
        /// </summary>
        public void TriggerDeath()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (animator.runtimeAnimatorController != _cachedController) CacheAnimatorParameters();
            if (_hasDie)
            {
                animator.SetTrigger(DieHash);
            }
        }

        /// <summary>
        /// Menghubungkan animator baru secara dinamis jika model karakter diganti saat runtime.
        /// </summary>
        public void SetTargetAnimator(Animator newAnimator)
        {
            animator = newAnimator;
            CacheAnimatorParameters();
        }
    }
}
