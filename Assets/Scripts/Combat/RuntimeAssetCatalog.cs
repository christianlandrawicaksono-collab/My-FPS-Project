using UnityEngine;
using UnityEngine.Audio;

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
        public const string MasterVolumeParam = "MasterVolume";
        public const string SFXVolumeParam = "SFXVolume";
        public const string VoiceVolumeParam = "VoiceVolume";
        public const string UIVolumeParam = "UIVolume";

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

        public static AudioMixer MainMixer => Current != null ? Current.mainAudioMixer : null;
        public static AudioMixerGroup MasterGroup => Current != null ? Current.masterMixerGroup : null;
        public static AudioMixerGroup SFXGroup => Current != null ? Current.sfxMixerGroup : null;
        public static AudioMixerGroup VoiceGroup => Current != null ? Current.voiceMixerGroup : null;
        public static AudioMixerGroup UIGroup => Current != null ? Current.uiMixerGroup : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cached = null;
        }

        [Header("Audio Mixer & Groups")]
        public AudioMixer mainAudioMixer;
        public AudioMixerGroup masterMixerGroup;
        public AudioMixerGroup sfxMixerGroup;
        public AudioMixerGroup voiceMixerGroup;
        public AudioMixerGroup uiMixerGroup;

        public static float LinearToDb(float linear)
        {
            if (linear <= 0.0001f) return -80f;
            return Mathf.Clamp(Mathf.Log10(linear) * 20f, -80f, 0f);
        }

        public static void ApplyVolumeSettings(float masterLinear, float sfxLinear, float voiceLinear = 1f, float uiLinear = 1f)
        {
            AudioMixer mixer = MainMixer;
            if (mixer == null) return;

            mixer.SetFloat(MasterVolumeParam, LinearToDb(masterLinear));
            mixer.SetFloat(SFXVolumeParam, LinearToDb(sfxLinear));
            mixer.SetFloat(VoiceVolumeParam, LinearToDb(voiceLinear));
            mixer.SetFloat(UIVolumeParam, LinearToDb(uiLinear));
        }

        public static void AssignMixerGroup(AudioSource source, AudioMixerGroup group)
        {
            if (source == null || group == null) return;
            source.outputAudioMixerGroup = group;
        }

        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume, AudioMixerGroup group)
        {
            if (clip == null) return;
            GameObject go = new GameObject("OneShotAudio_Routed");
            go.transform.position = position;
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1.0f;
            src.minDistance = 1f;
            src.maxDistance = 40f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            if (group != null) src.outputAudioMixerGroup = group;
            src.Play();
            Object.Destroy(go, clip.length + 0.1f);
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
        public Material botRifleMat;

        [Header("VFX & URP Decal Materials")]
        public Material bulletHoleDecalMat;
        public Material scorchDecalMat;
        public Material blastFireballMat;
        public Material shockwaveMat;
        public Material smokeMat;
        public Material muzzleFlashMat;
        public Material impactSparkMat;
        public Material tracerMat;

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
