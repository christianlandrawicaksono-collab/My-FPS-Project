#if UNITY_EDITOR
using System.Text;
using Coffee.UIEffects;
using Coffee.UISoftMask;
using FPSFramework.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.EditorTools
{
    /// <summary>
    /// Editor builder untuk Fase 5.2 Batch 5.2.3 (In-Game HUD, Radar Bulat SoftMaskForUGUI,
    /// Killfeed, Scope AWP, Banners, Prompt Defuse [E], Floating Damage Numbers Pool & DeathStatePostFX).
    /// Tidak menyentuh MainMenu_Screen atau BuyWheel_Screen.
    /// </summary>
    public static class UIGameplayHudBuilder
    {
        private const string ThemeAssetPath = "Assets/Resources/UIThemeConfig.asset";
        private const string PrefabsDir = "Assets/UI/Prefabs";

        [MenuItem("Project Retake/UI/Build Batch 5.2.3 In-Game HUD & Radar")]
        public static void BuildMenuCommand()
        {
            Debug.Log("[UIGameplayHudBuilder]\n" + BuildAll());
        }

        public static string BuildAll()
        {
            StringBuilder log = new StringBuilder();

            UIThemeConfig theme = AssetDatabase.LoadAssetAtPath<UIThemeConfig>(ThemeAssetPath);
            if (theme == null) return "ERROR: UIThemeConfig.asset not found.";

            // Wire standalone textures (outside UI_Core.spriteatlasv2)
            Sprite minimapSprite = AssetDatabase.LoadAssetAtPath<Sprite>(InfernoMinimapBaker.MinimapPath);
            Sprite scopeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(InfernoMinimapBaker.ScopeAperturePath);
            if (minimapSprite == null || scopeSprite == null)
            {
                return $"ERROR: Run InfernoMinimapBaker.BakeAll() first. minimap={minimapSprite != null}, scope={scopeSprite != null}";
            }

            theme.minimapInfernoSprite = minimapSprite;
            theme.minimapWorldCenterXZ = InfernoMinimapBaker.WorldCenterXZ;
            theme.minimapWorldSize = InfernoMinimapBaker.WorldSize;
            theme.scopeApertureSprite = scopeSprite;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            log.AppendLine("Synced minimap & scope aperture sprites into UIThemeConfig.");

            GameObject canvasGo = GameObject.Find("ProjectRetake_UICanvas");
            if (canvasGo == null) return "ERROR: ProjectRetake_UICanvas not found in active scene.";

            UIRootController rootCtrl = canvasGo.GetComponent<UIRootController>();
            if (rootCtrl == null) return "ERROR: UIRootController missing.";

            // Ensure DeathStatePostFX on canvas root
            DeathStatePostFX deathFx = canvasGo.GetComponent<DeathStatePostFX>();
            if (deathFx == null)
            {
                deathFx = canvasGo.AddComponent<DeathStatePostFX>();
                log.AppendLine("Added DeathStatePostFX to ProjectRetake_UICanvas.");
            }

            // Remove old Batch 5.2.3 roots if rebuilding
            string[] toReplace = { "DamageNumbers_Layer", "GameplayHUD_Screen", "Radar_Widget" };
            foreach (string n in toReplace)
            {
                Transform old = canvasGo.transform.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // Build in clean bottom-most order so menus/buywheel/scoreboard ALWAYS sit on top
            DamageNumbersPoolView dmgPool = BuildDamageNumbersLayer(canvasGo.transform, theme);
            GameplayHudView hudView = BuildGameplayHudScreen(canvasGo.transform, theme, canvasGo.GetComponent<RectTransform>());
            RadarView radarView = BuildRadarWidget(canvasGo.transform, theme);

            dmgPool.transform.SetSiblingIndex(0);
            hudView.transform.SetSiblingIndex(1);
            radarView.transform.SetSiblingIndex(2);

            // Start cleanly hidden in Edit Mode (LateUpdate shows them when IsCombatAllowed)
            SetChildrenActive(hudView.transform, false);
            SetChildrenActive(radarView.transform, false);

            // Save standalone prefabs
            PrefabUtility.SaveAsPrefabAsset(dmgPool.gameObject, PrefabsDir + "/DamageNumbers_Layer.prefab");
            PrefabUtility.SaveAsPrefabAsset(hudView.gameObject, PrefabsDir + "/GameplayHUD_Screen.prefab");
            PrefabUtility.SaveAsPrefabAsset(radarView.gameObject, PrefabsDir + "/Radar_Widget.prefab");
            log.AppendLine("Saved DamageNumbers_Layer, GameplayHUD_Screen, Radar_Widget prefabs.");

            // Wire UIRootController & save scene + root prefab
            rootCtrl.WireGameplayHudViews(hudView, radarView, dmgPool, deathFx);
            EditorUtility.SetDirty(rootCtrl);
            PrefabUtility.SaveAsPrefabAsset(canvasGo, PrefabsDir + "/ProjectRetake_UICanvas.prefab");

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            log.AppendLine("Wired UIRootController, saved ProjectRetake_UICanvas.prefab & Training.unity.");
            return log.ToString();
        }

        #region 1. Floating Damage Numbers Pool

        private static DamageNumbersPoolView BuildDamageNumbersLayer(Transform parent, UIThemeConfig theme)
        {
            GameObject layerGo = CreateUI("DamageNumbers_Layer", parent);
            RectTransform layerRt = layerGo.GetComponent<RectTransform>();
            StretchFull(layerRt);

            DamageNumbersPoolView pool = layerGo.AddComponent<DamageNumbersPoolView>();

            const int poolCount = 24;
            TextMeshProUGUI[] labels = new TextMeshProUGUI[poolCount];
            for (int i = 0; i < poolCount; i++)
            {
                TextMeshProUGUI tmp = CreateTMP($"DmgPopup_{i:00}", layerGo.transform, theme.fontDisplayBold, 22f, theme.textPrimary, TextAlignmentOptions.Center);
                SetCenterRect(tmp.rectTransform, 0f, 0f, 160f, 36f);
                tmp.fontStyle = FontStyles.Bold;
                tmp.outlineWidth = 0.24f;
                tmp.outlineColor = new Color32(0, 0, 0, 225);
                tmp.text = "-26";
                tmp.gameObject.SetActive(false);
                labels[i] = tmp;
            }

            pool.WireReferences(theme, layerRt, labels);
            return pool;
        }

        #endregion

        #region 2. Radar Widget (Circular SoftMaskForUGUI)

        private static RadarView BuildRadarWidget(Transform parent, UIThemeConfig theme)
        {
            GameObject rootGo = CreateUI("Radar_Widget", parent);
            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            StretchFull(rootRt);
            CanvasGroup cg = rootGo.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            cg.alpha = 0f;

            RadarView view = rootGo.AddComponent<RadarView>();

            const float radarDiameter = 228f;
            GameObject container = CreateUI("RadarContainer", rootGo.transform);
            RectTransform cRt = container.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 1f);
            cRt.anchoredPosition = new Vector2(32f, -32f);
            cRt.sizeDelta = new Vector2(radarDiameter, radarDiameter);

            // Soft drop backing behind circular radar
            GameObject shadowGo = CreateUI("RadarBackingGlow", container.transform);
            SetCenterRect(shadowGo.GetComponent<RectTransform>(), 0f, 0f, radarDiameter + 26f, radarDiameter + 26f);
            UnityEngine.UI.Image glowImg = shadowGo.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = theme.softGlowSprite;
            glowImg.color = new Color32(8, 10, 14, 195);
            glowImg.raycastTarget = false;

            // Circular SoftMask container
            GameObject maskGo = CreateUI("RadarSoftMask", container.transform);
            StretchFull(maskGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image maskImg = maskGo.AddComponent<UnityEngine.UI.Image>();
            maskImg.sprite = theme.radialHubSprite;
            maskImg.color = new Color32(14, 18, 24, 232);
            maskImg.raycastTarget = false;
            SoftMask softMask = maskGo.AddComponent<SoftMask>();
            softMask.showMaskGraphic = true;
            softMask.maskingMode = SoftMask.MaskingMode.SoftMasking;
            softMask.downSamplingRate = SoftMask.DownSamplingRate.x1;

            // Rotating Map Pivot inside SoftMask
            GameObject mapPivotGo = CreateUI("MapPivot", maskGo.transform);
            RectTransform pivotRt = mapPivotGo.GetComponent<RectTransform>();
            SetCenterRect(pivotRt, 0f, 0f, radarDiameter, radarDiameter);

            GameObject mapImgGo = CreateUI("MinimapImage", mapPivotGo.transform);
            RectTransform mapRt = mapImgGo.GetComponent<RectTransform>();
            SetCenterRect(mapRt, 0f, 0f, 250f, 250f);
            UnityEngine.UI.Image mapImg = mapImgGo.AddComponent<UnityEngine.UI.Image>();
            mapImg.sprite = theme.minimapInfernoSprite;
            mapImg.color = new Color32(255, 255, 255, 235);
            mapImg.preserveAspect = true;
            mapImg.raycastTarget = false;

            // Subtle concentric radar range rings
            GameObject ringMid = CreateUI("RangeRingInner", maskGo.transform);
            SetCenterRect(ringMid.GetComponent<RectTransform>(), 0f, 0f, radarDiameter * 0.50f, radarDiameter * 0.50f);
            UnityEngine.UI.Image rmImg = ringMid.AddComponent<UnityEngine.UI.Image>();
            rmImg.sprite = theme.radialRingSprite;
            rmImg.color = new Color32(242, 239, 233, 28);
            rmImg.raycastTarget = false;

            // Upright Image-only markers layer inside SoftMask (NO TextMeshProUGUI inside SoftMask — avoids modal TMP shader import popup!)
            GameObject markersGo = CreateUI("MarkersLayer", maskGo.transform);
            StretchFull(markersGo.GetComponent<RectTransform>());

            // Gunfire sonar ping pool (8 pure Image slots)
            RadarView.PingSlotUI[] pings = new RadarView.PingSlotUI[8];
            for (int i = 0; i < pings.Length; i++)
            {
                GameObject pGo = CreateUI($"Ping_{i}", markersGo.transform);
                RectTransform pRt = pGo.GetComponent<RectTransform>();
                SetCenterRect(pRt, 0f, 0f, 24f, 24f);

                GameObject ripGo = CreateUI("Ripple", pGo.transform);
                SetCenterRect(ripGo.GetComponent<RectTransform>(), 0f, 0f, 20f, 20f);
                UnityEngine.UI.Image ripImg = ripGo.AddComponent<UnityEngine.UI.Image>();
                ripImg.sprite = theme.radialRingSprite;
                ripImg.color = theme.teamT;
                ripImg.raycastTarget = false;

                GameObject dotGo = CreateUI("Dot", pGo.transform);
                SetCenterRect(dotGo.GetComponent<RectTransform>(), 0f, 0f, 10f, 10f);
                UnityEngine.UI.Image dotImg = dotGo.AddComponent<UnityEngine.UI.Image>();
                dotImg.sprite = theme.radialHubSprite;
                dotImg.color = theme.stateDanger;
                dotImg.raycastTarget = false;

                pGo.SetActive(false);
                pings[i] = new RadarView.PingSlotUI { root = pRt, dotImage = dotImg, rippleImage = ripImg };
            }

            // Site A & B TMP badges sit on container ABOVE SoftMask (clamped to rim, CS2-style, zero TMP SoftMask shader required!)
            GameObject siteLayerGo = CreateUI("SiteMarkersLayer", container.transform);
            StretchFull(siteLayerGo.GetComponent<RectTransform>());
            RectTransform siteA = BuildSiteBadge(siteLayerGo.transform, theme, "SiteMarker_A", "A");
            RectTransform siteB = BuildSiteBadge(siteLayerGo.transform, theme, "SiteMarker_B", "B");

            // C4 objective marker (above pings)
            GameObject c4Go = CreateUI("C4Marker", container.transform);
            RectTransform c4Rt = c4Go.GetComponent<RectTransform>();
            SetCenterRect(c4Rt, 0f, 0f, 28f, 28f);

            GameObject c4PulseGo = CreateUI("PulseRing", c4Go.transform);
            SetCenterRect(c4PulseGo.GetComponent<RectTransform>(), 0f, 0f, 26f, 26f);
            UnityEngine.UI.Image c4PulseImg = c4PulseGo.AddComponent<UnityEngine.UI.Image>();
            c4PulseImg.sprite = theme.radialRingSprite;
            c4PulseImg.color = theme.stateDanger;
            c4PulseImg.raycastTarget = false;

            GameObject c4IconGo = CreateUI("Icon", c4Go.transform);
            SetCenterRect(c4IconGo.GetComponent<RectTransform>(), 0f, 0f, 19f, 19f);
            UnityEngine.UI.Image c4IconImg = c4IconGo.AddComponent<UnityEngine.UI.Image>();
            c4IconImg.sprite = theme.iconC4;
            c4IconImg.preserveAspect = true;
            c4IconImg.color = theme.accentAmber;
            c4IconImg.raycastTarget = false;
            c4Go.SetActive(false);

            // Player 60° FOV vision cone (pointing UP / 12 o'clock)
            GameObject fovGo = CreateUI("PlayerVisionCone", container.transform);
            StretchFull(fovGo.GetComponent<RectTransform>());
            RadialWedgeGraphic fovWedge = fovGo.AddComponent<RadialWedgeGraphic>();
            fovWedge.Configure(0.04f, 0.42f, -30f, 60f, 0f, 18);
            fovWedge.color = new Color(theme.teamCT.r, theme.teamCT.g, theme.teamCT.b, 0.19f);
            fovWedge.raycastTarget = false;

            // Player center marker (CT-blue dot + white ring + upward pointer triangle)
            GameObject pDot = CreateUI("PlayerDot", container.transform);
            SetCenterRect(pDot.GetComponent<RectTransform>(), 0f, 0f, 11f, 11f);
            UnityEngine.UI.Image pDotImg = pDot.AddComponent<UnityEngine.UI.Image>();
            pDotImg.sprite = theme.radialHubSprite;
            pDotImg.color = theme.teamCT;
            pDotImg.raycastTarget = false;

            GameObject pRing = CreateUI("PlayerDotRing", container.transform);
            SetCenterRect(pRing.GetComponent<RectTransform>(), 0f, 0f, 14f, 14f);
            UnityEngine.UI.Image pRingImg = pRing.AddComponent<UnityEngine.UI.Image>();
            pRingImg.sprite = theme.radialRingSprite;
            pRingImg.color = theme.textPrimary;
            pRingImg.raycastTarget = false;

            // Crisp outer Tuscan glass bezel ring
            GameObject bezelGo = CreateUI("OuterBezel", container.transform);
            StretchFull(bezelGo.GetComponent<RectTransform>());
            RadialWedgeGraphic bezel = bezelGo.AddComponent<RadialWedgeGraphic>();
            bezel.Configure(0.956f, 1.0f, 0f, 360f, 0f, 96);
            bezel.color = new Color32(242, 239, 233, 145);
            bezel.raycastTarget = false;

            GameObject bezelAccentGo = CreateUI("OuterBezelAccent", container.transform);
            StretchFull(bezelAccentGo.GetComponent<RectTransform>());
            RadialWedgeGraphic bezelAcc = bezelAccentGo.AddComponent<RadialWedgeGraphic>();
            bezelAcc.Configure(0.985f, 1.0f, -30f, 60f, 0f, 24);
            bezelAcc.color = theme.accentAmber;
            bezelAcc.raycastTarget = false;

            // Compass labels (N amber, E/S/W muted cream)
            string[] dirs = { "N", "E", "S", "W" };
            RectTransform[] compass = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject bgGo = CreateUI($"Compass_{dirs[i]}", container.transform);
                RectTransform bgRt = bgGo.GetComponent<RectTransform>();
                SetCenterRect(bgRt, 0f, 0f, 22f, 22f);
                UnityEngine.UI.Image cBg = bgGo.AddComponent<UnityEngine.UI.Image>();
                cBg.sprite = theme.radialHubSprite;
                cBg.color = new Color32(15, 18, 22, 225);
                cBg.raycastTarget = false;

                TextMeshProUGUI ct = CreateTMP("Label", bgGo.transform, theme.fontDisplayBold, 12.5f, i == 0 ? theme.accentAmber : theme.textPrimary, TextAlignmentOptions.Center);
                StretchFull(ct.rectTransform);
                ct.text = dirs[i];
                compass[i] = bgRt;
            }

            view.WireReferences(
                theme, cg, cRt, softMask, pivotRt, mapRt, mapImg,
                theme.minimapInfernoSprite, theme.minimapWorldCenterXZ, theme.minimapWorldSize,
                siteA, siteB, c4Rt, c4IconImg, c4PulseImg, compass, pings);

            return view;
        }

        private static RectTransform BuildSiteBadge(Transform parent, UIThemeConfig theme, string name, string letter)
        {
            GameObject go = CreateUI(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenterRect(rt, 0f, 0f, 22f, 22f);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferBadgeSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color32(15, 18, 22, 210);
            bg.raycastTarget = false;

            TextMeshProUGUI t = CreateTMP("Text", go.transform, theme.fontDisplayBold, 13f, theme.accentAmber, TextAlignmentOptions.Center);
            StretchFull(t.rectTransform);
            t.text = letter;
            return rt;
        }

        #endregion

        #region 3. Gameplay HUD Screen

        private static GameplayHudView BuildGameplayHudScreen(Transform parent, UIThemeConfig theme, RectTransform canvasRoot)
        {
            GameObject screenGo = CreateUI("GameplayHUD_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            CanvasGroup masterCg = screenGo.AddComponent<CanvasGroup>();
            masterCg.blocksRaycasts = false;
            masterCg.interactable = false;
            masterCg.alpha = 0f;

            GameplayHudView view = screenGo.AddComponent<GameplayHudView>();
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("theme").objectReferenceValue = theme;
            so.FindProperty("hudMasterGroup").objectReferenceValue = masterCg;
            so.FindProperty("canvasRootRect").objectReferenceValue = canvasRoot;

            // --- Screen Vignettes ---
            Sprite vignetteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(InfernoMinimapBaker.DamageVignettePath);
            UnityEngine.UI.Image dmgFlash = CreateFullVignette(screenGo.transform, "DamageFlashVignette", vignetteSprite, theme.stateDanger, 0f);
            UnityEngine.UI.Image lowHpVig = CreateFullVignette(screenGo.transform, "LowHpVignette", vignetteSprite, new Color32(190, 22, 26, 255), 0f);
            so.FindProperty("damageFlashImage").objectReferenceValue = dmgFlash;
            so.FindProperty("lowHpVignetteImage").objectReferenceValue = lowHpVig;

            // --- Top-Center Esports Scoreboard ---
            BuildTopScoreboard(screenGo.transform, theme, so);

            // --- Bottom-Left Status & Economy ---
            BuildBottomLeftStatus(screenGo.transform, theme, so);

            // --- Bottom-Right Loadout & Ammo ---
            BuildBottomRightLoadout(screenGo.transform, theme, so);

            // --- Crosshair, Reload Ring & Hitmarker ---
            BuildCrosshairGroup(screenGo.transform, theme, so);

            // --- Killfeed (Top-Right) ---
            BuildKillfeed(screenGo.transform, theme, so);

            // --- Defuse Prompt [E] & Dropped C4 Warning ---
            BuildObjectivePrompts(screenGo.transform, theme, so);

            // --- Elimination, Freeze, RoundEnd, MatchOver, Death & FlyInHint ---
            BuildBannersAndHints(screenGo.transform, theme, so);

            // --- AWP Sniper Scope Overlay (above HUD chrome except banners/menus) ---
            BuildScopeOverlay(screenGo.transform, theme, so);

            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static UnityEngine.UI.Image CreateFullVignette(Transform parent, string name, Sprite vignetteSprite, Color col, float alpha)
        {
            GameObject go = CreateUI(name, parent);
            StretchFull(go.GetComponent<RectTransform>());
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = vignetteSprite;
            col.a = alpha;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private static void BuildTopScoreboard(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            GameObject sbGo = CreateUI("TopScoreboard", parent);
            RectTransform rt = sbGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            rt.sizeDelta = new Vector2(580f, 68f);

            UnityEngine.UI.Image bg = sbGo.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferPanelSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color32(15, 18, 22, 222);
            bg.raycastTarget = false;
            CreateBorder(sbGo.transform, theme, theme.borderSubtle);

            // Bottom subtle gradient divider accent
            GameObject leftBar = CreateUI("CTBottomAccent", sbGo.transform);
            RectTransform lbRt = leftBar.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(0.5f, 0f);
            lbRt.pivot = new Vector2(0f, 0f);
            lbRt.offsetMin = new Vector2(12f, 0f);
            lbRt.offsetMax = new Vector2(-62f, 3f);
            leftBar.AddComponent<UnityEngine.UI.Image>().color = theme.teamCT;
            leftBar.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            GameObject rightBar = CreateUI("TBottomAccent", sbGo.transform);
            RectTransform rbRt = rightBar.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0.5f, 0f);
            rbRt.anchorMax = new Vector2(1f, 0f);
            rbRt.pivot = new Vector2(1f, 0f);
            rbRt.offsetMin = new Vector2(62f, 0f);
            rbRt.offsetMax = new Vector2(-12f, 3f);
            rightBar.AddComponent<UnityEngine.UI.Image>().color = theme.teamT;
            rightBar.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            // CT Side
            TextMeshProUGUI ctLbl = CreateTMP("CTLabel", sbGo.transform, theme.fontDisplayBold, 12.5f, theme.teamCT, TextAlignmentOptions.Left);
            SetTopLeftRect(ctLbl.rectTransform, 22f, -10f, 88f, 18f);
            ctLbl.characterSpacing = 1.6f;
            ctLbl.text = "CT (YOU)";

            TextMeshProUGUI ctScore = CreateTMP("CTScore", sbGo.transform, theme.fontDisplayBold, 34f, theme.textPrimary, TextAlignmentOptions.Right);
            SetTopLeftRect(ctScore.rectTransform, 146f, -16f, 54f, 40f);
            ctScore.text = "0";

            SerializedProperty ctPipsProp = so.FindProperty("sbCTPips");
            ctPipsProp.arraySize = 9;
            for (int i = 0; i < 9; i++)
            {
                GameObject pGo = CreateUI($"CTPip_{i}", sbGo.transform);
                SetTopLeftRect(pGo.GetComponent<RectTransform>(), 22f + i * 13f, -38f, 9f, 11f);
                UnityEngine.UI.Image pi = pGo.AddComponent<UnityEngine.UI.Image>();
                pi.color = new Color32(242, 239, 233, 38);
                pi.raycastTarget = false;
                pGo.SetActive(i < 3);
                ctPipsProp.GetArrayElementAtIndex(i).objectReferenceValue = pi;
            }

            // Center Clock Box
            GameObject clockBox = CreateUI("ClockBox", sbGo.transform);
            SetCenterRect(clockBox.GetComponent<RectTransform>(), 0f, 0f, 144f, 68f);
            UnityEngine.UI.Image cbBg = clockBox.AddComponent<UnityEngine.UI.Image>();
            cbBg.color = new Color32(24, 30, 38, 210);
            cbBg.raycastTarget = false;

            TextMeshProUGUI timerTmp = CreateTMP("TimerText", clockBox.transform, theme.fontDisplayBold, 28f, theme.textPrimary, TextAlignmentOptions.Center);
            SetCenterRect(timerTmp.rectTransform, 0f, 9f, 136f, 34f);
            timerTmp.text = "01:45";

            TextMeshProUGUI roundTmp = CreateTMP("RoundLabel", clockBox.transform, theme.fontDisplaySemiBold, 11.5f, theme.textMuted, TextAlignmentOptions.Center);
            SetCenterRect(roundTmp.rectTransform, 0f, -17f, 136f, 18f);
            roundTmp.characterSpacing = 1.6f;
            roundTmp.text = "ROUND 1";

            // T Side
            TextMeshProUGUI tScore = CreateTMP("TScore", sbGo.transform, theme.fontDisplayBold, 34f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(tScore.rectTransform, 380f, -16f, 54f, 40f);
            tScore.text = "0";

            TextMeshProUGUI tLbl = CreateTMP("TLabel", sbGo.transform, theme.fontDisplayBold, 12.5f, theme.teamT, TextAlignmentOptions.Right);
            SetTopLeftRect(tLbl.rectTransform, 470f, -10f, 88f, 18f);
            tLbl.characterSpacing = 1.6f;
            tLbl.text = "T (BOTS)";

            SerializedProperty tPipsProp = so.FindProperty("sbTPips");
            tPipsProp.arraySize = 9;
            for (int i = 0; i < 9; i++)
            {
                GameObject pGo = CreateUI($"TPip_{i}", sbGo.transform);
                SetTopLeftRect(pGo.GetComponent<RectTransform>(), 549f - i * 13f, -38f, 9f, 11f);
                UnityEngine.UI.Image pi = pGo.AddComponent<UnityEngine.UI.Image>();
                pi.color = new Color32(242, 239, 233, 38);
                pi.raycastTarget = false;
                pGo.SetActive(i < 3);
                tPipsProp.GetArrayElementAtIndex(i).objectReferenceValue = pi;
            }

            so.FindProperty("scoreboardRoot").objectReferenceValue = rt;
            so.FindProperty("sbCTScoreText").objectReferenceValue = ctScore;
            so.FindProperty("sbTScoreText").objectReferenceValue = tScore;
            so.FindProperty("sbTimerText").objectReferenceValue = timerTmp;
            so.FindProperty("sbRoundLabelText").objectReferenceValue = roundTmp;
        }

        private static void BuildBottomLeftStatus(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            GameObject groupGo = CreateUI("BottomLeft_Status", parent);
            RectTransform gRt = groupGo.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0f, 0f);
            gRt.anchorMax = new Vector2(0f, 0f);
            gRt.pivot = new Vector2(0f, 0f);
            gRt.anchoredPosition = new Vector2(32f, 32f);
            gRt.sizeDelta = new Vector2(456f, 130f);

            // Cash Pill above HP card (widened to 278px so $16,000 + [B] BUY · 20s never crowd)
            GameObject cashGo = CreateUI("CashPill", groupGo.transform);
            RectTransform cashRt = cashGo.GetComponent<RectTransform>();
            cashRt.anchorMin = Vector2.zero;
            cashRt.anchorMax = Vector2.zero;
            cashRt.pivot = Vector2.zero;
            cashRt.anchoredPosition = new Vector2(0f, 84f);
            cashRt.sizeDelta = new Vector2(278f, 40f);
            UnityEngine.UI.Image cashBg = cashGo.AddComponent<UnityEngine.UI.Image>();
            cashBg.sprite = theme.chamferBadgeSprite;
            cashBg.type = UnityEngine.UI.Image.Type.Sliced;
            cashBg.color = new Color32(15, 18, 22, 232);
            cashBg.raycastTarget = false;
            CreateBorder(cashGo.transform, theme, theme.borderSubtle);

            GameObject cStripe = CreateUI("Stripe", cashGo.transform);
            RectTransform csRt = cStripe.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(0f, 0.16f);
            csRt.anchorMax = new Vector2(0f, 0.84f);
            csRt.pivot = new Vector2(0f, 0.5f);
            csRt.sizeDelta = new Vector2(4f, 0f);
            cStripe.AddComponent<UnityEngine.UI.Image>().color = theme.stateSuccess;
            cStripe.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            TextMeshProUGUI cashTxt = CreateTMP("CashValue", cashGo.transform, theme.fontDisplayBold, 23f, theme.stateSuccess, TextAlignmentOptions.Left);
            StretchPadding(cashTxt.rectTransform, 16f, 0f, 122f, 0f);
            cashTxt.text = "$800";

            GameObject buyPillGo = CreateUI("BuyHintPill", cashGo.transform);
            RectTransform bpRt = buyPillGo.GetComponent<RectTransform>();
            bpRt.anchorMin = new Vector2(1f, 0.5f);
            bpRt.anchorMax = new Vector2(1f, 0.5f);
            bpRt.pivot = new Vector2(1f, 0.5f);
            bpRt.anchoredPosition = new Vector2(-8f, 0f);
            bpRt.sizeDelta = new Vector2(108f, 26f);
            UnityEngine.UI.Image bpBg = buyPillGo.AddComponent<UnityEngine.UI.Image>();
            bpBg.sprite = theme.chamferBadgeSprite;
            bpBg.type = UnityEngine.UI.Image.Type.Sliced;
            bpBg.color = new Color(theme.accentAmber.r, theme.accentAmber.g, theme.accentAmber.b, 0.24f);
            bpBg.raycastTarget = false;
            TextMeshProUGUI bpTxt = CreateTMP("Text", buyPillGo.transform, theme.fontDisplayBold, 12f, theme.accentAmber, TextAlignmentOptions.Center);
            StretchFull(bpTxt.rectTransform);
            bpTxt.text = "[B] BUY · 20s";

            // Cash delta floating popup
            GameObject deltaGo = CreateUI("CashDeltaPopup", cashGo.transform);
            RectTransform dRt = deltaGo.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(0f, 1f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.anchoredPosition = new Vector2(0f, 8f);
            dRt.sizeDelta = new Vector2(260f, 26f);
            CanvasGroup dCg = deltaGo.AddComponent<CanvasGroup>();
            dCg.blocksRaycasts = false;
            TextMeshProUGUI dTxt = CreateTMP("Text", deltaGo.transform, theme.fontDisplayBold, 15f, theme.stateSuccess, TextAlignmentOptions.Left);
            StretchFull(dTxt.rectTransform);
            dTxt.outlineWidth = 0.2f;
            dTxt.outlineColor = Color.black;
            dTxt.text = "+$300 KILL REWARD";
            deltaGo.SetActive(false);

            // HP Card
            GameObject hpGo = CreateUI("HealthCard", groupGo.transform);
            RectTransform hpRt = hpGo.GetComponent<RectTransform>();
            hpRt.anchorMin = Vector2.zero;
            hpRt.anchorMax = Vector2.zero;
            hpRt.pivot = Vector2.zero;
            hpRt.anchoredPosition = Vector2.zero;
            hpRt.sizeDelta = new Vector2(246f, 74f);
            UnityEngine.UI.Image hpBg = hpGo.AddComponent<UnityEngine.UI.Image>();
            hpBg.sprite = theme.chamferPanelSprite;
            hpBg.type = UnityEngine.UI.Image.Type.Sliced;
            hpBg.color = new Color32(15, 18, 22, 224);
            hpBg.raycastTarget = false;
            CreateBorder(hpGo.transform, theme, theme.borderSubtle);

            GameObject hpGlowGo = CreateUI("LowHpGlow", hpGo.transform);
            StretchFull(hpGlowGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image hpGlow = hpGlowGo.AddComponent<UnityEngine.UI.Image>();
            hpGlow.sprite = theme.chamferBorderSprite;
            hpGlow.type = UnityEngine.UI.Image.Type.Sliced;
            hpGlow.color = theme.stateDanger;
            hpGlow.enabled = false;
            hpGlow.raycastTarget = false;

            GameObject hpStripeGo = CreateUI("AccentStripe", hpGo.transform);
            RectTransform hsRt = hpStripeGo.GetComponent<RectTransform>();
            hsRt.anchorMin = new Vector2(0f, 0.14f);
            hsRt.anchorMax = new Vector2(0f, 0.86f);
            hsRt.pivot = new Vector2(0f, 0.5f);
            hsRt.sizeDelta = new Vector2(4.5f, 0f);
            UnityEngine.UI.Image hpStripe = hpStripeGo.AddComponent<UnityEngine.UI.Image>();
            hpStripe.color = theme.stateSuccess;
            hpStripe.raycastTarget = false;

            TextMeshProUGUI hpLbl = CreateTMP("Label", hpGo.transform, theme.fontDisplaySemiBold, 11.5f, theme.textMuted, TextAlignmentOptions.Left);
            SetTopLeftRect(hpLbl.rectTransform, 18f, -10f, 80f, 16f);
            hpLbl.characterSpacing = 1.8f;
            hpLbl.text = "HEALTH";

            TextMeshProUGUI hpVal = CreateTMP("Value", hpGo.transform, theme.fontDisplayBold, 36f, theme.stateSuccess, TextAlignmentOptions.Left);
            SetTopLeftRect(hpVal.rectTransform, 18f, -24f, 86f, 40f);
            hpVal.text = "100";

            GameObject hpBarBg = CreateUI("BarBg", hpGo.transform);
            SetTopLeftRect(hpBarBg.GetComponent<RectTransform>(), 112f, -44f, 116f, 10f);
            hpBarBg.AddComponent<UnityEngine.UI.Image>().color = new Color32(34, 41, 51, 255);
            hpBarBg.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            GameObject hpBarFillGo = CreateUI("BarFill", hpBarBg.transform);
            StretchFull(hpBarFillGo.GetComponent<RectTransform>());
            UnityEngine.UI.Image hpFill = hpBarFillGo.AddComponent<UnityEngine.UI.Image>();
            hpFill.type = UnityEngine.UI.Image.Type.Simple;
            hpFill.color = theme.stateSuccess;
            hpFill.raycastTarget = false;

            // Armor Card
            GameObject arGo = CreateUI("ArmorCard", groupGo.transform);
            RectTransform arRt = arGo.GetComponent<RectTransform>();
            arRt.anchorMin = Vector2.zero;
            arRt.anchorMax = Vector2.zero;
            arRt.pivot = Vector2.zero;
            arRt.anchoredPosition = new Vector2(258f, 0f);
            arRt.sizeDelta = new Vector2(198f, 74f);
            UnityEngine.UI.Image arBg = arGo.AddComponent<UnityEngine.UI.Image>();
            arBg.sprite = theme.chamferPanelSprite;
            arBg.type = UnityEngine.UI.Image.Type.Sliced;
            arBg.color = new Color32(15, 18, 22, 224);
            arBg.raycastTarget = false;
            CreateBorder(arGo.transform, theme, theme.borderSubtle);

            GameObject arStripeGo = CreateUI("AccentStripe", arGo.transform);
            RectTransform asRt = arStripeGo.GetComponent<RectTransform>();
            asRt.anchorMin = new Vector2(0f, 0.14f);
            asRt.anchorMax = new Vector2(0f, 0.86f);
            asRt.pivot = new Vector2(0f, 0.5f);
            asRt.sizeDelta = new Vector2(4.5f, 0f);
            arStripeGo.AddComponent<UnityEngine.UI.Image>().color = theme.teamCT;
            arStripeGo.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            TextMeshProUGUI arLbl = CreateTMP("Label", arGo.transform, theme.fontDisplaySemiBold, 11.5f, theme.textMuted, TextAlignmentOptions.Left);
            SetTopLeftRect(arLbl.rectTransform, 18f, -10f, 70f, 16f);
            arLbl.characterSpacing = 1.8f;
            arLbl.text = "ARMOR";

            TextMeshProUGUI arVal = CreateTMP("Value", arGo.transform, theme.fontDisplayBold, 34f, theme.teamCT, TextAlignmentOptions.Left);
            SetTopLeftRect(arVal.rectTransform, 18f, -24f, 74f, 40f);
            arVal.text = "0";

            GameObject arBarBg = CreateUI("BarBg", arGo.transform);
            SetTopLeftRect(arBarBg.GetComponent<RectTransform>(), 94f, -44f, 88f, 10f);
            arBarBg.AddComponent<UnityEngine.UI.Image>().color = new Color32(34, 41, 51, 255);
            arBarBg.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            GameObject arBarFillGo = CreateUI("BarFill", arBarBg.transform);
            RectTransform arFillRt = arBarFillGo.GetComponent<RectTransform>();
            StretchFull(arFillRt);
            arFillRt.anchorMax = new Vector2(0f, 1f);
            UnityEngine.UI.Image arFill = arBarFillGo.AddComponent<UnityEngine.UI.Image>();
            arFill.type = UnityEngine.UI.Image.Type.Simple;
            arFill.color = theme.teamCT;
            arFill.raycastTarget = false;

            GameObject helmGo = BuildTinyBadge(arGo.transform, theme, "HelmetBadge", 94f, -12f, 44f, "HELM", theme.accentAmber);
            GameObject kitGo = BuildTinyBadge(arGo.transform, theme, "KitBadge", 142f, -12f, 40f, "KIT", theme.stateSuccess);
            helmGo.SetActive(false);
            kitGo.SetActive(false);

            so.FindProperty("hpCardRoot").objectReferenceValue = hpRt;
            so.FindProperty("hpAccentStripe").objectReferenceValue = hpStripe;
            so.FindProperty("hpValueText").objectReferenceValue = hpVal;
            so.FindProperty("hpBarFill").objectReferenceValue = hpFill;
            so.FindProperty("hpLowGlow").objectReferenceValue = hpGlow;
            so.FindProperty("armorValueText").objectReferenceValue = arVal;
            so.FindProperty("armorBarFill").objectReferenceValue = arFill;
            so.FindProperty("helmetBadge").objectReferenceValue = helmGo;
            so.FindProperty("kitBadge").objectReferenceValue = kitGo;
            so.FindProperty("cashValueText").objectReferenceValue = cashTxt;
            so.FindProperty("buyHintPill").objectReferenceValue = bpRt;
            so.FindProperty("buyHintText").objectReferenceValue = bpTxt;
            so.FindProperty("cashDeltaRoot").objectReferenceValue = dRt;
            so.FindProperty("cashDeltaGroup").objectReferenceValue = dCg;
            so.FindProperty("cashDeltaText").objectReferenceValue = dTxt;
        }

        private static GameObject BuildTinyBadge(Transform parent, UIThemeConfig theme, string name, float x, float y, float w, string txt, Color col)
        {
            GameObject go = CreateUI(name, parent);
            SetTopLeftRect(go.GetComponent<RectTransform>(), x, y, w, 19f);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferBadgeSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = col;
            bg.raycastTarget = false;
            TextMeshProUGUI t = CreateTMP("Text", go.transform, theme.fontDisplayBold, 10.5f, new Color32(15, 18, 22, 255), TextAlignmentOptions.Center);
            StretchFull(t.rectTransform);
            t.text = txt;
            return go;
        }

        private static void BuildBottomRightLoadout(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            GameObject groupGo = CreateUI("BottomRight_Loadout", parent);
            RectTransform gRt = groupGo.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(1f, 0f);
            gRt.anchorMax = new Vector2(1f, 0f);
            gRt.pivot = new Vector2(1f, 0f);
            gRt.anchoredPosition = new Vector2(-32f, 32f);
            gRt.sizeDelta = new Vector2(360f, 120f);

            // Weapon Slot Pills row
            string[] labels = { "1 SMG", "2 PSTL", "3 KNIF", "4 NADE", "5 C4" };
            GameObject pillsRow = CreateUI("SlotPillsRow", groupGo.transform);
            RectTransform prRt = pillsRow.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(1f, 0f);
            prRt.anchorMax = new Vector2(1f, 0f);
            prRt.pivot = new Vector2(1f, 0f);
            prRt.anchoredPosition = new Vector2(0f, 84f);
            prRt.sizeDelta = new Vector2(356f, 28f);

            HorizontalLayoutGroup hlg = pillsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = 6f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            SerializedProperty pillsProp = so.FindProperty("slotPills");
            pillsProp.arraySize = 5;
            for (int i = 0; i < 5; i++)
            {
                GameObject pGo = CreateUI($"Slot_{i + 1}", pillsRow.transform);
                RectTransform pRt = pGo.GetComponent<RectTransform>();
                pRt.sizeDelta = new Vector2(i == 4 ? 54f : 68f, 26f);
                UnityEngine.UI.Image pBg = pGo.AddComponent<UnityEngine.UI.Image>();
                pBg.sprite = theme.chamferBadgeSprite;
                pBg.type = UnityEngine.UI.Image.Type.Sliced;
                pBg.color = new Color32(15, 18, 22, 180);
                pBg.raycastTarget = false;
                UnityEngine.UI.Image pBorder = CreateBorder(pGo.transform, theme, theme.borderSubtle);
                TextMeshProUGUI pTxt = CreateTMP("Label", pGo.transform, theme.fontDisplayBold, 11.5f, theme.textMuted, TextAlignmentOptions.Center);
                StretchFull(pTxt.rectTransform);
                pTxt.characterSpacing = 0.8f;
                pTxt.text = labels[i];

                if (i == 4) pGo.SetActive(false);

                SerializedProperty el = pillsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("root").objectReferenceValue = pRt;
                el.FindPropertyRelative("bg").objectReferenceValue = pBg;
                el.FindPropertyRelative("border").objectReferenceValue = pBorder;
                el.FindPropertyRelative("label").objectReferenceValue = pTxt;
            }

            // Main Ammo Card
            GameObject cardGo = CreateUI("AmmoCard", groupGo.transform);
            RectTransform cRt = cardGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0f);
            cRt.anchorMax = new Vector2(1f, 0f);
            cRt.pivot = new Vector2(1f, 0f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(316f, 74f);

            UnityEngine.UI.Image cBg = cardGo.AddComponent<UnityEngine.UI.Image>();
            cBg.sprite = theme.chamferPanelSprite;
            cBg.type = UnityEngine.UI.Image.Type.Sliced;
            cBg.color = new Color32(15, 18, 22, 224);
            cBg.raycastTarget = false;
            CreateBorder(cardGo.transform, theme, theme.borderSubtle);

            GameObject aStripeGo = CreateUI("AccentStripe", cardGo.transform);
            RectTransform asRt = aStripeGo.GetComponent<RectTransform>();
            asRt.anchorMin = new Vector2(1f, 0.14f);
            asRt.anchorMax = new Vector2(1f, 0.86f);
            asRt.pivot = new Vector2(1f, 0.5f);
            asRt.sizeDelta = new Vector2(4.5f, 0f);
            UnityEngine.UI.Image aStripe = aStripeGo.AddComponent<UnityEngine.UI.Image>();
            aStripe.color = theme.teamCT;
            aStripe.raycastTarget = false;

            GameObject wIconGo = CreateUI("WeaponIcon", cardGo.transform);
            SetTopLeftRect(wIconGo.GetComponent<RectTransform>(), 16f, -18f, 52f, 38f);
            UnityEngine.UI.Image wIcon = wIconGo.AddComponent<UnityEngine.UI.Image>();
            wIcon.sprite = theme.iconSMG;
            wIcon.preserveAspect = true;
            wIcon.color = new Color32(242, 239, 233, 210);
            wIcon.raycastTarget = false;

            TextMeshProUGUI wName = CreateTMP("WeaponName", cardGo.transform, theme.fontDisplaySemiBold, 11.5f, theme.textMuted, TextAlignmentOptions.Left);
            SetTopLeftRect(wName.rectTransform, 80f, -9f, 216f, 16f);
            wName.characterSpacing = 1.4f;
            wName.text = "SMG-K TACTICAL";

            GameObject ammoNumGo = CreateUI("AmmoMainNum", cardGo.transform);
            RectTransform anRt = ammoNumGo.GetComponent<RectTransform>();
            anRt.anchorMin = new Vector2(0f, 1f);
            anRt.anchorMax = new Vector2(0f, 1f);
            anRt.pivot = new Vector2(0.5f, 0.5f);
            anRt.anchoredPosition = new Vector2(113f, -44f);
            anRt.sizeDelta = new Vector2(68f, 40f);
            TextMeshProUGUI ammoMain = ammoNumGo.AddComponent<TextMeshProUGUI>();
            ammoMain.font = theme.fontDisplayBold;
            ammoMain.fontSize = 36f;
            ammoMain.enableAutoSizing = true;
            ammoMain.fontSizeMin = 17f;
            ammoMain.fontSizeMax = 36f;
            ammoMain.textWrappingMode = TextWrappingModes.NoWrap;
            ammoMain.color = theme.textPrimary;
            ammoMain.alignment = TextAlignmentOptions.Left;
            ammoMain.raycastTarget = false;
            ammoMain.text = "30";

            TextMeshProUGUI ammoRes = CreateTMP("AmmoReserve", cardGo.transform, theme.fontDisplaySemiBold, 19f, theme.textMuted, TextAlignmentOptions.Left);
            SetTopLeftRect(ammoRes.rectTransform, 134f, -31f, 68f, 28f);
            ammoRes.text = "/ 90";

            TextMeshProUGUI ammoPrompt = CreateTMP("AmmoPrompt", cardGo.transform, theme.fontDisplayBold, 10.5f, theme.stateDanger, TextAlignmentOptions.Right);
            SetTopLeftRect(ammoPrompt.rectTransform, 152f, -38f, 148f, 20f);
            ammoPrompt.textWrappingMode = TextWrappingModes.NoWrap;
            ammoPrompt.text = "";

            GameObject rBarGo = CreateUI("ReloadBarBg", cardGo.transform);
            SetTopLeftRect(rBarGo.GetComponent<RectTransform>(), 80f, -54f, 214f, 7f);
            rBarGo.AddComponent<UnityEngine.UI.Image>().color = new Color32(34, 41, 51, 255);
            rBarGo.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            GameObject rFillGo = CreateUI("Fill", rBarGo.transform);
            RectTransform rFillRt = rFillGo.GetComponent<RectTransform>();
            StretchFull(rFillRt);
            rFillRt.anchorMax = new Vector2(0f, 1f);
            UnityEngine.UI.Image rFill = rFillGo.AddComponent<UnityEngine.UI.Image>();
            rFill.type = UnityEngine.UI.Image.Type.Simple;
            rFill.color = theme.accentAmber;
            rFill.raycastTarget = false;
            rBarGo.SetActive(false);

            so.FindProperty("ammoAccentStripe").objectReferenceValue = aStripe;
            so.FindProperty("weaponIconImage").objectReferenceValue = wIcon;
            so.FindProperty("weaponNameText").objectReferenceValue = wName;
            so.FindProperty("ammoMainNumRect").objectReferenceValue = anRt;
            so.FindProperty("ammoMainText").objectReferenceValue = ammoMain;
            so.FindProperty("ammoReserveText").objectReferenceValue = ammoRes;
            so.FindProperty("ammoPromptText").objectReferenceValue = ammoPrompt;
            so.FindProperty("reloadBarRoot").objectReferenceValue = rBarGo;
            so.FindProperty("reloadBarFill").objectReferenceValue = rFill;
        }

        private static void BuildCrosshairGroup(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            GameObject root = CreateUI("Crosshair_Root", parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            SetCenterRect(rt, 0f, 0f, 96f, 96f);

            // Reload progress ring around crosshair
            GameObject ringBgGo = CreateUI("ReloadRingBg", root.transform);
            SetCenterRect(ringBgGo.GetComponent<RectTransform>(), 0f, 0f, 54f, 54f);
            UnityEngine.UI.Image ringBg = ringBgGo.AddComponent<UnityEngine.UI.Image>();
            ringBg.sprite = theme.radialRingSprite;
            ringBg.color = new Color32(15, 18, 22, 160);
            ringBg.enabled = false;
            ringBg.raycastTarget = false;

            GameObject ringFillGo = CreateUI("ReloadRingFill", root.transform);
            SetCenterRect(ringFillGo.GetComponent<RectTransform>(), 0f, 0f, 54f, 54f);
            UnityEngine.UI.Image ringFill = ringFillGo.AddComponent<UnityEngine.UI.Image>();
            ringFill.sprite = theme.radialRingSprite;
            ringFill.type = UnityEngine.UI.Image.Type.Filled;
            ringFill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            ringFill.fillClockwise = true;
            ringFill.color = theme.accentAmber;
            ringFill.fillAmount = 0f;
            ringFill.enabled = false;
            ringFill.raycastTarget = false;

            // 4 arms (Outline behind Fill)
            SerializedProperty armsProp = so.FindProperty("crosshairArms");
            armsProp.arraySize = 4;
            string[] names = { "Left", "Right", "Top", "Bottom" };
            for (int i = 0; i < 4; i++)
            {
                GameObject outGo = CreateUI($"ArmOut_{names[i]}", root.transform);
                SetCenterRect(outGo.GetComponent<RectTransform>(), 0f, 0f, 14f, 5f);
                UnityEngine.UI.Image oImg = outGo.AddComponent<UnityEngine.UI.Image>();
                oImg.color = new Color32(0, 0, 0, 225);
                oImg.raycastTarget = false;

                SerializedProperty el = armsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("outlineRect").objectReferenceValue = outGo.GetComponent<RectTransform>();
                el.FindPropertyRelative("outlineImg").objectReferenceValue = oImg;
            }
            for (int i = 0; i < 4; i++)
            {
                GameObject fGo = CreateUI($"ArmFill_{names[i]}", root.transform);
                SetCenterRect(fGo.GetComponent<RectTransform>(), 0f, 0f, 11f, 2.4f);
                UnityEngine.UI.Image fImg = fGo.AddComponent<UnityEngine.UI.Image>();
                fImg.color = FPSFramework.UI.FPSMenuManager.CrosshairPalette[0];
                fImg.raycastTarget = false;

                SerializedProperty el = armsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("fillRect").objectReferenceValue = fGo.GetComponent<RectTransform>();
                el.FindPropertyRelative("fillImg").objectReferenceValue = fImg;
            }

            // Center dot
            GameObject dotOutGo = CreateUI("DotOutline", root.transform);
            SetCenterRect(dotOutGo.GetComponent<RectTransform>(), 0f, 0f, 5.4f, 5.4f);
            UnityEngine.UI.Image dotOut = dotOutGo.AddComponent<UnityEngine.UI.Image>();
            dotOut.color = new Color32(0, 0, 0, 225);
            dotOut.raycastTarget = false;

            GameObject dotFillGo = CreateUI("DotFill", root.transform);
            SetCenterRect(dotFillGo.GetComponent<RectTransform>(), 0f, 0f, 2.8f, 2.8f);
            UnityEngine.UI.Image dotFill = dotFillGo.AddComponent<UnityEngine.UI.Image>();
            dotFill.color = FPSFramework.UI.FPSMenuManager.CrosshairPalette[0];
            dotFill.raycastTarget = false;

            // Hitmarker X (45° rotated)
            GameObject hmGo = CreateUI("Hitmarker", root.transform);
            RectTransform hmRt = hmGo.GetComponent<RectTransform>();
            SetCenterRect(hmRt, 0f, 0f, 40f, 40f);
            hmRt.localEulerAngles = new Vector3(0f, 0f, 45f);
            SerializedProperty hmLines = so.FindProperty("hitmarkerLines");
            hmLines.arraySize = 4;
            Vector2[] hmPos = { new Vector2(-11f, 0f), new Vector2(11f, 0f), new Vector2(0f, 11f), new Vector2(0f, -11f) };
            Vector2[] hmSz = { new Vector2(9f, 2.6f), new Vector2(9f, 2.6f), new Vector2(2.6f, 9f), new Vector2(2.6f, 9f) };
            for (int i = 0; i < 4; i++)
            {
                GameObject lGo = CreateUI($"HM_{i}", hmGo.transform);
                SetCenterRect(lGo.GetComponent<RectTransform>(), hmPos[i].x, hmPos[i].y, hmSz[i].x, hmSz[i].y);
                UnityEngine.UI.Image li = lGo.AddComponent<UnityEngine.UI.Image>();
                li.color = Color.white;
                li.raycastTarget = false;
                hmLines.GetArrayElementAtIndex(i).objectReferenceValue = li;
            }
            hmGo.SetActive(false);

            so.FindProperty("crosshairRoot").objectReferenceValue = rt;
            so.FindProperty("crosshairDotOutlineRect").objectReferenceValue = dotOutGo.GetComponent<RectTransform>();
            so.FindProperty("crosshairDotOutlineImg").objectReferenceValue = dotOut;
            so.FindProperty("crosshairDotFillRect").objectReferenceValue = dotFillGo.GetComponent<RectTransform>();
            so.FindProperty("crosshairDotFillImg").objectReferenceValue = dotFill;
            so.FindProperty("reloadRingBg").objectReferenceValue = ringBg;
            so.FindProperty("reloadRingFill").objectReferenceValue = ringFill;
            so.FindProperty("hitmarkerRoot").objectReferenceValue = hmRt;
        }

        private static void BuildKillfeed(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            GameObject kfGo = CreateUI("Killfeed_Container", parent);
            RectTransform kfRt = kfGo.GetComponent<RectTransform>();
            kfRt.anchorMin = new Vector2(1f, 1f);
            kfRt.anchorMax = new Vector2(1f, 1f);
            kfRt.pivot = new Vector2(1f, 1f);
            kfRt.anchoredPosition = new Vector2(-28f, -24f);
            kfRt.sizeDelta = new Vector2(560f, 160f);

            SerializedProperty rowsProp = so.FindProperty("killfeedRows");
            rowsProp.arraySize = 4;

            for (int i = 0; i < 4; i++)
            {
                GameObject rowGo = CreateUI($"KillfeedRow_{i}", kfGo.transform);
                RectTransform rRt = rowGo.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(1f, 1f);
                rRt.anchorMax = new Vector2(1f, 1f);
                rRt.pivot = new Vector2(1f, 1f);
                rRt.anchoredPosition = new Vector2(0f, -i * 38f);
                rRt.sizeDelta = new Vector2(0f, 32f);

                CanvasGroup rCg = rowGo.AddComponent<CanvasGroup>();
                rCg.blocksRaycasts = false;

                UnityEngine.UI.Image bg = rowGo.AddComponent<UnityEngine.UI.Image>();
                bg.sprite = theme.chamferBadgeSprite;
                bg.type = UnityEngine.UI.Image.Type.Sliced;
                bg.color = new Color32(15, 18, 22, 224);
                bg.raycastTarget = false;

                HorizontalLayoutGroup hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 4, 4);
                hlg.spacing = 8f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                ContentSizeFitter csf = rowGo.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

                // Accent stripe on left (ignore layout so it hugs edge!)
                GameObject stGo = CreateUI("Stripe", rowGo.transform);
                LayoutElement stLe = stGo.AddComponent<LayoutElement>();
                stLe.ignoreLayout = true;
                RectTransform stRt = stGo.GetComponent<RectTransform>();
                stRt.anchorMin = new Vector2(0f, 0.14f);
                stRt.anchorMax = new Vector2(0f, 0.86f);
                stRt.pivot = new Vector2(0f, 0.5f);
                stRt.sizeDelta = new Vector2(3.5f, 0f);
                UnityEngine.UI.Image stripeImg = stGo.AddComponent<UnityEngine.UI.Image>();
                stripeImg.color = theme.teamCT;
                stripeImg.raycastTarget = false;

                TextMeshProUGUI attTmp = CreateInlineTMP("Attacker", rowGo.transform, theme.fontDisplayBold, 13.5f, theme.teamCT, "CT (YOU)");
                TextMeshProUGUI wpnTmp = CreateInlineTMP("Weapon", rowGo.transform, theme.fontDisplaySemiBold, 12.5f, theme.textPrimary, "AWP MAGNUM SNIPER");

                GameObject hsGo = CreateUI("HSBadge", rowGo.transform);
                RectTransform hsRt = hsGo.GetComponent<RectTransform>();
                hsRt.sizeDelta = new Vector2(22f, 20f);
                LayoutElement hsLe = hsGo.AddComponent<LayoutElement>();
                hsLe.preferredWidth = 22f;
                hsLe.preferredHeight = 20f;
                UnityEngine.UI.Image hsImg = hsGo.AddComponent<UnityEngine.UI.Image>();
                hsImg.sprite = theme.iconHeadshot;
                hsImg.preserveAspect = true;
                hsImg.color = theme.accentAmber;
                hsImg.raycastTarget = false;

                TextMeshProUGUI vicTmp = CreateInlineTMP("Victim", rowGo.transform, theme.fontDisplayBold, 13.5f, theme.teamT, "SOLDIER A");

                rowGo.SetActive(false);

                SerializedProperty el = rowsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("root").objectReferenceValue = rRt;
                el.FindPropertyRelative("group").objectReferenceValue = rCg;
                el.FindPropertyRelative("accentStripe").objectReferenceValue = stripeImg;
                el.FindPropertyRelative("attackerText").objectReferenceValue = attTmp;
                el.FindPropertyRelative("weaponText").objectReferenceValue = wpnTmp;
                el.FindPropertyRelative("hsBadgeRoot").objectReferenceValue = hsRt;
                el.FindPropertyRelative("hsIcon").objectReferenceValue = hsImg;
                el.FindPropertyRelative("victimText").objectReferenceValue = vicTmp;
            }

            so.FindProperty("killfeedContainer").objectReferenceValue = kfRt;
        }

        private static TextMeshProUGUI CreateInlineTMP(string name, Transform parent, TMP_FontAsset font, float size, Color color, string sample)
        {
            TextMeshProUGUI tmp = CreateTMP(name, parent, font, size, color, TextAlignmentOptions.Left);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.characterSpacing = 0.8f;
            tmp.text = sample;
            tmp.rectTransform.sizeDelta = new Vector2(0f, 22f);
            return tmp;
        }

        private static void BuildObjectivePrompts(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            // Dropped C4 Warning Pill
            GameObject dropGo = CreateUI("DroppedC4_Banner", parent);
            RectTransform dropRt = dropGo.GetComponent<RectTransform>();
            dropRt.anchorMin = new Vector2(0.5f, 0.28f);
            dropRt.anchorMax = new Vector2(0.5f, 0.28f);
            dropRt.pivot = new Vector2(0.5f, 0.5f);
            dropRt.sizeDelta = new Vector2(360f, 40f);
            UnityEngine.UI.Image dBg = dropGo.AddComponent<UnityEngine.UI.Image>();
            dBg.sprite = theme.chamferBadgeSprite;
            dBg.type = UnityEngine.UI.Image.Type.Sliced;
            dBg.color = new Color32(42, 16, 16, 228);
            dBg.raycastTarget = false;
            CreateBorder(dropGo.transform, theme, theme.stateDanger);
            TextMeshProUGUI dTxt = CreateTMP("Text", dropGo.transform, theme.fontDisplayBold, 14f, theme.stateDanger, TextAlignmentOptions.Center);
            StretchFull(dTxt.rectTransform);
            dTxt.characterSpacing = 1.6f;
            dTxt.text = "[!]  BOMB DROPPED  —  GUARD C4";
            dropGo.SetActive(false);

            // Defuse Prompt with circular radial progress ring around keycap [E]
            GameObject defGo = CreateUI("DefusePrompt_Root", parent);
            RectTransform defRt = defGo.GetComponent<RectTransform>();
            defRt.anchorMin = new Vector2(0.5f, 0.30f);
            defRt.anchorMax = new Vector2(0.5f, 0.30f);
            defRt.pivot = new Vector2(0.5f, 0.5f);
            defRt.sizeDelta = new Vector2(364f, 84f);

            UnityEngine.UI.Image defBg = defGo.AddComponent<UnityEngine.UI.Image>();
            defBg.sprite = theme.chamferPanelSprite;
            defBg.type = UnityEngine.UI.Image.Type.Sliced;
            defBg.color = new Color32(12, 15, 19, 242);
            defBg.raycastTarget = false;
            CreateBorder(defGo.transform, theme, theme.teamCT);

            // Keycap + radial ring on left side
            GameObject ringBgGo = CreateUI("DefuseRingBg", defGo.transform);
            RectTransform rbgRt = ringBgGo.GetComponent<RectTransform>();
            rbgRt.anchorMin = new Vector2(0f, 0.5f);
            rbgRt.anchorMax = new Vector2(0f, 0.5f);
            rbgRt.pivot = new Vector2(0.5f, 0.5f);
            rbgRt.anchoredPosition = new Vector2(46f, 0f);
            rbgRt.sizeDelta = new Vector2(62f, 62f);
            UnityEngine.UI.Image ringBg = ringBgGo.AddComponent<UnityEngine.UI.Image>();
            ringBg.sprite = theme.radialRingSprite;
            ringBg.color = new Color32(95, 168, 255, 58);
            ringBg.enabled = false;
            ringBg.raycastTarget = false;

            GameObject ringFillGo = CreateUI("DefuseRingFill", defGo.transform);
            RectTransform rfRt = ringFillGo.GetComponent<RectTransform>();
            rfRt.anchorMin = new Vector2(0f, 0.5f);
            rfRt.anchorMax = new Vector2(0f, 0.5f);
            rfRt.pivot = new Vector2(0.5f, 0.5f);
            rfRt.anchoredPosition = new Vector2(46f, 0f);
            rfRt.sizeDelta = new Vector2(62f, 62f);
            UnityEngine.UI.Image ringFill = ringFillGo.AddComponent<UnityEngine.UI.Image>();
            ringFill.sprite = theme.radialRingSprite;
            ringFill.type = UnityEngine.UI.Image.Type.Filled;
            ringFill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            ringFill.fillClockwise = true;
            ringFill.color = theme.teamCT;
            ringFill.fillAmount = 0f;
            ringFill.enabled = false;
            ringFill.raycastTarget = false;

            GameObject keyGo = CreateUI("Keycap_E", defGo.transform);
            RectTransform kRt = keyGo.GetComponent<RectTransform>();
            kRt.anchorMin = new Vector2(0f, 0.5f);
            kRt.anchorMax = new Vector2(0f, 0.5f);
            kRt.pivot = new Vector2(0.5f, 0.5f);
            kRt.anchoredPosition = new Vector2(46f, 0f);
            kRt.sizeDelta = new Vector2(40f, 40f);
            UnityEngine.UI.Image kBg = keyGo.AddComponent<UnityEngine.UI.Image>();
            kBg.sprite = theme.keycapBgSprite;
            kBg.type = UnityEngine.UI.Image.Type.Sliced;
            kBg.color = theme.glassElevated;
            kBg.raycastTarget = false;
            CreateBorder(keyGo.transform, theme, theme.teamCT);
            TextMeshProUGUI kTxt = CreateTMP("Key", keyGo.transform, theme.fontDisplayBold, 20f, theme.textPrimary, TextAlignmentOptions.Center);
            StretchFull(kTxt.rectTransform);
            kTxt.text = "E";

            TextMeshProUGUI defTitle = CreateTMP("Title", defGo.transform, theme.fontDisplayBold, 16f, theme.teamCT, TextAlignmentOptions.Left);
            SetTopLeftRect(defTitle.rectTransform, 92f, -18f, 252f, 24f);
            defTitle.characterSpacing = 1.4f;
            defTitle.text = "HOLD TO DEFUSE BOMB";

            TextMeshProUGUI defTime = CreateTMP("Timer", defGo.transform, theme.fontDisplaySemiBold, 18f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(defTime.rectTransform, 92f, -44f, 180f, 24f);
            defTime.text = "10.0s";

            defGo.SetActive(false);

            so.FindProperty("droppedC4Banner").objectReferenceValue = dropGo;
            so.FindProperty("defusePromptRoot").objectReferenceValue = defGo;
            so.FindProperty("defuseKeycapRect").objectReferenceValue = kRt;
            so.FindProperty("defuseRingBg").objectReferenceValue = ringBg;
            so.FindProperty("defuseRingFill").objectReferenceValue = ringFill;
            so.FindProperty("defuseTitleText").objectReferenceValue = defTitle;
            so.FindProperty("defuseTimerText").objectReferenceValue = defTime;
        }

        private static void BuildBannersAndHints(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            // 1. Elimination Banner
            GameObject elimGo = CreateUI("EliminationBanner", parent);
            RectTransform elimRt = elimGo.GetComponent<RectTransform>();
            elimRt.anchorMin = new Vector2(0.5f, 1f);
            elimRt.anchorMax = new Vector2(0.5f, 1f);
            elimRt.pivot = new Vector2(0.5f, 1f);
            elimRt.anchoredPosition = new Vector2(0f, -106f);
            elimRt.sizeDelta = new Vector2(400f, 46f);
            CanvasGroup elimCg = elimGo.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image elimBg = elimGo.AddComponent<UnityEngine.UI.Image>();
            elimBg.sprite = theme.chamferPanelSprite;
            elimBg.type = UnityEngine.UI.Image.Type.Sliced;
            elimBg.color = new Color32(15, 18, 22, 232);
            elimBg.raycastTarget = false;
            UnityEngine.UI.Image elimBorder = CreateBorder(elimGo.transform, theme, theme.accentAmber);
            GameObject elimStripeGo = CreateUI("Stripe", elimGo.transform);
            RectTransform esRt = elimStripeGo.GetComponent<RectTransform>();
            esRt.anchorMin = new Vector2(0f, 0.14f);
            esRt.anchorMax = new Vector2(0f, 0.86f);
            esRt.pivot = new Vector2(0f, 0.5f);
            esRt.sizeDelta = new Vector2(4.5f, 0f);
            UnityEngine.UI.Image elimStripe = elimStripeGo.AddComponent<UnityEngine.UI.Image>();
            elimStripe.color = theme.accentAmber;
            elimStripe.raycastTarget = false;
            TextMeshProUGUI elimTxt = CreateTMP("Text", elimGo.transform, theme.fontDisplayBold, 17f, theme.accentAmber, TextAlignmentOptions.Center);
            StretchFull(elimTxt.rectTransform);
            elimTxt.characterSpacing = 2.2f;
            elimTxt.text = "HEADSHOT ELIMINATION";
            elimGo.SetActive(false);

            // 2. FreezeTime Banner
            GameObject frGo = CreateUI("FreezeTimeBanner", parent);
            RectTransform frRt = frGo.GetComponent<RectTransform>();
            frRt.anchorMin = new Vector2(0.5f, 1f);
            frRt.anchorMax = new Vector2(0.5f, 1f);
            frRt.pivot = new Vector2(0.5f, 1f);
            frRt.anchoredPosition = new Vector2(0f, -104f);
            frRt.sizeDelta = new Vector2(380f, 56f);
            UnityEngine.UI.Image frBg = frGo.AddComponent<UnityEngine.UI.Image>();
            frBg.sprite = theme.chamferPanelSprite;
            frBg.type = UnityEngine.UI.Image.Type.Sliced;
            frBg.color = new Color32(15, 18, 22, 226);
            frBg.raycastTarget = false;
            CreateBorder(frGo.transform, theme, theme.teamCT);
            TextMeshProUGUI frTitle = CreateTMP("Title", frGo.transform, theme.fontDisplayBold, 19f, theme.teamCT, TextAlignmentOptions.Center);
            SetCenterRect(frTitle.rectTransform, 0f, 10f, 360f, 24f);
            frTitle.characterSpacing = 2.0f;
            frTitle.text = "ROUND 1  —  PREPARE";
            TextMeshProUGUI frSub = CreateTMP("Sub", frGo.transform, theme.fontDisplaySemiBold, 12.5f, theme.textPrimary, TextAlignmentOptions.Center);
            SetCenterRect(frSub.rectTransform, 0f, -13f, 360f, 18f);
            frSub.characterSpacing = 1.4f;
            frSub.text = "COMBAT STARTS IN 4 SECONDS  ·  [B] BUY";
            frGo.SetActive(false);

            // 3. RoundEnd Banner (with UIEffect blur->sharp backdrop!)
            GameObject reGo = CreateUI("RoundEndBanner", parent);
            RectTransform reRt = reGo.GetComponent<RectTransform>();
            reRt.anchorMin = new Vector2(0.5f, 0.72f);
            reRt.anchorMax = new Vector2(0.5f, 0.72f);
            reRt.pivot = new Vector2(0.5f, 0.5f);
            reRt.sizeDelta = new Vector2(580f, 84f);
            CanvasGroup reCg = reGo.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image reBg = reGo.AddComponent<UnityEngine.UI.Image>();
            reBg.sprite = theme.chamferPanelSprite;
            reBg.type = UnityEngine.UI.Image.Type.Sliced;
            reBg.color = new Color32(15, 18, 22, 236);
            reBg.raycastTarget = false;
            UIEffect reBlur = reGo.AddComponent<UIEffect>();
            reBlur.samplingFilter = SamplingFilter.BlurFast;
            reBlur.samplingIntensity = 0f;
            UnityEngine.UI.Image reBorder = CreateBorder(reGo.transform, theme, theme.stateSuccess);
            GameObject reStripeGo = CreateUI("Stripe", reGo.transform);
            RectTransform resRt = reStripeGo.GetComponent<RectTransform>();
            resRt.anchorMin = new Vector2(0f, 0.14f);
            resRt.anchorMax = new Vector2(0f, 0.86f);
            resRt.pivot = new Vector2(0f, 0.5f);
            resRt.sizeDelta = new Vector2(5f, 0f);
            UnityEngine.UI.Image reStripe = reStripeGo.AddComponent<UnityEngine.UI.Image>();
            reStripe.color = theme.stateSuccess;
            reStripe.raycastTarget = false;
            TextMeshProUGUI reTitle = CreateTMP("Title", reGo.transform, theme.fontDisplayBold, 24f, theme.stateSuccess, TextAlignmentOptions.Center);
            SetCenterRect(reTitle.rectTransform, 0f, 13f, 540f, 32f);
            reTitle.characterSpacing = 2.0f;
            TextMeshProUGUI reScore = CreateTMP("Score", reGo.transform, theme.fontDisplaySemiBold, 15f, theme.textPrimary, TextAlignmentOptions.Center);
            SetCenterRect(reScore.rectTransform, 0f, -18f, 540f, 22f);
            reScore.characterSpacing = 1.6f;
            reGo.SetActive(false);

            // 4. MatchOver Banner (with UIEffect blur->sharp backdrop!)
            GameObject moGo = CreateUI("MatchOverBanner", parent);
            RectTransform moRt = moGo.GetComponent<RectTransform>();
            SetCenterRect(moRt, 0f, 20f, 640f, 194f);
            CanvasGroup moCg = moGo.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image moBg = moGo.AddComponent<UnityEngine.UI.Image>();
            moBg.sprite = theme.chamferPanelSprite;
            moBg.type = UnityEngine.UI.Image.Type.Sliced;
            moBg.color = new Color32(15, 18, 22, 242);
            moBg.raycastTarget = false;
            UIEffect moBlur = moGo.AddComponent<UIEffect>();
            moBlur.samplingFilter = SamplingFilter.BlurFast;
            moBlur.samplingIntensity = 0f;
            UnityEngine.UI.Image moBorder = CreateBorder(moGo.transform, theme, theme.teamCT);
            TextMeshProUGUI moTitle = CreateTMP("Title", moGo.transform, theme.fontDisplayBold, 38f, theme.teamCT, TextAlignmentOptions.Center);
            SetCenterRect(moTitle.rectTransform, 0f, 44f, 600f, 46f);
            moTitle.characterSpacing = 3.0f;
            TextMeshProUGUI moScore = CreateTMP("Score", moGo.transform, theme.fontDisplaySemiBold, 18f, theme.textPrimary, TextAlignmentOptions.Center);
            SetCenterRect(moScore.rectTransform, 0f, -2f, 600f, 26f);
            moScore.characterSpacing = 1.8f;
            TextMeshProUGUI moStats = CreateTMP("Stats", moGo.transform, theme.fontDisplaySemiBold, 14f, theme.textMuted, TextAlignmentOptions.Center);
            SetCenterRect(moStats.rectTransform, 0f, -32f, 600f, 22f);
            moStats.characterSpacing = 1.6f;
            TextMeshProUGUI moHint = CreateTMP("Hint", moGo.transform, theme.fontDisplayBold, 13.5f, theme.accentAmber, TextAlignmentOptions.Center);
            SetCenterRect(moHint.rectTransform, 0f, -66f, 600f, 22f);
            moHint.characterSpacing = 1.8f;
            moHint.text = "PRESS  [SPACE]  OR CLICK TO RESTART MATCH";
            moGo.SetActive(false);

            // 5. Death State Banner (pairs with URP DeathStatePostFX grayscale Volume)
            GameObject deathGo = CreateUI("DeathBanner", parent);
            RectTransform dRt = deathGo.GetComponent<RectTransform>();
            SetCenterRect(dRt, 0f, -40f, 420f, 84f);
            CanvasGroup deathCg = deathGo.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image deathBg = deathGo.AddComponent<UnityEngine.UI.Image>();
            deathBg.sprite = theme.chamferPanelSprite;
            deathBg.type = UnityEngine.UI.Image.Type.Sliced;
            deathBg.color = new Color32(28, 12, 14, 226);
            deathBg.raycastTarget = false;
            CreateBorder(deathGo.transform, theme, theme.stateDanger);
            TextMeshProUGUI dTitle = CreateTMP("Title", deathGo.transform, theme.fontDisplayBold, 28f, theme.stateDanger, TextAlignmentOptions.Center);
            SetCenterRect(dTitle.rectTransform, 0f, 12f, 380f, 34f);
            dTitle.characterSpacing = 3.2f;
            dTitle.text = "ELIMINATED";
            TextMeshProUGUI dSub = CreateTMP("Sub", deathGo.transform, theme.fontDisplaySemiBold, 13f, theme.textPrimary, TextAlignmentOptions.Center);
            SetCenterRect(dSub.rectTransform, 0f, -20f, 380f, 20f);
            dSub.characterSpacing = 1.6f;
            dSub.text = "AWAITING NEXT ROUND";
            deathGo.SetActive(false);

            // 6. Fly-In Skip Hint Pill (bottom-right)
            GameObject flyGo = CreateUI("FlyInHint", parent);
            RectTransform flyRt = flyGo.GetComponent<RectTransform>();
            flyRt.anchorMin = new Vector2(1f, 0f);
            flyRt.anchorMax = new Vector2(1f, 0f);
            flyRt.pivot = new Vector2(1f, 0f);
            flyRt.anchoredPosition = new Vector2(-32f, 28f);
            flyRt.sizeDelta = new Vector2(276f, 38f);
            UnityEngine.UI.Image flyBg = flyGo.AddComponent<UnityEngine.UI.Image>();
            flyBg.sprite = theme.chamferBadgeSprite;
            flyBg.type = UnityEngine.UI.Image.Type.Sliced;
            flyBg.color = new Color32(15, 18, 22, 212);
            flyBg.raycastTarget = false;
            CreateBorder(flyGo.transform, theme, theme.accentAmber);
            TextMeshProUGUI flyTxt = CreateTMP("Text", flyGo.transform, theme.fontDisplayBold, 13f, theme.accentAmber, TextAlignmentOptions.Center);
            StretchFull(flyTxt.rectTransform);
            flyTxt.characterSpacing = 1.8f;
            flyTxt.text = "PRESS  [SPACE]  TO SKIP";
            flyGo.SetActive(false);

            so.FindProperty("eliminationBannerRoot").objectReferenceValue = elimRt;
            so.FindProperty("eliminationBannerGroup").objectReferenceValue = elimCg;
            so.FindProperty("eliminationBannerBorder").objectReferenceValue = elimBorder;
            so.FindProperty("eliminationBannerStripe").objectReferenceValue = elimStripe;
            so.FindProperty("eliminationBannerText").objectReferenceValue = elimTxt;
            so.FindProperty("freezeBannerRoot").objectReferenceValue = frGo;
            so.FindProperty("freezeTitleText").objectReferenceValue = frTitle;
            so.FindProperty("freezeSubText").objectReferenceValue = frSub;
            so.FindProperty("roundEndBannerRoot").objectReferenceValue = reGo;
            so.FindProperty("roundEndBannerGroup").objectReferenceValue = reCg;
            so.FindProperty("roundEndBackdropImg").objectReferenceValue = reBg;
            so.FindProperty("roundEndBlurEffect").objectReferenceValue = reBlur;
            so.FindProperty("roundEndBorder").objectReferenceValue = reBorder;
            so.FindProperty("roundEndStripe").objectReferenceValue = reStripe;
            so.FindProperty("roundEndTitleText").objectReferenceValue = reTitle;
            so.FindProperty("roundEndScoreText").objectReferenceValue = reScore;
            so.FindProperty("matchOverBannerRoot").objectReferenceValue = moGo;
            so.FindProperty("matchOverBannerGroup").objectReferenceValue = moCg;
            so.FindProperty("matchOverBackdropImg").objectReferenceValue = moBg;
            so.FindProperty("matchOverBlurEffect").objectReferenceValue = moBlur;
            so.FindProperty("matchOverBorder").objectReferenceValue = moBorder;
            so.FindProperty("matchOverTitleText").objectReferenceValue = moTitle;
            so.FindProperty("matchOverScoreText").objectReferenceValue = moScore;
            so.FindProperty("matchOverStatsText").objectReferenceValue = moStats;
            so.FindProperty("deathBannerRoot").objectReferenceValue = deathGo;
            so.FindProperty("deathBannerGroup").objectReferenceValue = deathCg;
            so.FindProperty("flyInHintRoot").objectReferenceValue = flyGo;
        }

        private static void BuildScopeOverlay(Transform parent, UIThemeConfig theme, SerializedObject so)
        {
            GameObject scopeGo = CreateUI("Scope_Overlay", parent);
            StretchFull(scopeGo.GetComponent<RectTransform>());

            const float apSize = 900f;
            // Outer black bars around central 900x900 aperture (sized huge so 21:9/4K never leaks edges)
            CreateScopeBar(scopeGo.transform, "Bar_Left", new Vector2(0f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-apSize * 0.5f, 0f));
            CreateScopeBar(scopeGo.transform, "Bar_Right", new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(apSize * 0.5f, 0f), Vector2.zero);
            CreateScopeBar(scopeGo.transform, "Bar_Top", new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, apSize * 0.5f), Vector2.zero);
            CreateScopeBar(scopeGo.transform, "Bar_Bottom", new Vector2(0f, 0f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, -apSize * 0.5f));

            GameObject apGo = CreateUI("ApertureMask", scopeGo.transform);
            SetCenterRect(apGo.GetComponent<RectTransform>(), 0f, 0f, apSize, apSize);
            UnityEngine.UI.Image apImg = apGo.AddComponent<UnityEngine.UI.Image>();
            apImg.sprite = theme.scopeApertureSprite;
            apImg.color = Color.white;
            apImg.raycastTarget = false;

            GameObject chHGo = CreateUI("CrossH", scopeGo.transform);
            SetCenterRect(chHGo.GetComponent<RectTransform>(), 0f, 0f, apSize, 1.6f);
            UnityEngine.UI.Image chHImg = chHGo.AddComponent<UnityEngine.UI.Image>();
            chHImg.color = new Color32(10, 10, 10, 245);
            chHImg.raycastTarget = false;

            GameObject chVGo = CreateUI("CrossV", scopeGo.transform);
            SetCenterRect(chVGo.GetComponent<RectTransform>(), 0f, 0f, 1.6f, apSize);
            UnityEngine.UI.Image chVImg = chVGo.AddComponent<UnityEngine.UI.Image>();
            chVImg.color = new Color32(10, 10, 10, 245);
            chVImg.raycastTarget = false;

            float[] ratios = { 0.2f, 0.4f, 0.6f, 0.8f };
            float rad = apSize * 0.5f;
            for (int i = 0; i < ratios.Length; i++)
            {
                float d = rad * ratios[i];
                CreateTick(scopeGo.transform, d, 0f, 1.4f, 8f);
                CreateTick(scopeGo.transform, -d, 0f, 1.4f, 8f);
                CreateTick(scopeGo.transform, 0f, d, 8f, 1.4f);
                CreateTick(scopeGo.transform, 0f, -d, 8f, 1.4f);
            }

            GameObject dotGo = CreateUI("CenterDot", scopeGo.transform);
            SetCenterRect(dotGo.GetComponent<RectTransform>(), 0f, 0f, 4f, 4f);
            UnityEngine.UI.Image dotImg = dotGo.AddComponent<UnityEngine.UI.Image>();
            dotImg.color = Color.black;
            dotImg.raycastTarget = false;

            // Untinted crisp telemetry texts with subtle glass backing pills inside scope aperture (radius 450)
            GameObject magPill = CreateScopeTelemetryPill(scopeGo.transform, "MagPill", -185f, 250f, 190f, 28f, theme);
            TextMeshProUGUI magTxt = CreateTMP("MagText", magPill.transform, theme.fontDisplayBold, 13.5f, theme.accentAmber, TextAlignmentOptions.Center);
            StretchFull(magTxt.rectTransform);
            magTxt.characterSpacing = 1.4f;
            magTxt.text = "MAG: 1.9x [WIDE]";

            GameObject calPill = CreateScopeTelemetryPill(scopeGo.transform, "CalPill", 185f, 250f, 190f, 28f, theme);
            TextMeshProUGUI calTxt = CreateTMP("CaliberText", calPill.transform, theme.fontDisplaySemiBold, 13f, theme.textPrimary, TextAlignmentOptions.Center);
            StretchFull(calTxt.rectTransform);
            calTxt.characterSpacing = 1.4f;
            calTxt.text = "CALIBER: .338 MAG";

            GameObject statPill = CreateScopeTelemetryPill(scopeGo.transform, "StatusPill", 0f, -305f, 258f, 28f, theme);
            TextMeshProUGUI statTxt = CreateTMP("StatusText", statPill.transform, theme.fontDisplayBold, 13.5f, theme.stateSuccess, TextAlignmentOptions.Center);
            StretchFull(statTxt.rectTransform);
            statTxt.characterSpacing = 1.6f;
            statTxt.text = "PIN-POINT READY";

            scopeGo.SetActive(false);

            so.FindProperty("scopeOverlayRoot").objectReferenceValue = scopeGo;
            so.FindProperty("scopeApertureImage").objectReferenceValue = apImg;
            so.FindProperty("scopeCrossH").objectReferenceValue = chHGo.GetComponent<RectTransform>();
            so.FindProperty("scopeCrossV").objectReferenceValue = chVGo.GetComponent<RectTransform>();
            so.FindProperty("scopeCrossHImg").objectReferenceValue = chHImg;
            so.FindProperty("scopeCrossVImg").objectReferenceValue = chVImg;
            so.FindProperty("scopeCenterDotRect").objectReferenceValue = dotGo.GetComponent<RectTransform>();
            so.FindProperty("scopeCenterDotImg").objectReferenceValue = dotImg;
            so.FindProperty("scopeMagText").objectReferenceValue = magTxt;
            so.FindProperty("scopeStatusText").objectReferenceValue = statTxt;
        }

        private static GameObject CreateScopeTelemetryPill(Transform parent, string name, float x, float y, float w, float h, UIThemeConfig theme)
        {
            GameObject go = CreateUI(name, parent);
            SetCenterRect(go.GetComponent<RectTransform>(), x, y, w, h);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferBadgeSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color32(10, 13, 17, 212);
            bg.raycastTarget = false;
            CreateBorder(go.transform, theme, new Color32(242, 239, 233, 52));
            return go;
        }

        private static void CreateScopeBar(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            GameObject go = CreateUI(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = Color.black;
            img.raycastTarget = false;
        }

        private static void CreateTick(Transform parent, float x, float y, float w, float h)
        {
            GameObject go = CreateUI("Tick", parent);
            SetCenterRect(go.GetComponent<RectTransform>(), x, y, w, h);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = new Color32(14, 14, 14, 215);
            img.raycastTarget = false;
        }

        #endregion

        #region Helpers

        private static GameObject CreateUI(string name, Transform parent)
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

        private static void StretchPadding(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetCenterRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetTopLeftRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static UnityEngine.UI.Image CreateBorder(Transform parent, UIThemeConfig theme, Color col)
        {
            GameObject go = CreateUI("Border", parent);
            StretchFull(go.GetComponent<RectTransform>());
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = theme.chamferBorderSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUI(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetChildrenActive(Transform root, bool active)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                root.GetChild(i).gameObject.SetActive(active);
            }
        }

        #endregion
    }
}
#endif
