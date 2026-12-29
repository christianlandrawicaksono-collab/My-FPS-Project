using UnityEngine;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Katalog terpusat berbasis ScriptableObject untuk seluruh aset runtime (prefab senjata, C4, granat,
    /// karakter bot Mixamo, AnimatorController, material crate, SFX senjata, dan 22 klip announcer).
    /// Menggantikan pemanggilan #if UNITY_EDITOR AssetDatabase.LoadAssetAtPath() agar build standalone (.exe) utuh.
    /// Simpan satu instance di Assets/Resources/RuntimeAssetCatalog.asset (dibuat otomatis oleh RuntimeAssetCatalogBuilder).
    /// </summary>
    [CreateAssetMenu(fileName = "RuntimeAssetCatalog", menuName = "Project Retake/Runtime Asset Catalog")]
    public class RuntimeAssetCatalog : ScriptableObject
    {
        public const string ResourcesPath = "RuntimeAssetCatalog";

        private static RuntimeAssetCatalog _cached;

        public static RuntimeAssetCatalog Current
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Resources.Load<RuntimeAssetCatalog>(ResourcesPath);
                }
                return _cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cached = null;
        }

        [Header("Weapons & Equipment Prefabs")]
        public GameObject sniperPrefab;
        public GameObject awpOpticPrefab;
        public GameObject awpMuzzlePrefab;
        public GameObject pistolPrefab;
        public GameObject knifePrefab;
        public GameObject grenadePrefab;
        public GameObject c4Prefab;
        public GameObject c4FallbackFbx;

        [Header("Bot & Arena Assets")]
        public GameObject mixamoBotPrefab;
        public RuntimeAnimatorController botAnimatorController;
        public Material woodBrightMat;
        public Material woodDarkMat;

        [Header("Rifle & Shared Combat SFX")]
        public AudioClip rifleShootSound;
        public AudioClip rifleReloadSound;
        public AudioClip rifleEquipSound;
        public AudioClip bulletImpactSound;
        public AudioClip headshotSound;
        public AudioClip fleshHitSound;

        [Header("AWP Sniper SFX")]
        public AudioClip awpShootSound;
        public AudioClip awpReloadSound;
        public AudioClip awpScopeSound;

        [Header("Pistol SFX")]
        public AudioClip pistolShootSound;
        public AudioClip[] pistolShootVariations;
        public AudioClip pistolReloadSound;
        public AudioClip pistolEquipSound;

        [Header("Knife SFX")]
        public AudioClip knifeEquipSound;
        public AudioClip knifeFleshHitSound;
        public AudioClip knifeWorldHitSound;

        [Header("Grenade SFX")]
        public AudioClip grenadeThrowSound;
        public AudioClip grenadeExplosionSound;
        public AudioClip grenadeEquipSound;

        [Header("Announcer Voice Clips (22)")]
        public AudioClip roundOneClip;
        public AudioClip roundTwoClip;
        public AudioClip roundThreeClip;
        public AudioClip roundFourClip;
        public AudioClip roundFiveClip;
        public AudioClip roundGenericClip;
        public AudioClip matchPointClip;
        public AudioClip finalRoundClip;
        public AudioClip ctWinClip;
        public AudioClip tWinClip;
        public AudioClip matchVictoryClip;
        public AudioClip matchDefeatClip;

        public AudioClip bombPlantedClip;
        public AudioClip bombDefusedClip;
        public AudioClip tenSecondsClip;
        public AudioClip targetDestroyedClip;

        public AudioClip announcerHeadshotClip;
        public AudioClip doubleKillClip;
        public AudioClip aceClip;
        public AudioClip knifeKillClip;
        public AudioClip fragOutClip;
        public AudioClip defusingBombClip;

        public GameObject GetC4Model() => c4Prefab != null ? c4Prefab : c4FallbackFbx;
    }
}
