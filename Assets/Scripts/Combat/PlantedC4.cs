using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FPSFramework.Player;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Objek C4 yang telah ditanam di Site A atau Site B:
    /// - Menggunakan aset 3D Dynamite_Multi dengan lampu indikator merah berkedip.
    /// - Menghitung mundur 45 detik dengan frekuensi audio bip yang semakin cepat.
    /// - Pemain CT dapat menjinakkan (Defuse) dengan menahan tombol [E] selama 5.0 detik.
    /// - Jika waktu habis (0 detik), memicu detonasi masif 24 meter yang memenangkan pihak T.
    /// </summary>
    public class PlantedC4 : MonoBehaviour
    {
        public static PlantedC4 ActiveC4 { get; private set; }

        [Header("Pengaturan Detonasi & Waktu")]
        [SerializeField] private float bombDuration = 45f;
        [SerializeField] private float defuseTimeRequired = 5.0f;
        [SerializeField] private float defuseRange = 2.4f;
        [SerializeField] private float explosionRadius = 24f;
        [SerializeField] private float explosionDamage = 400f;

        // State C4
        public float RemainingTime { get; private set; }
        public string SiteName { get; private set; } = "Site A";
        public bool IsDefused { get; private set; } = false;
        public bool HasDetonated { get; private set; } = false;
        public float CurrentDefuseProgress { get; private set; } = 0f;
        public bool IsBeingDefused { get; private set; } = false;
        public float RequiredDefuseTime => (FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.HasDefuseKit) ? 5.0f : 10.0f;

        // Static Events
        public static event System.Action<PlantedC4, string> OnAnyC4Planted;
        public static event System.Action<PlantedC4> OnAnyC4Defused;
        public static event System.Action<PlantedC4> OnAnyC4Exploded;
        public static event System.Action<PlantedC4> OnAnyDefuseStarted;
        public static event System.Action<float, float> OnAnyDefuseProgress; // current, required

        // Zero-overhead C4 outline tracking via RenderingLayerMask "Outline_1"
        private static int _activeOutlinedC4Count = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOutlineTracking()
        {
            _activeOutlinedC4Count = 0;
            OutlineRendererFeature.ForceCullPass = true;
        }

        public static void ApplyOutlineLayer(GameObject obj)
        {
            if (obj == null) return;
            uint outlineMask = RenderingLayerMask.GetMask("Outline_1");
            if (outlineMask == 0u) return;

            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].renderingLayerMask |= outlineMask;
                }
            }
        }

        public static void RefreshOutlinePassState()
        {
            bool hasDropped = EnemyHumanoidAI.ActiveDroppedC4 != null;
            bool hasPlanted = ActiveC4 != null && !ActiveC4.HasDetonated;
            OutlineRendererFeature.ForceCullPass = !(hasDropped || hasPlanted || _activeOutlinedC4Count > 0);
        }

        // Audio & Visual Helpers
        private AudioSource _audioSource;
        private Light _indicatorLight;
        private static AudioClip _sharedBeepClip;
        private static AudioClip _sharedDefuseClickClip;
        private static AudioClip _sharedExplosionClip;
        private static Material _sharedFallbackMat;
        private static Material _sharedMegaBlastMat;
        private static MaterialPropertyBlock _megaBlastMpb;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private float _nextBeepTime = 0f;
        private float _nextDefuseClickTime = 0f;
        private Transform _playerTransform;
        private PlayerHealth _playerHealth;
        private bool _defuseLockedWeapon = false;

        public static PlantedC4 SpawnPlantedC4(Vector3 position, Quaternion rotation, string site)
        {
            GameObject c4Root = new GameObject("Planted_C4_Dynamite");
            c4Root.transform.position = position;
            c4Root.transform.rotation = rotation;

            // Instansiasi model 3D Dynamite_Multi dari RuntimeAssetCatalog jika tersedia
            GameObject fbxModel = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.GetC4Model() : null;
            if (fbxModel != null)
            {
                GameObject meshObj = Instantiate(fbxModel, c4Root.transform);
                meshObj.name = "Dynamite_Mesh";
                meshObj.transform.localPosition = Vector3.zero;
                meshObj.transform.localRotation = Quaternion.identity;
                meshObj.transform.localScale = Vector3.one * 1.0f;
            }
            else
            {
                // Fallback procedural visual bundle dinamit
                GameObject bundle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bundle.name = "Dynamite_Fallback";
                bundle.transform.SetParent(c4Root.transform, false);
                bundle.transform.localScale = new Vector3(0.35f, 0.15f, 0.35f);
                bundle.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                SafeDestroy(bundle.GetComponent<Collider>());

                if (_sharedFallbackMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    _sharedFallbackMat = new Material(s) { name = "Mat_C4_FallbackShared", color = new Color(0.85f, 0.18f, 0.18f) };
                }
                bundle.GetComponent<MeshRenderer>().sharedMaterial = _sharedFallbackMat;
            }

            // Collider untuk raycast & deteksi
            BoxCollider box = c4Root.AddComponent<BoxCollider>();
            box.size = new Vector3(0.6f, 0.4f, 0.6f);
            box.center = new Vector3(0f, 0.2f, 0f);

            PlantedC4 c4Comp = c4Root.AddComponent<PlantedC4>();
            c4Comp.SiteName = site;

            FPSWeaponManager.FixRenderersMaterials(c4Root);
            ApplyOutlineLayer(c4Root);
            RefreshOutlinePassState();

            return c4Comp;
        }

        /// <summary>
        /// Membersihkan seketika seluruh C4 tertanam dari arena dan mengosongkan referensi statis ActiveC4.
        /// </summary>
        public static void ClearAllPlantedC4()
        {
            ActiveC4 = null;
            PlantedC4[] allC4 = FindObjectsByType<PlantedC4>();
            foreach (var c in allC4)
            {
                if (c != null)
                {
                    c.name = "Planted_C4_Destroyed";
                    if (Application.isPlaying) Destroy(c.gameObject);
                    else DestroyImmediate(c.gameObject);
                }
            }
            RefreshOutlinePassState();
        }

        private void Awake()
        {
            ActiveC4 = this;
            _activeOutlinedC4Count++;
            RefreshOutlinePassState();
            RemainingTime = bombDuration;

            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.spatialBlend = 1.0f;
            _audioSource.minDistance = 3.0f;
            _audioSource.maxDistance = 50.0f;
            _audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            RuntimeAssetCatalog.AssignMixerGroup(_audioSource, RuntimeAssetCatalog.SFXGroup);

            _indicatorLight = gameObject.AddComponent<Light>();
            _indicatorLight.type = LightType.Point;
            _indicatorLight.color = Color.red;
            _indicatorLight.range = 3.5f;
            _indicatorLight.intensity = 0f;

            if (_sharedBeepClip == null) _sharedBeepClip = GenerateProceduralBeepClip(950f, 0.08f);
            if (_sharedDefuseClickClip == null) _sharedDefuseClickClip = GenerateProceduralDefuseClickClip();
            if (_sharedExplosionClip == null) _sharedExplosionClip = GenerateGiantExplosionClip();
        }

        private void Start()
        {
            GameObject playerObj = GameObject.Find("Player_Capsule");
            if (playerObj != null)
            {
                _playerTransform = playerObj.transform;
                _playerHealth = playerObj.GetComponent<PlayerHealth>();
            }

            OnAnyC4Planted?.Invoke(this, SiteName);
        }

        private void Update()
        {
            if (IsDefused || HasDetonated) return;

            RemainingTime -= Time.deltaTime;

            // 1. Logika Audio Bip & Lampu LED Merah Kedip
            HandleBeepAndLight();

            // 2. Logika Defuse Pemain CT (Tahan [E])
            HandlePlayerDefuseInput();

            // 3. Cek Detonasi (Waktu Habis)
            if (RemainingTime <= 0f)
            {
                RemainingTime = 0f;
                Detonate();
            }
        }

        private void HandleBeepAndLight()
        {
            if (Time.time >= _nextBeepTime)
            {
                // Frekuensi bip:
                // 45s - 30s: tiap 1.0 detik
                // 30s - 15s: tiap 0.5 detik
                // 15s - 6s:  tiap 0.25 detik
                // 6s - 0s:   tiap 0.12 detik (Panic beep)
                float interval;
                if (RemainingTime > 30f) interval = 1.0f;
                else if (RemainingTime > 15f) interval = 0.5f;
                else if (RemainingTime > 6f) interval = 0.25f;
                else interval = 0.12f;

                _nextBeepTime = Time.time + interval;

                if (_sharedBeepClip != null && _audioSource != null)
                {
                    _audioSource.pitch = Mathf.Lerp(1.35f, 1.0f, RemainingTime / bombDuration);
                    _audioSource.PlayOneShot(_sharedBeepClip, 0.85f);
                }

                StartCoroutine(FlashIndicatorRoutine(0.09f));
            }
        }

        private IEnumerator FlashIndicatorRoutine(float duration)
        {
            if (_indicatorLight != null) _indicatorLight.intensity = 5.0f;
            yield return new WaitForSeconds(duration);
            if (_indicatorLight != null) _indicatorLight.intensity = 0f;
        }

        private void HandlePlayerDefuseInput()
        {
            if (_playerTransform == null)
            {
                GameObject p = GameObject.Find("Player_Capsule");
                if (p != null)
                {
                    _playerTransform = p.transform;
                    _playerHealth = p.GetComponent<PlayerHealth>();
                }
                if (_playerTransform == null) return;
            }

            GameStateCoordinator coord = GameStateCoordinator.ExistingInstance;
            bool canAct = Time.timeScale > 0f &&
                          (_playerHealth == null || !_playerHealth.IsDead) &&
                          (coord == null || coord.CanPerformWorldInteraction);

            float dist = Vector3.Distance(transform.position, _playerTransform.position);
            bool isNearby = dist <= defuseRange;
            bool isPressingE = canAct && FPSInputReader.Instance != null && FPSInputReader.Instance.IsInteractHeld;
            bool hasLOS = false;

            if (isNearby && isPressingE)
            {
                Vector3 eyePos = _playerTransform.position + Vector3.up * 1.4f;
                Vector3 targetPos = transform.position + Vector3.up * 0.2f;
                Vector3 toBomb = targetPos - eyePos;
                float rayDist = toBomb.magnitude;
                if (!Physics.Raycast(eyePos, toBomb.normalized, out RaycastHit hit, rayDist, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) ||
                    hit.transform == transform || hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(_playerTransform))
                {
                    hasLOS = true;
                }
            }

            // Deteksi kepemilikan Defuse Kit (CS2 / Valorant rule: 5s with kit, 10s without kit)
            float requiredDefuseTime = RequiredDefuseTime;

            if (isNearby && isPressingE && hasLOS)
            {
                if (!IsBeingDefused)
                {
                    _nextDefuseClickTime = Time.time + 0.3f;
                    OnAnyDefuseStarted?.Invoke(this);
                }
                IsBeingDefused = true;
                CurrentDefuseProgress += Time.deltaTime;

                if (!_defuseLockedWeapon)
                {
                    _defuseLockedWeapon = true;
                    GameStateCoordinator.Instance?.SetDefuseWeaponLock(true);
                }

                if (Time.time >= _nextDefuseClickTime && _sharedDefuseClickClip != null)
                {
                    _nextDefuseClickTime = Time.time + 0.3f;
                    _audioSource.PlayOneShot(_sharedDefuseClickClip, 0.5f);
                }

                OnAnyDefuseProgress?.Invoke(CurrentDefuseProgress, requiredDefuseTime);

                if (CurrentDefuseProgress >= requiredDefuseTime)
                {
                    ReleaseDefuseWeaponLock();
                    CompleteDefusal();
                }
            }
            else
            {
                if (IsBeingDefused)
                {
                    IsBeingDefused = false;
                    CurrentDefuseProgress = 0f;
                    ReleaseDefuseWeaponLock();
                    OnAnyDefuseProgress?.Invoke(0f, requiredDefuseTime);
                }
            }
        }

        private void ReleaseDefuseWeaponLock()
        {
            if (!_defuseLockedWeapon) return;
            _defuseLockedWeapon = false;
            GameStateCoordinator.ExistingInstance?.SetDefuseWeaponLock(false);
        }

        public void StepBotDefuse(float deltaTime)
        {
            if (IsDefused || HasDetonated) return;

            IsBeingDefused = true;
            CurrentDefuseProgress += deltaTime;
            OnAnyDefuseProgress?.Invoke(CurrentDefuseProgress, defuseTimeRequired);

            if (CurrentDefuseProgress >= defuseTimeRequired)
            {
                CompleteDefusal();
            }
        }

        private void CompleteDefusal()
        {
            if (IsDefused || HasDetonated) return;
            IsDefused = true;
            IsBeingDefused = false;

            if (_indicatorLight != null)
            {
                _indicatorLight.color = Color.cyan;
                _indicatorLight.intensity = 3.0f;
            }

            Debug.Log("[PlantedC4] Bomb has been defused! CT Wins the round.");
            OnAnyC4Defused?.Invoke(this);
        }

        private void Detonate()
        {
            if (HasDetonated || IsDefused) return;
            HasDetonated = true;

            Vector3 blastCenter = transform.position;

            // 1. Suara Ledakan Raksasa (cached static clip)
            if (_sharedExplosionClip == null) _sharedExplosionClip = GenerateGiantExplosionClip();
            GameObject soundObj = new GameObject("C4_MegaBlast_Audio");
            soundObj.transform.position = blastCenter;
            AudioSource src = soundObj.AddComponent<AudioSource>();
            src.clip = _sharedExplosionClip;
            src.spatialBlend = 0.5f;
            src.volume = 1.0f;
            RuntimeAssetCatalog.AssignMixerGroup(src, RuntimeAssetCatalog.SFXGroup);
            src.Play();
            Destroy(soundObj, 5.0f);

            // 1b. Camera shake masif berbasis jarak saat C4 meledak
            if (FPSCameraController.Instance != null)
            {
                float distToCam = Vector3.Distance(FPSCameraController.Instance.transform.position, blastCenter);
                if (distToCam < 50f)
                {
                    float falloff = 1f - Mathf.Clamp01(distToCam / 50f);
                    FPSCameraController.Instance.AddCameraShake(0.28f * falloff, 0.75f);
                }
            }

            // 2. Visual Ledakan Raksasa
            SpawnMegaBlastVFX(blastCenter);

            // 3. AoE Damage Mematikan (24 meter) dengan LOS occlusion & 1 impuls per root unik
            Collider[] colliders = Physics.OverlapSphere(blastCenter, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
            HashSet<GameObject> processedRoots = new HashSet<GameObject>();
            Vector3 losOrigin = blastCenter + Vector3.up * 0.35f;
            int occluderMask = LayerMask.GetMask("Default");

            foreach (var col in colliders)
            {
                if (col == null || col.isTrigger) continue;

                EnemyHumanoidAI bot = col.GetComponentInParent<EnemyHumanoidAI>();
                PlayerHealth player = col.GetComponentInParent<PlayerHealth>();
                IDamageable d = bot != null ? (IDamageable)bot : (player != null ? (IDamageable)player : col.GetComponentInParent<IDamageable>());
                GameObject entityRoot = (d as Component)?.gameObject ?? col.transform.root.gameObject;

                if (processedRoots.Contains(entityRoot)) continue;
                processedRoots.Add(entityRoot);

                // Cek apakah terhalang dinding solid
                Vector3 targetCenter = col.bounds.center;
                Vector3 toTarget = targetCenter - losOrigin;
                float dist = toTarget.magnitude;
                bool occluded = false;
                if (dist > 0.25f && Physics.Raycast(losOrigin, toTarget.normalized, out RaycastHit blockHit, dist, occluderMask, QueryTriggerInteraction.Ignore))
                {
                    if (!blockHit.transform.IsChildOf(entityRoot.transform) && !blockHit.transform.IsChildOf(transform))
                    {
                        occluded = true;
                    }
                }

                if (d != null && !occluded)
                {
                    bool alreadyDead = (bot != null && bot.IsDead) || (player != null && player.IsDead);
                    if (!alreadyDead)
                    {
                        float ratio = Mathf.Clamp01(dist / explosionRadius);
                        float dmg = Mathf.Lerp(explosionDamage, 80f, ratio);
                        if (bot != null) bot.RegisterDamageCause(KillCause.C4);
                        d.TakeDamage(dmg, HitboxType.Body, targetCenter, dist > 0.01f ? toTarget / dist : Vector3.up);
                    }
                }

                if (!occluded)
                {
                    HumanoidRagdollController ragdoll = entityRoot.GetComponentInChildren<HumanoidRagdollController>();
                    if (ragdoll != null)
                    {
                        ragdoll.ApplyExplosion(blastCenter, 2400f, explosionRadius, 1.8f);
                    }
                    else
                    {
                        Rigidbody rb = entityRoot.GetComponent<Rigidbody>();
                        if (rb != null)
                        {
                            rb.AddExplosionForce(1800f, blastCenter, explosionRadius, 1.5f, ForceMode.Impulse);
                        }
                    }
                }
            }

            Debug.Log("[PlantedC4] Target destroyed! C4 Detonated! T Wins the round.");
            ReleaseDefuseWeaponLock();
            if (ActiveC4 == this) ActiveC4 = null;
            OnAnyC4Exploded?.Invoke(this);

            // Sembunyikan model dan hancurkan
            Destroy(gameObject, 0.2f);
        }

        private void SpawnMegaBlastVFX(Vector3 pos)
        {
            GameObject blastObj = new GameObject("C4_MegaBlast_VFX");
            blastObj.transform.position = pos;

            Light blastLight = blastObj.AddComponent<Light>();
            blastLight.type = LightType.Point;
            blastLight.color = new Color(1.0f, 0.50f, 0.16f);
            blastLight.range = 40f;
            blastLight.intensity = 22f;

            // Fireball outer shell (transparent URP asset)
            Material fireballMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.blastFireballMat : null;
            if (fireballMat == null)
            {
                if (_sharedMegaBlastMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
                    _sharedMegaBlastMat = new Material(s) { name = "Mat_C4_MegaBlastShared", color = new Color(1.0f, 0.4f, 0.05f, 1.0f) };
                    if (_sharedMegaBlastMat.HasProperty("_Surface"))
                    {
                        _sharedMegaBlastMat.SetFloat("_Surface", 1f);
                        _sharedMegaBlastMat.SetFloat("_Blend", 0f);
                        _sharedMegaBlastMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        _sharedMegaBlastMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        _sharedMegaBlastMat.SetInt("_ZWrite", 0);
                        _sharedMegaBlastMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _sharedMegaBlastMat.renderQueue = 3000;
                    }
                }
                fireballMat = _sharedMegaBlastMat;
            }
            if (_megaBlastMpb == null) _megaBlastMpb = new MaterialPropertyBlock();

            // Fireball outer flash shell (transparan lembut — volume utama dibentuk partikel api & asap agar organik ala CS2)
            GameObject fireball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fireball.name = "C4_Fireball_Outer";
            fireball.transform.SetParent(blastObj.transform, false);
            fireball.transform.localScale = Vector3.one * 2.0f;
            Destroy(fireball.GetComponent<Collider>());
            MeshRenderer fbRenderer = fireball.GetComponent<MeshRenderer>();
            fbRenderer.sharedMaterial = fireballMat;
            fbRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color baseBlastColor = new Color(2.4f, 0.75f, 0.12f, 0.48f);
            _megaBlastMpb.SetColor(BaseColorPropId, baseBlastColor);
            _megaBlastMpb.SetColor(ColorPropId, baseBlastColor);
            fbRenderer.SetPropertyBlock(_megaBlastMpb);

            // Bright hot inner core
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "C4_Fireball_Core";
            core.transform.SetParent(blastObj.transform, false);
            core.transform.localScale = Vector3.one * 1.4f;
            Destroy(core.GetComponent<Collider>());
            MeshRenderer coreRenderer = core.GetComponent<MeshRenderer>();
            coreRenderer.sharedMaterial = fireballMat;
            coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color baseCoreColor = new Color(3.6f, 2.2f, 0.85f, 1.0f);
            MaterialPropertyBlock coreMpb = new MaterialPropertyBlock();
            coreMpb.SetColor(BaseColorPropId, baseCoreColor);
            coreMpb.SetColor(ColorPropId, baseCoreColor);
            coreRenderer.SetPropertyBlock(coreMpb);

            // Massive expanding ground shockwave ring
            Material shockMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.shockwaveMat : null;
            GameObject ringObj = null;
            MeshRenderer ringRenderer = null;
            Color baseRingColor = new Color(2.6f, 1.3f, 0.55f, 0.92f);
            if (shockMat != null)
            {
                ringObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringObj.name = "C4_ShockwaveRing";
                ringObj.transform.SetParent(blastObj.transform, false);
                ringObj.transform.localPosition = Vector3.up * 0.25f;
                ringObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ringObj.transform.localScale = Vector3.one * 2.5f;
                Destroy(ringObj.GetComponent<Collider>());
                ringRenderer = ringObj.GetComponent<MeshRenderer>();
                ringRenderer.sharedMaterial = shockMat;
                ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Turbulent flame plume, smoke & intense spark debris
            Material smokeMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.smokeMat : null;
            if (smokeMat != null)
            {
                ThrownGrenade.CreateBlastFireParticles(blastObj.transform, smokeMat, 28, 3.2f, 6.4f, 7.5f, 0.85f);
                ThrownGrenade.CreateBlastSmokeParticles(blastObj.transform, smokeMat, 32, 3.8f, 7.4f, 4.0f, 0.55f, 4.2f);
            }
            Material sparkMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.impactSparkMat : null;
            if (sparkMat != null)
            {
                ThrownGrenade.CreateBlastSparkParticles(blastObj.transform, sparkMat, 42, 10f, 22f, 0.95f, 0.14f);
            }

            // Big charred C4 crater DecalProjector
            int groundMask = LayerMask.GetMask("Default");
            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out RaycastHit groundHit, 4.0f, groundMask, QueryTriggerInteraction.Ignore))
            {
                ThrownGrenade.SpawnScorchDecal(groundHit.point, groundHit.normal, 7.5f, 35f);
            }

            IEnumerator MegaBlastRoutine()
            {
                float t = 0f;
                float dur = 0.95f;
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                MaterialPropertyBlock cMpb = new MaterialPropertyBlock();
                MaterialPropertyBlock rMpb = new MaterialPropertyBlock();

                while (t < dur)
                {
                    t += Time.deltaTime;
                    float p = Mathf.Clamp01(t / dur);
                    float ease = Mathf.Sqrt(p);

                    if (blastLight != null) blastLight.intensity = Mathf.Lerp(22f, 0f, p * p);
                    if (fireball != null)
                    {
                        float fp = Mathf.Clamp01(p * 1.6f);
                        fireball.transform.localScale = Vector3.Lerp(Vector3.one * 2.0f, Vector3.one * 11.5f, Mathf.Sqrt(fp));
                        Color c = Color.Lerp(baseBlastColor, new Color(0.55f, 0.12f, 0.03f, 0f), fp);
                        c.a = Mathf.Lerp(0.48f, 0f, fp * fp);
                        if (fbRenderer != null)
                        {
                            mpb.SetColor(BaseColorPropId, c);
                            mpb.SetColor(ColorPropId, c);
                            fbRenderer.SetPropertyBlock(mpb);
                        }
                    }
                    if (core != null)
                    {
                        float cp = Mathf.Clamp01(p * 1.8f);
                        core.transform.localScale = Vector3.Lerp(Vector3.one * 1.4f, Vector3.one * 8.5f, Mathf.Sqrt(cp));
                        Color cc = baseCoreColor;
                        cc.a = Mathf.Lerp(1.0f, 0f, cp * cp);
                        if (coreRenderer != null)
                        {
                            cMpb.SetColor(BaseColorPropId, cc);
                            cMpb.SetColor(ColorPropId, cc);
                            coreRenderer.SetPropertyBlock(cMpb);
                        }
                    }
                    if (ringObj != null && ringRenderer != null)
                    {
                        ringObj.transform.localScale = Vector3.Lerp(Vector3.one * 2.5f, Vector3.one * 24f, ease);
                        Color rc = baseRingColor;
                        rc.a = Mathf.Lerp(0.92f, 0f, p);
                        rMpb.SetColor(BaseColorPropId, rc);
                        ringRenderer.SetPropertyBlock(rMpb);
                    }
                    yield return null;
                }

                if (blastLight != null) blastLight.enabled = false;
                if (fireball != null) fireball.SetActive(false);
                if (core != null) core.SetActive(false);
                if (ringObj != null) ringObj.SetActive(false);

                yield return new WaitForSeconds(smokeMat != null ? 3.2f : 0.05f);
                if (blastObj != null) Destroy(blastObj);
            }

            StaticCoroutineRunner.StartStaticCoroutine(MegaBlastRoutine());
        }

        private void OnDestroy()
        {
            ReleaseDefuseWeaponLock();
            if (_activeOutlinedC4Count > 0) _activeOutlinedC4Count--;
            if (ActiveC4 == this) ActiveC4 = null;
            RefreshOutlinePassState();
        }

        private static AudioClip GenerateProceduralBeepClip(float frequency, float duration)
        {
            int sampleRate = 44100;
            int totalSamples = Mathf.FloorToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float envelope = Mathf.Sin(Mathf.PI * (t / duration));
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.7f;
            }

            AudioClip clip = AudioClip.Create("Proc_C4_Beep", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip GenerateProceduralDefuseClickClip()
        {
            int sampleRate = 44100;
            float duration = 0.05f;
            int totalSamples = Mathf.FloorToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                samples[i] = (Random.value * 2f - 1f) * Mathf.Exp(-t * 80f) * 0.5f;
            }

            AudioClip clip = AudioClip.Create("Proc_Defuse_Click", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip GenerateGiantExplosionClip()
        {
            int sampleRate = 44100;
            float duration = 3.5f;
            int totalSamples = Mathf.FloorToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 1.8f);
                float sub = Mathf.Sin(2f * Mathf.PI * 40f * t) * 0.8f;
                float noise = (Random.value * 2f - 1f) * 0.6f;
                samples[i] = Mathf.Clamp((sub + noise) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Proc_Giant_Explosion", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
