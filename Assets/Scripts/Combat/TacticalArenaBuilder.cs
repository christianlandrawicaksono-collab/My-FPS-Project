using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FPSFramework.Player;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Membangun Map Taktis Penuh (Tactical 3-Lane Map: 60m x 75m)
    /// bergaya Stylized Low-Poly bertema de_inferno khas Counter-Strike:
    /// - T-Spawn: Alun-alun desa Italia (Piazza del Villaggio) dikelilingi rumah desa, lentera, dan pohon cemara.
    /// - Banana: Lorong melengkung dengan pagar desa, barikade peti kayu 'Car' dan 'Half-Wall'.
    /// - Bombsite B: Alun-alun reruntuhan batu dengan landmark utama Stone Fountain, pilar batu, dan peti kayu Coffin.
    /// - Mid Lane & Alt-Mid: Koridor panjang berpagar gedung bertingkat tinggi untuk duel jarak jauh (AWP).
    /// - Apartments & Balcony: Bangunan bertingkat dengan tangga luar (Prop_BuildingStairs) dan balkon menghadap Site A.
    /// - Bombsite A: Area terbuka dengan Pit, jajaran pilar Graveyard, guci batu, dan cover Triple Box.
    /// - CT Spawn & Speedway: Jalur rotasi penghubung cepat antar site di bagian belakang.
    /// </summary>
    [ExecuteAlways]
    public class TacticalArenaBuilder : MonoBehaviour
    {
        public const string ArenaRootName = "Inferno_Stylized_Arena";
        public const string ProBuilderMarkerName = "ProBuilder_Arena_Baked";

        [Header("Pengaturan Palet Warna Tuscan/Inferno")]
        [SerializeField] private Color wallStuccoColor = new Color(0.84f, 0.78f, 0.66f);     // Warm Italian Stucco / Plaster
        [SerializeField] private Color wallBrickColor = new Color(0.68f, 0.38f, 0.28f);      // Tuscan Terracotta Brick
        [SerializeField] private Color groundStoneColor = new Color(0.70f, 0.65f, 0.56f);    // Aged Cobblestone Paving
        [SerializeField] private Color stoneTrimColor = new Color(0.56f, 0.53f, 0.48f);      // Limestone Pillars & Arches
        [SerializeField] private Color terracottaRoofColor = new Color(0.74f, 0.34f, 0.22f); // Terracotta Clay Roof
        [SerializeField] private Color wroughtIronColor = new Color(0.22f, 0.24f, 0.26f);    // Black Wrought Iron Balcony
        [SerializeField] private Color woodCrateColor = new Color(0.58f, 0.44f, 0.28f);      // Rustic Oak Wood Crate
        [SerializeField] private Color interiorTileColor = new Color(0.62f, 0.58f, 0.50f);   // Interior Stone Tile

        [Header("Opsi Otomatis")]
        [SerializeField] private bool autoBuildOnStart = true;

        private static Shader _cachedUrpShader;
        private static Material _woodBrightMat;
        private static Material _woodDarkMat;
        private static Material _sharedBotMat;
        private static Material _sharedVisorMat;
        private static Material _sharedGunMat;
        private static Material _sharedMissingMatFallback;
        private static readonly Dictionary<Color32, Material> _sharedColorMatCache = new Dictionary<Color32, Material>();
        private static readonly Dictionary<Material, Material> _sharedConvertedMatCache = new Dictionary<Material, Material>();

        private static Shader GetUrpShader()
        {
            if (_cachedUrpShader == null)
            {
                _cachedUrpShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }
            return _cachedUrpShader;
        }

        private static Material GetOrCreateColorMat(string matName, Color color)
        {
            Color32 key = color;
            if (_sharedColorMatCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }
            Material mat = new Material(GetUrpShader()) { color = color, name = matName };
            _sharedColorMatCache[key] = mat;
            return mat;
        }

        private void Start()
        {
            if (autoBuildOnStart && GameObject.Find(ArenaRootName) == null)
            {
                BuildArena();
            }
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void AutoEnsureMapExistsEditor()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                // Hanya cek non-destruktif saat Editor dibuka; jangan men-dirty scene otomatis bila arena sudah ada.
                Scene activeScene = SceneManager.GetActiveScene();
                if (activeScene.name == "Training" && GameObject.Find(ArenaRootName) == null)
                {
                    EnsureMapAndBotInScene();
                }
            };
        }

        [UnityEditor.MenuItem("Tools/Rebuild Inferno Arena & Clean Old Maps")]
        public static void MenuBuildTacticalMap()
        {
            ForceRebuildArena();
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureMapExistsRuntime()
        {
            EnsureMapAndBotInScene();
        }

        public static void CleanupOldMapRoots()
        {
            string[] oldRoots = { "Tactical_3Lane_Map", "Tactical_Arena" };
            bool anyRemoved = false;
            foreach (var rootName in oldRoots)
            {
                if (rootName == ArenaRootName) continue;
                GameObject root = GameObject.Find(rootName);
                if (root != null)
                {
                    Debug.Log($"[TacticalArenaBuilder] Menghapus root map usang: {rootName}");
                    if (Application.isPlaying) Destroy(root);
                    else DestroyImmediate(root);
                    anyRemoved = true;
                }
            }

#if UNITY_EDITOR
            if (anyRemoved && !Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
#endif
        }

        public static void EnsureMapAndBotInScene()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.name != "Training") return;

            // Bersihkan sisa map lama (seperti Tactical_3Lane_Map dengan 153 collider)
            CleanupOldMapRoots();

            GameObject existingMap = GameObject.Find(ArenaRootName);
            if (existingMap != null && existingMap.transform.Find(ProBuilderMarkerName) != null)
            {
                // Jangan pernah menimpa geometri ProBuilder hasil edit manual di Training.unity.
                GameObject playerObjPB = GameObject.Find("Player_Capsule");
                if (playerObjPB != null && (playerObjPB.transform.position.z < 50f || Mathf.Abs(playerObjPB.transform.position.x) > 15f))
                {
                    RepositionPlayerStatic(playerObjPB);
                }
                EnsureEnemyBotsExist();
                return;
            }

            if (existingMap == null || existingMap.transform.Find("Inferno_Fountain_SiteB") == null || existingMap.transform.Find("PlantZone_A_FloorPlate") == null)
            {
#if UNITY_EDITOR
                ForceRebuildArena();
#else
                Debug.LogWarning("[TacticalArenaBuilder] Inferno_Stylized_Arena tidak lengkap atau tidak ditemukan di scene standalone.");
#endif
                return;
            }

            // Jika map sudah ada, pastikan pemain sudah berada di CT Spawn
            GameObject playerObj = GameObject.Find("Player_Capsule");
            if (playerObj != null && (playerObj.transform.position.z < 50f || Mathf.Abs(playerObj.transform.position.x) > 15f))
            {
                RepositionPlayerStatic(playerObj);
            }

            // Selalu pastikan kedua bot prajurit (Bot A & Bot B) ada dan berada di lantai
            EnsureEnemyBotsExist();
        }

        public static void ForceRebuildArena()
        {
#if UNITY_EDITOR
            GameObject lockedMap = GameObject.Find(ArenaRootName);
            if (!Application.isPlaying && lockedMap != null && lockedMap.transform.Find(ProBuilderMarkerName) != null)
            {
                bool confirmed = UnityEditor.EditorUtility.DisplayDialog(
                    "ProBuilder Arena Terdeteksi",
                    "Inferno_Stylized_Arena saat ini sudah menggunakan geometri ProBuilder hasil Fase 4.3.\n\nRebuild ulang akan menimpa seluruh perubahan ProBuilder. Tetap lanjutkan?",
                    "Timpa",
                    "Batal");
                if (!confirmed) return;
            }
#endif
            CleanupOldMapRoots();

            GameObject existingMap = GameObject.Find(ArenaRootName);
            if (existingMap != null)
            {
                if (Application.isPlaying) Destroy(existingMap);
                else DestroyImmediate(existingMap);
            }

            GameObject oldBuilder = GameObject.Find("TacticalMap_AutoBuilder");
            if (oldBuilder != null)
            {
                if (Application.isPlaying) Destroy(oldBuilder);
                else DestroyImmediate(oldBuilder);
            }

            string[] botNames = { "Enemy_Bot_Soldier", "Enemy_Bot_Soldier_A", "Enemy_Bot_Soldier_B" };
            foreach (var bName in botNames)
            {
                GameObject bObj = GameObject.Find(bName);
                if (bObj != null)
                {
                    if (Application.isPlaying) Destroy(bObj);
                    else DestroyImmediate(bObj);
                }
            }

            GameObject existingDummy = GameObject.Find("Target_Dummy");
            if (existingDummy != null)
            {
                if (Application.isPlaying) Destroy(existingDummy);
                else DestroyImmediate(existingDummy);
            }

            GameObject builderObj = new GameObject("TacticalMap_AutoBuilder");
            TacticalArenaBuilder builder = builderObj.AddComponent<TacticalArenaBuilder>();
            builder.BuildArena();

            if (Application.isPlaying) Destroy(builderObj);
            else DestroyImmediate(builderObj);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
            }
#endif
        }

        [ContextMenu("Build 3-Lane Tactical Map")]
        public void BuildArena()
        {
            ClearArena();

            GameObject mapRoot = new GameObject(ArenaRootName);
            mapRoot.transform.position = Vector3.zero;

            // Inisialisasi Shader URP Lit
            Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null) urpShader = Shader.Find("Standard");
            _cachedUrpShader = urpShader;

            // Load Materials dari RuntimeAssetCatalog (bebas AssetDatabase di runtime)
            RuntimeAssetCatalog cat = RuntimeAssetCatalog.Current;
            if (cat != null)
            {
                _woodBrightMat = cat.woodBrightMat;
                _woodDarkMat = cat.woodDarkMat;
            }
            if (_woodBrightMat == null) _woodBrightMat = GetOrCreateColorMat("Mat_WoodBrightFallback", woodCrateColor);
            if (_woodDarkMat == null) _woodDarkMat = GetOrCreateColorMat("Mat_WoodDarkFallback", woodCrateColor * 0.7f);

            Material stuccoMat = GetOrCreateColorMat("Mat_ItalianStucco", wallStuccoColor);
            Material brickMat = GetOrCreateColorMat("Mat_TerracottaBrick", wallBrickColor);
            Material groundMat = GetOrCreateColorMat("Mat_CobblestoneGround", groundStoneColor);
            Material stoneMat = GetOrCreateColorMat("Mat_LimestoneTrim", stoneTrimColor);
            Material roofMat = GetOrCreateColorMat("Mat_TerracottaRoof", terracottaRoofColor);
            Material ironMat = GetOrCreateColorMat("Mat_WroughtIron", wroughtIronColor);
            Material interiorMat = GetOrCreateColorMat("Mat_InteriorStone", interiorTileColor);
            Material plantHazardMat = GetOrCreateColorMat("Mat_PlantHazard", new Color(0.92f, 0.72f, 0.12f, 0.95f));
            Material accentCyanMat = GetOrCreateColorMat("Mat_TechCore", new Color(0.0f, 0.75f, 0.85f));
            Material barrelDarkMat = GetOrCreateColorMat("Mat_BarrelDark", new Color(0.22f, 0.20f, 0.18f));
            Material barrelRedMat = GetOrCreateColorMat("Mat_BarrelRed", new Color(0.70f, 0.22f, 0.20f));
            Material bollardYellowMat = GetOrCreateColorMat("Mat_BollardYellow", new Color(0.88f, 0.70f, 0.15f));

            // ==========================================
            // 0. LANTAI DASAR DAN DINDING PERIMETER DESA INFERNO
            // ==========================================
            CreateBlock(mapRoot.transform, "Inferno_Floor", new Vector3(0f, -0.05f, 32.5f), new Vector3(60f, 0.1f, 75f), groundMat);

            // Dinding Luar Keliling (60m x 75m x 5.5m)
            CreateBlock(mapRoot.transform, "Outer_Wall_South", new Vector3(0f, 2.75f, -5f), new Vector3(60f, 5.5f, 1.2f), stuccoMat);
            CreateBlock(mapRoot.transform, "Outer_Wall_North", new Vector3(0f, 2.75f, 70f), new Vector3(60f, 5.5f, 1.2f), stuccoMat);
            CreateBlock(mapRoot.transform, "Outer_Wall_West", new Vector3(-30f, 2.75f, 32.5f), new Vector3(1.2f, 5.5f, 76f), stuccoMat);
            CreateBlock(mapRoot.transform, "Outer_Wall_East", new Vector3(30f, 2.75f, 32.5f), new Vector3(1.2f, 5.5f, 76f), stuccoMat);

            // Dinding Pemisah Utama (Banana & Mid, serta Mid & Long A)
            CreateBlock(mapRoot.transform, "Divider_Banana_Mid_1", new Vector3(-12f, 2.5f, 18f), new Vector3(1.2f, 5f, 16f), stuccoMat);
            CreateBlock(mapRoot.transform, "Divider_Banana_Mid_Arch", new Vector3(-12f, 4.5f, 28f), new Vector3(1.2f, 1f, 4f), stoneMat);
            CreateBlock(mapRoot.transform, "Divider_Banana_Mid_2", new Vector3(-12f, 2.5f, 46f), new Vector3(1.2f, 5f, 32f), brickMat);

            CreateBlock(mapRoot.transform, "Divider_Mid_LongA_1", new Vector3(12f, 2.5f, 20f), new Vector3(1.2f, 5f, 20f), stuccoMat);
            CreateBlock(mapRoot.transform, "Divider_Mid_LongA_Arch", new Vector3(12f, 4.5f, 32f), new Vector3(1.2f, 1f, 4f), stoneMat);
            // Segmen utara hanya di utara Balcony (Z[57.8..62.2]); segmen Z[35..57.75] sudah tertutup Apartments & Balcony
            CreateBlock(mapRoot.transform, "Divider_Mid_LongA_North", new Vector3(12f, 2.5f, 60f), new Vector3(1.2f, 5f, 4.4f), brickMat);

            // ==========================================
            // 1. T-SPAWN (PIAZZA DEL VILLAGGIO: Z = -4 s/d 12)
            // ==========================================
            // Rumah-rumah pedesaan Italia di sisi kiri dan kanan T-Spawn
            SpawnPrefab(mapRoot.transform, "TSpawn_House_L", "Assets/Models/Environment/Village/Prefabs/House_1.prefab", new Vector3(-18f, 0f, 1f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.1f, stuccoMat);
            SpawnPrefab(mapRoot.transform, "TSpawn_House_R", "Assets/Models/Environment/Village/Prefabs/House_2.prefab", new Vector3(18f, 0f, 1f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 1.1f, stuccoMat);

            // Pohon cemara pedesaan (Pine Trees)
            SpawnPrefab(mapRoot.transform, "TSpawn_Pine_1", "Assets/Models/Environment/Village/Prefabs/Pine Tree_1.prefab", new Vector3(-25f, 0f, -2f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "TSpawn_Pine_2", "Assets/Models/Environment/Village/Prefabs/Pine Tree_2.prefab", new Vector3(25f, 0f, -2f), Quaternion.identity, Vector3.one * 1.2f);

            // Bangku taman, pot bunga, dan lentera desa di T-Spawn
            SpawnPrefab(mapRoot.transform, "TSpawn_Bench", "Assets/Models/Environment/Village/Prefabs/Bench.prefab", new Vector3(0f, 0f, -3f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "TSpawn_Lantern_L", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(-6f, 0f, 6f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "TSpawn_Lantern_R", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(6f, 0f, 6f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "TSpawn_FlowerPot_1", "Assets/Models/Environment/Village/Prefabs/Flower Pot.prefab", new Vector3(-8f, 0f, 2f), Quaternion.identity, Vector3.one * 1.4f);
            SpawnPrefab(mapRoot.transform, "TSpawn_FlowerPot_2", "Assets/Models/Environment/Village/Prefabs/Flower Pot.prefab", new Vector3(8f, 0f, 2f), Quaternion.identity, Vector3.one * 1.4f);

            // Barikade staging peti kayu & logistik di T-Spawn
            SpawnWoodCrate(mapRoot.transform, "TSpawn_Crate_1", "Crate_01", new Vector3(-3.5f, 0.6f, -1.5f), Vector3.one * 1.2f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "TSpawn_Crate_2", "Crate_04", new Vector3(3.5f, 0.6f, -1.5f), Vector3.one * 1.2f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "TSpawn_Crate_Stack", "Crate_08", new Vector3(0f, 0.6f, 2.5f), Vector3.one * 1.3f, _woodBrightMat);
            CreateBarrelCluster(mapRoot.transform, "TSpawn_Barrels_W", new Vector3(-12f, 0f, 0f), barrelDarkMat, barrelRedMat);
            SpawnPrefab(mapRoot.transform, "TSpawn_TrashBags_W", "Assets/Models/Environment/Town/Prefabs/Prop_TrashBag_01.prefab", new Vector3(-11f, 0f, 1.5f), Quaternion.identity, Vector3.one * 1.3f);
            CreateBarrelCluster(mapRoot.transform, "TSpawn_Barrels_E", new Vector3(12f, 0f, 0f), barrelDarkMat, barrelRedMat);
            SpawnWoodCrate(mapRoot.transform, "TSpawn_Supply_E", "Crate_03", new Vector3(11f, 0.6f, 1.5f), Vector3.one * 1.2f, _woodBrightMat);

            // Gapura lengkung batu di gerbang keluar T-Spawn
            CreateBlock(mapRoot.transform, "TSpawn_Gate_Banana", new Vector3(-19f, 4.5f, 10f), new Vector3(6f, 1.0f, 1.2f), stoneMat);
            CreateBlock(mapRoot.transform, "TSpawn_Gate_Mid", new Vector3(0f, 4.5f, 10f), new Vector3(6f, 1.0f, 1.2f), stoneMat);
            CreateBlock(mapRoot.transform, "TSpawn_Gate_LaneA", new Vector3(19f, 4.5f, 10f), new Vector3(6f, 1.0f, 1.2f), stoneMat);

            // ==========================================
            // 2. JALUR KIRI: BANANA (B CHOKEPOINT: Z = 12 s/d 38)
            // ==========================================
            // Pagar kayu desa (Fence) di sepanjang dinding luar Banana
            SpawnPrefab(mapRoot.transform, "Banana_Fence_1", "Assets/Models/Environment/Village/Prefabs/Fence.prefab", new Vector3(-28.5f, 0f, 14f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Banana_Fence_2", "Assets/Models/Environment/Village/Prefabs/Fence.prefab", new Vector3(-28.5f, 0f, 20f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Banana_Fence_3", "Assets/Models/Environment/Village/Prefabs/Fence.prefab", new Vector3(-28.5f, 0f, 26f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Banana_Fence_4", "Assets/Models/Environment/Village/Prefabs/Fence.prefab", new Vector3(-28.5f, 0f, 32f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.2f);

            // Barikade 'Half-Wall' khas Banana menggunakan balok batu dan peti
            CreateBlock(mapRoot.transform, "Banana_HalfWall_Base", new Vector3(-21f, 0.6f, 27f), new Vector3(4.5f, 1.2f, 0.8f), stoneMat);
            SpawnWoodCrate(mapRoot.transform, "Banana_HalfWall_Crate", "Crate_07", new Vector3(-22.5f, 0.6f, 28.5f), Vector3.one * 1.2f, _woodDarkMat);

            // Barikade 'Car' khas Banana dengan susunan peti kayu bertingkat, drum, dan karung suplai
            CreateBlock(mapRoot.transform, "Banana_Car_Base", new Vector3(-17f, 0.4f, 23f), new Vector3(2.2f, 0.8f, 4.0f), ironMat);
            SpawnWoodCrate(mapRoot.transform, "Banana_Car_Crate_1", "Crate_01", new Vector3(-16.2f, 0.6f, 22.0f), Vector3.one * 1.35f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "Banana_Car_Crate_2", "Crate_05", new Vector3(-16.2f, 1.7f, 22.0f), Vector3.one * 1.15f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "Banana_Car_Crate_3", "Crate_03", new Vector3(-17.8f, 0.6f, 23.5f), Vector3.one * 1.25f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "Banana_Car_Crate_4", "Crate_02", new Vector3(-16.5f, 0.6f, 24.5f), Vector3.one * 1.2f, _woodDarkMat);
            SpawnPrefab(mapRoot.transform, "Banana_Car_Barrel_1", "Assets/Models/Environment/Town/Prefabs/Prop_OilBerrel_01.prefab", new Vector3(-15.6f, 0f, 20.8f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Banana_Car_Trash_1", "Assets/Models/Environment/Town/Prefabs/Prop_TrashBag_01.prefab", new Vector3(-18.0f, 0f, 21.5f), Quaternion.identity, Vector3.one * 1.3f);
            CreateBarrelCluster(mapRoot.transform, "Banana_Barrels_Sandbag", new Vector3(-25f, 0f, 20f), barrelDarkMat, barrelRedMat);

            // Vegetasi dan lentera penerang jalan di Banana
            SpawnPrefab(mapRoot.transform, "Banana_Lantern_Entry", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(-24f, 0f, 13f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Banana_Lantern_Choke", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(-14f, 0f, 32f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Banana_PineTree_1", "Assets/Models/Environment/Village/Prefabs/Pine Tree_3.prefab", new Vector3(-28f, 0f, 18f), Quaternion.identity, Vector3.one * 1.25f);
            SpawnPrefab(mapRoot.transform, "Banana_PineTree_2", "Assets/Models/Environment/Village/Prefabs/Pine Tree_2.prefab", new Vector3(-28f, 0f, 35f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "Banana_Bush_1", "Assets/Models/Environment/Town/Prefabs/Prop_Bush_01.prefab", new Vector3(-27.5f, 0f, 23f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "Banana_Bush_2", "Assets/Models/Environment/Town/Prefabs/Prop_Bush_02.prefab", new Vector3(-27.5f, 0f, 30f), Quaternion.identity, Vector3.one * 1.3f);

            // ==========================================
            // 3. BOMBSITE B: THE FOUNTAIN RUINS (Z = 38 s/d 64, X = -28 s/d -12)
            // ==========================================
            CreateBlock(mapRoot.transform, "BSite_Courtyard_Floor", new Vector3(-20f, 0.02f, 51f), new Vector3(16f, 0.05f, 26f), interiorMat);

            // LANDMARK UTAMA: STONE FOUNTAIN digeser ke sudut barat laut courtyard agar PlantZone_B bebas obstacle!
            SpawnPrefab(mapRoot.transform, "Inferno_Fountain_SiteB", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Fountain.prefab", new Vector3(-23.5f, 0f, 57.0f), Quaternion.identity, Vector3.one * 1.3f, stoneMat);
            SpawnPrefab(mapRoot.transform, "BSite_Fountain_Platform", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Platform.prefab", new Vector3(-23.5f, 0f, 57.0f), Quaternion.identity, new Vector3(3.2f, 0.3f, 3.2f), stoneMat);

            // RUINS & CHURCH COLONNADE (Pilar batu kuno di sisi Utara dan Timur Site B)
            SpawnPrefab(mapRoot.transform, "BSite_Pillar_1", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Pillar.prefab", new Vector3(-26f, 0f, 62f), Quaternion.identity, Vector3.one * 1.1f, stoneMat);
            SpawnPrefab(mapRoot.transform, "BSite_Pillar_2", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Pillar.prefab", new Vector3(-21f, 0f, 62f), Quaternion.identity, Vector3.one * 1.1f, stoneMat);
            SpawnPrefab(mapRoot.transform, "BSite_Pillar_3", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Pillar.prefab", new Vector3(-16f, 0f, 62f), Quaternion.identity, Vector3.one * 1.1f, stoneMat);
            SpawnPrefab(mapRoot.transform, "BSite_StoneRail_Ruins", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(-18.5f, 0f, 62f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.0f, 1.0f, 1.45f), stoneMat);

            // Rumah Pedesaan di sudut barat Bombsite B (Gereja / Ruins Facade)
            SpawnPrefab(mapRoot.transform, "BSite_Church_House", "Assets/Models/Environment/Village/Prefabs/House_3.prefab", new Vector3(-27f, 0f, 44f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.25f, stuccoMat);

            // COFFIN / DARK SPOT (Tumpukan peti kayu gelap di sudut bombsite B)
            SpawnWoodCrate(mapRoot.transform, "BSite_Coffin_1", "Crate_02", new Vector3(-14f, 0.6f, 48f), Vector3.one * 1.4f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "BSite_Coffin_2", "Crate_05", new Vector3(-14f, 1.7f, 48f), Vector3.one * 1.2f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "BSite_Coffin_3", "Crate_09", new Vector3(-14f, 0.6f, 49.5f), Vector3.one * 1.3f, _woodDarkMat);

            // 1st / 2nd Oranges & Construction Box (digeser menjauh dari air mancur baru)
            SpawnWoodCrate(mapRoot.transform, "BSite_Oranges_Box_1", "Crate_04", new Vector3(-26.8f, 0.6f, 59.5f), Vector3.one * 1.3f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "BSite_Oranges_Box_2", "Crate_08", new Vector3(-26.8f, 1.6f, 59.5f), Vector3.one * 1.1f, _woodDarkMat);
            CreateBarrelCluster(mapRoot.transform, "BSite_Barrels_Oranges", new Vector3(-26.5f, 0f, 53f), barrelDarkMat, barrelRedMat);

            // BOMB PLANT ZONE SITE B (Area terbuka bebas obstacle >= 6m x 6m)
            GameObject pzBFloor = CreateBlock(mapRoot.transform, "PlantZone_B_FloorPlate", new Vector3(-18.5f, 0.03f, 51.0f), new Vector3(6.0f, 0.06f, 6.0f), plantHazardMat);
            PlantZone pzB = pzBFloor.AddComponent<PlantZone>();
            pzB.ConfigureZone("Site B", new Vector3(6.0f, 3.5f, 6.0f));
            CreateCornerHazardBrackets(mapRoot.transform, "SiteB_HazardBracket", new Vector3(-18.5f, 0.06f, 51.0f), new Vector3(6.0f, 0.06f, 6.0f), bollardYellowMat, barrelDarkMat);
            CreateTacticalZoneSign(mapRoot.transform, "SiteB_WallSign", new Vector3(-29.2f, 2.8f, 52f), "B", new Color(0.2f, 0.8f, 0.95f));
            Transform signB = mapRoot.transform.Find("SiteB_WallSign");
            if (signB != null) signB.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // ==========================================
            // 4. JALUR TENGAH: MID LANE & ALT-MID (Z = 12 s/d 48, X = -8 s/d 10)
            // ==========================================
            // Gedung-gedung bertingkat (Town Pack) memagari lorong Mid Lane
            SpawnPrefab(mapRoot.transform, "Mid_Resident_2", "Assets/Models/Environment/Town/Prefabs/Env_ResidentBuilding_02.prefab", new Vector3(-5.5f, 0f, 18f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.1f, stuccoMat);
            SpawnPrefab(mapRoot.transform, "Mid_Commercial_1", "Assets/Models/Environment/Town/Prefabs/Env_CommercialBuilding_01.prefab", new Vector3(6f, 0f, 22f), Quaternion.identity, Vector3.one * 1.15f, stuccoMat);
            SpawnPrefab(mapRoot.transform, "Mid_Townhouse_1", "Assets/Models/Environment/Town/Prefabs/Env_ResidentBuilding_01.prefab", new Vector3(-4.5f, 0f, 38f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f, brickMat);

            // Cover duel peti kayu di T-Mid Gate (Z = 15)
            SpawnWoodCrate(mapRoot.transform, "Mid_Gate_Crate_W", "Crate_01", new Vector3(-3.0f, 0.6f, 15f), Vector3.one * 1.3f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "Mid_Gate_Crate_E", "Crate_04", new Vector3(3.0f, 0.6f, 15f), Vector3.one * 1.3f, _woodDarkMat);

            // Monumen taman batu tengah Mid, bangku taman, dan pot bunga
            CreateBlock(mapRoot.transform, "Mid_Plaza_Planter", new Vector3(0f, 0.4f, 26f), new Vector3(3.6f, 0.8f, 3.0f), stoneMat);
            SpawnPrefab(mapRoot.transform, "Mid_Vase_Monument", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Vase.prefab", new Vector3(0f, 0.8f, 26f), Quaternion.identity, Vector3.one * 1.4f, stoneMat);
            SpawnPrefab(mapRoot.transform, "Mid_Bench_Plaza_S", "Assets/Models/Environment/Village/Prefabs/Bench.prefab", new Vector3(0f, 0f, 23.5f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Mid_Bench_Plaza_N", "Assets/Models/Environment/Village/Prefabs/Bench.prefab", new Vector3(0f, 0f, 28.5f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "Mid_FlowerPot_W", "Assets/Models/Environment/Village/Prefabs/Flower Pot.prefab", new Vector3(-2.4f, 0f, 26f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "Mid_FlowerPot_E", "Assets/Models/Environment/Village/Prefabs/Flower Pot.prefab", new Vector3(2.4f, 0f, 26f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "Mid_Lantern_W", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(-3.5f, 0f, 26f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "Mid_Lantern_E", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(3.5f, 0f, 26f), Quaternion.identity, Vector3.one * 1.3f);

            // Cover duel di Top Mid / Boiler Corner (Z = 34)
            SpawnWoodCrate(mapRoot.transform, "Mid_Top_Crate_W", "Crate_02", new Vector3(-6.0f, 0.6f, 34f), Vector3.one * 1.3f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "Mid_Top_Crate_E", "Crate_05", new Vector3(4.5f, 0.6f, 34f), Vector3.one * 1.3f, _woodBrightMat);
            CreateBarrelCluster(mapRoot.transform, "Mid_Top_Barrels", new Vector3(-4.5f, 0f, 46f), barrelDarkMat, barrelRedMat);

            // ==========================================
            // 5. APARTMENTS (APS) & BALCONY (Z = 28 s/d 58, X = 6 s/d 16)
            // ==========================================
            // Tangga outdoor batu solid (Visible Stone Staircase) naik ke lantai 2 apartemen
            int stepCount = 12;
            float stairStartZ = 28.0f;
            float stairEndZ = 35.0f;
            float totalRise = 3.0f;
            float stairWidth = 2.2f;
            float stepDepth = (stairEndZ - stairStartZ) / stepCount; // 0.583m
            float stepHeight = totalRise / stepCount; // 0.25m

            for (int i = 0; i < stepCount; i++)
            {
                float stepZ = stairStartZ + (i + 0.5f) * stepDepth;
                float currentHeight = (i + 1) * stepHeight;
                // Balok batu nyata dari tanah ke ketinggian anak tangga (struktur solid, tidak melayang)
                CreateBlock(mapRoot.transform, $"Aps_StoneStep_{i}",
                    new Vector3(10.0f, currentHeight * 0.5f, stepZ),
                    new Vector3(stairWidth, currentHeight, stepDepth + 0.05f),
                    stoneMat);
            }

            // Pagar pembatas batu (Parapet) di sisi barat tangga agar pemain terlindung dan tidak jatuh ke samping
            CreateBlock(mapRoot.transform, "Aps_Stairs_Parapet_Low", new Vector3(8.8f, 1.0f, 30.0f), new Vector3(0.25f, 1.8f, 4.0f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Stairs_Parapet_High", new Vector3(8.8f, 2.4f, 33.5f), new Vector3(0.25f, 1.8f, 3.5f), stoneMat);

            // Undakan transisi di dasar tangga
            CreateBlock(mapRoot.transform, "Aps_Stairs_BottomLanding", new Vector3(10.0f, 0.1f, 27.5f), new Vector3(stairWidth + 0.4f, 0.2f, 1.0f), groundMat);

            // Smooth Incline Collider flush dengan puncak dek lantai 2 (top Y = 3.175m)
            CreateInvisibleRamp(mapRoot.transform, "Aps_Stairs_SmoothRamp",
                new Vector3(10.0f, totalRise * 0.5f + 0.10f, (stairStartZ + stairEndZ) * 0.5f),
                new Vector3(-23.2f, 0f, 0f),
                new Vector3(stairWidth, 0.15f, 7.65f));

            // Lantai 1: Jalan setapak batu paving di bawah pilar apartemen
            CreateBlock(mapRoot.transform, "Aps_Ground_Paving", new Vector3(10.0f, 0.02f, 43.5f), new Vector3(6.2f, 0.04f, 17.0f), groundMat);

            // Lantai 1: 6 Pilar batu penyangga di bawah dek apartemen (menghilangkan kesan melayang)
            CreateBlock(mapRoot.transform, "Aps_Pillar_W1", new Vector3(7.2f, 1.5f, 36.0f), new Vector3(0.65f, 3.0f, 0.65f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Pillar_W2", new Vector3(7.2f, 1.5f, 43.5f), new Vector3(0.65f, 3.0f, 0.65f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Pillar_W3", new Vector3(7.2f, 1.5f, 51.0f), new Vector3(0.65f, 3.0f, 0.65f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Pillar_E1", new Vector3(12.8f, 1.5f, 36.0f), new Vector3(0.65f, 3.0f, 0.65f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Pillar_E2", new Vector3(12.8f, 1.5f, 43.5f), new Vector3(0.65f, 3.0f, 0.65f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Pillar_E3", new Vector3(12.8f, 1.5f, 51.0f), new Vector3(0.65f, 3.0f, 0.65f), stoneMat);

            // Lantai 2: Lantai solid dek lorong apartemen dan atap genteng terakota
            CreateBlock(mapRoot.transform, "Aps_SecondFloor_Deck", new Vector3(10.0f, 3.0f, 43.5f), new Vector3(6.2f, 0.35f, 17.0f), interiorMat);
            CreateBlock(mapRoot.transform, "Aps_Hallway_Roof", new Vector3(10.0f, 6.0f, 43.5f), new Vector3(6.6f, 0.4f, 17.5f), roofMat);

            // Lantai 2: Dinding Barat solid (memisahkan koridor dari Mid Lane)
            CreateBlock(mapRoot.transform, "Aps_Wall_West", new Vector3(6.9f, 4.5f, 43.5f), new Vector3(0.4f, 3.0f, 17.0f), stuccoMat);

            // Lantai 2: Dinding Timur dengan bukaan jendela intip sniper ke Long A
            CreateBlock(mapRoot.transform, "Aps_Wall_East_S", new Vector3(13.1f, 4.5f, 38.5f), new Vector3(0.4f, 3.0f, 7.0f), stuccoMat);
            CreateBlock(mapRoot.transform, "Aps_Wall_East_N", new Vector3(13.1f, 4.5f, 48.5f), new Vector3(0.4f, 3.0f, 7.0f), stuccoMat);
            CreateBlock(mapRoot.transform, "Aps_Window_Sill", new Vector3(13.1f, 3.55f, 43.5f), new Vector3(0.4f, 1.1f, 3.0f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Window_Lintel", new Vector3(13.1f, 5.55f, 43.5f), new Vector3(0.4f, 0.9f, 3.0f), stoneMat);

            // Lantai 2: Dinding Selatan dengan pintu masuk dari tangga
            CreateBlock(mapRoot.transform, "Aps_Wall_South_L", new Vector3(7.9f, 4.5f, 35.0f), new Vector3(2.0f, 3.0f, 0.4f), stuccoMat);
            CreateBlock(mapRoot.transform, "Aps_Wall_South_R", new Vector3(12.1f, 4.5f, 35.0f), new Vector3(2.0f, 3.0f, 0.4f), stuccoMat);
            CreateBlock(mapRoot.transform, "Aps_Wall_South_Top", new Vector3(10.0f, 5.6f, 35.0f), new Vector3(2.2f, 0.8f, 0.4f), stuccoMat);

            // Lantai 2: Dinding Utara dengan pintu keluar menuju balkon Site A (tutup penuh celah lintel X[10.1..12.7])
            CreateBlock(mapRoot.transform, "Aps_Wall_North_L", new Vector3(8.5f, 4.5f, 52.0f), new Vector3(3.2f, 3.0f, 0.4f), stuccoMat);
            CreateBlock(mapRoot.transform, "Aps_Wall_North_R", new Vector3(13.0f, 4.5f, 52.0f), new Vector3(0.6f, 3.0f, 0.4f), stuccoMat);
            CreateBlock(mapRoot.transform, "Aps_Wall_North_Top", new Vector3(11.4f, 5.6f, 52.0f), new Vector3(2.6f, 0.8f, 0.4f), stuccoMat);

            // Tactical Cover dan Pencahayaan di dalam lorong apartemen
            SpawnWoodCrate(mapRoot.transform, "Aps_Hall_Crate_1", "Crate_04", new Vector3(8.5f, 3.6f, 40.0f), Vector3.one * 1.1f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "Aps_Hall_Crate_2", "Crate_01", new Vector3(11.5f, 3.6f, 47.0f), Vector3.one * 1.1f, _woodDarkMat);
            SpawnPrefab(mapRoot.transform, "Aps_Hall_Lantern", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(7.3f, 4.2f, 43.5f), Quaternion.identity, Vector3.one * 1.1f);

            // BALKON APARTEMEN MENGHADAP BOMBSITE A (Sesuai CS de_inferno Balcony)
            CreateBlock(mapRoot.transform, "Aps_Balcony_Deck", new Vector3(11.5f, 3.0f, 55.0f), new Vector3(4.6f, 0.35f, 5.5f), stoneMat);
            // Penyangga arsitektur di bawah balkon (Corbel brackets)
            CreateBlock(mapRoot.transform, "Aps_Balcony_Corbel_1", new Vector3(9.8f, 2.2f, 53.5f), new Vector3(0.6f, 1.4f, 2.8f), stoneMat);
            CreateBlock(mapRoot.transform, "Aps_Balcony_Corbel_2", new Vector3(13.0f, 2.2f, 53.5f), new Vector3(0.6f, 1.4f, 2.8f), stoneMat);

            // Railing balustrade batu di sisi Utara dan Timur balkon
            SpawnPrefab(mapRoot.transform, "Aps_Balcony_Rail_North_1", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(10.2f, 3.35f, 57.6f), Quaternion.identity, Vector3.one * 1.25f, stoneMat);
            SpawnPrefab(mapRoot.transform, "Aps_Balcony_Rail_North_2", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(12.8f, 3.35f, 57.6f), Quaternion.identity, Vector3.one * 1.25f, stoneMat);
            SpawnPrefab(mapRoot.transform, "Aps_Balcony_Rail_East_1", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(13.7f, 3.35f, 53.6f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.25f, stoneMat);
            SpawnPrefab(mapRoot.transform, "Aps_Balcony_Rail_East_2", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(13.7f, 3.35f, 56.4f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.25f, stoneMat);

            // Cover intip peti kayu dan lentera di balkon
            SpawnWoodCrate(mapRoot.transform, "Aps_Balcony_Crate_1", "Crate_06", new Vector3(10.2f, 3.75f, 54.5f), Vector3.one * 1.15f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "Aps_Balcony_Crate_2", "Crate_02", new Vector3(10.2f, 4.65f, 54.5f), Vector3.one * 0.95f, _woodBrightMat);
            SpawnPrefab(mapRoot.transform, "Aps_Balcony_Lantern", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(13.2f, 3.35f, 52.5f), Quaternion.identity, Vector3.one * 1.2f);

            // ==========================================
            // 6. BOMBSITE A: GRAVEYARD, PIT & TRIPLE BOX (Z = 20 s/d 66, X = 14 s/d 28)
            // ==========================================
            CreateBlock(mapRoot.transform, "SiteA_Paved_Floor", new Vector3(21f, 0.02f, 58f), new Vector3(15f, 0.05f, 18f), groundMat);

            // Tactical Cover di sepanjang lorong Long A
            SpawnWoodCrate(mapRoot.transform, "LongA_Cover_1A", "Crate_01", new Vector3(18f, 0.6f, 24f), Vector3.one * 1.3f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "LongA_Cover_1B", "Crate_06", new Vector3(18f, 1.6f, 24f), Vector3.one * 1.1f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "LongA_Cover_2A", "Crate_03", new Vector3(23f, 0.6f, 34f), Vector3.one * 1.4f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "LongA_Cover_2B", "Crate_05", new Vector3(23f, 1.7f, 34f), Vector3.one * 1.2f, _woodDarkMat);
            CreateBarrelCluster(mapRoot.transform, "LongA_Connector_Barrels", new Vector3(16f, 0f, 44f), barrelDarkMat, barrelRedMat);
            SpawnPrefab(mapRoot.transform, "LongA_Lantern", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(25f, 0f, 28f), Quaternion.identity, Vector3.one * 1.3f);

            // GRAVEYARD COLONNADE (Barisan pilar batu di sepanjang dinding utara/timur Site A)
            SpawnPrefab(mapRoot.transform, "SiteA_Pillar_1", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Pillar.prefab", new Vector3(16f, 0f, 65f), Quaternion.identity, Vector3.one * 1.1f, stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Pillar_2", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Pillar.prefab", new Vector3(21f, 0f, 65f), Quaternion.identity, Vector3.one * 1.1f, stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Pillar_3", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Pillar.prefab", new Vector3(26f, 0f, 65f), Quaternion.identity, Vector3.one * 1.1f, stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Graveyard_Rail_1", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(18.5f, 0f, 65f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.0f, 1.0f, 1.45f), stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Graveyard_Rail_2", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Rail.prefab", new Vector3(23.5f, 0f, 65f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.0f, 1.0f, 1.45f), stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Graveyard_Vase_1", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Vase.prefab", new Vector3(16f, 2.2f, 65f), Quaternion.identity, Vector3.one * 1.3f, stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Graveyard_Vase_2", "Assets/Models/Environment/TrimSheet/TrimSheet_Prefabs/Vase.prefab", new Vector3(26f, 2.2f, 65f), Quaternion.identity, Vector3.one * 1.3f, stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Graveyard_Bench", "Assets/Models/Environment/Village/Prefabs/Bench.prefab", new Vector3(25f, 0f, 62f), Quaternion.identity, Vector3.one * 1.2f);
            SpawnPrefab(mapRoot.transform, "SiteA_Graveyard_Pine", "Assets/Models/Environment/Village/Prefabs/Pine Tree_3.prefab", new Vector3(28f, 0f, 67f), Quaternion.identity, Vector3.one * 1.4f);

            // PIT (Posisi pertahanan sunken di sudut barat daya Site A)
            CreateBlock(mapRoot.transform, "SiteA_Pit_Wall_N", new Vector3(26f, 0.65f, 44f), new Vector3(4.5f, 1.3f, 0.8f), stoneMat);
            CreateBlock(mapRoot.transform, "SiteA_Pit_Wall_W", new Vector3(23.5f, 0.65f, 41f), new Vector3(0.8f, 1.3f, 6.0f), stoneMat);
            SpawnPrefab(mapRoot.transform, "SiteA_Pit_Bush_1", "Assets/Models/Environment/Town/Prefabs/Prop_Bush_01.prefab", new Vector3(27f, 0f, 39f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnWoodCrate(mapRoot.transform, "SiteA_Pit_Crate_1", "Crate_02", new Vector3(26f, 0.6f, 42f), Vector3.one * 1.3f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "SiteA_Pit_Crate_2", "Crate_07", new Vector3(26f, 1.6f, 42f), Vector3.one * 1.1f, _woodDarkMat);

            // TRIPLE BOX (digeser ke z=55.5 agar area planting & defuse Site A lebih lega)
            SpawnWoodCrate(mapRoot.transform, "SiteA_Triple_1", "Crate_01", new Vector3(20f, 0.6f, 55.5f), Vector3.one * 1.4f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "SiteA_Triple_2", "Crate_03", new Vector3(22f, 0.6f, 55.5f), Vector3.one * 1.4f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "SiteA_Triple_3", "Crate_05", new Vector3(21f, 1.7f, 55.5f), Vector3.one * 1.3f, _woodDarkMat);

            // BOMB PLANT ZONE SITE A
            GameObject pzAFloor = CreateBlock(mapRoot.transform, "PlantZone_A_FloorPlate", new Vector3(21f, 0.03f, 59.0f), new Vector3(8.0f, 0.06f, 6.5f), plantHazardMat);
            PlantZone pzA = pzAFloor.AddComponent<PlantZone>();
            pzA.ConfigureZone("Site A", new Vector3(8.0f, 3.5f, 6.5f));
            CreateCornerHazardBrackets(mapRoot.transform, "SiteA_HazardBracket", new Vector3(21f, 0.06f, 59.0f), new Vector3(8.0f, 0.06f, 6.5f), bollardYellowMat, barrelDarkMat);
            CreateTacticalZoneSign(mapRoot.transform, "SiteA_WallSign", new Vector3(21f, 2.8f, 69.2f), "A", new Color(0.95f, 0.75f, 0.1f));

            // ==========================================
            // 7. CT SPAWN COMMAND OUTPOST & SPEEDWAY (Z = 64 s/d 70, X = -12 s/d 12)
            // ==========================================
            CreateBlock(mapRoot.transform, "CTSpawn_PavedDeck", new Vector3(0f, 0.02f, 66.5f), new Vector3(24f, 0.05f, 7f), groundMat);

            // Pos komando CT & Radio
            CreateBlock(mapRoot.transform, "CT_CommandDesk", new Vector3(0f, 0.6f, 67.5f), new Vector3(3.2f, 1.2f, 1.2f), stoneMat);
            CreateCylinder(mapRoot.transform, "CT_Radio_Antenna", new Vector3(2f, 2.5f, 68f), new Vector3(0.15f, 2.5f, 0.15f), ironMat);
            SpawnWoodCrate(mapRoot.transform, "CT_Supply_1", "Crate_10", new Vector3(-2.5f, 0.6f, 67f), Vector3.one * 1.3f, _woodBrightMat);
            SpawnWoodCrate(mapRoot.transform, "CT_Supply_2", "Crate_12", new Vector3(2.5f, 0.6f, 67f), Vector3.one * 1.3f, _woodDarkMat);

            // Cover taktis di jalan keluar CT Speedway menuju Site A & Site B
            SpawnWoodCrate(mapRoot.transform, "CT_Speedway_Cover_W", "Crate_04", new Vector3(-8f, 0.6f, 63f), Vector3.one * 1.3f, _woodDarkMat);
            SpawnWoodCrate(mapRoot.transform, "CT_Speedway_Cover_E", "Crate_02", new Vector3(8f, 0.6f, 63f), Vector3.one * 1.3f, _woodBrightMat);

            // Lentera & pohon di jalan CT Speedway
            SpawnPrefab(mapRoot.transform, "CT_Lantern_L", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(-6f, 0f, 65f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "CT_Lantern_R", "Assets/Models/Environment/Village/Prefabs/Lantern.prefab", new Vector3(6f, 0f, 65f), Quaternion.identity, Vector3.one * 1.3f);
            SpawnPrefab(mapRoot.transform, "CT_PineTree_Back", "Assets/Models/Environment/Village/Prefabs/Pine Tree_1.prefab", new Vector3(0f, 0f, 69f), Quaternion.identity, Vector3.one * 1.4f);

            // Setup Musuh 2 Bot Bersenjata T di T-Spawn
            EnsureEnemyBotsExist();

            // Pindahkan Pemain ke CT Spawn dan Nonaktifkan Objek Kamar Lama
            RepositionPlayerToCTSpawn();
            DeactivateOldRoomObjects();

            Debug.Log("[TacticalArenaBuilder] Stylized Low-Poly de_inferno Arena berhasil dibangun!");
        }

        private GameObject SpawnPrefab(Transform parent, string objName, string assetPath, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material fallbackMat = null)
        {
            GameObject instance = null;
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab != null)
            {
                if (Application.isPlaying)
                {
                    instance = Instantiate(prefab, parent);
                }
                else
                {
                    instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
                }
                instance.name = objName;
                instance.transform.localPosition = localPos;
                instance.transform.localRotation = localRot;
                instance.transform.localScale = localScale;
            }
#endif
            if (instance == null)
            {
                Material mat = fallbackMat != null ? fallbackMat : GetOrCreateColorMat("Mat_ItalianStucco", wallStuccoColor);
                instance = CreateBlock(parent, objName + "_Fallback", localPos, localScale, mat);
                instance.transform.localRotation = localRot;
            }

            EnsureCollider(instance);
            FixRenderers(instance);
            return instance;
        }

        private GameObject SpawnWoodCrate(Transform parent, string objName, string crateMeshName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject instance = null;
#if UNITY_EDITOR
            string fbxPath = $"Assets/Models/Props/WoodCrates/Meshes/{crateMeshName}.fbx";
            GameObject fbx = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx != null)
            {
                if (Application.isPlaying) instance = Instantiate(fbx, parent);
                else instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(fbx, parent);

                instance.name = objName;
                instance.transform.localPosition = localPos;
                instance.transform.localRotation = Quaternion.identity;
                // Pertahankan skala bawaan FBX (WoodCrates diekspor dengan skala cm = 100x)
                Vector3 baseScale = fbx.transform.localScale;
                instance.transform.localScale = baseScale.x > 10f ? Vector3.Scale(baseScale, localScale) : localScale;

                Renderer rend = instance.GetComponentInChildren<Renderer>();
                if (rend != null && mat != null) rend.sharedMaterial = mat;
            }
#endif
            if (instance == null)
            {
                instance = CreateBlock(parent, objName, localPos, localScale, mat != null ? mat : _woodBrightMat);
            }

            EnsureCollider(instance);
            FixRenderers(instance);
            return instance;
        }

        private static void EnsureCollider(GameObject obj)
        {
            if (obj == null) return;
            Collider existingCol = obj.GetComponentInChildren<Collider>();
            if (existingCol != null) return;

            MeshFilter[] meshFilters = obj.GetComponentsInChildren<MeshFilter>(true);
            bool addedAny = false;
            foreach (var mf in meshFilters)
            {
                if (mf != null && mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                {
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    addedAny = true;
                }
            }

            if (!addedAny)
            {
                Renderer r = obj.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    BoxCollider box = r.gameObject.AddComponent<BoxCollider>();
                    box.center = r.transform.InverseTransformPoint(r.bounds.center);
                    Vector3 worldSize = r.bounds.size;
                    Vector3 lossy = r.transform.lossyScale;
                    box.size = new Vector3(
                        lossy.x != 0f ? worldSize.x / Mathf.Abs(lossy.x) : worldSize.x,
                        lossy.y != 0f ? worldSize.y / Mathf.Abs(lossy.y) : worldSize.y,
                        lossy.z != 0f ? worldSize.z / Mathf.Abs(lossy.z) : worldSize.z);
                }
            }
        }

        public static void FixRenderers(GameObject obj)
        {
            if (obj == null) return;
            Shader urpShader = GetUrpShader();

            Renderer[] rends = obj.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                if (r == null) continue;

                // Cegah Frustum Culling pada SkinnedMeshRenderer (karakter Mixamo) saat dekat dinding
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    smr.localBounds = new Bounds(Vector3.up * 1.0f, new Vector3(3.5f, 3.5f, 3.5f));
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    smr.receiveShadows = true;
                }

                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null)
                    {
                        if (_sharedMissingMatFallback == null)
                        {
                            _sharedMissingMatFallback = new Material(urpShader) { name = "Mat_MissingFallbackShared", color = new Color(0.35f, 0.38f, 0.35f) };
                        }
                        mats[i] = _sharedMissingMatFallback;
                        changed = true;
                        continue;
                    }

                    bool needsUrpClone = m.shader != null && (!m.shader.name.StartsWith("Universal Render Pipeline") || m.shader.name.Contains("Error"));
                    if (needsUrpClone)
                    {
                        if (!_sharedConvertedMatCache.TryGetValue(m, out Material cached) || cached == null)
                        {
                            cached = new Material(urpShader) { name = m.name + "_URPCached" };
                            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
                                cached.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                            else if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null)
                                cached.SetTexture("_BaseMap", m.GetTexture("_MainTex"));

                            if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)
                                cached.SetTexture("_BumpMap", m.GetTexture("_BumpMap"));

                            Color col = Color.white;
                            if (m.HasProperty("_BaseColor")) col = m.GetColor("_BaseColor");
                            else if (m.HasProperty("_Color")) col = m.GetColor("_Color");
                            col.a = 1.0f;
                            cached.SetColor("_BaseColor", col);
                            cached.SetFloat("_Surface", 0f);
                            cached.renderQueue = 2000;
                            _sharedConvertedMatCache[m] = cached;
                        }
                        mats[i] = cached;
                        changed = true;
                    }
                    // Tidak memutasi aset .mat URP shared secara langsung saat runtime
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        [ContextMenu("Clear Arena")]
        public void ClearArena()
        {
            CleanupOldMapRoots();

            GameObject existingNew = GameObject.Find(ArenaRootName);
            if (existingNew != null)
            {
                if (Application.isPlaying) Destroy(existingNew);
                else DestroyImmediate(existingNew);
            }

            GameObject existingOld = GameObject.Find("Tactical_Arena");
            if (existingOld != null)
            {
                if (Application.isPlaying) Destroy(existingOld);
                else DestroyImmediate(existingOld);
            }

            string[] botNames = { "Enemy_Bot_Soldier", "Enemy_Bot_Soldier_A", "Enemy_Bot_Soldier_B" };
            foreach (var bName in botNames)
            {
                GameObject bObj = GameObject.Find(bName);
                if (bObj != null)
                {
                    if (Application.isPlaying) Destroy(bObj);
                    else DestroyImmediate(bObj);
                }
            }
        }

        private void RepositionPlayerToCTSpawn()
        {
            GameObject playerObj = GameObject.Find("Player_Capsule");
            if (playerObj != null)
            {
                RepositionPlayerStatic(playerObj);
            }
        }

        private static void RepositionPlayerStatic(GameObject playerObj)
        {
            CharacterController cc = playerObj.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            // Player adalah CT (Defender), spawn di CT Spawn (Z = 66) menghadap selatan (180 deg)
            playerObj.transform.position = new Vector3(0f, 1f, 66f);
            playerObj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            if (cc != null) cc.enabled = true;

            PlayerHealth ph = playerObj.GetComponent<PlayerHealth>();
            if (ph == null)
            {
                ph = playerObj.AddComponent<PlayerHealth>();
            }
            ph.SetSpawnPoint(new Vector3(0f, 1f, 66f), Quaternion.Euler(0f, 180f, 0f));

            // Reset rotasi Camera_Pivot jika ada
            Transform camPivot = playerObj.transform.Find("Camera_Pivot");
            if (camPivot != null)
            {
                camPivot.localRotation = Quaternion.identity;
            }

            // Pastikan FPSWeaponManager terpasang untuk sistem Switch Weapon (Slot 1-4)
            FPSWeaponManager wm = playerObj.GetComponent<FPSWeaponManager>();
            if (wm == null)
            {
                wm = playerObj.AddComponent<FPSWeaponManager>();
            }
        }

        private void DeactivateOldRoomObjects()
        {
            string[] oldObjNames = new string[]
            {
                "Wall 1", "Wall 2", "Wall 3", "Wall 4", "Ground",
                "Cube", "Cube (1)", "Cube (2)", "Cube (3)", "Cube (4)", "Cube (5)",
                "Tactical_Arena", "Target_Dummy", "Button_Static", "Button_Linear", "Button_Jiggle", "Idle", "Enemy_Bot_Soldier"
            };

            foreach (string objName in oldObjNames)
            {
                GameObject obj = GameObject.Find(objName);
                if (obj != null)
                {
                    if (Application.isPlaying) Destroy(obj);
                    else DestroyImmediate(obj);
                }
            }
        }

        public static void CleanupStrayObjects()
        {
            string[] trashNames = { "Target_Dummy", "Button_Static", "Button_Linear", "Button_Jiggle", "Idle", "Enemy_Bot_Soldier", "Aps_Stairs_InvisibleRamp", "Aps_Stairs_Access" };
            foreach (var tName in trashNames)
            {
                GameObject obj = GameObject.Find(tName);
                if (obj != null)
                {
                    if (Application.isPlaying) Destroy(obj);
                    else DestroyImmediate(obj);
                }
            }
        }

        public static List<EnemyHumanoidAI> EnsureEnemyBotsExist(bool forceRespawn = false)
        {
            // Bersihkan dummy cyan, tombol mode, dan objek melayang di void
            CleanupStrayObjects();

            List<EnemyHumanoidAI> spawnedBots = new List<EnemyHumanoidAI>(2);

            // Setup Bot A (T Attacker pembawa C4 menuju Site A Graveyard & Triple Box)
            List<Vector3> waypointsA = new List<Vector3>
            {
                new Vector3(4f, 0f, 2f),       // T-Spawn Base
                new Vector3(18f, 0f, 10f),     // Gate Lane A
                new Vector3(21f, 0f, 22f),     // Long A Street
                new Vector3(19f, 0f, 32f),     // Long A Connector A area
                new Vector3(20f, 0f, 44f),     // Long A North
                new Vector3(21f, 0f, 52f),     // Site A Entrance
                new Vector3(21f, 0f, 59.0f)    // Site A Plant Zone (area terbuka di utara Triple Box)
            };
            EnemyHumanoidAI botA = CreateSingleEnemyBot("Enemy_Bot_Soldier_A", new Vector3(4f, 0f, 2f), waypointsA, hasC4: true, forceRespawn: forceRespawn);
            if (botA != null) spawnedBots.Add(botA);

            // Setup Bot B (T Attacker pendukung menuju Banana dan Site B bebas air mancur)
            List<Vector3> waypointsB = new List<Vector3>
            {
                new Vector3(-4f, 0f, 2f),      // T-Spawn Base
                new Vector3(-18f, 0f, 10f),    // Gate Lane B
                new Vector3(-20f, 0f, 22f),    // Banana Choke
                new Vector3(-18f, 0f, 32f),    // Banana Car / Half-Wall
                new Vector3(-17f, 0f, 40f),    // Site B Ruins Entrance
                new Vector3(-18.5f, 0f, 51.0f) // Site B Plant Zone (bersih dari air mancur)
            };
            EnemyHumanoidAI botB = CreateSingleEnemyBot("Enemy_Bot_Soldier_B", new Vector3(-4f, 0f, 2f), waypointsB, hasC4: false, forceRespawn: forceRespawn);
            if (botB != null) spawnedBots.Add(botB);

            return spawnedBots;
        }

        private static EnemyHumanoidAI CreateSingleEnemyBot(string botName, Vector3 spawnPos, List<Vector3> waypoints, bool hasC4 = false, bool forceRespawn = false)
        {
            GameObject existingBot = GameObject.Find(botName);
            if (existingBot != null)
            {
                if (forceRespawn)
                {
                    existingBot.name = botName + "_Dying_" + System.Guid.NewGuid().ToString("N");
                    if (Application.isPlaying) Destroy(existingBot);
                    else DestroyImmediate(existingBot);
                }
                else
                {
                    if (existingBot.transform.position.y > 0.05f)
                    {
                        Vector3 p = existingBot.transform.position;
                        p.y = 0f;
                        existingBot.transform.position = p;
                    }

                    EnemyHumanoidAI existingAI = existingBot.GetComponent<EnemyHumanoidAI>();
                    if (existingAI != null)
                    {
                        existingAI.SetPatrolWaypoints(waypoints);
                        existingAI.HasC4 = hasC4;
                    }
                    return existingAI;
                }
            }

            GameObject botObj = new GameObject(botName);
            botObj.transform.position = spawnPos;
            botObj.transform.rotation = Quaternion.identity;

            CharacterController cc = botObj.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.875f, 0f);

            Shader urpShader = _cachedUrpShader != null ? _cachedUrpShader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            bool meshSpawned = false;

            RuntimeAssetCatalog cat = RuntimeAssetCatalog.Current;
            GameObject mixamoFbx = cat != null ? cat.mixamoBotPrefab : null;
            if (mixamoFbx != null)
            {
                GameObject mixamoMesh;
#if UNITY_EDITOR
                mixamoMesh = Application.isPlaying
                    ? Instantiate(mixamoFbx, botObj.transform)
                    : (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(mixamoFbx, botObj.transform);
#else
                mixamoMesh = Instantiate(mixamoFbx, botObj.transform);
#endif
                mixamoMesh.name = "Bot_MixamoMesh";
                mixamoMesh.transform.localPosition = Vector3.zero;
                mixamoMesh.transform.localRotation = Quaternion.identity;

                RuntimeAnimatorController animCtrl = cat != null ? cat.botAnimatorController : null;
                Animator anim = mixamoMesh.GetComponent<Animator>();
                if (anim != null && animCtrl != null)
                {
                    anim.runtimeAnimatorController = animCtrl;
                    anim.applyRootMotion = false;
                }

                Collider[] mixamoCols = mixamoMesh.GetComponentsInChildren<Collider>();
                foreach (var c in mixamoCols) SafeDestroy(c);

                SkinnedMeshRenderer[] smrs = mixamoMesh.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var smr in smrs)
                {
                    if (smr == null) continue;
                    smr.updateWhenOffscreen = true;
                    smr.localBounds = new Bounds(Vector3.up * 1.0f, new Vector3(3.5f, 3.5f, 3.5f));
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    smr.receiveShadows = true;
                }

                FixRenderers(mixamoMesh);
                meshSpawned = true;
            }

            if (!meshSpawned)
            {
                GameObject meshObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                meshObj.name = "Visual_Capsule";
                meshObj.transform.SetParent(botObj.transform, false);
                meshObj.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                SafeDestroy(meshObj.GetComponent<Collider>());

                if (_sharedBotMat == null) _sharedBotMat = new Material(urpShader) { color = new Color(0.25f, 0.32f, 0.22f), name = "Mat_BotArmor" };
                meshObj.GetComponent<MeshRenderer>().sharedMaterial = _sharedBotMat;

                GameObject visorObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visorObj.name = "Visor";
                visorObj.transform.SetParent(meshObj.transform, false);
                visorObj.transform.localPosition = new Vector3(0f, 0.45f, 0.35f);
                visorObj.transform.localScale = new Vector3(0.5f, 0.15f, 0.2f);
                SafeDestroy(visorObj.GetComponent<Collider>());

                if (_sharedVisorMat == null) _sharedVisorMat = new Material(urpShader) { color = new Color(0.95f, 0.2f, 0.2f), name = "Mat_BotVisor" };
                visorObj.GetComponent<MeshRenderer>().sharedMaterial = _sharedVisorMat;
            }

            // Tempel senjata ke tulang RightHand agar tidak mengambang saat animasi & ragdoll mati
            Transform rightHandBone = FindBoneRecursive(botObj.transform, "RightHand");
            GameObject gunObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gunObj.name = "Enemy_Gun_Mesh";
            if (rightHandBone != null)
            {
                gunObj.transform.SetParent(rightHandBone, false);
                gunObj.transform.localPosition = new Vector3(0.05f, 0.08f, 0.22f);
                gunObj.transform.localRotation = Quaternion.identity;
            }
            else
            {
                gunObj.transform.SetParent(botObj.transform, false);
                gunObj.transform.localPosition = new Vector3(0.35f, 1.0f, 0.5f);
            }
            gunObj.transform.localScale = new Vector3(0.1f, 0.15f, 0.7f);
            SafeDestroy(gunObj.GetComponent<Collider>());

            if (_sharedGunMat == null) _sharedGunMat = new Material(urpShader) { color = new Color(0.12f, 0.12f, 0.14f), name = "Mat_BotRifle" };
            gunObj.GetComponent<MeshRenderer>().sharedMaterial = _sharedGunMat;

            HumanoidRagdollController ragdoll = botObj.AddComponent<HumanoidRagdollController>();
            ragdoll.InitializeRagdoll();

            EnemyHumanoidAI ai = botObj.AddComponent<EnemyHumanoidAI>();
            ai.SetPatrolWaypoints(waypoints);
            ai.HasC4 = hasC4;

            Debug.Log($"[TacticalArenaBuilder] Bot '{botName}' berhasil di-spawn di {spawnPos}. hasC4: {hasC4}");
            return ai;
        }

        private static Transform FindBoneRecursive(Transform parent, string boneName)
        {
            if (parent.name.Contains(boneName)) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindBoneRecursive(parent.GetChild(i), boneName);
                if (found != null) return found;
            }
            return null;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private GameObject CreateBlock(Transform parent, string blockName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = blockName;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = localScale;

            if (mat != null)
            {
                MeshRenderer mr = cube.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
            }

            return cube;
        }

        private GameObject CreateCylinder(Transform parent, string cylName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = cylName;
            cyl.transform.SetParent(parent, false);
            cyl.transform.localPosition = localPos;
            cyl.transform.localScale = localScale;

            if (mat != null)
            {
                MeshRenderer mr = cyl.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
            }

            return cyl;
        }

        private GameObject CreateInvisibleRamp(Transform parent, string rampName, Vector3 localPos, Vector3 localEulerAngles, Vector3 boxSize)
        {
            GameObject ramp = new GameObject(rampName);
            ramp.transform.SetParent(parent, false);
            ramp.transform.localPosition = localPos;
            ramp.transform.localEulerAngles = localEulerAngles;
            ramp.transform.localScale = Vector3.one;

            BoxCollider col = ramp.AddComponent<BoxCollider>();
            col.size = boxSize;
            col.isTrigger = false;
            return ramp;
        }

        private void CreateBarrelCluster(Transform parent, string clusterName, Vector3 centerPos, Material barrelMat, Material secondaryMat = null)
        {
            GameObject group = new GameObject(clusterName);
            group.transform.SetParent(parent, false);
            group.transform.localPosition = centerPos;

            Material secMat = secondaryMat != null ? secondaryMat : barrelMat;

            CreateCylinder(group.transform, "Barrel_A", new Vector3(-0.35f, 0.58f, -0.25f), new Vector3(0.85f, 0.58f, 0.85f), barrelMat);
            CreateCylinder(group.transform, "Barrel_B", new Vector3(0.35f, 0.58f, -0.25f), new Vector3(0.85f, 0.58f, 0.85f), secMat);
            CreateCylinder(group.transform, "Barrel_C", new Vector3(0f, 0.58f, 0.35f), new Vector3(0.85f, 0.58f, 0.85f), barrelMat);
        }

        private void CreateCornerHazardBrackets(Transform parent, string prefix, Vector3 center, Vector3 size, Material yellowMat, Material darkMat)
        {
            float hx = size.x * 0.5f;
            float hz = size.z * 0.5f;
            Vector3[] corners = new Vector3[]
            {
                center + new Vector3(-hx, 0f, -hz),
                center + new Vector3(hx, 0f, -hz),
                center + new Vector3(-hx, 0f, hz),
                center + new Vector3(hx, 0f, hz)
            };

            for (int i = 0; i < corners.Length; i++)
            {
                GameObject cornerObj = CreateBlock(parent, prefix + "_" + i, corners[i], new Vector3(0.6f, 0.14f, 0.6f), yellowMat);
                CreateBlock(cornerObj.transform, "Inner", Vector3.up * 0.04f, new Vector3(0.38f, 0.14f, 0.38f), darkMat);
            }
        }

        private void CreateTacticalZoneSign(Transform parent, string name, Vector3 pos, string letter, Color glowColor)
        {
            GameObject signRoot = new GameObject(name);
            signRoot.transform.SetParent(parent, false);
            signRoot.transform.localPosition = pos;

            Material boardMat = GetOrCreateColorMat("Mat_ZoneSignBoard", new Color(0.12f, 0.14f, 0.16f));
            Material glowMat = GetOrCreateColorMat("Mat_ZoneSignGlow_" + letter, glowColor);

            CreateBlock(signRoot.transform, "Backboard", Vector3.zero, new Vector3(1.8f, 1.2f, 0.12f), boardMat);
            CreateBlock(signRoot.transform, "Border_Top", new Vector3(0f, 0.55f, 0.07f), new Vector3(1.7f, 0.08f, 0.08f), glowMat);
            CreateBlock(signRoot.transform, "Border_Bot", new Vector3(0f, -0.55f, 0.07f), new Vector3(1.7f, 0.08f, 0.08f), glowMat);

            if (!string.IsNullOrEmpty(letter) && letter.Contains("A"))
            {
                CreateBlock(signRoot.transform, "A_Left", new Vector3(-0.22f, 0f, 0.08f), new Vector3(0.12f, 0.75f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "A_Right", new Vector3(0.22f, 0f, 0.08f), new Vector3(0.12f, 0.75f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "A_Top", new Vector3(0f, 0.32f, 0.08f), new Vector3(0.56f, 0.12f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "A_Mid", new Vector3(0f, -0.02f, 0.08f), new Vector3(0.46f, 0.11f, 0.06f), glowMat);
            }
            else if (!string.IsNullOrEmpty(letter) && letter.Contains("B"))
            {
                CreateBlock(signRoot.transform, "B_Stem", new Vector3(-0.22f, 0f, 0.08f), new Vector3(0.12f, 0.75f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "B_Top", new Vector3(0f, 0.32f, 0.08f), new Vector3(0.52f, 0.11f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "B_Mid", new Vector3(0f, 0f, 0.08f), new Vector3(0.52f, 0.11f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "B_Bot", new Vector3(0f, -0.32f, 0.08f), new Vector3(0.52f, 0.11f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "B_RightTop", new Vector3(0.22f, 0.16f, 0.08f), new Vector3(0.11f, 0.25f, 0.06f), glowMat);
                CreateBlock(signRoot.transform, "B_RightBot", new Vector3(0.22f, -0.16f, 0.08f), new Vector3(0.11f, 0.25f, 0.06f), glowMat);
            }
            else
            {
                CreateBlock(signRoot.transform, "Letter_Icon", new Vector3(0f, 0f, 0.08f), new Vector3(0.55f, 0.75f, 0.06f), glowMat);
            }
        }
    }
}