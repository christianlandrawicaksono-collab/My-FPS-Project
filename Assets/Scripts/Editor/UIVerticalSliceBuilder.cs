#if UNITY_EDITOR
using System.IO;
using System.Text;
using Coffee.UIEffects;
using FPSFramework.Combat;
using FPSFramework.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace FPSFramework.EditorTools
{
    /// <summary>
    /// Editor builder untuk Fase 5.2 Batch 5.2.1 (Vertical Slice):
    /// 1. Generate sprite struktural anti-aliased 9-slice & radial (Assets/UI/Sprites/).
    /// 2. Konfigurasi import settings seluruh ikon & sprite UI.
    /// 3. Bake TMP SDF FontAssets statis (Chakra Petch SemiBold/Bold & Inter Regular/Medium).
    /// 4. Build SpriteAtlas V2 (UI_Core.spriteatlasv2) melalui UISpriteAtlasPrebuild.
    /// 5. Buat/update Assets/Resources/UIThemeConfig.asset.
    /// 6. Bangun prefab TacticalButton, MainMenu_Screen, BuyWheel_Screen, ProjectRetake_UICanvas & wire ke Training.unity.
    /// </summary>
    public static class UIVerticalSliceBuilder
    {
        private const string SpritesDir = "Assets/UI/Sprites";
        private const string IconsDir = "Assets/UI/Icons";
        private const string FontsDir = "Assets/UI/Fonts";
        private const string AudioDir = "Assets/UI/Audio";
        private const string PrefabsDir = "Assets/UI/Prefabs";
        private const string ThemeAssetPath = "Assets/Resources/UIThemeConfig.asset";

        private const string AsciiWithSymbols =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u00B7\u2013\u2014\u2192";

        public static string BuildAll()
        {
            StringBuilder log = new StringBuilder();

            EnsureDir(SpritesDir);
            EnsureDir(PrefabsDir);
            EnsureDir("Assets/Resources");

            // 1. Generate structural crisp sprites
            GenerateChamferPanelSprite(SpritesDir + "/ui_chamfer_panel.png", 128, 128, 14f, 0f, true);
            GenerateChamferPanelSprite(SpritesDir + "/ui_chamfer_border.png", 128, 128, 14f, 2.6f, false);
            GenerateChamferPanelSprite(SpritesDir + "/ui_chamfer_badge.png", 96, 40, 8f, 0f, true);
            GenerateCircleDiscSprite(SpritesDir + "/ui_radial_hub.png", 512, 0.96f, 0.012f);
            GenerateRingSprite(SpritesDir + "/ui_radial_ring.png", 512, 0.86f, 0.93f);
            GenerateSoftGlowSprite(SpritesDir + "/ui_soft_glow.png", 256);
            GenerateLeftGradientSprite(SpritesDir + "/ui_left_glass_gradient.png", 256, 64);
            GenerateChamferPanelSprite(SpritesDir + "/ui_keycap_bg.png", 64, 64, 9f, 0f, true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            log.AppendLine("Generated 8 structural UI sprites.");

            // 2. Configure texture importers (Sprite, no mipmaps, 9-slice borders)
            ConfigureSpriteImporter(SpritesDir + "/ui_chamfer_panel.png", new Vector4(22, 22, 22, 22), 512);
            ConfigureSpriteImporter(SpritesDir + "/ui_chamfer_border.png", new Vector4(22, 22, 22, 22), 512);
            ConfigureSpriteImporter(SpritesDir + "/ui_chamfer_badge.png", new Vector4(14, 10, 14, 10), 256);
            ConfigureSpriteImporter(SpritesDir + "/ui_keycap_bg.png", new Vector4(12, 12, 12, 12), 128);
            ConfigureSpriteImporter(SpritesDir + "/ui_radial_hub.png", Vector4.zero, 512);
            ConfigureSpriteImporter(SpritesDir + "/ui_radial_ring.png", Vector4.zero, 512);
            ConfigureSpriteImporter(SpritesDir + "/ui_soft_glow.png", Vector4.zero, 256);
            ConfigureSpriteImporter(SpritesDir + "/ui_left_glass_gradient.png", Vector4.zero, 256);

            string[] iconFiles = Directory.Exists(IconsDir) ? Directory.GetFiles(IconsDir, "*.png") : new string[0];
            foreach (string f in iconFiles)
            {
                string norm = f.Replace("\\", "/");
                ConfigureSpriteImporter(norm, Vector4.zero, 256);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            log.AppendLine($"Configured sprite importers ({iconFiles.Length} icons).");

            // 3. Configure UI audio importers (DecompressOnLoad, mono/force stereo safe, fast UI playback)
            string[] audioFiles = Directory.Exists(AudioDir) ? Directory.GetFiles(AudioDir, "*.wav") : new string[0];
            foreach (string f in audioFiles)
            {
                ConfigureAudioImporter(f.Replace("\\", "/"));
            }

            // 4. Create static TMP SDF Font Assets (10% padding/sampling ratio, Scale=1.0, SDF16)
            TMP_FontAsset cpSemiBold = CreateOrLoadStaticTMPFont(
                FontsDir + "/ChakraPetch/ChakraPetch-SemiBold.ttf",
                FontsDir + "/ChakraPetch/ChakraPetch-SemiBold SDF.asset",
                80, 8, 1024);
            TMP_FontAsset cpBold = CreateOrLoadStaticTMPFont(
                FontsDir + "/ChakraPetch/ChakraPetch-Bold.ttf",
                FontsDir + "/ChakraPetch/ChakraPetch-Bold SDF.asset",
                80, 8, 1024);
            TMP_FontAsset interReg = CreateOrLoadStaticTMPFont(
                FontsDir + "/Inter/Inter-Regular.ttf",
                FontsDir + "/Inter/Inter-Regular SDF.asset",
                80, 8, 1024);
            TMP_FontAsset interMed = CreateOrLoadStaticTMPFont(
                FontsDir + "/Inter/Inter-Medium.ttf",
                FontsDir + "/Inter/Inter-Medium SDF.asset",
                80, 8, 1024);
            log.AppendLine($"TMP SDF ready: CP_SB={(cpSemiBold != null)}, CP_B={(cpBold != null)}, Inter_R={(interReg != null)}, Inter_M={(interMed != null)}");

            // 5. Build SpriteAtlas V2 & verify packing
            UISpriteAtlasPrebuild.EnsureCoreAtlas();
            SpriteAtlas coreAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(UISpriteAtlasPrebuild.AtlasPath);
            if (coreAtlas != null)
            {
                SpriteAtlasUtility.PackAtlases(new[] { coreAtlas }, EditorUserBuildSettings.activeBuildTarget, false);
                log.AppendLine($"SpriteAtlasV2 packed: mode={EditorSettings.spritePackerMode}, spriteCount={coreAtlas.spriteCount}");
            }

            // 6. Build/sync UIThemeConfig.asset
            UIThemeConfig theme = BuildThemeAsset(cpSemiBold, cpBold, interReg, interMed);
            log.AppendLine($"UIThemeConfig synced: {ThemeAssetPath}");

            // 7. Build TacticalButton prefab
            GameObject buttonPrefab = BuildTacticalButtonPrefab(theme);
            log.AppendLine($"TacticalButton prefab saved.");

            // 8. Build MainMenu, BuyWheel & Root Canvas in active scene + save prefabs
            BuildSceneCanvasAndPrefabs(theme, buttonPrefab);
            log.AppendLine("ProjectRetake_UICanvas + EventSystem wired into Training.unity & prefabs saved.");

            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        private static UIThemeConfig BuildThemeAsset(TMP_FontAsset cpSB, TMP_FontAsset cpB, TMP_FontAsset interR, TMP_FontAsset interM)
        {
            UIThemeConfig theme = AssetDatabase.LoadAssetAtPath<UIThemeConfig>(ThemeAssetPath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UIThemeConfig>();
                AssetDatabase.CreateAsset(theme, ThemeAssetPath);
            }

            theme.fontDisplaySemiBold = cpSB;
            theme.fontDisplayBold = cpB;
            theme.fontBodyRegular = interR;
            theme.fontBodyMedium = interM;

            theme.chamferPanelSprite = LoadSprite(SpritesDir + "/ui_chamfer_panel.png");
            theme.chamferBorderSprite = LoadSprite(SpritesDir + "/ui_chamfer_border.png");
            theme.chamferBadgeSprite = LoadSprite(SpritesDir + "/ui_chamfer_badge.png");
            theme.radialHubSprite = LoadSprite(SpritesDir + "/ui_radial_hub.png");
            theme.radialRingSprite = LoadSprite(SpritesDir + "/ui_radial_ring.png");
            theme.softGlowSprite = LoadSprite(SpritesDir + "/ui_soft_glow.png");
            theme.gradientLeftPanelSprite = LoadSprite(SpritesDir + "/ui_left_glass_gradient.png");
            theme.keycapBgSprite = LoadSprite(SpritesDir + "/ui_keycap_bg.png");

            theme.iconGear = LoadSprite(IconsDir + "/icon_gear.png");
            theme.iconKevlar = LoadSprite(IconsDir + "/icon_kevlar.png");
            theme.iconHelmet = LoadSprite(IconsDir + "/icon_helmet.png");
            theme.iconKevlarHelmet = LoadSprite(IconsDir + "/icon_kevlar_helmet.png");
            theme.iconDefuseKit = LoadSprite(IconsDir + "/icon_defuse_kit.png");
            theme.iconSMG = LoadSprite(IconsDir + "/icon_smg.png");
            theme.iconAWP = LoadSprite(IconsDir + "/icon_awp.png");
            theme.iconPistol = LoadSprite(IconsDir + "/icon_pistol.png");
            theme.iconKnife = LoadSprite(IconsDir + "/icon_knife.png");
            theme.iconAmmo = LoadSprite(IconsDir + "/icon_ammo.png");
            theme.iconGrenade = LoadSprite(IconsDir + "/icon_grenade.png");
            theme.iconC4 = LoadSprite(IconsDir + "/icon_c4.png");
            theme.iconHeadshot = LoadSprite(IconsDir + "/icon_headshot.png");
            theme.iconSkull = LoadSprite(IconsDir + "/icon_skull.png");
            theme.iconLock = LoadSprite(IconsDir + "/icon_lock.png");
            theme.iconQuickBuy = LoadSprite(IconsDir + "/icon_quick_buy.png");

            theme.sfxHoverTick = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/ui_hover_tick.wav");
            theme.sfxClickConfirm = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/ui_click_confirm.wav");
            theme.sfxBackCancel = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/ui_back_cancel.wav");
            theme.sfxBuySuccess = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/ui_buy_success.wav");
            theme.sfxBuyDenied = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/ui_buy_denied.wav");
            theme.sfxWheelTick = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/ui_wheel_tick.wav");

            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        private static GameObject BuildTacticalButtonPrefab(UIThemeConfig theme)
        {
            GameObject root = new GameObject("TacticalButton", typeof(RectTransform), typeof(CanvasGroup), typeof(UnityEngine.UI.Image), typeof(TacticalButton));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(440f, 68f);

            CanvasGroup cg = root.GetComponent<CanvasGroup>();
            UnityEngine.UI.Image bg = root.GetComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferPanelSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = theme.glassButtonNormal;
            bg.raycastTarget = true;

            // Subtle UIEffect vertical sheen on container? Keep base crisp; dedicated shine sweep overlay!
            GameObject borderGo = CreateUIObject("Border", root.transform);
            StretchFull(borderGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image borderImg = borderGo.AddComponent<UnityEngine.UI.Image>();
            borderImg.sprite = theme.chamferBorderSprite;
            borderImg.type = UnityEngine.UI.Image.Type.Sliced;
            borderImg.color = theme.borderSubtle;
            borderImg.raycastTarget = false;

            // Shine sweep layer using UIEffect TransitionFilter.Shiny (on Image, zero TMP warnings!)
            GameObject shineGo = CreateUIObject("ShineSweep", root.transform);
            StretchFull(shineGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image shineImg = shineGo.AddComponent<UnityEngine.UI.Image>();
            shineImg.sprite = theme.chamferPanelSprite;
            shineImg.type = UnityEngine.UI.Image.Type.Sliced;
            shineImg.color = new Color(1f, 0.96f, 0.88f, 0.14f);
            shineImg.raycastTarget = false;
            shineImg.enabled = false;
            UIEffect shineFx = shineGo.AddComponent<UIEffect>();
            shineFx.transitionFilter = TransitionFilter.Shiny;
            shineFx.transitionRate = 0f;
            shineFx.transitionWidth = 0.24f;
            shineFx.transitionSoftness = 0.45f;
            shineFx.transitionRotation = 25f;
            shineFx.transitionColor = theme.accentAmber;
            shineFx.transitionColorFilter = ColorFilter.Additive;

            // Left Amber Accent Bar (pivoted left so scaleX 0 -> 1 grows from edge)
            GameObject accentGo = CreateUIObject("LeftAccentBar", root.transform);
            RectTransform accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 0.14f);
            accentRt.anchorMax = new Vector2(0f, 0.86f);
            accentRt.pivot = new Vector2(0f, 0.5f);
            accentRt.anchoredPosition = new Vector2(0f, 0f);
            accentRt.sizeDelta = new Vector2(4.5f, 0f);
            UnityEngine.UI.Image accentImg = accentGo.AddComponent<UnityEngine.UI.Image>();
            accentImg.color = theme.accentAmber;
            accentImg.raycastTarget = false;

            // Content group (shifts +6px right on hover)
            GameObject contentGo = CreateUIObject("Content", root.transform);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 0f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.offsetMin = new Vector2(24f, 6f);
            contentRt.offsetMax = new Vector2(-18f, -6f);

            TextMeshProUGUI titleTmp = CreateTMP("TitleText", contentGo.transform, theme.fontDisplayBold, 21f, theme.textPrimary, TextAlignmentOptions.Left);
            RectTransform tRt = titleTmp.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.44f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            titleTmp.characterSpacing = 2.5f;
            titleTmp.text = "ACTION";

            TextMeshProUGUI subTmp = CreateTMP("SubtitleText", contentGo.transform, theme.fontBodyRegular, 13.5f, theme.textMuted, TextAlignmentOptions.Left);
            RectTransform sRt = subTmp.rectTransform;
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0.46f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            subTmp.text = "Description";

            TacticalButton btn = root.GetComponent<TacticalButton>();
            btn.WireReferences(theme, bg, borderImg, accentImg, shineImg, shineFx, contentRt, titleTmp, subTmp, cg);

            string prefabPath = PrefabsDir + "/TacticalButton.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildSceneCanvasAndPrefabs(UIThemeConfig theme, GameObject buttonPrefab)
        {
            // Clean previous canvas if rebuilding
            GameObject existing = GameObject.Find("ProjectRetake_UICanvas");
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            // Ensure single EventSystem with InputSystemUIInputModule
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
            StandaloneInputModule legacyMod = es.GetComponent<StandaloneInputModule>();
            if (legacyMod != null) Object.DestroyImmediate(legacyMod);
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            // Root Canvas
            GameObject canvasGo = new GameObject("ProjectRetake_UICanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster),
                typeof(AudioSource),
                typeof(UIAudioPlayer),
                typeof(UIRootController));

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            AudioSource uiAudioSrc = canvasGo.GetComponent<AudioSource>();
            uiAudioSrc.playOnAwake = false;
            uiAudioSrc.spatialBlend = 0f;
            RuntimeAssetCatalog.AssignMixerGroup(uiAudioSrc, RuntimeAssetCatalog.UIGroup);

            UIAudioPlayer audioPlayer = canvasGo.GetComponent<UIAudioPlayer>();
            audioPlayer.SetTheme(theme);

            // Build Main Menu Screen
            TacticalMainMenuView mainMenuView = BuildMainMenuScreen(canvasGo.transform, theme, buttonPrefab);
            PrefabUtility.SaveAsPrefabAsset(mainMenuView.gameObject, PrefabsDir + "/MainMenu_Screen.prefab");

            // Build Radial Buy Wheel Screen
            RadialBuyWheelView buyWheelView = BuildBuyWheelScreen(canvasGo.transform, theme, buttonPrefab);
            PrefabUtility.SaveAsPrefabAsset(buyWheelView.gameObject, PrefabsDir + "/BuyWheel_Screen.prefab");

            // Wire UIRootController
            UIRootController rootCtrl = canvasGo.GetComponent<UIRootController>();
            rootCtrl.WireReferences(theme, canvas, scaler, audioPlayer, mainMenuView, buyWheelView);

            PrefabUtility.SaveAsPrefabAsset(canvasGo, PrefabsDir + "/ProjectRetake_UICanvas.prefab");

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        private static TacticalMainMenuView BuildMainMenuScreen(Transform parent, UIThemeConfig theme, GameObject buttonPrefab)
        {
            GameObject screenGo = CreateUIObject("MainMenu_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            CanvasGroup rootCg = screenGo.AddComponent<CanvasGroup>();
            TacticalMainMenuView view = screenGo.AddComponent<TacticalMainMenuView>();

            // Soft full-width dark atmospheric gradient so de_inferno golden-hour shines on right 65%
            GameObject gradGo = CreateUIObject("AtmosphericGradient", screenGo.transform);
            RectTransform gradRt = gradGo.GetComponent<RectTransform>();
            gradRt.anchorMin = new Vector2(0f, 0f);
            gradRt.anchorMax = new Vector2(0f, 1f);
            gradRt.pivot = new Vector2(0f, 0.5f);
            gradRt.anchoredPosition = Vector2.zero;
            gradRt.sizeDelta = new Vector2(980f, 0f);
            UnityEngine.UI.Image gradImg = gradGo.AddComponent<UnityEngine.UI.Image>();
            gradImg.sprite = theme.gradientLeftPanelSprite;
            gradImg.color = new Color32(10, 13, 17, 232);
            gradImg.raycastTarget = false;

            // Left frosted glass column
            GameObject panelGo = CreateUIObject("LeftGlassPanel", screenGo.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(610f, 0f);

            UnityEngine.UI.Image panelBg = panelGo.AddComponent<UnityEngine.UI.Image>();
            panelBg.color = new Color32(15, 18, 22, 212); // Crisp Tuscan glass over sunlit roof
            panelBg.raycastTarget = true;

            // Subtle UIEffect vertical sheen gradation across the glass panel
            UIEffect panelFx = panelGo.AddComponent<UIEffect>();
            panelFx.gradationMode = GradationMode.VerticalGradient;
            panelFx.gradationColorFilter = GradationColorFilter.Multiply;
            panelFx.gradationIntensity = 0.25f;
            panelFx.gradationColor1 = new Color32(255, 240, 220, 255);
            panelFx.gradationColor2 = new Color32(150, 175, 205, 255);

            // Far-left thin amber vertical edge stripe
            GameObject edgeBar = CreateUIObject("AmberEdgeStripe", panelGo.transform);
            RectTransform edgeRt = edgeBar.GetComponent<RectTransform>();
            edgeRt.anchorMin = new Vector2(0f, 0f);
            edgeRt.anchorMax = new Vector2(0f, 1f);
            edgeRt.pivot = new Vector2(0f, 0.5f);
            edgeRt.sizeDelta = new Vector2(4f, 0f);
            UnityEngine.UI.Image edgeImg = edgeBar.AddComponent<UnityEngine.UI.Image>();
            edgeImg.color = theme.accentAmber;
            edgeImg.raycastTarget = false;

            // Right-edge subtle glass border hairline
            GameObject rightLine = CreateUIObject("RightGlassBorder", panelGo.transform);
            RectTransform rRt = rightLine.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1f, 0f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(1f, 0.5f);
            rRt.sizeDelta = new Vector2(1.5f, 0f);
            UnityEngine.UI.Image rImg = rightLine.AddComponent<UnityEngine.UI.Image>();
            rImg.color = theme.borderSubtle;
            rImg.raycastTarget = false;

            // Content column inside safe margins (x=72..512)
            float leftX = 74f;
            float colW = 456f;

            // Badge
            GameObject badgeGo = CreateUIObject("ProtocolBadge", panelGo.transform);
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(leftX, -138f);
            badgeRt.sizeDelta = new Vector2(304f, 32f);
            UnityEngine.UI.Image badgeBg = badgeGo.AddComponent<UnityEngine.UI.Image>();
            badgeBg.sprite = theme.chamferBadgeSprite;
            badgeBg.type = UnityEngine.UI.Image.Type.Sliced;
            badgeBg.color = new Color32(24, 28, 34, 220);
            badgeBg.raycastTarget = false;

            GameObject badgeBorderGo = CreateUIObject("BadgeBorder", badgeGo.transform);
            StretchFull(badgeBorderGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image badgeBorderImg = badgeBorderGo.AddComponent<UnityEngine.UI.Image>();
            badgeBorderImg.sprite = theme.chamferBorderSprite;
            badgeBorderImg.type = UnityEngine.UI.Image.Type.Sliced;
            badgeBorderImg.color = new Color(theme.accentAmber.r, theme.accentAmber.g, theme.accentAmber.b, 0.72f);
            badgeBorderImg.raycastTarget = false;

            GameObject dotGo = CreateUIObject("AmbientPulseDot", badgeGo.transform);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0f, 0.5f);
            dotRt.anchorMax = new Vector2(0f, 0.5f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.anchoredPosition = new Vector2(18f, 0f);
            dotRt.sizeDelta = new Vector2(7f, 7f);
            UnityEngine.UI.Image dotImg = dotGo.AddComponent<UnityEngine.UI.Image>();
            dotImg.color = theme.accentAmber;
            dotImg.raycastTarget = false;

            TextMeshProUGUI badgeTmp = CreateTMP("BadgeText", badgeGo.transform, theme.fontDisplaySemiBold, 13f, theme.accentAmber, TextAlignmentOptions.Left);
            RectTransform btRt = badgeTmp.rectTransform;
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.offsetMin = new Vector2(34f, 0f);
            btRt.offsetMax = new Vector2(-12f, 0f);
            badgeTmp.characterSpacing = 3f;
            badgeTmp.text = "COMPETITIVE ARENA PROTOCOL";

            // Game Title
            TextMeshProUGUI titleTmp = CreateTMP("TitleText", panelGo.transform, theme.fontDisplayBold, 60f, theme.textPrimary, TextAlignmentOptions.Left);
            RectTransform titleRt = titleTmp.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(leftX - 2f, -186f);
            titleRt.sizeDelta = new Vector2(colW + 40f, 74f);
            titleTmp.characterSpacing = 2.5f;
            titleTmp.text = "PROJECT RETAKE";

            // Subtitle (dynamic format + bot difficulty)
            TextMeshProUGUI subTmp = CreateTMP("SubtitleText", panelGo.transform, theme.fontDisplaySemiBold, 15.5f, new Color32(190, 200, 212, 255), TextAlignmentOptions.Left);
            RectTransform subRt = subTmp.rectTransform;
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(0f, 1f);
            subRt.pivot = new Vector2(0f, 1f);
            subRt.anchoredPosition = new Vector2(leftX, -262f);
            subRt.sizeDelta = new Vector2(colW + 20f, 26f);
            subTmp.characterSpacing = 1.6f;
            subTmp.text = "FIRST TO 3 WINS  ·  SHORT MATCH  //  BOTS: TACTICAL";

            // Horizontal divider + short amber bar
            GameObject divGo = CreateUIObject("HeaderDivider", panelGo.transform);
            RectTransform divRt = divGo.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(0f, 1f);
            divRt.pivot = new Vector2(0f, 1f);
            divRt.anchoredPosition = new Vector2(leftX, -304f);
            divRt.sizeDelta = new Vector2(colW, 1.5f);
            UnityEngine.UI.Image divImg = divGo.AddComponent<UnityEngine.UI.Image>();
            divImg.color = theme.borderSubtle;
            divImg.raycastTarget = false;

            GameObject divAccent = CreateUIObject("HeaderDividerAccent", divGo.transform);
            RectTransform daRt = divAccent.GetComponent<RectTransform>();
            daRt.anchorMin = new Vector2(0f, 0f);
            daRt.anchorMax = new Vector2(0f, 1f);
            daRt.pivot = new Vector2(0f, 0.5f);
            daRt.sizeDelta = new Vector2(56f, 1.5f);
            UnityEngine.UI.Image daImg = divAccent.AddComponent<UnityEngine.UI.Image>();
            daImg.color = theme.accentAmber;
            daImg.raycastTarget = false;

            // Stacked Tactical Buttons
            float btnY = -356f;
            float btnStep = 86f;
            TacticalButton playBtn = InstantiateMenuButton(buttonPrefab, panelGo.transform, "PlayMatchButton", leftX, btnY, colW, 70f, "PLAY MATCH", "Configure format & deploy to arena", true);
            TacticalButton setBtn = InstantiateMenuButton(buttonPrefab, panelGo.transform, "SettingsButton", leftX, btnY - btnStep, colW, 70f, "SETTINGS", "Mouse sensitivity, optics, FOV & audio", false);
            TacticalButton ctrlBtn = InstantiateMenuButton(buttonPrefab, panelGo.transform, "ControlsButton", leftX, btnY - btnStep * 2f, colW, 70f, "CONTROLS & MANUAL", "View keyboard bindings & mechanics", false);
            TacticalButton quitBtn = InstantiateMenuButton(buttonPrefab, panelGo.transform, "QuitButton", leftX, btnY - btnStep * 3f, colW, 70f, "QUIT GAME", "Exit Project Retake to desktop", false);

            // Map Tag pill near bottom
            GameObject mapPill = CreateUIObject("MapPill", panelGo.transform);
            RectTransform mpRt = mapPill.GetComponent<RectTransform>();
            mpRt.anchorMin = new Vector2(0f, 0f);
            mpRt.anchorMax = new Vector2(0f, 0f);
            mpRt.pivot = new Vector2(0f, 0f);
            mpRt.anchoredPosition = new Vector2(leftX, 76f);
            mpRt.sizeDelta = new Vector2(288f, 34f);
            UnityEngine.UI.Image mpImg = mapPill.AddComponent<UnityEngine.UI.Image>();
            mpImg.sprite = theme.chamferBadgeSprite;
            mpImg.type = UnityEngine.UI.Image.Type.Sliced;
            mpImg.color = theme.glassElevated;
            mpImg.raycastTarget = false;
            TextMeshProUGUI mpTmp = CreateTMP("MapPillText", mapPill.transform, theme.fontDisplaySemiBold, 14f, theme.textPrimary, TextAlignmentOptions.Left);
            StretchFullWithPadding(mpTmp.rectTransform, 14f, 0f, 14f, 0f);
            mpTmp.characterSpacing = 2f;
            mpTmp.text = "MAP: DE_INFERNO  ·  GOLDEN HOUR";

            // Footer tag
            TextMeshProUGUI footerTmp = CreateTMP("FooterText", panelGo.transform, theme.fontBodyMedium, 13f, theme.textMuted, TextAlignmentOptions.Left);
            RectTransform fRt = footerTmp.rectTransform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(0f, 0f);
            fRt.pivot = new Vector2(0f, 0f);
            fRt.anchoredPosition = new Vector2(leftX, 38f);
            fRt.sizeDelta = new Vector2(colW, 24f);
            footerTmp.characterSpacing = 1.2f;
            footerTmp.text = "SUNDAYDEV  //  UNITY 6 URP 17.6  //  v0.1.0";

            // Bottom-right subtle corner arena label (balanced composition over golden hour vista)
            GameObject vistaTag = CreateUIObject("VistaCornerTag", screenGo.transform);
            RectTransform vRt = vistaTag.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(1f, 0f);
            vRt.anchorMax = new Vector2(1f, 0f);
            vRt.pivot = new Vector2(1f, 0f);
            vRt.anchoredPosition = new Vector2(-48f, 38f);
            vRt.sizeDelta = new Vector2(360f, 48f);
            TextMeshProUGUI vTitle = CreateTMP("VistaTitle", vistaTag.transform, theme.fontDisplayBold, 22f, new Color(0.95f, 0.94f, 0.91f, 0.88f), TextAlignmentOptions.Right);
            vTitle.rectTransform.anchorMin = new Vector2(0f, 0.45f);
            vTitle.rectTransform.anchorMax = Vector2.one;
            vTitle.rectTransform.offsetMin = Vector2.zero;
            vTitle.rectTransform.offsetMax = Vector2.zero;
            vTitle.characterSpacing = 4f;
            vTitle.text = "TACTICAL TUSCAN";
            TextMeshProUGUI vSub = CreateTMP("VistaSub", vistaTag.transform, theme.fontBodyRegular, 13f, new Color(0.95f, 0.94f, 0.91f, 0.62f), TextAlignmentOptions.Right);
            vSub.rectTransform.anchorMin = Vector2.zero;
            vSub.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            vSub.rectTransform.offsetMin = Vector2.zero;
            vSub.rectTransform.offsetMax = Vector2.zero;
            vSub.characterSpacing = 2f;
            vSub.text = "DEFUSE SCENARIO  ·  CT vs T BOTS";

            RectTransform[] staggerList = {
                badgeRt,
                titleRt,
                subRt,
                playBtn.GetComponent<RectTransform>(),
                setBtn.GetComponent<RectTransform>(),
                ctrlBtn.GetComponent<RectTransform>(),
                quitBtn.GetComponent<RectTransform>()
            };

            view.WireReferences(theme, rootCg, panelRt, dotImg, badgeTmp, titleTmp, subTmp, footerTmp, playBtn, setBtn, ctrlBtn, quitBtn, staggerList);
            return view;
        }

        private static TacticalButton InstantiateMenuButton(GameObject buttonPrefab, Transform parent, string name, float x, float y, float w, float h, string title, string subtitle, bool isPrimary)
        {
            GameObject go = PrefabUtility.InstantiatePrefab(buttonPrefab, parent) as GameObject;
            go.name = name;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);

            TacticalButton btn = go.GetComponent<TacticalButton>();
            btn.IsPrimary = isPrimary;
            btn.SetLabels(title, subtitle);
            return btn;
        }

        private static RadialBuyWheelView BuildBuyWheelScreen(Transform parent, UIThemeConfig theme, GameObject buttonPrefab)
        {
            GameObject screenGo = CreateUIObject("BuyWheel_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            CanvasGroup rootCg = screenGo.AddComponent<CanvasGroup>();
            RadialBuyWheelView view = screenGo.AddComponent<RadialBuyWheelView>();

            // Dark translucent glass backdrop
            GameObject backdropGo = CreateUIObject("Backdrop", screenGo.transform);
            StretchFull(backdropGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image backdropImg = backdropGo.AddComponent<UnityEngine.UI.Image>();
            backdropImg.color = new Color32(10, 13, 17, 152);
            backdropImg.raycastTarget = true;

            // Main wheel container (680x680 centered)
            GameObject wheelGo = CreateUIObject("WheelContainer", screenGo.transform);
            RectTransform wheelRt = wheelGo.GetComponent<RectTransform>();
            wheelRt.anchorMin = new Vector2(0.5f, 0.5f);
            wheelRt.anchorMax = new Vector2(0.5f, 0.5f);
            wheelRt.pivot = new Vector2(0.5f, 0.5f);
            wheelRt.anchoredPosition = new Vector2(0f, 14f);
            wheelRt.sizeDelta = new Vector2(700f, 700f);

            // Soft warm glow behind wheel
            GameObject glowGo = CreateUIObject("WheelAmbientGlow", wheelGo.transform);
            RectTransform glowRt = glowGo.GetComponent<RectTransform>();
            glowRt.anchorMin = new Vector2(0.5f, 0.5f);
            glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            glowRt.sizeDelta = new Vector2(780f, 780f);
            UnityEngine.UI.Image glowImg = glowGo.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = theme.softGlowSprite;
            glowImg.color = new Color32(15, 18, 22, 140);
            glowImg.raycastTarget = false;

            // Outer Countdown Timer Track & Fill (sleek CS:GO thin arc)
            GameObject ringBgGo = CreateUIObject("BuyTimerRingBg", wheelGo.transform);
            StretchFull(ringBgGo.GetComponent<RectTransform>());
            RadialWedgeGraphic ringBg = ringBgGo.AddComponent<RadialWedgeGraphic>();
            ringBg.Configure(0.974f, 0.988f, 0f, 360f, 0f, 96);
            ringBg.color = new Color32(242, 239, 233, 30);
            ringBg.raycastTarget = false;

            GameObject ringFillGo = CreateUIObject("BuyTimerRingFill", wheelGo.transform);
            StretchFull(ringFillGo.GetComponent<RectTransform>());
            RadialWedgeGraphic ringFill = ringFillGo.AddComponent<RadialWedgeGraphic>();
            ringFill.Configure(0.974f, 0.988f, 0f, 360f, 0f, 96);
            ringFill.color = theme.teamCT;
            ringFill.raycastTarget = false;

            // Expanding amber pulse ring on buy success
            GameObject pulseGo = CreateUIObject("PurchasePulseRing", wheelGo.transform);
            RectTransform pulseRt = pulseGo.GetComponent<RectTransform>();
            pulseRt.anchorMin = new Vector2(0.5f, 0.5f);
            pulseRt.anchorMax = new Vector2(0.5f, 0.5f);
            pulseRt.sizeDelta = new Vector2(690f, 690f);
            UnityEngine.UI.Image pulseImg = pulseGo.AddComponent<UnityEngine.UI.Image>();
            pulseImg.sprite = theme.radialRingSprite;
            pulseImg.color = new Color(theme.accentAmber.r, theme.accentAmber.g, theme.accentAmber.b, 0f);
            pulseImg.raycastTarget = false;

            // Wedges Root
            GameObject wedgesRootGo = CreateUIObject("WedgesRoot", wheelGo.transform);
            RectTransform wedgesRootRt = wedgesRootGo.GetComponent<RectTransform>();
            StretchFull(wedgesRootRt);

            RadialBuyWheelView.WedgeSlotUI[] slots = new RadialBuyWheelView.WedgeSlotUI[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject sGo = CreateUIObject($"Wedge_{i + 1}", wedgesRootGo.transform);
                RectTransform sRt = sGo.GetComponent<RectTransform>();
                StretchFull(sRt);
                CanvasGroup sCg = sGo.AddComponent<CanvasGroup>();

                GameObject wGraphicGo = CreateUIObject("SectorGraphic", sGo.transform);
                StretchFull(wGraphicGo.GetComponent<RectTransform>());
                RadialWedgeGraphic wg = wGraphicGo.AddComponent<RadialWedgeGraphic>();
                wg.Configure(0.43f, 0.94f, -45f + i * 90f, 90f, 9f, 48);
                wg.DrawOuterAccent = true;
                wg.AccentThicknessPx = 4f;
                wg.color = theme.glassDark;
                wg.AccentColor = theme.borderSubtle;
                wg.raycastTarget = false;

                // Content Anchor (positioned along mid-angle in runtime)
                GameObject anchorGo = CreateUIObject("ContentAnchor", sGo.transform);
                RectTransform anchorRt = anchorGo.GetComponent<RectTransform>();
                anchorRt.anchorMin = new Vector2(0.5f, 0.5f);
                anchorRt.anchorMax = new Vector2(0.5f, 0.5f);
                anchorRt.pivot = new Vector2(0.5f, 0.5f);
                anchorRt.sizeDelta = new Vector2(180f, 128f);

                // Icon silhouette
                GameObject iconGo = CreateUIObject("Icon", anchorGo.transform);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(0f, 22f);
                iconRt.sizeDelta = new Vector2(58f, 58f);
                UnityEngine.UI.Image iconImg = iconGo.AddComponent<UnityEngine.UI.Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                // Keycap badge (top-left of content anchor)
                GameObject keyGo = CreateUIObject("Keycap", anchorGo.transform);
                RectTransform keyRt = keyGo.GetComponent<RectTransform>();
                keyRt.anchorMin = new Vector2(0.5f, 0.5f);
                keyRt.anchorMax = new Vector2(0.5f, 0.5f);
                keyRt.anchoredPosition = new Vector2(-54f, 34f);
                keyRt.sizeDelta = new Vector2(28f, 28f);
                UnityEngine.UI.Image keyBg = keyGo.AddComponent<UnityEngine.UI.Image>();
                keyBg.sprite = theme.keycapBgSprite;
                keyBg.type = UnityEngine.UI.Image.Type.Sliced;
                keyBg.color = theme.glassElevated;
                keyBg.raycastTarget = false;
                TextMeshProUGUI keyTmp = CreateTMP("KeyText", keyGo.transform, theme.fontDisplayBold, 14f, theme.textPrimary, TextAlignmentOptions.Center);
                StretchFull(keyTmp.rectTransform);
                keyTmp.text = (i + 1).ToString();

                // Title
                TextMeshProUGUI wTitle = CreateTMP("TitleText", anchorGo.transform, theme.fontDisplayBold, 19f, theme.textPrimary, TextAlignmentOptions.Center);
                RectTransform wtRt = wTitle.rectTransform;
                wtRt.anchorMin = new Vector2(0.5f, 0.5f);
                wtRt.anchorMax = new Vector2(0.5f, 0.5f);
                wtRt.anchoredPosition = new Vector2(0f, -20f);
                wtRt.sizeDelta = new Vector2(180f, 26f);
                wTitle.characterSpacing = 1.6f;

                // Price / Tag
                TextMeshProUGUI wPrice = CreateTMP("PriceText", anchorGo.transform, theme.fontDisplaySemiBold, 14f, theme.textMuted, TextAlignmentOptions.Center);
                RectTransform wpRt = wPrice.rectTransform;
                wpRt.anchorMin = new Vector2(0.5f, 0.5f);
                wpRt.anchorMax = new Vector2(0.5f, 0.5f);
                wpRt.anchoredPosition = new Vector2(0f, -42f);
                wpRt.sizeDelta = new Vector2(160f, 20f);
                wPrice.characterSpacing = 1.2f;

                slots[i] = new RadialBuyWheelView.WedgeSlotUI
                {
                    container = sRt,
                    canvasGroup = sCg,
                    wedgeGraphic = wg,
                    contentAnchor = anchorRt,
                    iconImage = iconImg,
                    keycapBg = keyBg,
                    keyText = keyTmp,
                    titleText = wTitle,
                    priceText = wPrice
                };
            }

            // Center Circular Hub
            GameObject hubGo = CreateUIObject("CenterHub", wheelGo.transform);
            RectTransform hubRt = hubGo.GetComponent<RectTransform>();
            hubRt.anchorMin = new Vector2(0.5f, 0.5f);
            hubRt.anchorMax = new Vector2(0.5f, 0.5f);
            hubRt.sizeDelta = new Vector2(276f, 276f);
            UnityEngine.UI.Image hubBg = hubGo.AddComponent<UnityEngine.UI.Image>();
            hubBg.sprite = theme.radialHubSprite;
            hubBg.color = new Color32(15, 19, 25, 240);
            hubBg.raycastTarget = false;

            // Preview Group inside hub (crossfades on hover)
            GameObject hubPreviewGo = CreateUIObject("HubPreviewGroup", hubGo.transform);
            StretchFull(hubPreviewGo.GetComponent<RectTransform>());
            CanvasGroup hubPreviewCg = hubPreviewGo.AddComponent<CanvasGroup>();

            TextMeshProUGUI breadcrumb = CreateTMP("BreadcrumbText", hubGo.transform, theme.fontDisplaySemiBold, 11.5f, theme.textMuted, TextAlignmentOptions.Center);
            breadcrumb.rectTransform.anchoredPosition = new Vector2(0f, 94f);
            breadcrumb.rectTransform.sizeDelta = new Vector2(200f, 18f);
            breadcrumb.characterSpacing = 1.8f;
            breadcrumb.text = "PROJECT RETAKE  //  BUY";

            GameObject hIconGo = CreateUIObject("HubIcon", hubPreviewGo.transform);
            RectTransform hiRt = hIconGo.GetComponent<RectTransform>();
            hiRt.anchoredPosition = new Vector2(0f, 50f);
            hiRt.sizeDelta = new Vector2(52f, 52f);
            UnityEngine.UI.Image hubIcon = hIconGo.AddComponent<UnityEngine.UI.Image>();
            hubIcon.preserveAspect = true;
            hubIcon.sprite = theme.iconGear;
            hubIcon.color = theme.textMuted;
            hubIcon.raycastTarget = false;

            TextMeshProUGUI hubTitle = CreateTMP("HubTitle", hubPreviewGo.transform, theme.fontDisplayBold, 22f, theme.textPrimary, TextAlignmentOptions.Center);
            hubTitle.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            hubTitle.rectTransform.sizeDelta = new Vector2(226f, 28f);
            hubTitle.characterSpacing = 1.5f;
            hubTitle.text = "BUY MENU";

            TextMeshProUGUI hubStat = CreateTMP("HubStat", hubPreviewGo.transform, theme.fontBodyRegular, 12.5f, theme.textMuted, TextAlignmentOptions.Center);
            hubStat.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            hubStat.rectTransform.sizeDelta = new Vector2(216f, 28f);
            hubStat.textWrappingMode = TextWrappingModes.Normal;
            hubStat.text = "Flick mouse or press 1–4";

            GameObject badgeBgGo = CreateUIObject("HubStatusBadge", hubPreviewGo.transform);
            RectTransform hbbRt = badgeBgGo.GetComponent<RectTransform>();
            hbbRt.anchoredPosition = new Vector2(0f, -48f);
            hbbRt.sizeDelta = new Vector2(148f, 24f);
            UnityEngine.UI.Image hubPriceBg = badgeBgGo.AddComponent<UnityEngine.UI.Image>();
            hubPriceBg.sprite = theme.chamferBadgeSprite;
            hubPriceBg.type = UnityEngine.UI.Image.Type.Sliced;
            hubPriceBg.color = new Color(1f, 1f, 1f, 0.08f);
            hubPriceBg.raycastTarget = false;

            TextMeshProUGUI hubPriceBadge = CreateTMP("BadgeText", badgeBgGo.transform, theme.fontDisplayBold, 12.5f, theme.accentAmber, TextAlignmentOptions.Center);
            StretchFull(hubPriceBadge.rectTransform);
            hubPriceBadge.characterSpacing = 1.4f;
            hubPriceBadge.text = "TACTICAL LOADOUT";

            // Divider inside hub above cash
            GameObject hDiv = CreateUIObject("HubDivider", hubGo.transform);
            RectTransform hdRt = hDiv.GetComponent<RectTransform>();
            hdRt.anchoredPosition = new Vector2(0f, -68f);
            hdRt.sizeDelta = new Vector2(138f, 1f);
            UnityEngine.UI.Image hdImg = hDiv.AddComponent<UnityEngine.UI.Image>();
            hdImg.color = theme.borderSubtle;
            hdImg.raycastTarget = false;

            // Live $CASH counter inside hub
            TextMeshProUGUI hubCash = CreateTMP("HubCashText", hubGo.transform, theme.fontDisplayBold, 30f, theme.stateSuccess, TextAlignmentOptions.Center);
            hubCash.rectTransform.anchoredPosition = new Vector2(0f, -92f);
            hubCash.rectTransform.sizeDelta = new Vector2(180f, 34f);
            hubCash.characterSpacing = 1f;
            hubCash.text = "$800";

            // Buy time readout below wheel top / inside hub bottom
            TextMeshProUGUI hubBuyTime = CreateTMP("HubBuyTimeText", hubGo.transform, theme.fontDisplaySemiBold, 13.5f, theme.teamCT, TextAlignmentOptions.Center);
            hubBuyTime.rectTransform.anchoredPosition = new Vector2(0f, -118f);
            hubBuyTime.rectTransform.sizeDelta = new Vector2(96f, 20f);
            hubBuyTime.characterSpacing = 1f;
            hubBuyTime.text = "20s";

            // Quick Buy button (bottom-right above legacy Ammo HUD, zero overlap at all resolutions)
            GameObject qbGo = PrefabUtility.InstantiatePrefab(buttonPrefab, screenGo.transform) as GameObject;
            qbGo.name = "QuickBuyButton";
            RectTransform qbRt = qbGo.GetComponent<RectTransform>();
            qbRt.anchorMin = new Vector2(1f, 0f);
            qbRt.anchorMax = new Vector2(1f, 0f);
            qbRt.pivot = new Vector2(1f, 0f);
            qbRt.anchoredPosition = new Vector2(-40f, 198f);
            qbRt.sizeDelta = new Vector2(304f, 68f);
            TacticalButton quickBtn = qbGo.GetComponent<TacticalButton>();
            quickBtn.IsPrimary = true;
            quickBtn.SetLabels("QUICK BUY  [Q]", "Armor + Kit + Ammo");

            // Give Content right padding so title never touches QuickBuyPrice
            Transform qbContent = qbGo.transform.Find("Content");
            if (qbContent != null)
            {
                RectTransform qbcRt = qbContent.GetComponent<RectTransform>();
                qbcRt.offsetMax = new Vector2(-108f, -6f);
            }

            TextMeshProUGUI qbPrice = CreateTMP("QuickBuyPrice", qbGo.transform, theme.fontDisplayBold, 17f, theme.accentAmber, TextAlignmentOptions.Right);
            RectTransform qbpRt = qbPrice.rectTransform;
            qbpRt.anchorMin = new Vector2(1f, 0.5f);
            qbpRt.anchorMax = new Vector2(1f, 0.5f);
            qbpRt.pivot = new Vector2(1f, 0.5f);
            qbpRt.anchoredPosition = new Vector2(-18f, 0f);
            qbpRt.sizeDelta = new Vector2(96f, 26f);
            qbPrice.text = "$1,400";

            // Bottom hint strip
            TextMeshProUGUI footerHint = CreateTMP("FooterHintText", screenGo.transform, theme.fontDisplaySemiBold, 14f, theme.textPrimary, TextAlignmentOptions.Center);
            RectTransform fhRt = footerHint.rectTransform;
            fhRt.anchorMin = new Vector2(0.5f, 0f);
            fhRt.anchorMax = new Vector2(0.5f, 0f);
            fhRt.pivot = new Vector2(0.5f, 0f);
            fhRt.anchoredPosition = new Vector2(0f, 48f);
            fhRt.sizeDelta = new Vector2(760f, 28f);
            footerHint.characterSpacing = 1.8f;
            footerHint.color = new Color(0.95f, 0.94f, 0.91f, 0.78f);
            footerHint.text = "[1–4] CATEGORY   ·   [Q] QUICK BUY   ·   [B / ESC] CLOSE";

            view.WireReferences(
                theme, rootCg, backdropImg, wheelRt, wedgesRootRt, ringBg, ringFill, pulseImg,
                hubRt, hubPreviewCg, breadcrumb, hubIcon, hubTitle, hubStat, hubPriceBadge,
                hubPriceBg, hubCash, hubBuyTime, quickBtn, qbPrice, footerHint, slots);

            return view;
        }

        #region Helpers — UI GameObjects & TMP

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFullWithPadding(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableAutoSizing = false; // Zero runtime CPU spike per optimize-text-mesh-pro
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }

        #endregion

        #region Helpers — Importers & Static TMP SDF Baking

        private static void ConfigureSpriteImporter(string assetPath, Vector4 border, int maxSize)
        {
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
            if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
            if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
            if (imp.spriteBorder != border) { imp.spriteBorder = border; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static void ConfigureAudioImporter(string assetPath)
        {
            AudioImporter imp = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (imp == null) return;
            var sampleSettings = imp.defaultSampleSettings;
            sampleSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            sampleSettings.compressionFormat = AudioCompressionFormat.PCM;
            imp.defaultSampleSettings = sampleSettings;
            imp.SaveAndReimport();
        }

        private static TMP_FontAsset CreateOrLoadStaticTMPFont(string ttfPath, string assetPath, int samplingSize, int padding, int atlasRes)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                Debug.LogError($"[UIVerticalSliceBuilder] Source TTF missing: {ttfPath}");
                return null;
            }

            // Create SDF16 font asset with Dynamic population first so TryAddCharacters bakes all needed glyphs cleanly, then freeze to Static!
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                samplingSize,
                padding,
                GlyphRenderMode.SDF16,
                atlasRes,
                atlasRes,
                AtlasPopulationMode.Dynamic,
                false);

            if (fontAsset == null)
            {
                Debug.LogError($"[UIVerticalSliceBuilder] Failed to create TMP_FontAsset for {ttfPath}");
                return null;
            }

            fontAsset.name = Path.GetFileNameWithoutExtension(assetPath);
            fontAsset.TryAddCharacters(AsciiWithSymbols, out string missing);
            if (!string.IsNullOrEmpty(missing))
            {
                Debug.LogWarning($"[UIVerticalSliceBuilder] Missing glyphs in {fontAsset.name}: '{missing}'");
            }

            // Freeze to Static (baked atlas) & enforce Scale = 1.0 per optimize-text-mesh-pro
            var faceInfo = fontAsset.faceInfo;
            faceInfo.scale = 1.0f;
            fontAsset.faceInfo = faceInfo;
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            fontAsset.ReadFontAssetDefinition();

            AssetDatabase.CreateAsset(fontAsset, assetPath);
            if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
            {
                fontAsset.atlasTextures[0].name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }

        #endregion

        #region Helpers — Procedural Crisp Anti-Aliased Sprites

        private static void GenerateChamferPanelSprite(string path, int w, int h, float chamfer, float borderThickness, bool fillInside)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[w * h];
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            float pad = 1.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = Mathf.Abs((x + 0.5f) - halfW);
                    float py = Mathf.Abs((y + 0.5f) - halfH);

                    float dx = px - (halfW - pad);
                    float dy = py - (halfH - pad);
                    float boxSdf = Mathf.Max(dx, dy);

                    // 45° chamfer on top-left & bottom-right (tactical diagonal cut!) or all 4 corners cleanly
                    float diagDist = (px + py - (halfW + halfH - pad * 2f - chamfer)) * 0.70710678f;
                    float sdf = Mathf.Max(boxSdf, diagDist);

                    float alpha;
                    if (fillInside)
                    {
                        alpha = Mathf.Clamp01(0.5f - sdf);
                    }
                    else
                    {
                        float outer = Mathf.Clamp01(0.5f - sdf);
                        float inner = Mathf.Clamp01(0.5f - (sdf + borderThickness));
                        alpha = Mathf.Clamp01(outer - inner);
                    }

                    pixels[y * w + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            SavePng(tex, pixels, path);
        }

        private static void GenerateCircleDiscSprite(string path, int size, float radiusRatio, float rimThickness)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            float c = size * 0.5f;
            float rMax = c * radiusRatio;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((rMax - dist) * 0.65f + 0.5f);

                    // Subtle rim highlight inside edge
                    float rimDist = Mathf.Abs(dist - (rMax - size * rimThickness));
                    float rim = Mathf.Clamp01(1f - rimDist / (size * 0.0045f));
                    float lum = Mathf.Lerp(0.86f, 1.0f, rim);

                    pixels[y * size + x] = new Color(lum, lum, lum, alpha);
                }
            }

            SavePng(tex, pixels, path);
        }

        private static void GenerateRingSprite(string path, int size, float innerRatio, float outerRatio)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            float c = size * 0.5f;
            float rIn = c * innerRatio;
            float rOut = c * outerRatio;
            float mid = (rIn + rOut) * 0.5f;
            float halfT = (rOut - rIn) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(dist - mid) - halfT;
                    float alpha = Mathf.Clamp01(0.5f - d * 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            SavePng(tex, pixels, path);
        }

        private static void GenerateSoftGlowSprite(string path, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            float c = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - c) / c;
                    float dy = (y + 0.5f - c) / c;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float alpha = Mathf.Pow(1f - r, 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            SavePng(tex, pixels, path);
        }

        private static void GenerateLeftGradientSprite(string path, int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[w * h];

            for (int x = 0; x < w; x++)
            {
                float t = (float)x / (w - 1);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.Pow(t, 0.85f));
                Color c = new Color(1f, 1f, 1f, alpha);
                for (int y = 0; y < h; y++)
                {
                    pixels[y * w + x] = c;
                }
            }

            SavePng(tex, pixels, path);
        }

        private static void SavePng(Texture2D tex, Color[] pixels, string path)
        {
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        #endregion
    }
}
#endif
