using Coffee.UISoftMask;
using FPSFramework.Combat;
using FPSFramework.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Radar bulat bergaya CS2 dengan SoftMaskForUGUI:
    /// - Tekstur siluet arsitektural de_inferno berputar mengikuti arah pandang pemain (yaw = atas).
    /// - Label Site A & Site B tetap tegak, kompas N/E/S/W dinamis di bezel luar.
    /// - Pool 8 sonar ping tembakan musuh (dot + ripple memudar).
    /// - Marker Dropped C4 (amber pulse) & Planted C4 (sinkron interval beep bom) ter-clamp ke rim jika di luar jangkauan.
    /// - Menyediakan GetScreenRect() agar telemetri [F3] legacy tidak pernah overlap dengan radar.
    /// </summary>
    [DisallowMultipleComponent]
    public class RadarView : MonoBehaviour
    {
        [System.Serializable]
        public class PingSlotUI
        {
            public RectTransform root;
            public UnityEngine.UI.Image dotImage;
            public UnityEngine.UI.Image rippleImage;
        }

        [Header("Core & Theme")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private RectTransform radarContainer;
        [SerializeField] private SoftMask softMask;

        [Header("Map Mapping (Matched to InfernoMinimapBaker)")]
        [SerializeField] private RectTransform mapPivot;
        [SerializeField] private RectTransform mapImageRect;
        [SerializeField] private UnityEngine.UI.Image mapImage;
        [SerializeField] private Sprite minimapSprite;
        [SerializeField] private Vector2 mapWorldCenterXZ = new Vector2(0f, 32.5f);
        [SerializeField] private float mapWorldSize = 86f;
        [SerializeField] private float maxDetectionRange = 36f;

        [Header("Site & Objective Markers")]
        [SerializeField] private RectTransform siteAMarker;
        [SerializeField] private RectTransform siteBMarker;
        [SerializeField] private RectTransform c4MarkerRoot;
        [SerializeField] private UnityEngine.UI.Image c4IconImage;
        [SerializeField] private UnityEngine.UI.Image c4PulseRing;

        [Header("Player & Compass")]
        [SerializeField] private RectTransform[] compassLabels; // 0=N, 1=E, 2=S, 3=W

        [Header("Gunfire Sonar Ping Pool (8 slots)")]
        [SerializeField] private PingSlotUI[] pingSlots;
        [SerializeField] private float gunfireDotDuration = 0.35f;
        [SerializeField] private float gunfireRippleDuration = 1.15f;

        private struct PingState
        {
            public bool Active;
            public EnemyHumanoidAI Source;
            public Vector3 WorldPos;
            public float Timestamp;
        }

        private static readonly float[] CompassAngles = { 0f, 90f, 180f, 270f };
        private static readonly Vector2 FallbackSiteA = new Vector2(21.0f, 59.0f);
        private static readonly Vector2 FallbackSiteB = new Vector2(-18.5f, 51.0f);

        private PingState[] _pings;
        private int _nextPingSlot;
        private Transform _playerTransform;
        private Camera _cachedCam;
        private readonly Vector3[] _worldCorners = new Vector3[4];
        private bool _isShown;
        private bool _subscribed;
        private float _radarRadius;
        private float _c4FlashTimer;
        private float _c4NextBeepVisual;
        private Vector2 _siteAPosXZ = FallbackSiteA;
        private Vector2 _siteBPosXZ = FallbackSiteB;
        private bool _sitesCached;

        public bool IsShown => _isShown;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            InitializePings();
            if (mapImage != null && minimapSprite != null)
            {
                mapImage.sprite = minimapSprite;
            }
            UpdateRadiusAndMapSize();
        }

        private void OnEnable()
        {
            InitializePings();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ClearPings();
        }

        public void WireReferences(
            UIThemeConfig config,
            CanvasGroup group,
            RectTransform container,
            SoftMask mask,
            RectTransform pivot,
            RectTransform mapRt,
            UnityEngine.UI.Image mapImg,
            Sprite mapSprite,
            Vector2 worldCenter,
            float worldSize,
            RectTransform siteA,
            RectTransform siteB,
            RectTransform c4Root,
            UnityEngine.UI.Image c4Icon,
            UnityEngine.UI.Image c4Pulse,
            RectTransform[] compass,
            PingSlotUI[] pings)
        {
            theme = config;
            rootGroup = group;
            radarContainer = container;
            softMask = mask;
            mapPivot = pivot;
            mapImageRect = mapRt;
            mapImage = mapImg;
            minimapSprite = mapSprite;
            mapWorldCenterXZ = worldCenter;
            mapWorldSize = worldSize;
            siteAMarker = siteA;
            siteBMarker = siteB;
            c4MarkerRoot = c4Root;
            c4IconImage = c4Icon;
            c4PulseRing = c4Pulse;
            compassLabels = compass;
            pingSlots = pings;
            if (mapImage != null && minimapSprite != null) mapImage.sprite = minimapSprite;
            _pings = null;
            InitializePings();
            UpdateRadiusAndMapSize();
        }

        private void InitializePings()
        {
            if (pingSlots == null) return;
            if (_pings != null && _pings.Length == pingSlots.Length) return;

            _pings = new PingState[pingSlots.Length];
            ClearPings();
        }

        private void UpdateRadiusAndMapSize()
        {
            if (radarContainer != null)
            {
                float d = Mathf.Min(radarContainer.rect.width, radarContainer.rect.height);
                _radarRadius = d > 10f ? d * 0.5f : 114f;
            }
            else
            {
                _radarRadius = 114f;
            }

            if (mapImageRect != null)
            {
                float ppm = GetPixelsPerMeter();
                float mapPx = mapWorldSize * ppm;
                mapImageRect.sizeDelta = new Vector2(mapPx, mapPx);
            }
        }

        private float GetPixelsPerMeter()
        {
            float usableRadius = Mathf.Max(40f, _radarRadius - 6f);
            return usableRadius / Mathf.Max(10f, maxDetectionRange);
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EnemyHumanoidAI.OnAnyEnemyShot += HandleEnemyShot;
            TacticalRoundManager.OnRoundStateChanged += HandleRoundStateChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EnemyHumanoidAI.OnAnyEnemyShot -= HandleEnemyShot;
            TacticalRoundManager.OnRoundStateChanged -= HandleRoundStateChanged;
        }

        private void HandleRoundStateChanged(RoundState state)
        {
            if (state == RoundState.FreezeTime)
            {
                ClearPings();
                _c4FlashTimer = 0f;
                _c4NextBeepVisual = 0f;
            }
        }

        private void HandleEnemyShot(EnemyHumanoidAI bot, Vector3 shotPosition)
        {
            if (_pings == null || _pings.Length == 0) return;

            int idx = -1;
            if (bot != null)
            {
                for (int i = 0; i < _pings.Length; i++)
                {
                    if (_pings[i].Active && _pings[i].Source == bot)
                    {
                        idx = i;
                        break;
                    }
                }
            }

            if (idx < 0)
            {
                for (int i = 0; i < _pings.Length; i++)
                {
                    int candidate = (_nextPingSlot + i) % _pings.Length;
                    if (!_pings[candidate].Active)
                    {
                        idx = candidate;
                        break;
                    }
                }
            }

            if (idx < 0) idx = _nextPingSlot % _pings.Length;
            _nextPingSlot = (idx + 1) % _pings.Length;

            _pings[idx].Active = true;
            _pings[idx].Source = bot;
            _pings[idx].WorldPos = shotPosition;
            _pings[idx].Timestamp = Time.time;
        }

        private void ClearPings()
        {
            if (_pings != null)
            {
                for (int i = 0; i < _pings.Length; i++) _pings[i].Active = false;
            }
            if (pingSlots != null)
            {
                for (int i = 0; i < pingSlots.Length; i++)
                {
                    if (pingSlots[i] != null && pingSlots[i].root != null)
                    {
                        pingSlots[i].root.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void CachePlayerAndSites()
        {
            if (_cachedCam == null) _cachedCam = Camera.main;
            if (_playerTransform == null)
            {
                FPSMovementController mc = FindAnyObjectByType<FPSMovementController>();
                if (mc != null) _playerTransform = mc.transform;
                else if (_cachedCam != null) _playerTransform = _cachedCam.transform;
            }

            if (!_sitesCached && PlantZone.AllZones.Count > 0)
            {
                for (int i = 0; i < PlantZone.AllZones.Count; i++)
                {
                    PlantZone pz = PlantZone.AllZones[i];
                    if (pz == null) continue;
                    if (pz.SiteName != null && pz.SiteName.IndexOf("B", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _siteBPosXZ = new Vector2(pz.transform.position.x, pz.transform.position.z);
                    }
                    else
                    {
                        _siteAPosXZ = new Vector2(pz.transform.position.x, pz.transform.position.z);
                    }
                }
                _sitesCached = true;
            }
        }

        private void LateUpdate()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool isScoped = false;
            FPSWeaponManager wm = FPSWeaponManager.Instance;
            if (wm != null && wm.ActiveGun != null && wm.ActiveGun.IsScoped) isScoped = true;

            bool shouldShow = mm != null && mm.IsCombatAllowed && !isScoped;
            if (shouldShow != _isShown)
            {
                _isShown = shouldShow;
                SetChildrenActive(shouldShow);
                if (rootGroup != null)
                {
                    rootGroup.alpha = shouldShow ? 1f : 0f;
                    rootGroup.blocksRaycasts = false;
                    rootGroup.interactable = false;
                }
                if (shouldShow)
                {
                    UpdateRadiusAndMapSize();
                }
            }

            if (!shouldShow) return;

            CachePlayerAndSites();
            if (_playerTransform == null) return;

            float playerYaw = _cachedCam != null ? _cachedCam.transform.eulerAngles.y : _playerTransform.eulerAngles.y;
            float yawRad = playerYaw * Mathf.Deg2Rad;
            float cosYaw = Mathf.Cos(yawRad);
            float sinYaw = Mathf.Sin(yawRad);
            float ppm = GetPixelsPerMeter();
            Vector3 playerPos = _playerTransform.position;

            // 1. Rotate and translate architectural minimap inside SoftMask
            if (mapPivot != null)
            {
                mapPivot.localEulerAngles = new Vector3(0f, 0f, playerYaw);
            }
            if (mapImageRect != null)
            {
                float offX = playerPos.x - mapWorldCenterXZ.x;
                float offZ = playerPos.z - mapWorldCenterXZ.y;
                mapImageRect.anchoredPosition = new Vector2(-offX * ppm, -offZ * ppm);
            }

            // 2. Upright Site A & B markers (pinned cleanly to radar rim when out of range, CS2-style)
            UpdateUprightMarker(siteAMarker, _siteAPosXZ.x, _siteAPosXZ.y, playerPos, cosYaw, sinYaw, ppm, true);
            UpdateUprightMarker(siteBMarker, _siteBPosXZ.x, _siteBPosXZ.y, playerPos, cosYaw, sinYaw, ppm, true);

            // 3. Compass markers orbiting outer bezel ring
            if (compassLabels != null)
            {
                float compassRadius = _radarRadius + 2f;
                for (int i = 0; i < compassLabels.Length && i < 4; i++)
                {
                    RectTransform ct = compassLabels[i];
                    if (ct == null) continue;
                    float rel = (CompassAngles[i] - playerYaw) * Mathf.Deg2Rad;
                    ct.anchoredPosition = new Vector2(Mathf.Sin(rel) * compassRadius, Mathf.Cos(rel) * compassRadius);
                }
            }

            // 4. Gunfire Sonar Pings
            UpdateGunfirePings(playerPos, cosYaw, sinYaw, ppm);

            // 5. C4 Objective Icon (Dropped or Planted with beep-sync flash)
            UpdateC4Marker(playerPos, cosYaw, sinYaw, ppm);
        }

        private void UpdateUprightMarker(RectTransform marker, float worldX, float worldZ, Vector3 playerPos, float cosYaw, float sinYaw, float ppm, bool clampToRim)
        {
            if (marker == null) return;
            Vector2 local = WorldToRadarLocal(worldX - playerPos.x, worldZ - playerPos.z, cosYaw, sinYaw, ppm, clampToRim, _radarRadius - 14f);
            marker.anchoredPosition = local;
        }

        private void UpdateGunfirePings(Vector3 playerPos, float cosYaw, float sinYaw, float ppm)
        {
            if (_pings == null || pingSlots == null) return;

            float now = Time.time;
            float maxTotal = Mathf.Max(gunfireDotDuration, gunfireRippleDuration);
            float clampR = _radarRadius - 12f;

            for (int i = 0; i < _pings.Length; i++)
            {
                PingSlotUI slot = pingSlots[i];
                if (slot == null || slot.root == null) continue;

                if (!_pings[i].Active)
                {
                    if (slot.root.gameObject.activeSelf) slot.root.gameObject.SetActive(false);
                    continue;
                }

                float elapsed = now - _pings[i].Timestamp;
                if (elapsed >= maxTotal)
                {
                    _pings[i].Active = false;
                    slot.root.gameObject.SetActive(false);
                    continue;
                }

                if (!slot.root.gameObject.activeSelf) slot.root.gameObject.SetActive(true);

                Vector2 local = WorldToRadarLocal(
                    _pings[i].WorldPos.x - playerPos.x,
                    _pings[i].WorldPos.z - playerPos.z,
                    cosYaw, sinYaw, ppm, true, clampR);
                slot.root.anchoredPosition = local;

                // Sharp core crimson dot fades quickly
                if (slot.dotImage != null)
                {
                    float dotAlpha = elapsed < gunfireDotDuration
                        ? Mathf.Clamp01(1f - (elapsed / gunfireDotDuration) * 0.45f)
                        : Mathf.Clamp01(1f - (elapsed - gunfireDotDuration) / 0.15f);
                    Color dc = theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255);
                    dc.a = dotAlpha;
                    slot.dotImage.color = dc;
                    slot.dotImage.rectTransform.localScale = Vector3.one * (elapsed < 0.08f ? 1.25f : 1.0f);
                }

                // Expanding sonar ripple ring
                if (slot.rippleImage != null)
                {
                    float rt = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, gunfireRippleDuration));
                    float scale = Mathf.Lerp(0.45f, 2.25f, 1f - Mathf.Pow(1f - rt, 2f));
                    slot.rippleImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
                    Color rc = theme != null ? theme.teamT : new Color32(232, 93, 74, 255);
                    rc.a = (1f - rt) * 0.85f;
                    slot.rippleImage.color = rc;
                }
            }
        }

        private void UpdateC4Marker(Vector3 playerPos, float cosYaw, float sinYaw, float ppm)
        {
            if (c4MarkerRoot == null) return;

            PlantedC4 planted = PlantedC4.ActiveC4;
            GameObject dropped = planted == null ? EnemyHumanoidAI.ActiveDroppedC4 : null;

            if (planted == null && dropped == null)
            {
                if (c4MarkerRoot.gameObject.activeSelf) c4MarkerRoot.gameObject.SetActive(false);
                _c4FlashTimer = 0f;
                _c4NextBeepVisual = 0f;
                return;
            }

            if (!c4MarkerRoot.gameObject.activeSelf) c4MarkerRoot.gameObject.SetActive(true);

            Vector3 targetPos = planted != null ? planted.transform.position : dropped.transform.position;
            float clampR = _radarRadius - 14f;
            Vector2 local = WorldToRadarLocal(targetPos.x - playerPos.x, targetPos.z - playerPos.z, cosYaw, sinYaw, ppm, true, clampR);
            c4MarkerRoot.anchoredPosition = local;

            Color amber = theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255);
            Color danger = theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255);

            if (planted != null)
            {
                // Match PlantedC4 beep cadence exactly
                float rem = planted.RemainingTime;
                float interval = rem > 30f ? 1.0f : (rem > 15f ? 0.5f : (rem > 6f ? 0.25f : 0.12f));
                if (Time.time >= _c4NextBeepVisual)
                {
                    _c4NextBeepVisual = Time.time + interval;
                    _c4FlashTimer = 0.11f;
                }

                if (_c4FlashTimer > 0f) _c4FlashTimer -= Time.deltaTime;
                float flash = Mathf.Clamp01(_c4FlashTimer / 0.11f);

                if (c4IconImage != null)
                {
                    c4IconImage.color = Color.Lerp(amber, danger, flash * 0.85f + 0.15f);
                    c4IconImage.rectTransform.localScale = Vector3.one * (1f + flash * 0.25f);
                }
                if (c4PulseRing != null)
                {
                    float ringT = 1f - flash;
                    c4PulseRing.enabled = true;
                    c4PulseRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.85f, ringT);
                    Color rc = danger;
                    rc.a = flash * 0.9f;
                    c4PulseRing.color = rc;
                }
            }
            else
            {
                // Dropped C4: gentle amber breathing pulse
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f);
                if (c4IconImage != null)
                {
                    c4IconImage.color = Color.Lerp(amber, Color.white, pulse * 0.25f);
                    c4IconImage.rectTransform.localScale = Vector3.one * (0.95f + pulse * 0.1f);
                }
                if (c4PulseRing != null)
                {
                    c4PulseRing.enabled = true;
                    c4PulseRing.rectTransform.localScale = Vector3.one * (0.9f + pulse * 0.55f);
                    Color rc = amber;
                    rc.a = (1f - pulse) * 0.45f;
                    c4PulseRing.color = rc;
                }
            }
        }

        private static Vector2 WorldToRadarLocal(float dx, float dz, float cosYaw, float sinYaw, float ppm, bool clampToRim, float maxRadiusPx)
        {
            float rx = (dx * cosYaw - dz * sinYaw) * ppm;
            float ry = (dx * sinYaw + dz * cosYaw) * ppm;
            Vector2 v = new Vector2(rx, ry);
            if (clampToRim && v.sqrMagnitude > maxRadiusPx * maxRadiusPx)
            {
                v = v.normalized * maxRadiusPx;
            }
            return v;
        }

        /// <summary>
        /// Mengembalikan rect radar dalam koordinat GUI (top-left origin) agar F3 Telemetry tidak pernah tumpang tindih.
        /// </summary>
        public Rect GetScreenRect()
        {
            if (radarContainer == null) return new Rect(22f, 22f, 228f, 228f);

            radarContainer.GetWorldCorners(_worldCorners);
            float minX = _worldCorners[0].x;
            float maxX = _worldCorners[2].x;
            float minY = _worldCorners[0].y;
            float maxY = _worldCorners[2].y;
            return new Rect(minX, Screen.height - maxY, maxX - minX, maxY - minY);
        }

        private void SetChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }
    }
}
