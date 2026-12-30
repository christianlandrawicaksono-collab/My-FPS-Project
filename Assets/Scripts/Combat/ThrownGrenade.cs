using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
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

            // Flash Light dinamis hangat
            Light flashLight = vfxObj.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.0f, 0.62f, 0.22f);
            flashLight.range = 16f;
            flashLight.intensity = 10f;

            // Fireball soft core flash transparan HDR (cepat & halus, dibantu partikel api berlapis agar tidak terlihat seperti bola kaca)
            GameObject flashSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flashSphere.name = "Blast_Fireball";
            flashSphere.transform.SetParent(vfxObj.transform, false);
            flashSphere.transform.localScale = Vector3.one * 0.7f;
            Destroy(flashSphere.GetComponent<Collider>());

            Material fireballMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.blastFireballMat : null;
            if (fireballMat == null)
            {
                if (_sharedGlowMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
                    _sharedGlowMat = new Material(s) { name = "Mat_GrenadeGlowShared", color = new Color(1.0f, 0.5f, 0.1f, 1.0f) };
                    ConfigureTransparentMaterial(_sharedGlowMat);
                }
                fireballMat = _sharedGlowMat;
            }
            MeshRenderer flashRenderer = flashSphere.GetComponent<MeshRenderer>();
            flashRenderer.sharedMaterial = fireballMat;
            flashRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color baseGlowColor = new Color(2.6f, 1.15f, 0.25f, 0.65f);
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            mpb.SetColor(BaseColorPropId, baseGlowColor);
            mpb.SetColor(ColorPropId, baseGlowColor);
            flashRenderer.SetPropertyBlock(mpb);

            // Shockwave Ring horizontal mengembang cepat
            Material shockMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.shockwaveMat : null;
            GameObject ringObj = null;
            MeshRenderer ringRenderer = null;
            Color baseRingColor = new Color(2.0f, 1.15f, 0.55f, 0.85f);
            if (shockMat != null)
            {
                ringObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringObj.name = "Blast_ShockwaveRing";
                ringObj.transform.SetParent(vfxObj.transform, false);
                ringObj.transform.localPosition = Vector3.up * 0.15f;
                ringObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ringObj.transform.localScale = Vector3.one * 1.2f;
                Destroy(ringObj.GetComponent<Collider>());
                ringRenderer = ringObj.GetComponent<MeshRenderer>();
                ringRenderer.sharedMaterial = shockMat;
                ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                MaterialPropertyBlock ringMpbInit = new MaterialPropertyBlock();
                ringMpbInit.SetColor(BaseColorPropId, baseRingColor);
                ringRenderer.SetPropertyBlock(ringMpbInit);
            }

            // Turbulent fire, smoke & spark bursts (soft transparent particles — CS2 tactical explosion look)
            Material smokeMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.smokeMat : null;
            if (smokeMat != null)
            {
                CreateBlastFireParticles(vfxObj.transform, smokeMat, 14, 1.4f, 2.8f, 3.8f, 0.58f);
                CreateBlastSmokeParticles(vfxObj.transform, smokeMat, 18, 2.0f, 4.0f, 2.4f, 0.42f, 2.8f);
            }
            Material sparkMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.impactSparkMat : null;
            if (sparkMat != null)
            {
                CreateBlastSparkParticles(vfxObj.transform, sparkMat, 24, 6f, 14f, 0.55f, 0.08f);
            }

            // Bekas hangus (URP DecalProjector pooled) hanya pada permukaan lingkungan valid
            int groundMask = LayerMask.GetMask("Default");
            if (Physics.Raycast(pos + Vector3.up * 0.25f, Vector3.down, out RaycastHit groundHit, 3.5f, groundMask, QueryTriggerInteraction.Ignore) &&
                groundHit.collider.GetComponentInParent<PlayerHealth>() == null &&
                groundHit.collider.GetComponentInParent<EnemyHumanoidAI>() == null)
            {
                SpawnScorchDecal(groundHit.point, groundHit.normal, 4.4f, 25f);
            }

            // Animasi fireball flash cepat, shockwave, & flash light (MaterialPropertyBlock — zero material alloc)
            IEnumerator FadeRoutine()
            {
                float t = 0f;
                float duration = 0.38f;
                Vector3 initialScale = Vector3.one * 0.7f;
                Vector3 targetScale = Vector3.one * 3.6f;
                MaterialPropertyBlock ringMpb = new MaterialPropertyBlock();

                while (t < duration)
                {
                    t += Time.deltaTime;
                    float progress = Mathf.Clamp01(t / duration);
                    float easeOut = Mathf.Sqrt(progress);

                    if (flashLight != null)
                    {
                        flashLight.intensity = Mathf.Lerp(10f, 0f, progress * progress);
                    }

                    if (flashSphere != null)
                    {
                        flashSphere.transform.localScale = Vector3.Lerp(initialScale, targetScale, easeOut);
                        if (flashRenderer != null)
                        {
                            Color c = Color.Lerp(baseGlowColor, new Color(0.85f, 0.24f, 0.05f, 0f), progress);
                            c.a = Mathf.Lerp(0.65f, 0f, progress * progress);
                            mpb.SetColor(BaseColorPropId, c);
                            mpb.SetColor(ColorPropId, c);
                            flashRenderer.SetPropertyBlock(mpb);
                        }
                    }

                    if (ringObj != null && ringRenderer != null)
                    {
                        ringObj.transform.localScale = Vector3.Lerp(Vector3.one * 1.2f, Vector3.one * 9.5f, easeOut);
                        Color rc = baseRingColor;
                        rc.a = Mathf.Lerp(0.85f, 0f, progress);
                        ringMpb.SetColor(BaseColorPropId, rc);
                        ringRenderer.SetPropertyBlock(ringMpb);
                    }

                    yield return null;
                }

                if (flashLight != null) flashLight.enabled = false;
                if (flashSphere != null) flashSphere.SetActive(false);
                if (ringObj != null) ringObj.SetActive(false);

                // Tunggu partikel asap selesai memudar sebelum menghapus container
                yield return new WaitForSeconds(smokeMat != null ? 2.6f : 0.05f);
                if (vfxObj != null) Destroy(vfxObj);
            }

            StaticCoroutineRunner.StartStaticCoroutine(FadeRoutine());
        }

        /// <summary>
        /// Memunculkan URP DecalProjector bekas hangus ledakan (dipakai bersama oleh Granat & C4).
        /// </summary>
        public static void SpawnScorchDecal(Vector3 point, Vector3 normal, float diameter, float lifetime = 25f)
        {
            GameObject scorch = AcquireScorchDecal();
            if (scorch == null) return;

            int gen = _scorchGenerations.TryGetValue(scorch, out int prevGen) ? prevGen + 1 : 1;
            _scorchGenerations[scorch] = gen;

            DecalProjector decal = scorch.GetComponent<DecalProjector>();
            if (decal != null)
            {
                Vector3 upHint = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
                scorch.transform.SetPositionAndRotation(
                    point,
                    Quaternion.LookRotation(-normal, upHint) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
                scorch.transform.localScale = Vector3.one;
                decal.size = new Vector3(diameter, diameter, 1.5f);
                decal.pivot = Vector3.zero;
                decal.fadeFactor = 1f;
            }
            else
            {
                scorch.transform.SetPositionAndRotation(point + normal * 0.02f, Quaternion.LookRotation(normal));
                scorch.transform.localScale = Vector3.one * diameter;
            }

            scorch.SetActive(true);
            _activeScorchDecals.Add(scorch);

            StaticCoroutineRunner.StartStaticCoroutine(ReturnScorchAfterDelay(scorch, decal, lifetime, gen));
        }

        public static void CreateBlastFireParticles(Transform parent, Material mat, int count, float minSize, float maxSize, float burstSpeed, float maxLifetime)
        {
            GameObject go = new GameObject("Blast_FireParticles");
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(maxLifetime * 0.55f, maxLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(burstSpeed * 0.35f, burstSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.85f, 0.45f, 0.95f),
                new Color(1.0f, 0.50f, 0.14f, 0.9f));
            main.gravityModifier = -0.18f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = minSize * 0.3f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.3f, 1.15f),
                new Keyframe(1f, 1.65f)));

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1.0f, 0.95f, 0.65f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.48f, 0.08f), 0.32f),
                    new GradientColorKey(new Color(0.38f, 0.12f, 0.05f), 0.72f),
                    new GradientColorKey(new Color(0.16f, 0.14f, 0.13f), 1f)
                },
                new[] {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.85f, 0.35f),
                    new GradientAlphaKey(0.35f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.25f;
            limitVel.limit = burstSpeed * 0.45f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
        }

        public static void CreateBlastSmokeParticles(Transform parent, Material mat, int count, float minSize, float maxSize, float riseSpeed, float startAlpha, float maxLifetime)
        {
            GameObject go = new GameObject("Blast_SmokeParticles");
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(maxLifetime * 0.65f, maxLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.4f, riseSpeed * 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.18f, 0.16f, 0.14f, startAlpha),
                new Color(0.32f, 0.29f, 0.26f, startAlpha * 0.85f));
            main.gravityModifier = -0.08f; // Naik perlahan

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = minSize * 0.35f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 1.6f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.72f, 0.45f), 0f), new GradientColorKey(new Color(0.28f, 0.26f, 0.24f), 0.22f), new GradientColorKey(new Color(0.20f, 0.20f, 0.20f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.65f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.2f;
            limitVel.limit = riseSpeed * 0.8f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
        }

        public static void CreateBlastSparkParticles(Transform parent, Material mat, int count, float minSpeed, float maxSpeed, float maxLifetime, float size)
        {
            GameObject go = new GameObject("Blast_SparkParticles");
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(maxLifetime * 0.5f, maxLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            main.startColor = new Color(2.6f, 1.55f, 0.42f, 1f);
            main.gravityModifier = 2.6f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.25f;

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.045f;
            psr.lengthScale = 1.6f;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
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

            Material scorchDecalMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.scorchDecalMat : null;
            if (scorchDecalMat != null)
            {
                GameObject decalObj = new GameObject("Explosion_Scorch_Decal");
                DecalProjector projector = decalObj.AddComponent<DecalProjector>();
                projector.material = scorchDecalMat;
                projector.drawDistance = 75f;
                projector.fadeScale = 0.85f;
                projector.startAngleFade = 55f;
                projector.endAngleFade = 85f;
                projector.scaleMode = DecalScaleMode.InheritFromHierarchy;
                projector.size = new Vector3(4.4f, 4.4f, 1.5f);
                projector.pivot = Vector3.zero;
                projector.fadeFactor = 1f;
                return decalObj;
            }

            // Fallback quad hanya jika catalog tidak tersedia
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

        private static IEnumerator ReturnScorchAfterDelay(GameObject scorch, DecalProjector decal, float delay, int expectedGen)
        {
            const float fadeDur = 5f;
            float waitSolid = Mathf.Max(0f, delay - fadeDur);
            yield return new WaitForSeconds(waitSolid);

            float t = 0f;
            while (t < fadeDur)
            {
                if (scorch == null || !_scorchGenerations.TryGetValue(scorch, out int currentGen) || currentGen != expectedGen || !scorch.activeSelf)
                {
                    yield break;
                }
                t += Time.deltaTime;
                if (decal != null) decal.fadeFactor = 1f - Mathf.Clamp01(t / fadeDur);
                yield return null;
            }

            if (scorch != null && _scorchGenerations.TryGetValue(scorch, out int finalGen) && finalGen == expectedGen &&
                scorch.activeSelf && _activeScorchDecals.Remove(scorch))
            {
                if (decal != null) decal.fadeFactor = 1f;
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
