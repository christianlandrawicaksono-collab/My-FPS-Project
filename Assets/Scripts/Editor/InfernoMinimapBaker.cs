#if UNITY_EDITOR
using System;
using System.IO;
using FPSFramework.Combat;
using UnityEditor;
using UnityEngine;

namespace FPSFramework.EditorTools
{
    /// <summary>
    /// Editor baker untuk menghasilkan tekstur radar top-down arsitektural de_inferno (CS2-style)
    /// dan tekstur aperture teropong AWP di luar SpriteAtlas UI_Core agar atlas tetap ramping.
    /// </summary>
    public static class InfernoMinimapBaker
    {
        public const string MinimapPath = "Assets/UI/Minimap/minimap_inferno.png";
        public const string ScopeAperturePath = "Assets/UI/Textures/ui_scope_aperture.png";
        public const string DamageVignettePath = "Assets/UI/Textures/ui_damage_vignette.png";

        // Exact world mapping shared with UIThemeConfig / RadarView
        public static readonly Vector2 WorldCenterXZ = new Vector2(0f, 32.5f);
        public const float WorldSize = 86f; // Covers X[-43..43], Z[-10.5..75.5] (playable [-30..30] x [-5..70])
        private const int Resolution = 512;

        private enum PixelLayer : byte
        {
            Void = 0,
            Floor = 1,
            FloorCourtyard = 2,
            FloorElevated = 3,
            Stairs = 4,
            Water = 5,
            Cover = 6,
            Wall = 7,
            Pillar = 8
        }

        [MenuItem("Project Retake/UI/Bake de_inferno Minimap & Scope Aperture")]
        public static void BakeMenu()
        {
            Debug.Log("[InfernoMinimapBaker] " + BakeAll());
        }

        public static string BakeAll()
        {
            EnsureDir("Assets/UI/Minimap");
            EnsureDir("Assets/UI/Textures");

            BakeMinimap(MinimapPath);
            BakeScopeAperture(ScopeAperturePath, 1024);
            BakeDamageVignette(DamageVignettePath, 512);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureTextureAsSprite(MinimapPath, 512, TextureWrapMode.Clamp, FilterMode.Bilinear);
            ConfigureTextureAsSprite(ScopeAperturePath, 1024, TextureWrapMode.Clamp, FilterMode.Bilinear);
            ConfigureTextureAsSprite(DamageVignettePath, 512, TextureWrapMode.Clamp, FilterMode.Bilinear);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return $"Baked {MinimapPath} (center={WorldCenterXZ}, size={WorldSize}m), {ScopeAperturePath} & {DamageVignettePath}.";
        }

        private static void BakeMinimap(string outputPath)
        {
            GameObject arena = GameObject.Find(TacticalArenaBuilder.ArenaRootName);
            Transform arenaRoot = arena != null ? arena.transform : null;

            PixelLayer[] layers = new PixelLayer[Resolution * Resolution];
            float[] heights = new float[Resolution * Resolution];
            float minX = WorldCenterXZ.x - WorldSize * 0.5f;
            float minZ = WorldCenterXZ.y - WorldSize * 0.5f;
            float step = WorldSize / Resolution;

            // Playable interior bounds (Outer walls sit right around ±30 and -5..70)
            const float playMinX = -31.2f;
            const float playMaxX = 31.2f;
            const float playMinZ = -6.2f;
            const float playMaxZ = 71.2f;

            // Temporarily cache Physics autoSync not needed; RaycastAll works on existing scene colliders.
            RaycastHit[] hitBuffer = new RaycastHit[32];

            for (int py = 0; py < Resolution; py++)
            {
                float wz = minZ + (py + 0.5f) * step;
                bool insideZ = wz >= playMinZ && wz <= playMaxZ;

                for (int px = 0; px < Resolution; px++)
                {
                    int idx = py * Resolution + px;
                    float wx = minX + (px + 0.5f) * step;

                    if (!insideZ || wx < playMinX || wx > playMaxX)
                    {
                        layers[idx] = PixelLayer.Void;
                        continue;
                    }

                    Vector3 origin = new Vector3(wx, 22f, wz);
                    int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuffer, 26f, ~0, QueryTriggerInteraction.Ignore);

                    PixelLayer bestLayer = PixelLayer.Floor;
                    float bestY = -1f;
                    int bestPriority = 0;

                    for (int h = 0; h < hitCount; h++)
                    {
                        Collider col = hitBuffer[h].collider;
                        if (col == null) continue;
                        Transform t = col.transform;

                        if (arenaRoot != null && !t.IsChildOf(arenaRoot)) continue;

                        string name = GetHierarchyTag(t, arenaRoot);
                        if (ShouldIgnoreCollider(name)) continue;

                        float hy = hitBuffer[h].point.y;
                        if (hy < -0.5f) continue;

                        PixelLayer classified = ClassifyHit(name, hy, hitBuffer[h].normal.y, wx, wz);
                        int prio = GetLayerPriority(classified);

                        if (prio > bestPriority || (prio == bestPriority && hy > bestY))
                        {
                            bestPriority = prio;
                            bestLayer = classified;
                            bestY = hy;
                        }
                    }

                    // Keep interior perimeter outside outer walls clean void
                    if (wx < -30.1f || wx > 30.1f || wz < -5.1f || wz > 70.1f)
                    {
                        if (bestLayer != PixelLayer.Wall && bestLayer != PixelLayer.Pillar)
                        {
                            bestLayer = PixelLayer.Void;
                        }
                    }

                    layers[idx] = bestLayer;
                    heights[idx] = bestY;
                }
            }

            // Palette — Tactical Tuscan Glass architectural radar
            Color32 colVoid = new Color32(11, 14, 18, 0);
            Color32 colFloor = new Color32(43, 51, 62, 255);
            Color32 colFloorCourtyard = new Color32(55, 65, 79, 255);
            Color32 colFloorElevated = new Color32(72, 84, 100, 255);
            Color32 colStairs = new Color32(84, 96, 114, 255);
            Color32 colWater = new Color32(56, 126, 168, 255);
            Color32 colWaterRim = new Color32(118, 132, 148, 255);
            Color32 colCover = new Color32(104, 114, 126, 255);
            Color32 colCoverEdge = new Color32(30, 36, 44, 255);
            Color32 colWall = new Color32(17, 21, 27, 255);
            Color32 colWallRim = new Color32(138, 152, 170, 255);
            Color32 colPillar = new Color32(146, 158, 172, 255);

            Color32[] pixels = new Color32[Resolution * Resolution];

            for (int py = 0; py < Resolution; py++)
            {
                float wz = minZ + (py + 0.5f) * step;
                for (int px = 0; px < Resolution; px++)
                {
                    int idx = py * Resolution + px;
                    float wx = minX + (px + 0.5f) * step;
                    PixelLayer layer = layers[idx];

                    if (layer == PixelLayer.Void)
                    {
                        pixels[idx] = colVoid;
                        continue;
                    }

                    Color32 c = layer switch
                    {
                        PixelLayer.FloorCourtyard => colFloorCourtyard,
                        PixelLayer.FloorElevated => colFloorElevated,
                        PixelLayer.Stairs => (((int)(wz * 2.6f) & 1) == 0 ? colStairs : new Color32(66, 76, 92, 255)),
                        PixelLayer.Water => colWater,
                        PixelLayer.Cover => colCover,
                        PixelLayer.Wall => colWall,
                        PixelLayer.Pillar => colPillar,
                        _ => colFloor
                    };

                    // Crisp architectural outline where walls/pillars meet walkable floor
                    if (layer == PixelLayer.Wall && IsAdjacentToWalkable(layers, px, py, 2))
                    {
                        c = colWallRim;
                    }
                    else if (layer == PixelLayer.Cover && IsAdjacentToLower(layers, px, py, PixelLayer.Cover, 1))
                    {
                        c = colCoverEdge;
                    }
                    else if (layer == PixelLayer.Water && IsAdjacentToDifferent(layers, px, py, PixelLayer.Water, 2))
                    {
                        c = colWaterRim;
                    }
                    else if ((layer == PixelLayer.Floor || layer == PixelLayer.FloorCourtyard || layer == PixelLayer.FloorElevated)
                             && IsOnMeterGrid(wx, wz, 10f, step * 1.15f))
                    {
                        // Subtle 10m tactical grid overlay
                        c = Blend(c, new Color32(242, 239, 233, 255), 0.06f);
                    }

                    // Overlay amber border & subtle fill on PlantZone A & B
                    if (IsInsideSiteZone(wx, wz, 21.0f, 59.0f, 8.0f, 6.5f, out bool isBorderA))
                    {
                        if (layer != PixelLayer.Wall && layer != PixelLayer.Cover && layer != PixelLayer.Pillar)
                        {
                            c = isBorderA
                                ? new Color32(245, 166, 35, 255)
                                : Blend(c, new Color32(245, 166, 35, 255), 0.24f);
                        }
                    }
                    else if (IsInsideSiteZone(wx, wz, -18.5f, 51.0f, 6.0f, 6.0f, out bool isBorderB))
                    {
                        if (layer != PixelLayer.Wall && layer != PixelLayer.Cover && layer != PixelLayer.Pillar)
                        {
                            c = isBorderB
                                ? new Color32(245, 166, 35, 255)
                                : Blend(c, new Color32(245, 166, 35, 255), 0.24f);
                        }
                    }

                    // Subtle CT Spawn (blue) & T Spawn (terracotta) floor tint pads
                    if (layer == PixelLayer.FloorCourtyard || layer == PixelLayer.Floor)
                    {
                        float dCT = Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, 66f));
                        if (dCT < 4.2f)
                        {
                            float w = (1f - dCT / 4.2f) * 0.22f;
                            c = Blend(c, new Color32(95, 168, 255, 255), w);
                        }
                        float dT = Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, 2f));
                        if (dT < 4.2f)
                        {
                            float w = (1f - dT / 4.2f) * 0.20f;
                            c = Blend(c, new Color32(232, 93, 74, 255), w);
                        }
                    }

                    pixels[idx] = c;
                }
            }

            Texture2D tex = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static string GetHierarchyTag(Transform t, Transform arenaRoot)
        {
            string n = t.name;
            Transform cur = t.parent;
            int depth = 0;
            while (cur != null && cur != arenaRoot && depth < 3)
            {
                if (cur.name == "Structure_ProBuilder" || cur.name == "Architecture_Trim" || cur.name == "Props_Cover_Decor")
                    break;
                n = cur.name + "/" + n;
                cur = cur.parent;
                depth++;
            }
            return n;
        }

        private static bool ShouldIgnoreCollider(string tag)
        {
            return tag.Contains("Outskirts")
                || tag.Contains("Roof")
                || tag.Contains("Ceiling")
                || tag.Contains("Lantern")
                || tag.Contains("WallSign")
                || tag.Contains("Window")
                || tag.Contains("Win_")
                || tag.Contains("Bush")
                || tag.Contains("FlowerPot")
                || tag.Contains("Trash")
                || tag.Contains("Antenna")
                || tag.Contains("PlantZone")
                || tag.Contains("Lintel")
                || tag.Contains("Coping")
                || tag.Contains("Cap")
                || tag.Contains("Beam")
                || tag.Contains("Arch_Cap")
                || tag.Contains("_Arch/")
                || tag.EndsWith("_Arch")
                || tag.Contains("Aps_Wall_North_Top")
                || tag.Contains("Aps_Wall_South_Top")
                || tag.Contains("Gate_Banana") && !tag.Contains("Pier")
                || tag.Contains("Gate_LaneA") && !tag.Contains("Pier")
                || tag.Contains("Gate_Mid") && !tag.Contains("Pier")
                || tag.Contains("Player_Capsule")
                || tag.Contains("Enemy_Bot");
        }

        private static PixelLayer ClassifyHit(string tag, float y, float normalY, float wx, float wz)
        {
            if (tag.Contains("Inferno_Fountain_SiteB"))
            {
                float d = Vector2.Distance(new Vector2(wx, wz), new Vector2(-23.5f, 57.0f));
                return d <= 2.1f ? PixelLayer.Water : PixelLayer.Pillar;
            }

            if (tag.Contains("StoneStep") || tag.Contains("SmoothRamp"))
            {
                return PixelLayer.Stairs;
            }

            if (tag.Contains("SecondFloor_Deck") || tag.Contains("Balcony_Deck") || tag.Contains("BottomLanding"))
            {
                return PixelLayer.FloorElevated;
            }

            if (tag.Contains("BSite_Courtyard_Floor") || tag.Contains("SiteA_Paved_Floor") || tag.Contains("CTSpawn_PavedDeck") || tag.Contains("Aps_Ground_Paving"))
            {
                return PixelLayer.FloorCourtyard;
            }

            if (tag.Contains("Inferno_Floor"))
            {
                return PixelLayer.Floor;
            }

            if (tag.Contains("Pillar") || tag.Contains("Pier") || tag.Contains("Pilaster"))
            {
                return PixelLayer.Pillar;
            }

            if (tag.Contains("Wall") || tag.Contains("Divider") || tag.Contains("Wing_") || tag.Contains("Resident") || tag.Contains("Parapet") || tag.Contains("Rail"))
            {
                if (tag.Contains("HalfWall")) return PixelLayer.Cover;
                if (tag.Contains("StoneRail") || tag.Contains("Graveyard_Rail") || tag.Contains("Balcony_Rail")) return PixelLayer.Pillar;
                return PixelLayer.Wall;
            }

            if (tag.Contains("Crate") || tag.Contains("Box") || tag.Contains("Triple") || tag.Contains("Coffin")
                || tag.Contains("Barrel") || tag.Contains("Car") || tag.Contains("Planter") || tag.Contains("Desk")
                || tag.Contains("Cabinet") || tag.Contains("Supply") || tag.Contains("Cover") || tag.Contains("Bench")
                || tag.Contains("VasePedestal") || tag.Contains("Fence") || tag.Contains("Intel"))
            {
                return PixelLayer.Cover;
            }

            if (y > 2.2f || normalY < 0.65f)
            {
                return PixelLayer.Wall;
            }

            return y > 0.45f ? PixelLayer.Cover : PixelLayer.Floor;
        }

        private static int GetLayerPriority(PixelLayer layer)
        {
            return layer switch
            {
                PixelLayer.Void => 0,
                PixelLayer.Floor => 1,
                PixelLayer.FloorCourtyard => 2,
                PixelLayer.FloorElevated => 3,
                PixelLayer.Stairs => 4,
                PixelLayer.Water => 5,
                PixelLayer.Cover => 6,
                PixelLayer.Pillar => 7,
                PixelLayer.Wall => 8,
                _ => 0
            };
        }

        private static bool IsAdjacentToWalkable(PixelLayer[] layers, int px, int py, int r)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int ny = py + dy;
                if (ny < 0 || ny >= Resolution) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = px + dx;
                    if (nx < 0 || nx >= Resolution) continue;
                    PixelLayer l = layers[ny * Resolution + nx];
                    if (l == PixelLayer.Floor || l == PixelLayer.FloorCourtyard || l == PixelLayer.FloorElevated || l == PixelLayer.Stairs || l == PixelLayer.Water)
                        return true;
                }
            }
            return false;
        }

        private static bool IsAdjacentToLower(PixelLayer[] layers, int px, int py, PixelLayer self, int r)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int ny = py + dy;
                if (ny < 0 || ny >= Resolution) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = px + dx;
                    if (nx < 0 || nx >= Resolution) continue;
                    if (layers[ny * Resolution + nx] < self) return true;
                }
            }
            return false;
        }

        private static bool IsAdjacentToDifferent(PixelLayer[] layers, int px, int py, PixelLayer self, int r)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int ny = py + dy;
                if (ny < 0 || ny >= Resolution) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = px + dx;
                    if (nx < 0 || nx >= Resolution) continue;
                    if (layers[ny * Resolution + nx] != self) return true;
                }
            }
            return false;
        }

        private static bool IsOnMeterGrid(float wx, float wz, float spacing, float halfThick)
        {
            float mx = Mathf.Abs(Mathf.Repeat(wx + spacing * 0.5f, spacing) - spacing * 0.5f);
            float mz = Mathf.Abs(Mathf.Repeat(wz + spacing * 0.5f, spacing) - spacing * 0.5f);
            return mx <= halfThick || mz <= halfThick;
        }

        private static bool IsInsideSiteZone(float wx, float wz, float cx, float cz, float sx, float sz, out bool isBorder)
        {
            float dx = Mathf.Abs(wx - cx);
            float dz = Mathf.Abs(wz - cz);
            float hx = sx * 0.5f;
            float hz = sz * 0.5f;
            if (dx <= hx && dz <= hz)
            {
                isBorder = (hx - dx <= 0.24f) || (hz - dz <= 0.24f);
                return true;
            }
            isBorder = false;
            return false;
        }

        private static Color32 Blend(Color32 a, Color32 b, float t)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.r, b.r, t)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.g, b.g, t)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.b, b.b, t)),
                255);
        }

        private static void BakeScopeAperture(string outputPath, int size)
        {
            Color32[] pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float outerR = size * 0.5f - 2f;
            float aaWidth = 3.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    byte alpha;
                    if (dist < outerR - 36f)
                    {
                        alpha = 0;
                    }
                    else if (dist < outerR - aaWidth)
                    {
                        // Subtle inner optical lens darkening right at the rim
                        float vt = (dist - (outerR - 36f)) / (36f - aaWidth);
                        alpha = (byte)Mathf.RoundToInt(vt * vt * 115f);
                    }
                    else if (dist < outerR)
                    {
                        float t = Mathf.Clamp01((dist - (outerR - aaWidth)) / aaWidth);
                        alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(115f, 255f, t));
                    }
                    else
                    {
                        alpha = 255;
                    }

                    pixels[y * size + x] = new Color32(0, 0, 0, alpha);
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void BakeDamageVignette(string outputPath, int size)
        {
            Color32[] pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv * 2f - 1f;
                    // Elliptical radial falloff: crystal-clear center, strong crimson edges
                    float r = Mathf.Sqrt(nx * nx * 0.92f + ny * ny * 1.08f);
                    float edge = Mathf.Clamp01((r - 0.56f) / 0.62f);
                    float alpha = edge * edge * (3f - 2f * edge);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ConfigureTextureAsSprite(string path, int maxSize, TextureWrapMode wrap, FilterMode filter)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = wrap;
            importer.filterMode = filter;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
    }
}
#endif
