using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FPSFramework.Player;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Proyektil Granat Frag Taktis:
    /// - Menggunakan Rigidbody dengan pantulan fisika realistis.
    /// - Fuse timer 2.2 detik setelah dilepaskan.
    /// - Detonasi: Suara ledakan bass berat, kilatan cahaya, partikel api/asap,
    ///   dan Area of Effect (AoE) damage 6.5m dengan degradasi jarak.
    /// - Mendorong objek Rigidbody di sekitarnya.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ThrownGrenade : MonoBehaviour
    {
        [Header("Pengaturan Fuse & Ledakan")]
        [SerializeField] private float fuseTime = 2.2f;
        [SerializeField] private float explosionRadius = 6.5f;
        [SerializeField] private float maxDamage = 100f;
        [SerializeField] private float explosionForce = 750f;

        [Header("Audio Ledakan")]
        [SerializeField] private AudioClip explosionSound;

        private Rigidbody _rb;
        private bool _hasExploded = false;
        private static AudioClip _procExplosionClip;
        private static PhysicsMaterial _cachedBounceMat;
        private static Material _sharedGlowMat;
        private static Material _sharedScorchMat;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly List<ThrownGrenade> _activeGrenades = new List<ThrownGrenade>();
        private static readonly List<GameObject> _activeScorchDecals = new List<GameObject>();
        private static readonly Queue<GameObject> _freeScorchDecals = new Queue<GameObject>();
        private static readonly Dictionary<GameObject, int> _scorchGenerations = new Dictionary<GameObject, int>();
        private const int MaxScorchDecals = 12;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistries()
        {
            _activeGrenades.Clear();
            _activeScorchDecals.Clear();
            _freeScorchDecals.Clear();
            _scorchGenerations.Clear();
        }

        public static void ClearAllActiveGrenadesAndDecals()
        {
            for (int i = _activeGrenades.Count - 1; i >= 0; i--)
            {
                ThrownGrenade g = _activeGrenades[i];
                if (g != null)
                {
                    g._hasExploded = true;
                    if (Application.isPlaying) Destroy(g.gameObject);
                    else DestroyImmediate(g.gameObject);
                }
            }
            _activeGrenades.Clear();

            for (int i = _activeScorchDecals.Count - 1; i >= 0; i--)
            {
                GameObject decal = _activeScorchDecals[i];
                if (decal != null)
                {
                    if (Application.isPlaying)
                    {
                        decal.SetActive(false);
                        _freeScorchDecals.Enqueue(decal);
                    }
                    else
                    {
                        DestroyImmediate(decal);
                    }
                }
            }
            _activeScorchDecals.Clear();
        }

        private void Awake()
        {
            if (!_activeGrenades.Contains(this)) _activeGrenades.Add(this);

            _rb = GetComponent<Rigidbody>();
            if (_rb != null)
            {
                _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            Collider col = GetComponent<Collider>();
            if (col == null)
            {
                SphereCollider sc = gameObject.AddComponent<SphereCollider>();
                sc.radius = 0.12f;
                col = sc;
            }

            // Cache PhysicsMaterial agar tidak bocor per lemparan
            if (_cachedBounceMat == null)
            {
                _cachedBounceMat = new PhysicsMaterial("GrenadeBounce")
                {
                    bounciness = 0.45f,
                    dynamicFriction = 0.6f,
                    staticFriction = 0.6f,
                    bounceCombine = PhysicsMaterialCombine.Average
                };
            }
            if (col != null) col.sharedMaterial = _cachedBounceMat;

            if (_procExplosionClip == null)
            {
                _procExplosionClip = GenerateProceduralExplosionClip();
            }

            if (explosionSound == null && RuntimeAssetCatalog.Current != null)
            {
                explosionSound = RuntimeAssetCatalog.Current.grenadeExplosionSound;
            }
        }

        private void OnDestroy()
        {
            _activeGrenades.Remove(this);
        }

        private void Start()
        {
            StartCoroutine(FuseRoutine());
        }

        public void InitializeVelocity(Vector3 velocity, Vector3 angularVelocity)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = angularVelocity;
        }

        public void SetExplosionSound(AudioClip clip)
        {
            if (clip != null) explosionSound = clip;
        }

        private IEnumerator FuseRoutine()
        {
            yield return new WaitForSeconds(fuseTime);
            Explode();
        }

        private void Explode()
        {
            if (_hasExploded) return;
            _hasExploded = true;

            Vector3 blastCenter = transform.position;

            // 1. Audio Ledakan Spatial 3D
            PlayExplosionSound(blastCenter);

            // 1b. Camera shake ringan berbasis jarak
            if (FPSCameraController.Instance != null)
            {
                float distToCam = Vector3.Distance(FPSCameraController.Instance.transform.position, blastCenter);
                if (distToCam < 22f)
                {
                    float falloff = 1f - Mathf.Clamp01(distToCam / 22f);
                    FPSCameraController.Instance.AddCameraShake(0.14f * falloff, 0.38f);
                }
            }

            // 2. Visual Ledakan (Light Flash, Fireball, Sparks, Shockwave)
            SpawnExplosionVFX(blastCenter);

            // 3. AoE Damage Calculation (1 impuls per root unik, layer valid & ignore trigger)
            int losMask = LayerMask.GetMask("Default");
            Collider[] hitColliders = Physics.OverlapSphere(blastCenter, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
            HashSet<GameObject> processedRoots = new HashSet<GameObject>();

            foreach (var hitCol in hitColliders)
            {
                if (hitCol == null || hitCol.isTrigger) continue;

                EnemyHumanoidAI bot = hitCol.GetComponentInParent<EnemyHumanoidAI>();
                PlayerHealth player = hitCol.GetComponentInParent<PlayerHealth>();
                IDamageable damageable = bot != null ? (IDamageable)bot : (player != null ? (IDamageable)player : hitCol.GetComponentInParent<IDamageable>());
                GameObject entityRoot = (damageable as Component)?.gameObject ?? hitCol.transform.root.gameObject;

                if (processedRoots.Contains(entityRoot)) continue;
                processedRoots.Add(entityRoot);

                // Cek Line of Sight agar granat tidak menembus dinding tebal
                Vector3 targetCenter = hitCol.bounds.center;
                Vector3 dir = (targetCenter - blastCenter).normalized;
                float dist = Vector3.Distance(blastCenter, targetCenter);

                if (dist > 0.2f && Physics.Raycast(blastCenter, dir, out RaycastHit hit, dist, losMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != hitCol && !hit.transform.IsChildOf(entityRoot.transform) && !hit.transform.IsChildOf(transform))
                    {
                        // Terhalang dinding solid
                        continue;
                    }
                }

                if (damageable != null)
                {
                    bool alreadyDead = (bot != null && bot.IsDead) || (player != null && player.IsDead);
                    if (!alreadyDead)
                    {
                        float distanceRatio = Mathf.Clamp01(dist / explosionRadius);
                        // Damage falloff: 100% di pusat, 20% di tepi lingkaran
                        float damageToApply = Mathf.Lerp(maxDamage, maxDamage * 0.2f, distanceRatio);
                        if (bot != null) bot.RegisterDamageCause(KillCause.Grenade);
                        damageable.TakeDamage(damageToApply, HitboxType.Body, targetCenter, dir);
                    }
                }

                // Satu sumber impuls fisika per root unik
                HumanoidRagdollController ragdoll = entityRoot.GetComponentInChildren<HumanoidRagdollController>();
                if (ragdoll != null)
                {
                    ragdoll.ApplyExplosion(blastCenter, explosionForce * 1.5f, explosionRadius, 1.2f);
                }
                else
                {
                    Rigidbody hitRb = entityRoot.GetComponent<Rigidbody>();
                    if (hitRb != null && hitRb != _rb)
                    {
                        hitRb.AddExplosionForce(explosionForce, blastCenter, explosionRadius, 1.0f, ForceMode.Impulse);
                    }
                }
            }

            Destroy(gameObject);
        }

        private void PlayExplosionSound(Vector3 pos)
        {
            GameObject soundObj = new GameObject("Grenade_Explosion_Audio");
            soundObj.transform.position = pos;

            AudioSource src = soundObj.AddComponent<AudioSource>();
            src.clip = explosionSound != null ? explosionSound : _procExplosionClip;
            src.spatialBlend = 1.0f; // 3D Spatial
            src.minDistance = 6f;
            src.maxDistance = 65f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.volume = 1.0f;
            src.pitch = Random.Range(0.95f, 1.05f); // Variasi pitch natural
            RuntimeAssetCatalog.AssignMixerGroup(src, RuntimeAssetCatalog.SFXGroup);
            src.Play();

            Destroy(soundObj, 3.5f);
        }

        private void SpawnExplosionVFX(Vector3 pos)
        {
            GameObject vfxObj = new GameObject("Grenade_Explosion_VFX");
            vfxObj.transform.position = pos;

            // Flash Light dinamis
            Light flashLight = vfxObj.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.0f, 0.65f, 0.25f);
            flashLight.range = 14f;
            flashLight.intensity = 8f;

            // Flash Sphere oranye mengembang cepat
            GameObject flashSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flashSphere.transform.SetParent(vfxObj.transform, false);
            flashSphere.transform.localScale = Vector3.one * 1.2f;
            Destroy(flashSphere.GetComponent<Collider>());

            if (_sharedGlowMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
                _sharedGlowMat = new Material(s) { name = "Mat_GrenadeGlowShared", color = new Color(1.0f, 0.5f, 0.1f, 1.0f) };
                ConfigureTransparentMaterial(_sharedGlowMat);
            }
            MeshRenderer flashRenderer = flashSphere.GetComponent<MeshRenderer>();
            flashRenderer.sharedMaterial = _sharedGlowMat;
            Color baseGlowColor = new Color(1.0f, 0.5f, 0.1f, 1.0f);
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            mpb.SetColor(BaseColorPropId, baseGlowColor);
            mpb.SetColor(ColorPropId, baseGlowColor);
            flashRenderer.SetPropertyBlock(mpb);

            // Bekas hangus (Scorch Decal) pooled hanya pada permukaan lingkungan valid (abaikan trigger & entitas karakter)
            int groundMask = LayerMask.GetMask("Default");
            if (Physics.Raycast(pos, Vector3.down, out RaycastHit groundHit, 3.0f, groundMask, QueryTriggerInteraction.Ignore) &&
                groundHit.collider.GetComponentInParent<PlayerHealth>() == null &&
                groundHit.collider.GetComponentInParent<EnemyHumanoidAI>() == null)
            {
                GameObject scorch = AcquireScorchDecal();
                int gen = _scorchGenerations.TryGetValue(scorch, out int prevGen) ? prevGen + 1 : 1;
                _scorchGenerations[scorch] = gen;
                scorch.transform.SetPositionAndRotation(groundHit.point + groundHit.normal * 0.02f, Quaternion.LookRotation(groundHit.normal));
                scorch.transform.localScale = Vector3.one * 3.2f;
                scorch.SetActive(true);
                _activeScorchDecals.Add(scorch);

                StaticCoroutineRunner.StartStaticCoroutine(ReturnScorchAfterDelay(scorch, 25f, gen));
            }

            // Animasi membesar dan redup dalam coroutine terpisah (MaterialPropertyBlock — zero material alloc)
            IEnumerator FadeRoutine()
            {
                float t = 0f;
                float duration = 0.45f;
                Vector3 initialScale = flashSphere.transform.localScale;
                Vector3 targetScale = Vector3.one * 4.5f;

                while (t < duration)
                {
                    t += Time.deltaTime;
                    float progress = t / duration;

                    if (flashLight != null)
                    {
                        flashLight.intensity = Mathf.Lerp(8f, 0f, progress);
                    }

                    if (flashSphere != null)
                    {
                        flashSphere.transform.localScale = Vector3.Lerp(initialScale, targetScale, Mathf.Sqrt(progress));
                        if (flashRenderer != null)
                        {
                            Color c = baseGlowColor;
                            c.a = Mathf.Lerp(1.0f, 0f, progress);
                            mpb.SetColor(BaseColorPropId, c);
                            mpb.SetColor(ColorPropId, c);
                            flashRenderer.SetPropertyBlock(mpb);
                        }
                    }

                    yield return null;
                }

                Destroy(vfxObj);
            }

            StaticCoroutineRunner.StartStaticCoroutine(FadeRoutine());
        }

        private static GameObject AcquireScorchDecal()
        {
            while (_freeScorchDecals.Count > 0)
            {
                GameObject pooled = _freeScorchDecals.Dequeue();
                if (pooled != null) return pooled;
            }

            if (_activeScorchDecals.Count >= MaxScorchDecals)
            {
                GameObject oldest = _activeScorchDecals[0];
                _activeScorchDecals.RemoveAt(0);
                if (oldest != null) return oldest;
            }

            if (_sharedScorchMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
                _sharedScorchMat = new Material(s) { name = "Mat_GrenadeScorchShared", color = new Color(0.08f, 0.08f, 0.08f, 0.85f) };
                ConfigureTransparentMaterial(_sharedScorchMat);
            }

            GameObject scorch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            scorch.name = "Grenade_Scorch_Decal";
            Collider col = scorch.GetComponent<Collider>();
            if (col != null) Destroy(col);
            MeshRenderer mr = scorch.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _sharedScorchMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return scorch;
        }

        private static IEnumerator ReturnScorchAfterDelay(GameObject scorch, float delay, int expectedGen)
        {
            yield return new WaitForSeconds(delay);
            if (scorch != null && _scorchGenerations.TryGetValue(scorch, out int currentGen) && currentGen == expectedGen &&
                scorch.activeSelf && _activeScorchDecals.Remove(scorch))
            {
                scorch.SetActive(false);
                _freeScorchDecals.Enqueue(scorch);
            }
        }

        private static void ConfigureTransparentMaterial(Material mat)
        {
            if (mat == null || !mat.HasProperty("_Surface")) return;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }

        private static AudioClip GenerateProceduralExplosionClip()
        {
            int sampleRate = 44100;
            float duration = 1.8f;
            int totalSamples = Mathf.FloorToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float time = (float)i / sampleRate;
                float envelope = Mathf.Exp(-time * 3.5f);

                // Dentuman bass rendah 55Hz - 110Hz + white noise gemuruh
                float subBass = Mathf.Sin(2f * Mathf.PI * (55f - 20f * Mathf.Clamp01(time)) * time);
                float punch = Mathf.Sin(2f * Mathf.PI * 110f * time) * Mathf.Exp(-time * 12f);
                float noise = (Random.value * 2f - 1f) * Mathf.Exp(-time * 4.0f);

                float combined = (subBass * 0.6f + punch * 0.4f + noise * 0.45f) * envelope;
                samples[i] = Mathf.Clamp(combined, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Proc_Explosion_Bass", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }

    /// <summary>
    /// Runner helper untuk menjalankan coroutine visual efek ledakan yang berdurasi singkat.
    /// </summary>
    public class StaticCoroutineRunner : MonoBehaviour
    {
        private static StaticCoroutineRunner _instance;

        public static void StartStaticCoroutine(IEnumerator routine)
        {
            if (_instance == null)
            {
                GameObject obj = new GameObject("StaticCoroutineRunner");
                _instance = obj.AddComponent<StaticCoroutineRunner>();
                DontDestroyOnLoad(obj);
            }
            _instance.StartCoroutine(routine);
        }
    }
}
