#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using FPSFramework.Combat;

namespace FPSFramework.EditorTools
{
    /// <summary>
    /// Editor utility untuk membuat dan menyinkronkan Assets/Resources/RuntimeAssetCatalog.asset
    /// dari seluruh aset proyek yang dibutuhkan saat runtime (sehingga kode runtime bebas dari AssetDatabase).
    /// </summary>
    public static class RuntimeAssetCatalogBuilder
    {
        private const string ResourcesDir = "Assets/Resources";
        private const string AssetPath = ResourcesDir + "/RuntimeAssetCatalog.asset";

        [InitializeOnLoadMethod]
        private static void EnsureCatalogExistsOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                RuntimeAssetCatalog existing = AssetDatabase.LoadAssetAtPath<RuntimeAssetCatalog>(AssetPath);
                if (existing == null || existing.sniperPrefab == null || existing.mixamoBotPrefab == null || existing.roundOneClip == null || existing.mainAudioMixer == null || existing.sfxMixerGroup == null || existing.voiceMixerGroup == null || existing.uiMixerGroup == null || existing.bulletHoleDecalMat == null || existing.scorchDecalMat == null || existing.blastFireballMat == null || existing.muzzleFlashMat == null || existing.botRifleMat == null)
                {
                    BuildOrSyncCatalog();
                }
            };
        }

        [MenuItem("Tools/Build or Sync Runtime Asset Catalog")]
        public static void BuildOrSyncCatalog()
        {
            if (!Directory.Exists(ResourcesDir))
            {
                Directory.CreateDirectory(ResourcesDir);
                AssetDatabase.Refresh();
            }

            RuntimeAssetCatalog catalog = AssetDatabase.LoadAssetAtPath<RuntimeAssetCatalog>(AssetPath);
            bool created = false;
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<RuntimeAssetCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
                created = true;
            }

            // Audio Mixer & Groups
            AudioMixer mixer = Load<AudioMixer>("Assets/Audio/Audio_Mixer/MainAudioMixer.mixer");
            if (mixer == null)
            {
                string[] guids = AssetDatabase.FindAssets("MainAudioMixer t:AudioMixer");
                if (guids != null && guids.Length > 0)
                {
                    mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }
            catalog.mainAudioMixer = mixer;
            if (mixer != null)
            {
                catalog.masterMixerGroup = FindExactGroup(mixer, "Master");
                catalog.sfxMixerGroup = FindExactGroup(mixer, "SFX");
                catalog.voiceMixerGroup = FindExactGroup(mixer, "Voice");
                catalog.uiMixerGroup = FindExactGroup(mixer, "UI");
            }
            else
            {
                catalog.masterMixerGroup = null;
                catalog.sfxMixerGroup = null;
                catalog.voiceMixerGroup = null;
                catalog.uiMixerGroup = null;
            }

            // Weapons & Equipment Prefabs
            catalog.sniperPrefab = Load<GameObject>("Assets/Models/Weapons/Sniper_AWP/Prefabs/Weapons/Weapons_PreSet/Recon_P_PreSet.prefab");
            catalog.awpOpticPrefab = Load<GameObject>("Assets/Models/Weapons/Sniper_AWP/Prefabs/Attachments/Optics/Optics_Recon/Optic_Recon_T.prefab");
            catalog.awpMuzzlePrefab = Load<GameObject>("Assets/Models/Weapons/Sniper_AWP/Prefabs/Attachments/Barrels/Muzzles_Recon/Muzzle_Recon_Brake_D.prefab");
            catalog.pistolPrefab = Load<GameObject>("Assets/Models/Weapons/Pistol/Prefabs/Weapons/Pistol_A.prefab");
            catalog.knifePrefab = Load<GameObject>("Assets/Models/Weapons/Knife/Prefabs/Knife_Blue/Knife_SciFi_Pack1_03_FREE.prefab");
            catalog.grenadePrefab = Load<GameObject>("Assets/Models/Props/Grenades/Prefabs/Cosmic_Retro_Grenades_Pack_2.prefab");
            catalog.c4Prefab = Load<GameObject>("Assets/Models/Props/Explosives/Prefabs/Dynamite_Multi.prefab");
            catalog.c4FallbackFbx = Load<GameObject>("Assets/Models/Props/Explosives/Models/Dynamite_Multi.fbx");

            // Bot & Arena Assets
            catalog.mixamoBotPrefab = Load<GameObject>("Assets/Models/Characters/Mixamo/Base/Idle.fbx");
            catalog.botAnimatorController = Load<RuntimeAnimatorController>("Assets/Models/Characters/Mixamo/Player_AnimatorController.controller");
            catalog.woodBrightMat = Load<Material>("Assets/Models/Props/WoodCrates/Materials/Wood_bright.mat");
            catalog.woodDarkMat = Load<Material>("Assets/Models/Props/WoodCrates/Materials/Wood_dark.mat");
            catalog.botRifleMat = Load<Material>("Assets/Models/Characters/Mixamo/Materials/Mat_BotRifle.mat");

            // VFX & URP Decal Materials
            catalog.bulletHoleDecalMat = Load<Material>("Assets/Materials/VFX/Mat_BulletHole_Decal.mat");
            catalog.scorchDecalMat = Load<Material>("Assets/Materials/VFX/Mat_Scorch_Decal.mat");
            catalog.blastFireballMat = Load<Material>("Assets/Materials/VFX/Mat_BlastFireball_Transparent.mat");
            catalog.shockwaveMat = Load<Material>("Assets/Materials/VFX/Mat_Shockwave_Additive.mat");
            catalog.smokeMat = Load<Material>("Assets/Materials/VFX/Mat_Smoke_Transparent.mat");
            catalog.muzzleFlashMat = Load<Material>("Assets/Materials/VFX/Mat_MuzzleFlash_Additive.mat");
            catalog.impactSparkMat = Load<Material>("Assets/Materials/VFX/Mat_ImpactSpark_Additive.mat");
            catalog.tracerMat = Load<Material>("Assets/Materials/VFX/Mat_Tracer_Additive.mat");

            // Rifle & Shared Combat SFX
            catalog.rifleShootSound = Load<AudioClip>("Assets/Audio/SFX/AK_Sound.wav");
            catalog.rifleReloadSound = Load<AudioClip>("Assets/Audio/SFX/Reload-sound.wav");
            catalog.rifleEquipSound = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/AssaultRifle/Foley/sfx_wpn_ar_foley_equip_01.wav");
            catalog.bulletImpactSound = Load<AudioClip>("Assets/Audio/SFX/Bullet_impact_2.wav");
            catalog.headshotSound = Load<AudioClip>("Assets/Audio/SFX/headshot.wav");
            catalog.fleshHitSound = Load<AudioClip>("Assets/Audio/SFX/hit-flesh.wav");

            // AWP Sniper SFX
            catalog.awpShootSound = Load<AudioClip>("Assets/Audio/SFX/AWP Sound Effect.wav");
            catalog.awpReloadSound = Load<AudioClip>("Assets/Audio/SFX/Csgo AWP Reload Sound effect.wav");
            catalog.awpScopeSound = Load<AudioClip>("Assets/Audio/SFX/Csgo AWP Scope in Sound effect.wav");

            // Pistol SFX
            AudioClip pistol01 = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav");
            AudioClip pistol02 = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_02.wav");
            AudioClip pistol03 = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_03.wav");
            catalog.pistolShootSound = pistol01;
            catalog.pistolShootVariations = new[] { pistol01, pistol02, pistol03 };
            catalog.pistolReloadSound = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_04_magIn.wav");
            catalog.pistolEquipSound = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_01.wav");

            // Knife SFX
            catalog.knifeEquipSound = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_02.wav");
            catalog.knifeFleshHitSound = catalog.fleshHitSound;
            catalog.knifeWorldHitSound = catalog.bulletImpactSound;

            // Grenade SFX
            catalog.grenadeThrowSound = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/GrenadeLauncher/sfx_wpn_gl_fire.wav");
            catalog.grenadeExplosionSound = Load<AudioClip>("Assets/Audio/Packs/FreeWeaponSFX_v1.1/GrenadeLauncher/sfx_wpn_gl_explosion.wav");
            catalog.grenadeEquipSound = catalog.knifeEquipSound;

            // Announcer Clips (22)
            const string annBase = "Assets/Audio/Announcer/";
            catalog.roundOneClip = Load<AudioClip>(annBase + "round_one.mp3");
            catalog.roundTwoClip = Load<AudioClip>(annBase + "round_two.mp3");
            catalog.roundThreeClip = Load<AudioClip>(annBase + "round_three.mp3");
            catalog.roundFourClip = Load<AudioClip>(annBase + "round_four.mp3");
            catalog.roundFiveClip = Load<AudioClip>(annBase + "round_five.mp3");
            catalog.roundGenericClip = Load<AudioClip>(annBase + "round_generic.mp3");
            catalog.matchPointClip = Load<AudioClip>(annBase + "match_point.mp3");
            catalog.finalRoundClip = Load<AudioClip>(annBase + "final_round.mp3");
            catalog.ctWinClip = Load<AudioClip>(annBase + "ct_win.mp3");
            catalog.tWinClip = Load<AudioClip>(annBase + "t_win.mp3");
            catalog.matchVictoryClip = Load<AudioClip>(annBase + "match_victory.mp3");
            catalog.matchDefeatClip = Load<AudioClip>(annBase + "match_defeat.mp3");

            catalog.bombPlantedClip = Load<AudioClip>(annBase + "bomb_planted.mp3");
            catalog.bombDefusedClip = Load<AudioClip>(annBase + "bomb_defused.mp3");
            catalog.tenSecondsClip = Load<AudioClip>(annBase + "ten_seconds.mp3");
            catalog.targetDestroyedClip = Load<AudioClip>(annBase + "target_destroyed.mp3");

            catalog.announcerHeadshotClip = Load<AudioClip>(annBase + "headshot.mp3");
            catalog.doubleKillClip = Load<AudioClip>(annBase + "double_kill.mp3");
            catalog.aceClip = Load<AudioClip>(annBase + "ace.mp3");
            catalog.knifeKillClip = Load<AudioClip>(annBase + "knife_kill.mp3");
            catalog.fragOutClip = Load<AudioClip>(annBase + "frag_out.mp3");
            catalog.defusingBombClip = Load<AudioClip>(annBase + "defusing_bomb.mp3");

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            Debug.Log($"[RuntimeAssetCatalogBuilder] {(created ? "Membuat" : "Menyinkronkan")} {AssetPath} selesai.");
        }

        private static AudioMixerGroup FindExactGroup(AudioMixer mixer, string groupName)
        {
            AudioMixerGroup[] matches = mixer.FindMatchingGroups(groupName);
            if (matches != null)
            {
                for (int i = 0; i < matches.Length; i++)
                {
                    if (matches[i] != null && matches[i].name == groupName)
                    {
                        return matches[i];
                    }
                }
            }
            Debug.LogWarning($"[RuntimeAssetCatalogBuilder] AudioMixerGroup '{groupName}' tidak ditemukan di {mixer.name}");
            return null;
        }

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[RuntimeAssetCatalogBuilder] Aset tidak ditemukan: {path}");
            }
            return asset;
        }
    }
}
#endif
