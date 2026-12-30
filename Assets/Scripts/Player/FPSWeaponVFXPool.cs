using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using FPSFramework.Combat;

namespace FPSFramework.Player
{
    /// <summary>
    /// Pool terpusat & bebas kebocoran (zero-leak) untuk VFX senjata:
    /// - Bullet tracers (LineRenderer)
    /// - Shell casings (per prefab key / procedural fallback)
    /// - Bullet hole decals (URP DecalProjector — zero Z-fighting & zero wall-scale distortion)
    /// - Impact sparks (1 ParticleSystem bersama — mencegah tumpukan WeaponImpactSparks_Pool)
    /// Seluruh Material & Texture2D fallback milik runtime disimpan sekali dan dihancurkan bersih di OnDestroy().
    /// </summary>
    public class FPSWeaponVFXPool : MonoBehaviour
    {
        private static FPSWeaponVFXPool _instance;
        private static bool _isQuitting;

        private const int MaxTracers = 24;
        private const int MaxBulletHoles = 50;
        private const int MaxCasingsPerKey = 24;
        private const float BulletHoleLifetime = 25f;
        private const float BulletHoleFadeOutDuration = 4f;

        private struct TimedEntry
        {
            public GameObject Obj;
            public DecalProjector Decal;
            public float ExpireAt;
            public GameObject PoolKey;
        }

        // Owned runtime resources (destroyed in OnDestroy)
        private Shader _unlitShader;
        private Shader _litShader;
        private Shader _spriteDefaultShader;
        private Material _sharedTracerMat;
        private Material _sharedSparkMat;
        private Material _sharedBrassMat;
        private Material _sharedBulletHoleMat;
        private Texture2D _bulletHoleTex;

        // Pools & roots
        private Transform _tracerRoot;
        private Transform _bulletHoleRoot;
        private Transform _casingRoot;
        private ParticleSystem _impactSparks;

        private readonly Queue<LineRenderer> _freeTracers = new Queue<LineRenderer>(MaxTracers);
        private readonly List<TimedEntry> _activeTracers = new List<TimedEntry>(MaxTracers);

        private readonly Queue<GameObject> _freeBulletHoles = new Queue<GameObject>(MaxBulletHoles);
        private readonly List<TimedEntry> _activeBulletHoles = new List<TimedEntry>(MaxBulletHoles);

        private readonly Queue<GameObject> _freeProceduralCasings = new Queue<GameObject>(MaxCasingsPerKey);
        private int _totalProceduralCasings;
        private readonly Dictionary<GameObject, Queue<GameObject>> _freeCasings = new Dictionary<GameObject, Queue<GameObject>>();
        private readonly Dictionary<GameObject, int> _totalCasingsPerKey = new Dictionary<GameObject, int>();
        private readonly List<TimedEntry> _activeCasings = new List<TimedEntry>(MaxCasingsPerKey * 2);

        private readonly HashSet<Collider> _ignoredCasingColliders = new HashSet<Collider>();
        private CharacterController _lastIgnoredPlayerCC;
        private readonly Dictionary<Material, Material> _convertedMatCache = new Dictionary<Material, Material>();
        private Material _missingMatFallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _isQuitting = false;
        }

        public static FPSWeaponVFXPool Instance
        {
            get
            {
                if (_isQuitting || !Application.isPlaying) return null;
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<FPSWeaponVFXPool>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("WeaponVFX_Pool");
                        _instance = go.AddComponent<FPSWeaponVFXPool>();
                    }
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            _isQuitting = false;

            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _spriteDefaultShader = Shader.Find("Sprites/Default") ?? _unlitShader;

            _tracerRoot = CreateChildRoot("Tracers");
            _bulletHoleRoot = CreateChildRoot("BulletHoles");
            _casingRoot = CreateChildRoot("Casings");

            SetupImpactSparks();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void Update()
        {
            float now = Time.time;

            // Recycle expired tracers (tetap selesai mulus walau senjata di-switch/disabled)
            for (int i = _activeTracers.Count - 1; i >= 0; i--)
            {
                TimedEntry entry = _activeTracers[i];
                if (entry.Obj == null)
                {
                    _activeTracers.RemoveAt(i);
                    continue;
                }
                if (now >= entry.ExpireAt)
                {
                    entry.Obj.SetActive(false);
                    LineRenderer lr = entry.Obj.GetComponent<LineRenderer>();
                    if (lr != null) _freeTracers.Enqueue(lr);
                    _activeTracers.RemoveAt(i);
                }
            }

            // Recycle expired bullet holes (with smooth fadeFactor transition on URP DecalProjector)
            for (int i = _activeBulletHoles.Count - 1; i >= 0; i--)
            {
                TimedEntry entry = _activeBulletHoles[i];
                if (entry.Obj == null)
                {
                    _activeBulletHoles.RemoveAt(i);
                    continue;
                }
                float remaining = entry.ExpireAt - now;
                if (remaining <= 0f)
                {
                    if (entry.Decal != null) entry.Decal.fadeFactor = 1f;
                    entry.Obj.SetActive(false);
                    _freeBulletHoles.Enqueue(entry.Obj);
                    _activeBulletHoles.RemoveAt(i);
                }
                else if (entry.Decal != null && remaining < BulletHoleFadeOutDuration)
                {
                    entry.Decal.fadeFactor = Mathf.Clamp01(remaining / BulletHoleFadeOutDuration);
                }
            }

            // Recycle expired shell casings
            for (int i = _activeCasings.Count - 1; i >= 0; i--)
            {
                TimedEntry entry = _activeCasings[i];
                if (entry.Obj == null)
                {
                    _activeCasings.RemoveAt(i);
                    continue;
                }
                if (now >= entry.ExpireAt)
                {
                    DeactivateCasing(entry.Obj, entry.PoolKey);
                    _activeCasings.RemoveAt(i);
                }
            }
        }

        public void SpawnTracer(Vector3 start, Vector3 end, Material customMaterial, float duration)
        {
            LineRenderer line = AcquireTracer();
            if (line == null) return;

            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);

            if (customMaterial != null)
            {
                line.sharedMaterial = customMaterial;
            }
            else
            {
                Material catalogTracer = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.tracerMat : null;
                if (catalogTracer != null)
                {
                    line.sharedMaterial = catalogTracer;
                }
                else
                {
                    if (_sharedTracerMat == null && _spriteDefaultShader != null)
                    {
                        _sharedTracerMat = new Material(_spriteDefaultShader) { name = "Mat_SharedTracer" };
                    }
                    line.sharedMaterial = _sharedTracerMat;
                }
                line.startColor = new Color(1f, 0.85f, 0.45f, 0.9f);
                line.endColor = new Color(1f, 0.48f, 0.1f, 0.15f);
            }

            line.gameObject.SetActive(true);
            _activeTracers.Add(new TimedEntry
            {
                Obj = line.gameObject,
                ExpireAt = Time.time + Mathf.Max(0.01f, duration),
                PoolKey = null
            });
        }

        private LineRenderer AcquireTracer()
        {
            while (_freeTracers.Count > 0)
            {
                LineRenderer pooled = _freeTracers.Dequeue();
                if (pooled != null) return pooled;
            }

            if (_activeTracers.Count >= MaxTracers)
            {
                // Recycle oldest active tracer
                TimedEntry oldest = _activeTracers[0];
                _activeTracers.RemoveAt(0);
                if (oldest.Obj != null)
                {
                    LineRenderer reused = oldest.Obj.GetComponent<LineRenderer>();
                    if (reused != null) return reused;
                }
            }

            GameObject tracerObj = new GameObject("Tracer_Pooled");
            tracerObj.transform.SetParent(_tracerRoot, false);
            LineRenderer line = tracerObj.AddComponent<LineRenderer>();
            line.startWidth = 0.02f;
            line.endWidth = 0.01f;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        public void EmitImpactSparks(Vector3 position, Vector3 normal)
        {
            if (_impactSparks == null) SetupImpactSparks();
            if (_impactSparks == null) return;

            _impactSparks.transform.position = position;
            _impactSparks.transform.rotation = Quaternion.LookRotation(normal);
            _impactSparks.Emit(Random.Range(8, 14));
        }

        public void SpawnBulletHole(RaycastHit hit)
        {
            if (hit.collider == null || hit.collider.isTrigger) return;

            // Jangan tempelkan lubang peluru pada collider tanpa mesh aktif
            Renderer colRend = hit.collider.GetComponent<Renderer>() ?? hit.collider.GetComponentInParent<Renderer>();
            if (colRend != null && !colRend.enabled) return;

            GameObject hole = AcquireBulletHole();
            if (hole == null) return;

            float holeSize = Random.Range(0.085f, 0.125f);
            DecalProjector decal = hole.GetComponent<DecalProjector>();
            if (decal != null)
            {
                // URP DecalProjector memproyeksi sepanjang local +Z -> arahkan ke dalam permukaan (-hit.normal)
                hole.transform.SetPositionAndRotation(
                    hit.point,
                    Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
                hole.transform.localScale = Vector3.one;
                decal.size = new Vector3(holeSize, holeSize, 0.30f);
                decal.pivot = Vector3.zero;
                decal.fadeFactor = 1f;
            }
            else
            {
                hole.transform.position = hit.point + (hit.normal * 0.0025f);
                hole.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                hole.transform.localScale = Vector3.one * (holeSize * 0.6f);
            }

            hole.SetActive(true);

            _activeBulletHoles.Add(new TimedEntry
            {
                Obj = hole,
                Decal = decal,
                ExpireAt = Time.time + BulletHoleLifetime,
                PoolKey = null
            });
        }

        private GameObject AcquireBulletHole()
        {
            while (_freeBulletHoles.Count > 0)
            {
                GameObject pooled = _freeBulletHoles.Dequeue();
                if (pooled != null) return pooled;
            }

            if (_activeBulletHoles.Count >= MaxBulletHoles)
            {
                TimedEntry oldest = _activeBulletHoles[0];
                _activeBulletHoles.RemoveAt(0);
                if (oldest.Obj != null) return oldest.Obj;
            }

            Material decalMat = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.bulletHoleDecalMat : null;
            if (decalMat != null)
            {
                GameObject decalObj = new GameObject("BulletHole_Decal_Pooled");
                decalObj.transform.SetParent(_bulletHoleRoot, false);
                DecalProjector projector = decalObj.AddComponent<DecalProjector>();
                projector.material = decalMat;
                projector.drawDistance = 55f;
                projector.fadeScale = 0.85f;
                projector.startAngleFade = 60f;
                projector.endAngleFade = 85f;
                projector.scaleMode = DecalScaleMode.InheritFromHierarchy;
                projector.size = new Vector3(0.10f, 0.10f, 0.30f);
                projector.pivot = Vector3.zero;
                projector.fadeFactor = 1f;
                return decalObj;
            }

            // Fallback quad hanya jika RuntimeAssetCatalog belum memiliki Mat_BulletHole_Decal
            if (_sharedBulletHoleMat == null)
            {
                _sharedBulletHoleMat = CreateBulletHoleMaterial();
            }

            GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hole.name = "BulletHole_Pooled";
            hole.transform.SetParent(_bulletHoleRoot, false);
            Collider col = hole.GetComponent<Collider>();
            if (col != null) Destroy(col);

            MeshRenderer mr = hole.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _sharedBulletHoleMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return hole;
        }

        public void EjectCasing(
            GameObject casingPrefab,
            Vector3 spawnPos,
            Quaternion spawnRot,
            Vector3 linearVelocity,
            Vector3 angularVelocity,
            float lifetime,
            CharacterController playerCC)
        {
            GameObject casing = AcquireCasing(casingPrefab);
            if (casing == null) return;

            casing.transform.SetPositionAndRotation(spawnPos, spawnRot);
            casing.SetActive(true);

            Collider casingCol = casing.GetComponentInChildren<Collider>();
            if (casingCol != null && playerCC != null)
            {
                if (_lastIgnoredPlayerCC != playerCC)
                {
                    _ignoredCasingColliders.Clear();
                    _lastIgnoredPlayerCC = playerCC;
                }
                if (_ignoredCasingColliders.Add(casingCol))
                {
                    Physics.IgnoreCollision(casingCol, playerCC);
                }
            }

            Rigidbody rb = casing.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = linearVelocity;
                rb.angularVelocity = angularVelocity;
            }

            _activeCasings.Add(new TimedEntry
            {
                Obj = casing,
                ExpireAt = Time.time + Mathf.Max(0.25f, lifetime),
                PoolKey = casingPrefab
            });
        }

        private Queue<GameObject> GetCasingQueue(GameObject casingPrefab)
        {
            if (casingPrefab == null) return _freeProceduralCasings;
            if (!_freeCasings.TryGetValue(casingPrefab, out Queue<GameObject> queue))
            {
                queue = new Queue<GameObject>(MaxCasingsPerKey);
                _freeCasings[casingPrefab] = queue;
            }
            return queue;
        }

        private GameObject AcquireCasing(GameObject casingPrefab)
        {
            Queue<GameObject> queue = GetCasingQueue(casingPrefab);

            while (queue.Count > 0)
            {
                GameObject pooled = queue.Dequeue();
                if (pooled != null) return pooled;
            }

            int createdCount = casingPrefab == null
                ? _totalProceduralCasings
                : (_totalCasingsPerKey.TryGetValue(casingPrefab, out int c) ? c : 0);

            if (createdCount >= MaxCasingsPerKey)
            {
                for (int i = 0; i < _activeCasings.Count; i++)
                {
                    if (_activeCasings[i].PoolKey == casingPrefab && _activeCasings[i].Obj != null)
                    {
                        GameObject reused = _activeCasings[i].Obj;
                        _activeCasings.RemoveAt(i);
                        return reused;
                    }
                }
            }

            GameObject casing;
            if (casingPrefab != null)
            {
                casing = Instantiate(casingPrefab, _casingRoot);
                casing.name = casingPrefab.name + "_Pooled";
            }
            else
            {
                casing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                casing.name = "BrassCasing_Pooled";
                casing.transform.SetParent(_casingRoot, false);
                casing.transform.localScale = new Vector3(0.015f, 0.025f, 0.015f);

                if (_sharedBrassMat == null && _litShader != null)
                {
                    _sharedBrassMat = new Material(_litShader) { name = "Mat_SharedBrassCasing" };
                    _sharedBrassMat.color = new Color(0.85f, 0.7f, 0.25f);
                }
                MeshRenderer mr = casing.GetComponent<MeshRenderer>();
                if (mr != null && _sharedBrassMat != null) mr.sharedMaterial = _sharedBrassMat;
            }

            Collider casingCol = casing.GetComponentInChildren<Collider>();
            if (casingCol == null) casingCol = casing.AddComponent<BoxCollider>();

            Rigidbody rb = casing.GetComponent<Rigidbody>();
            if (rb == null) rb = casing.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            if (casingPrefab == null) _totalProceduralCasings = createdCount + 1;
            else _totalCasingsPerKey[casingPrefab] = createdCount + 1;
            return casing;
        }

        private void DeactivateCasing(GameObject casing, GameObject casingPrefab)
        {
            if (casing == null) return;
            Rigidbody rb = casing.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            casing.SetActive(false);

            GetCasingQueue(casingPrefab).Enqueue(casing);
        }

        public static void ClearAllActiveVFX()
        {
            if (_instance == null) return;
            _instance.ClearAllInternal();
        }

        public static void ClearAllBulletHoles()
        {
            if (_instance == null) return;
            _instance.ClearBulletHolesInternal();
        }

        private void ClearAllInternal()
        {
            ClearBulletHolesInternal();

            for (int i = _activeTracers.Count - 1; i >= 0; i--)
            {
                GameObject go = _activeTracers[i].Obj;
                if (go != null)
                {
                    go.SetActive(false);
                    LineRenderer lr = go.GetComponent<LineRenderer>();
                    if (lr != null) _freeTracers.Enqueue(lr);
                }
            }
            _activeTracers.Clear();

            for (int i = _activeCasings.Count - 1; i >= 0; i--)
            {
                DeactivateCasing(_activeCasings[i].Obj, _activeCasings[i].PoolKey);
            }
            _activeCasings.Clear();

            if (_impactSparks != null) _impactSparks.Clear();
        }

        private void ClearBulletHolesInternal()
        {
            for (int i = _activeBulletHoles.Count - 1; i >= 0; i--)
            {
                TimedEntry entry = _activeBulletHoles[i];
                if (entry.Obj != null)
                {
                    if (entry.Decal != null) entry.Decal.fadeFactor = 1f;
                    entry.Obj.SetActive(false);
                    _freeBulletHoles.Enqueue(entry.Obj);
                }
            }
            _activeBulletHoles.Clear();
        }

        /// <summary>
        /// Pengganti aman non-mutasi untuk memperbaiki shader non-URP jika memang ditemukan.
        /// Tidak pernah memodifikasi aset .mat asli di disk.
        /// </summary>
        public Material GetOrCreateSafeUrpMaterial(Material source)
        {
            if (_litShader == null) _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (source == null)
            {
                if (_missingMatFallback == null)
                {
                    _missingMatFallback = new Material(_litShader) { name = "Mat_MissingFallback" };
                    _missingMatFallback.SetColor("_BaseColor", new Color(0.35f, 0.38f, 0.35f, 1f));
                }
                return _missingMatFallback;
            }

            if (_convertedMatCache.TryGetValue(source, out Material cached) && cached != null)
            {
                return cached;
            }

            Material cloned = new Material(_litShader) { name = source.name + "_URPRuntime" };
            Texture tex = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            if (tex == null && source.HasProperty("_MainTex")) tex = source.GetTexture("_MainTex");
            if (tex != null)
            {
                cloned.SetTexture("_BaseMap", tex);
            }
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") != null)
            {
                cloned.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
            }

            Color col = Color.white;
            if (source.HasProperty("_BaseColor")) col = source.GetColor("_BaseColor");
            else if (source.HasProperty("_Color")) col = source.GetColor("_Color");
            col.a = 1f;
            cloned.SetColor("_BaseColor", col);
            cloned.SetFloat("_Surface", 0f);
            cloned.renderQueue = 2000;

            _convertedMatCache[source] = cloned;
            return cloned;
        }

        private Transform CreateChildRoot(string childName)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        private void SetupImpactSparks()
        {
            if (_impactSparks != null) return;

            GameObject sparkObj = new GameObject("ImpactSparks");
            sparkObj.transform.SetParent(transform, false);
            _impactSparks = sparkObj.AddComponent<ParticleSystem>();

            var main = _impactSparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            main.startColor = new Color(1f, 0.8f, 0.25f, 1f);
            main.gravityModifier = 4.5f;
            main.playOnAwake = false;

            var emission = _impactSparks.emission;
            emission.rateOverTime = 0;

            var shape = _impactSparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.02f;

            var psRenderer = sparkObj.GetComponent<ParticleSystemRenderer>();
            Material catalogSpark = RuntimeAssetCatalog.Current != null ? RuntimeAssetCatalog.Current.impactSparkMat : null;
            if (catalogSpark != null)
            {
                psRenderer.sharedMaterial = catalogSpark;
            }
            else
            {
                if (_sharedSparkMat == null && _unlitShader != null)
                {
                    _sharedSparkMat = new Material(_unlitShader) { name = "Mat_SharedImpactSparks" };
                    _sharedSparkMat.color = new Color(1f, 0.85f, 0.3f);
                }
                if (_sharedSparkMat != null) psRenderer.sharedMaterial = _sharedSparkMat;
            }
        }

        private Material CreateBulletHoleMaterial()
        {
            if (_bulletHoleTex == null) _bulletHoleTex = GenerateHoleTexture();

            Material mat = new Material(_unlitShader) { name = "Mat_SharedBulletHole" };
            mat.mainTexture = _bulletHoleTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _bulletHoleTex);
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = 3000;
            return mat;
        }

        private static Texture2D GenerateHoleTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_BulletHole_Proc",
                wrapMode = TextureWrapMode.Clamp
            };
            float center = size * 0.5f;
            float radius = size * 0.42f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    if (dist < radius * 0.45f)
                    {
                        tex.SetPixel(x, y, new Color(0.04f, 0.04f, 0.04f, 0.95f));
                    }
                    else if (dist < radius)
                    {
                        float t = (dist - radius * 0.45f) / (radius * 0.55f);
                        float a = Mathf.Lerp(0.85f, 0f, t);
                        tex.SetPixel(x, y, new Color(0.12f, 0.1f, 0.08f, a));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;

            foreach (var kvp in _convertedMatCache)
            {
                if (kvp.Value != null) Destroy(kvp.Value);
            }
            _convertedMatCache.Clear();

            if (_missingMatFallback != null) Destroy(_missingMatFallback);
            if (_sharedTracerMat != null) Destroy(_sharedTracerMat);
            if (_sharedSparkMat != null) Destroy(_sharedSparkMat);
            if (_sharedBrassMat != null) Destroy(_sharedBrassMat);
            if (_sharedBulletHoleMat != null) Destroy(_sharedBulletHoleMat);
            if (_bulletHoleTex != null) Destroy(_bulletHoleTex);
        }
    }
}
