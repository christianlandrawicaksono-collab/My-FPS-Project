using UnityEngine;

namespace FPSFramework.Player
{
    /// <summary>
    /// HUD Debug sederhana (menggunakan OnGUI) untuk melihat status pergerakan
    /// secara real-time saat Play Mode tanpa perlu setup Canvas UI manual.
    /// Sangat berguna untuk memverifikasi akurasi CS/Valorant dan counter-strafing.
    /// </summary>
    public class FPSMovementDebugHUD : MonoBehaviour
    {
        [Header("Pengaturan Tampilan")]
        [SerializeField] private bool showHUD = true;
        [SerializeField] private FPSMovementController movementController;
        private FPSWeapon _weapon;

        [Header("CS2 Follow Recoil Setting (cl_crosshair_recoil 1)")]
        [Tooltip("Jika dicentang, crosshair akan bergerak dinamis mengikuti arah peluru recoil (fitur Follow Recoil CS2).")]
        [SerializeField] private bool followRecoil = true;

        [Tooltip("Kecepatan respon pergerakan crosshair mengikuti recoil.")]
        [SerializeField] private float followRecoilSnappiness = 32f;

        private Vector2 _smoothCrosshairScreenPos;
        private bool _isCrosshairPosInitialized = false;
        private FPSTacticalHUD _tacticalHud;
        private Camera _mainCamera;
        [System.NonSerialized] private GUIStyle _labelStyle;
        private int _lastScreenW;
        private int _lastScreenH;
        private float _cachedTotalSpread;

        private void Awake()
        {
            if (movementController == null)
            {
                movementController = GetComponent<FPSMovementController>();
            }
        }

        private void Start()
        {
            _weapon = GetComponentInChildren<FPSWeapon>();
            _tacticalHud = FindAnyObjectByType<FPSTacticalHUD>();
            _mainCamera = Camera.main;
            if (_weapon != null)
            {
                _weapon.OnTargetHitEvent += HandleTargetHit;
            }
        }

        private void OnGUI()
        {
            // Jika FPSTacticalHUD aktif di mana pun dalam scene, hindari overlap crosshair & HUD debug
            if (_tacticalHud != null && _tacticalHud.isActiveAndEnabled) return;
            if (!showHUD || movementController == null) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;

            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label) { richText = true };
            }

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            // Panel background di kiri atas
            GUI.Box(new Rect(15, 15, 300, 225), "Tactical FPS Movement & Gunplay");

            float lx = 25f;
            float ly = 45f;
            float lw = 280f;

            // Kecepatan
            float speed = movementController.CurrentHorizontalSpeed;
            GUI.Label(new Rect(lx, ly, lw, 20f), $"Speed: <b>{speed:F2} m/s</b> (Max: {movementController.TargetMaxSpeed:F1})", _labelStyle);
            ly += 20f;

            // Status Gerak
            string stateStr = "IDLE (Diam)";
            if (!movementController.IsGrounded) stateStr = "<color=red>IN AIR (Melompat)</color>";
            else if (movementController.IsCrouching) stateStr = "<color=orange>CROUCHING (Jongkok)</color>";
            else if (movementController.IsWalking) stateStr = "<color=cyan>WALKING (Jalan Pelan/Shift)</color>";
            else if (speed > 0.2f) stateStr = "<color=green>RUNNING (Lari/Default)</color>";

            GUI.Label(new Rect(lx, ly, lw, 20f), $"State: {stateStr}", _labelStyle); ly += 20f;
            GUI.Label(new Rect(lx, ly, lw, 20f), movementController.IsGrounded ? "Grounded: YES" : "Grounded: NO", _labelStyle); ly += 20f;

            if (movementController.IsHeadObstructed)
            {
                GUI.Label(new Rect(lx, ly, lw, 20f), "<color=red><b>HEAD BLOCKED (Forced Crouch)</b></color>", _labelStyle);
                ly += 20f;
            }

            // Inakurasi Tembakan (CS / Valorant)
            float inaccuracy = movementController.InaccuracyModifier;
            string accColor = inaccuracy < 0.05f ? "lime" : (inaccuracy < 0.5f ? "yellow" : "red");
            string accStatus = inaccuracy < 0.05f ? "PERFECT ACCURACY" : (inaccuracy < 0.5f ? "MODERATE SPREAD" : "HIGH RECOIL / SPREAD");

            GUI.Label(new Rect(lx, ly, lw, 20f), $"Inaccuracy: <color={accColor}><b>{inaccuracy:F2}x</b> ({accStatus})</color>", _labelStyle);
            ly += 20f;

            // Status Senjata (Ammo & Reload & Recoil Burst)
            if (_weapon != null)
            {
                if (_weapon.IsReloading)
                {
                    GUI.Label(new Rect(lx, ly, lw, 20f), "Weapon: <color=yellow><b>RELOADING...</b></color>", _labelStyle);
                }
                else
                {
                    string burstText = _weapon.BurstBulletIndex > 0 ? $"<color=orange>Burst: {_weapon.BurstBulletIndex}</color>" : "<color=lime>Tap-Fire (Ready)</color>";
                    GUI.Label(new Rect(lx, ly, lw, 20f), $"Ammo: <b><color=white>{_weapon.CurrentAmmo}</color> / {_weapon.MagazineSize}</b> | {burstText}", _labelStyle);
                }
                ly += 24f;
            }

            GUI.Label(new Rect(lx, ly, lw, 32f), "<size=11>Controls: WASD=Move | Shift=Walk | Ctrl=Crouch | LMB=Fire | R=Reload</size>", _labelStyle);

            // Dynamic Crosshair CS/Valorant Style (4 Lines + Center Gap)
            DrawDynamicCrosshair();

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private void DrawDynamicCrosshair()
        {
            if (_weapon != null && _weapon.IsScoped) return;

            float totalSpread = _cachedTotalSpread;
            float baseGap = 6f;
            float gap = baseGap + (totalSpread * 22f); // Gap membesar saat lari / spray
            float length = 10f;
            float thickness = 2f;

            float cx = _smoothCrosshairScreenPos.x;
            float cy = _smoothCrosshairScreenPos.y;

            Color crosshairColor = totalSpread < 0.1f ? Color.cyan : (totalSpread < 0.5f ? Color.yellow : Color.red);
            GUI.color = crosshairColor;

            // Top line
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy - gap - length, thickness, length), Texture2D.whiteTexture);
            // Bottom line
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy + gap, thickness, length), Texture2D.whiteTexture);
            // Left line
            GUI.DrawTexture(new Rect(cx - gap - length, cy - thickness / 2f, length, thickness), Texture2D.whiteTexture);
            // Right line
            GUI.DrawTexture(new Rect(cx + gap, cy - thickness / 2f, length, thickness), Texture2D.whiteTexture);

            // Center tiny dot
            float dotSize = 2f;
            GUI.DrawTexture(new Rect(cx - dotSize / 2f, cy - dotSize / 2f, dotSize, dotSize), Texture2D.whiteTexture);

            // Draw Dynamic Hitmarker "X"
            DrawHitmarker(cx, cy);
        }

        private float _hitmarkerTimer;
        private bool _isHeadshotHit;

        private void OnEnable()
        {
            if (_weapon != null)
            {
                _weapon.OnTargetHitEvent += HandleTargetHit;
            }
        }

        private void OnDisable()
        {
            if (_weapon != null)
            {
                _weapon.OnTargetHitEvent -= HandleTargetHit;
            }
        }

        private void Update()
        {
            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
            }

            if (_tacticalHud != null && _tacticalHud.isActiveAndEnabled) return;

            // Hook listener jika weapon baru ditemukan
            if (_weapon == null)
            {
                _weapon = GetComponentInChildren<FPSWeapon>();
                if (_weapon != null)
                {
                    _weapon.OnTargetHitEvent += HandleTargetHit;
                }
            }

            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            float totalSpread = movementController != null ? movementController.InaccuracyModifier : 0f;
            if (_weapon != null)
            {
                totalSpread += (_weapon.CurrentSpread * 15f) + (_weapon.BurstBulletIndex * 0.035f);
            }
            _cachedTotalSpread = totalSpread;

            int screenW = Screen.width;
            int screenH = Screen.height;
            if (_lastScreenW != screenW || _lastScreenH != screenH)
            {
                _lastScreenW = screenW;
                _lastScreenH = screenH;
                _isCrosshairPosInitialized = false;
            }

            Vector2 targetCrosshairPos = new Vector2(screenW * 0.5f, screenH * 0.5f);
            if (followRecoil && _weapon != null && _mainCamera != null)
            {
                Vector3 worldAimPoint = _weapon.GetCurrentRecoilAimPoint(30f);
                Vector3 screenPoint = _mainCamera.WorldToScreenPoint(worldAimPoint);
                if (screenPoint.z > 0f)
                {
                    targetCrosshairPos = new Vector2(screenPoint.x, screenH - screenPoint.y);
                }
            }

            if (!_isCrosshairPosInitialized)
            {
                _smoothCrosshairScreenPos = targetCrosshairPos;
                _isCrosshairPosInitialized = true;
            }
            else if (Time.deltaTime > 0f)
            {
                _smoothCrosshairScreenPos = Vector2.Lerp(_smoothCrosshairScreenPos, targetCrosshairPos, 1f - Mathf.Exp(-followRecoilSnappiness * Time.deltaTime));
            }
        }

        private void HandleTargetHit(bool isHeadshot)
        {
            _isHeadshotHit = isHeadshot;
            _hitmarkerTimer = 0.18f;
        }

        private void DrawHitmarker(float cx, float cy)
        {
            if (_hitmarkerTimer <= 0f) return;

            float alpha = Mathf.Clamp01(_hitmarkerTimer / 0.18f);
            Color hitColor = _isHeadshotHit ? new Color(1f, 0.2f, 0.2f, alpha) : new Color(1f, 1f, 1f, alpha);
            GUI.color = hitColor;

            float hitGap = _isHeadshotHit ? 7f : 5f;
            float hitLength = _isHeadshotHit ? 9f : 6f;
            float thickness = 2.5f;

            // Simpan matriks GUI dan putar 45 derajat agar garis silang menjadi tanda 'X'
            Matrix4x4 matrixBackup = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));

            // 4 sayap diagonal hitmarker X
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy - hitGap - hitLength, thickness, hitLength), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - thickness / 2f, cy + hitGap, thickness, hitLength), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - hitGap - hitLength, cy - thickness / 2f, hitLength, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + hitGap, cy - thickness / 2f, hitLength, thickness), Texture2D.whiteTexture);

            // Kembalikan matriks GUI semula
            GUI.matrix = matrixBackup;
        }
    }
}
