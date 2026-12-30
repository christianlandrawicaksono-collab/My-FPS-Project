// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:PREBUILD]
// Option A: Built-in Data (includeInBuild = true) for Core UI sprites.
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace FPSFramework.EditorTools
{
    public class UISpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        public const string AtlasPath = "Assets/UI/Atlases/UI_Core.spriteatlasv2";
        public static readonly string[] SourceFolders = { "Assets/UI/Icons", "Assets/UI/Sprites" };

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureCoreAtlas();
        }

        public static void EnsureCoreAtlas()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            string dir = Path.GetDirectoryName(AtlasPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string[] existingFolders = SourceFolders.Where(AssetDatabase.IsValidFolder).ToArray();
            if (existingFolders.Length == 0)
            {
                Debug.LogWarning("[UISpriteAtlasPrebuild] No UI sprite folders found.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Sprite", existingFolders);
            Object[] sprites = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.StartsWith("Assets/") && !p.Contains("/Packages/"))
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>)
                .Where(s => s != null)
                .Cast<Object>()
                .ToArray();

            if (sprites.Length == 0)
            {
                Debug.LogWarning("[UISpriteAtlasPrebuild] No Sprite assets found under UI folders.");
                return;
            }

            SpriteAtlasAsset atlasAsset;
            if (File.Exists(AtlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(AtlasPath);
                SpriteAtlas runtimeAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
                if (runtimeAtlas != null)
                {
                    Object[] oldPackables = runtimeAtlas.GetPackables();
                    if (oldPackables != null && oldPackables.Length > 0)
                    {
                        atlasAsset.Remove(oldPackables);
                    }
                }
            }
            else
            {
                atlasAsset = new SpriteAtlasAsset();
            }

            atlasAsset.Add(sprites);
            SpriteAtlasAsset.Save(atlasAsset, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath);

            SpriteAtlasImporter importer = AssetImporter.GetAtPath(AtlasPath) as SpriteAtlasImporter;
            if (importer != null)
            {
                var texSettings = importer.textureSettings;
                texSettings.filterMode = FilterMode.Bilinear;
                texSettings.generateMipMaps = false;
                texSettings.sRGB = true;
                importer.textureSettings = texSettings;

                var packSettings = importer.packingSettings;
                packSettings.padding = 4;
                packSettings.enableTightPacking = false;
                packSettings.enableRotation = false;
                packSettings.enableAlphaDilation = true;
                importer.packingSettings = packSettings;

                importer.includeInBuild = true;
                importer.SaveAndReimport();
            }

            AssetDatabase.SaveAssets();
        }
    }
}
#endif
