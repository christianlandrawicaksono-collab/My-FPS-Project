#if UNITY_EDITOR
using System.Text;
using Coffee.UIEffects;
using FPSFramework.Combat;
using FPSFramework.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.EditorTools
{
    /// <summary>
    /// Editor builder untuk Fase 5.2 Batch 5.2.2 (Overlay Menu & Tab Scoreboard):
    /// Membangun 5 prefab "Tactical Tuscan Glass" di Assets/UI/Prefabs/ tanpa menyentuh MainMenu/BuyWheel:
    /// - MatchSetup_Screen.prefab
    /// - Settings_Screen.prefab
    /// - Controls_Screen.prefab
    /// - Pause_Screen.prefab
    /// - Scoreboard_Screen.prefab
    /// Lalu memasang & me-wire semuanya ke ProjectRetake_UICanvas di Training.unity (+ MatchStatsTracker).
    /// </summary>
    public static class UIOverlayMenusBuilder
    {
        private const string ThemeAssetPath = "Assets/Resources/UIThemeConfig.asset";
        private const string ButtonPrefabPath = "Assets/UI/Prefabs/TacticalButton.prefab";
        private const string PrefabsDir = "Assets/UI/Prefabs";

        [MenuItem("Project Retake/UI/Build Batch 5.2.2 Overlay Menus")]
        public static void BuildMenuCommand()
        {
            string report = BuildAll();
            Debug.Log("[UIOverlayMenusBuilder]\n" + report);
        }

        public static string BuildAll()
        {
            StringBuilder log = new StringBuilder();

            UIThemeConfig theme = AssetDatabase.LoadAssetAtPath<UIThemeConfig>(ThemeAssetPath);
            GameObject buttonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath);
            if (theme == null || buttonPrefab == null)
            {
                return $"ERROR: Missing theme ({theme != null}) or TacticalButton prefab ({buttonPrefab != null}).";
            }

            GameObject canvasGo = GameObject.Find("ProjectRetake_UICanvas");
            if (canvasGo == null)
            {
                return "ERROR: ProjectRetake_UICanvas not found in active scene.";
            }

            UIRootController rootCtrl = canvasGo.GetComponent<UIRootController>();
            if (rootCtrl == null)
            {
                return "ERROR: UIRootController missing on ProjectRetake_UICanvas.";
            }

            // Ensure MatchStatsTracker lives in scene (on ProjectRetake_UICanvas if absent anywhere)
            if (Object.FindAnyObjectByType<MatchStatsTracker>() == null)
            {
                canvasGo.AddComponent<MatchStatsTracker>();
                log.AppendLine("Added MatchStatsTracker to ProjectRetake_UICanvas.");
            }

            // Remove old overlay screens only (leave MainMenu_Screen & BuyWheel_Screen untouched)
            string[] toReplace = { "Scoreboard_Screen", "Pause_Screen", "MatchSetup_Screen", "Settings_Screen", "Controls_Screen" };
            foreach (string name in toReplace)
            {
                Transform old = canvasGo.transform.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // Build in clean sibling order (bottom -> top)
            ScoreboardView scoreboardView = BuildScoreboardScreen(canvasGo.transform, theme);
            PauseMenuView pauseView = BuildPauseScreen(canvasGo.transform, theme, buttonPrefab);
            MatchSetupView matchSetupView = BuildMatchSetupScreen(canvasGo.transform, theme, buttonPrefab);
            SettingsView settingsView = BuildSettingsScreen(canvasGo.transform, theme, buttonPrefab);
            ControlsManualView controlsView = BuildControlsScreen(canvasGo.transform, theme, buttonPrefab);

            // Ensure all 5 screens start hidden (parent active, children inactive)
            SetChildrenActive(scoreboardView.transform, false);
            SetChildrenActive(pauseView.transform, false);
            SetChildrenActive(matchSetupView.transform, false);
            SetChildrenActive(settingsView.transform, false);
            SetChildrenActive(controlsView.transform, false);

            // Save individual prefabs
            PrefabUtility.SaveAsPrefabAsset(scoreboardView.gameObject, PrefabsDir + "/Scoreboard_Screen.prefab");
            PrefabUtility.SaveAsPrefabAsset(pauseView.gameObject, PrefabsDir + "/Pause_Screen.prefab");
            PrefabUtility.SaveAsPrefabAsset(matchSetupView.gameObject, PrefabsDir + "/MatchSetup_Screen.prefab");
            PrefabUtility.SaveAsPrefabAsset(settingsView.gameObject, PrefabsDir + "/Settings_Screen.prefab");
            PrefabUtility.SaveAsPrefabAsset(controlsView.gameObject, PrefabsDir + "/Controls_Screen.prefab");
            log.AppendLine("Saved 5 overlay prefabs to Assets/UI/Prefabs/.");

            // Wire UIRootController & save root prefab + scene
            rootCtrl.WireOverlayViews(matchSetupView, settingsView, controlsView, pauseView, scoreboardView);
            EditorUtility.SetDirty(rootCtrl);
            PrefabUtility.SaveAsPrefabAsset(canvasGo, PrefabsDir + "/ProjectRetake_UICanvas.prefab");

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            log.AppendLine("Wired UIRootController, saved ProjectRetake_UICanvas.prefab & Training.unity.");
            return log.ToString();
        }

        #region 1. Match Setup Screen

        private static MatchSetupView BuildMatchSetupScreen(Transform parent, UIThemeConfig theme, GameObject buttonPrefab)
        {
            GameObject screenGo = CreateUIObject("MatchSetup_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            MatchSetupView view = screenGo.AddComponent<MatchSetupView>();

            TacticalModalFrame frame = BuildModalFrame(
                screenGo, theme, new Vector2(1160f, 724f),
                "OPERATION DEPLOYMENT  //  MATCH SETUP",
                "DE_INFERNO · GOLDEN HOUR",
                showCloseBtn: true,
                out RectTransform contentRoot);

            float cw = 1072f;
            float left = 44f;

            // Section 1: Tournament Format
            CreateSectionHeader(contentRoot, theme, left, -24f, cw, "01  //  TOURNAMENT FORMAT", "TARGET ROUND WINS");

            float cardW = 344f;
            float cardH = 112f;
            float cardGap = 20f;
            float row1Y = -66f;

            TacticalOptionCard ft3 = BuildOptionCard(contentRoot, theme, "Card_FT3", left, row1Y, cardW, cardH,
                "SHORT MATCH", "FIRST TO 3 WINS", "~5–8 MIN", theme.accentAmber);
            TacticalOptionCard ft5 = BuildOptionCard(contentRoot, theme, "Card_FT5", left + cardW + cardGap, row1Y, cardW, cardH,
                "STANDARD", "FIRST TO 5 WINS", "~10–15 MIN", theme.accentAmber);
            TacticalOptionCard ft9 = BuildOptionCard(contentRoot, theme, "Card_FT9", left + (cardW + cardGap) * 2f, row1Y, cardW, cardH,
                "CHAMPIONSHIP", "FIRST TO 9 WINS", "~20–30 MIN", theme.accentAmber);

            // Format description bar
            GameObject fmtBar = CreateAnchoredBox("FormatInfoBar", contentRoot, left, -194f, cw, 42f, TopLeft);
            UnityEngine.UI.Image fmtBg = fmtBar.AddComponent<UnityEngine.UI.Image>();
            fmtBg.sprite = theme.chamferPanelSprite;
            fmtBg.type = UnityEngine.UI.Image.Type.Sliced;
            fmtBg.color = new Color32(24, 30, 38, 200);
            fmtBg.raycastTarget = false;
            CreateBorderOverlay(fmtBar.transform, theme, theme.borderSubtle);

            TextMeshProUGUI fmtInfo = CreateTMP("FormatInfoText", fmtBar.transform, theme.fontBodyRegular, 15f, theme.textMuted, TextAlignmentOptions.Left);
            StretchPadding(fmtInfo.rectTransform, 18f, 0f, 18f, 0f);
            fmtInfo.text = "EST. 5–8 MIN  ·  Fast-paced skirmish ideal for warmups, reflexes & aim practice.";

            // Section 2: Bot Difficulty
            CreateSectionHeader(contentRoot, theme, left, -264f, cw, "02  //  T-BOT AI DIFFICULTY", "COMBAT PROFILE");

            float row2Y = -306f;
            TacticalOptionCard rec = BuildOptionCard(contentRoot, theme, "Card_Recruit", left, row2Y, cardW, cardH,
                "RECRUIT", "CASUAL TRAINING", "RELAXED AIM", theme.stateSuccess);
            TacticalOptionCard tac = BuildOptionCard(contentRoot, theme, "Card_Tactical", left + cardW + cardGap, row2Y, cardW, cardH,
                "TACTICAL", "STANDARD BALANCE", "COMPETITIVE", theme.teamCT);
            TacticalOptionCard vet = BuildOptionCard(contentRoot, theme, "Card_Veteran", left + (cardW + cardGap) * 2f, row2Y, cardW, cardH,
                "VETERAN", "HIGH AGGRESSION", "LASER BURST", theme.teamT);

            // Intel Summary Strip
            GameObject intelGo = CreateAnchoredBox("BotIntelStrip", contentRoot, left, -434f, cw, 74f, TopLeft);
            UnityEngine.UI.Image intelBg = intelGo.AddComponent<UnityEngine.UI.Image>();
            intelBg.sprite = theme.chamferPanelSprite;
            intelBg.type = UnityEngine.UI.Image.Type.Sliced;
            intelBg.color = new Color(theme.teamCT.r, theme.teamCT.g, theme.teamCT.b, 0.10f);
            intelBg.raycastTarget = false;
            UnityEngine.UI.Image intelBorder = CreateBorderOverlay(intelGo.transform, theme, new Color(theme.teamCT.r, theme.teamCT.g, theme.teamCT.b, 0.48f));

            GameObject intelStripeGo = CreateAnchoredBox("IntelStripe", intelGo.transform, 0f, -12f, 4.5f, 50f, TopLeft);
            UnityEngine.UI.Image intelStripe = intelStripeGo.AddComponent<UnityEngine.UI.Image>();
            intelStripe.color = theme.teamCT;
            intelStripe.raycastTarget = false;

            TextMeshProUGUI intelLabel = CreateTMP("IntelLabel", intelGo.transform, theme.fontDisplayBold, 13.5f, theme.teamCT, TextAlignmentOptions.Left);
            SetTopLeftRect(intelLabel.rectTransform, 22f, -12f, cw - 40f, 22f);
            intelLabel.characterSpacing = 2f;
            intelLabel.text = "T-BOT INTEL  //  TACTICAL PROFILE";

            TextMeshProUGUI intelStats = CreateTMP("IntelStats", intelGo.transform, theme.fontDisplaySemiBold, 15f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(intelStats.rectTransform, 22f, -38f, cw - 40f, 26f);
            intelStats.characterSpacing = 0.8f;
            intelStats.text = "REACTION 0.35s   ·   BURST 3 SHOTS   ·   COOLDOWN 1.3s   ·   SPREAD 0.045   ·   14 DMG / HIT (BODY)";

            // Footer Buttons
            TacticalButton backBtn = InstantiateTacticalButton(buttonPrefab, contentRoot, "BackButton",
                left, 28f, 412f, 68f, BottomLeft, "BACK TO TITLE  [ESC]", "Return to main menu", false);
            TacticalButton deployBtn = InstantiateTacticalButton(buttonPrefab, contentRoot, "DeployButton",
                left + 436f, 28f, 636f, 68f, BottomLeft, "DEPLOY TO ARENA", "Enter de_inferno with selected configuration", true);

            view.WireReferences(theme, frame, ft3, ft5, ft9, fmtInfo, rec, tac, vet,
                intelBg, intelBorder, intelStripe, intelLabel, intelStats, backBtn, deployBtn);
            return view;
        }

        #endregion

        #region 2. Settings Screen

        private static SettingsView BuildSettingsScreen(Transform parent, UIThemeConfig theme, GameObject buttonPrefab)
        {
            GameObject screenGo = CreateUIObject("Settings_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            SettingsView view = screenGo.AddComponent<SettingsView>();

            TacticalModalFrame frame = BuildModalFrame(
                screenGo, theme, new Vector2(1240f, 788f),
                "TACTICAL SETTINGS & OPTICS",
                "PREFERENCES",
                showCloseBtn: true,
                out RectTransform contentRoot);

            float left = 44f;
            float colW = 548f;
            float rightX = left + colW + 56f;

            // Center vertical divider
            GameObject vDiv = CreateAnchoredBox("ColumnDivider", contentRoot, left + colW + 27f, -24f, 1.5f, 560f, TopLeft);
            UnityEngine.UI.Image vDivImg = vDiv.AddComponent<UnityEngine.UI.Image>();
            vDivImg.color = theme.borderSubtle;
            vDivImg.raycastTarget = false;

            // LEFT COLUMN — INPUT & OPTICS
            CreateSectionHeader(contentRoot, theme, left, -20f, colW, "01  //  INPUT & CONTROLS", "AIMING");
            TacticalSlider sensSlider = BuildSliderRow(contentRoot, theme, "Slider_Sensitivity", left, -60f, colW,
                "MOUSE SENSITIVITY", 0.2f, 4.0f, 0.05f, TacticalSliderFormat.Sensitivity, 1.5f);
            TacticalToggle invertToggle = BuildToggleRow(contentRoot, theme, "Toggle_InvertY", left, -128f, colW,
                "INVERT VERTICAL LOOK (Y-AXIS)", false);

            CreateSectionHeader(contentRoot, theme, left, -190f, colW, "02  //  OPTICS & CROSSHAIR", "RETICLE");
            TacticalSlider fovSlider = BuildSliderRow(contentRoot, theme, "Slider_FOV", left, -230f, colW,
                "FIELD OF VIEW (FOV)", 60f, 100f, 1f, TacticalSliderFormat.Degrees, 75f);

            // Crosshair Color Label + Swatches + Live Preview Box
            TextMeshProUGUI chLabel = CreateTMP("CrosshairLabel", contentRoot, theme.fontDisplaySemiBold, 15f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(chLabel.rectTransform, left, -310f, 360f, 24f);
            chLabel.characterSpacing = 1.2f;
            chLabel.text = "CROSSHAIR COLOR";

            TextMeshProUGUI chName = CreateTMP("CrosshairColorName", contentRoot, theme.fontDisplayBold, 13.5f, FPSMenuManager.CrosshairPalette[0], TextAlignmentOptions.Left);
            SetTopLeftRect(chName.rectTransform, left, -408f, 320f, 22f);
            chName.characterSpacing = 1.6f;
            chName.text = FPSMenuManager.CrosshairPaletteNames[0];

            SettingsView.CrosshairSwatchSlot[] swatches = new SettingsView.CrosshairSwatchSlot[FPSMenuManager.CrosshairPalette.Length];
            for (int i = 0; i < swatches.Length; i++)
            {
                swatches[i] = BuildCrosshairSwatch(contentRoot, theme, i, left + i * 62f, -346f, FPSMenuManager.CrosshairPalette[i]);
            }

            // Live Crosshair Preview Box (136x136 on right side of left column)
            GameObject previewBox = CreateAnchoredBox("CrosshairPreviewBox", contentRoot, left + colW - 138f, -306f, 138f, 138f, TopLeft);
            UnityEngine.UI.Image pvBg = previewBox.AddComponent<UnityEngine.UI.Image>();
            pvBg.sprite = theme.chamferPanelSprite;
            pvBg.type = UnityEngine.UI.Image.Type.Sliced;
            pvBg.color = new Color32(58, 62, 68, 245); // Mid-tone stucco backdrop so black outline & colors both read clearly!
            pvBg.raycastTarget = false;
            CreateBorderOverlay(previewBox.transform, theme, theme.borderStrong);

            // Faint grid lines inside preview
            GameObject gridH = CreateUIObject("GridH", previewBox.transform);
            SetCenterRect(gridH.GetComponent<RectTransform>(), 0f, 0f, 112f, 1f);
            gridH.AddComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.10f);
            gridH.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            GameObject gridV = CreateUIObject("GridV", previewBox.transform);
            SetCenterRect(gridV.GetComponent<RectTransform>(), 0f, 0f, 1f, 112f);
            gridV.AddComponent<UnityEngine.UI.Image>().color = new Color(1f, 1f, 1f, 0.10f);
            gridV.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            TextMeshProUGUI pvTag = CreateTMP("PreviewTag", previewBox.transform, theme.fontDisplaySemiBold, 11f, theme.textPrimary, TextAlignmentOptions.Center);
            RectTransform pvTagRt = pvTag.rectTransform;
            pvTagRt.anchorMin = new Vector2(0f, 0f);
            pvTagRt.anchorMax = new Vector2(1f, 0f);
            pvTagRt.pivot = new Vector2(0.5f, 0f);
            pvTagRt.anchoredPosition = new Vector2(0f, 7f);
            pvTagRt.sizeDelta = new Vector2(0f, 16f);
            pvTag.characterSpacing = 1.6f;
            pvTag.text = "LIVE PREVIEW";

            UnityEngine.UI.Image[] outlines = new UnityEngine.UI.Image[4];
            outlines[0] = CreateCrosshairLine(previewBox.transform, "Outline_Left", -18f, 0f, 19.2f, 6.2f, Color.black);
            outlines[1] = CreateCrosshairLine(previewBox.transform, "Outline_Right", 18f, 0f, 19.2f, 6.2f, Color.black);
            outlines[2] = CreateCrosshairLine(previewBox.transform, "Outline_Top", 0f, 18f, 6.2f, 19.2f, Color.black);
            outlines[3] = CreateCrosshairLine(previewBox.transform, "Outline_Bottom", 0f, -18f, 6.2f, 19.2f, Color.black);

            UnityEngine.UI.Image[] lines = new UnityEngine.UI.Image[4];
            Color defCh = FPSMenuManager.CrosshairPalette[0];
            lines[0] = CreateCrosshairLine(previewBox.transform, "Line_Left", -18f, 0f, 16f, 3f, defCh);
            lines[1] = CreateCrosshairLine(previewBox.transform, "Line_Right", 18f, 0f, 16f, 3f, defCh);
            lines[2] = CreateCrosshairLine(previewBox.transform, "Line_Top", 0f, 18f, 3f, 16f, defCh);
            lines[3] = CreateCrosshairLine(previewBox.transform, "Line_Bottom", 0f, -18f, 3f, 16f, defCh);

            UnityEngine.UI.Image dotOutline = CreateCrosshairLine(previewBox.transform, "Dot_Outline", 0f, 0f, 6.2f, 6.2f, Color.black);
            UnityEngine.UI.Image dotFill = CreateCrosshairLine(previewBox.transform, "Dot_Fill", 0f, 0f, 3.2f, 3.2f, defCh);

            TacticalToggle chDotToggle = BuildToggleRow(contentRoot, theme, "Toggle_CrosshairDot", left, -464f, colW,
                "CROSSHAIR CENTER DOT", true);
            TacticalToggle chOutlineToggle = BuildToggleRow(contentRoot, theme, "Toggle_CrosshairOutline", left, -522f, colW,
                "CROSSHAIR BLACK OUTLINE", true);

            // RIGHT COLUMN — AUDIO MIXER (4 GROUPS) + GAMEPLAY HUD
            CreateSectionHeader(contentRoot, theme, rightX, -20f, colW, "03  //  AUDIO MIXER", "4 GROUPS");
            TacticalSlider masterSlider = BuildSliderRow(contentRoot, theme, "Slider_MasterVol", rightX, -60f, colW,
                "MASTER VOLUME", 0f, 1f, 0.01f, TacticalSliderFormat.Percent, 1f);
            TacticalSlider sfxSlider = BuildSliderRow(contentRoot, theme, "Slider_SFXVol", rightX, -130f, colW,
                "SFX & COMBAT VOLUME", 0f, 1f, 0.01f, TacticalSliderFormat.Percent, 1f);
            TacticalSlider voiceSlider = BuildSliderRow(contentRoot, theme, "Slider_VoiceVol", rightX, -200f, colW,
                "VOICE / ANNOUNCER VOLUME", 0f, 1f, 0.01f, TacticalSliderFormat.Percent, 1f);
            TacticalSlider uiSlider = BuildSliderRow(contentRoot, theme, "Slider_UIVol", rightX, -270f, colW,
                "UI INTERFACE SFX", 0f, 1f, 0.01f, TacticalSliderFormat.Percent, 1f);

            CreateSectionHeader(contentRoot, theme, rightX, -354f, colW, "04  //  GAMEPLAY HUD", "FEEDBACK");
            TacticalToggle dmgNumToggle = BuildToggleRow(contentRoot, theme, "Toggle_DamageNumbers", rightX, -398f, colW,
                "FLOATING DAMAGE NUMBERS", true);

            // Audio Info Note
            GameObject noteGo = CreateAnchoredBox("AudioNoteBox", contentRoot, rightX, -474f, colW, 96f, TopLeft);
            UnityEngine.UI.Image noteBg = noteGo.AddComponent<UnityEngine.UI.Image>();
            noteBg.sprite = theme.chamferPanelSprite;
            noteBg.type = UnityEngine.UI.Image.Type.Sliced;
            noteBg.color = new Color32(24, 30, 38, 175);
            noteBg.raycastTarget = false;
            CreateBorderOverlay(noteGo.transform, theme, theme.borderSubtle);

            GameObject noteStripe = CreateAnchoredBox("NoteStripe", noteGo.transform, 0f, -14f, 3.5f, 68f, TopLeft);
            noteStripe.AddComponent<UnityEngine.UI.Image>().color = theme.accentAmber;
            noteStripe.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            TextMeshProUGUI noteTitle = CreateTMP("NoteTitle", noteGo.transform, theme.fontDisplayBold, 13f, theme.accentAmber, TextAlignmentOptions.Left);
            SetTopLeftRect(noteTitle.rectTransform, 18f, -14f, colW - 36f, 20f);
            noteTitle.characterSpacing = 1.6f;
            noteTitle.text = "MAIN AUDIO MIXER  ·  UNSCALED";

            TextMeshProUGUI noteBody = CreateTMP("NoteBody", noteGo.transform, theme.fontBodyRegular, 14f, theme.textMuted, TextAlignmentOptions.TopLeft);
            SetTopLeftRect(noteBody.rectTransform, 18f, -38f, colW - 36f, 50f);
            noteBody.textWrappingMode = TextWrappingModes.Normal;
            noteBody.text = "Drag any audio slider for live preview. Release to hear a tick. Press BACK or ESC to discard unsaved edits.";

            // Footer Buttons
            TacticalButton resetBtn = InstantiateTacticalButton(buttonPrefab, contentRoot, "ResetButton",
                left, 28f, 268f, 66f, BottomLeft, "RESET DEFAULTS", "Restore baseline values", false);
            TacticalButton backBtn = InstantiateTacticalButton(buttonPrefab, contentRoot, "BackButton",
                left + 286f, 28f, 268f, 66f, BottomLeft, "BACK  [ESC]", "Discard unsaved edits", false);
            TacticalButton saveBtn = InstantiateTacticalButton(buttonPrefab, contentRoot, "SaveButton",
                left + 572f, 28f, 580f, 66f, BottomLeft, "SAVE & APPLY", "Persist settings and update active systems", true);

            view.WireReferences(theme, frame, sensSlider, invertToggle, fovSlider,
                swatches, chName, lines, masterSlider, sfxSlider, voiceSlider, uiSlider,
                resetBtn, backBtn, saveBtn);
            view.WireGameplayReticleExtras(outlines, dotOutline, dotFill, chDotToggle, chOutlineToggle, dmgNumToggle);
            return view;
        }

        #endregion

        #region 3. Controls & Field Manual Screen

        private static ControlsManualView BuildControlsScreen(Transform parent, UIThemeConfig theme, GameObject buttonPrefab)
        {
            GameObject screenGo = CreateUIObject("Controls_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            ControlsManualView view = screenGo.AddComponent<ControlsManualView>();

            TacticalModalFrame frame = BuildModalFrame(
                screenGo, theme, new Vector2(1320f, 742f),
                "CONTROLS & FIELD MANUAL",
                "DE_INFERNO SPEC",
                showCloseBtn: true,
                out RectTransform contentRoot);

            float padX = 44f;
            float cardW = 604f;
            float cardH = 252f;
            float gapX = 24f;
            float gapY = 20f;
            float topY = -24f;

            BuildGuideCard(contentRoot, theme, "Card_Movement", padX, topY, cardW, cardH,
                "MOVEMENT & TELEMETRY", theme.teamCT, new[]
                {
                    ("W A S D", "Move & Strafe  (Run 6.2 m/s)"),
                    ("L-SHIFT", "Silent Walk  (3.2 m/s)"),
                    ("CTRL / C", "Crouch Silent  (2.2 m/s)"),
                    ("SPACE", "Jump"),
                    ("F3", "Toggle Physics Telemetry")
                });

            BuildGuideCard(contentRoot, theme, "Card_Inventory", padX + cardW + gapX, topY, cardW, cardH,
                "WEAPONS & INVENTORY", theme.accentAmber, new[]
                {
                    ("1", "Primary  (SMG-K / AWP Magnum)"),
                    ("2", "Secondary Pistol-A  (12 / 36)"),
                    ("3", "Combat Tactical Knife"),
                    ("4", "Frag Grenade  (Max 1)"),
                    ("SCROLL", "Seamless Fast Weapon Cycle"),
                    ("TAB", "Hold Tactical Scoreboard")
                });

            BuildGuideCard(contentRoot, theme, "Card_Combat", padX, topY - cardH - gapY, cardW, cardH,
                "COMBAT MECHANICS", theme.teamT, new[]
                {
                    ("LMB", "Fire  /  Knife Slash  (40 Dmg)"),
                    ("RMB", "AWP Scope  /  Knife Stab  (65 / 120 Back)"),
                    ("NADE LMB", "Long Throw  (18 m/s)"),
                    ("NADE RMB", "Underhand Short Roll  (8 m/s)"),
                    ("R", "Reload Magazine")
                });

            BuildGuideCard(contentRoot, theme, "Card_Objectives", padX + cardW + gapX, topY - cardH - gapY, cardW, cardH,
                "OBJECTIVES & ECONOMY", theme.stateSuccess, new[]
                {
                    ("B", "Radial Buy Wheel  ($800 start)"),
                    ("Q", "Quick Buy inside Wheel"),
                    ("HOLD E", "Defuse C4  (5s kit / 10s no kit)"),
                    ("KNIFE", "+12% Run Speed when equipped"),
                    ("ARMOR", "65% Body  /  70% Helmet Mitigation"),
                    ("ESC", "Back  /  Pause Match")
                });

            TacticalButton backBtn = InstantiateTacticalButton(buttonPrefab, contentRoot, "BackButton",
                0f, 24f, 340f, 60f, BottomCenter, "BACK  [ESC]", "", true);

            view.WireReferences(frame, backBtn);
            return view;
        }

        #endregion

        #region 4. Pause Menu Screen

        private static PauseMenuView BuildPauseScreen(Transform parent, UIThemeConfig theme, GameObject buttonPrefab)
        {
            GameObject screenGo = CreateUIObject("Pause_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            PauseMenuView view = screenGo.AddComponent<PauseMenuView>();

            TacticalModalFrame frame = BuildModalFrame(
                screenGo, theme, new Vector2(540f, 684f),
                "MATCH PAUSED",
                null,
                showCloseBtn: false,
                out RectTransform contentRoot);

            float btnW = 452f;
            float left = 44f;

            // Live Match Score Strip
            GameObject stripGo = CreateAnchoredBox("ScoreStrip", contentRoot, left, -20f, btnW, 50f, TopLeft);
            UnityEngine.UI.Image stripBg = stripGo.AddComponent<UnityEngine.UI.Image>();
            stripBg.sprite = theme.chamferBadgeSprite;
            stripBg.type = UnityEngine.UI.Image.Type.Sliced;
            stripBg.color = new Color32(24, 30, 38, 224);
            stripBg.raycastTarget = false;
            CreateBorderOverlay(stripGo.transform, theme, theme.borderSubtle);

            TextMeshProUGUI roundTmp = CreateTMP("RoundText", stripGo.transform, theme.fontDisplaySemiBold, 14f, theme.accentAmber, TextAlignmentOptions.Left);
            SetTopLeftRect(roundTmp.rectTransform, 18f, -14f, 150f, 22f);
            roundTmp.characterSpacing = 1.8f;
            roundTmp.text = "ROUND 1";

            TextMeshProUGUI ctTmp = CreateTMP("CTScoreText", stripGo.transform, theme.fontDisplayBold, 20f, theme.teamCT, TextAlignmentOptions.Right);
            RectTransform ctRt = ctTmp.rectTransform;
            ctRt.anchorMin = new Vector2(1f, 0.5f);
            ctRt.anchorMax = new Vector2(1f, 0.5f);
            ctRt.pivot = new Vector2(1f, 0.5f);
            ctRt.anchoredPosition = new Vector2(-114f, 0f);
            ctRt.sizeDelta = new Vector2(96f, 28f);
            ctTmp.text = "CT  0";

            TextMeshProUGUI sepTmp = CreateTMP("ScoreSep", stripGo.transform, theme.fontDisplaySemiBold, 18f, theme.textMuted, TextAlignmentOptions.Center);
            RectTransform sepRt = sepTmp.rectTransform;
            sepRt.anchorMin = new Vector2(1f, 0.5f);
            sepRt.anchorMax = new Vector2(1f, 0.5f);
            sepRt.pivot = new Vector2(0.5f, 0.5f);
            sepRt.anchoredPosition = new Vector2(-96f, 0f);
            sepRt.sizeDelta = new Vector2(20f, 26f);
            sepTmp.text = "–";

            TextMeshProUGUI tTmp = CreateTMP("TScoreText", stripGo.transform, theme.fontDisplayBold, 20f, theme.teamT, TextAlignmentOptions.Left);
            RectTransform tRt = tTmp.rectTransform;
            tRt.anchorMin = new Vector2(1f, 0.5f);
            tRt.anchorMax = new Vector2(1f, 0.5f);
            tRt.pivot = new Vector2(0f, 0.5f);
            tRt.anchoredPosition = new Vector2(-78f, 0f);
            tRt.sizeDelta = new Vector2(72f, 28f);
            tTmp.text = "0  T";

            // 6 Stacked Buttons
            float y = -90f;
            float bh = 64f;
            float gap = 12f;

            TacticalButton bResume = InstantiateTacticalButton(buttonPrefab, contentRoot, "ResumeButton", left, y, btnW, bh, TopLeft, "RESUME MATCH", "Continue match  [ESC]", true); y -= bh + gap;
            TacticalButton bRestart = InstantiateTacticalButton(buttonPrefab, contentRoot, "RestartButton", left, y, btnW, bh, TopLeft, "RESTART MATCH", "Reset tournament to Round 1", false); y -= bh + gap;
            TacticalButton bSettings = InstantiateTacticalButton(buttonPrefab, contentRoot, "SettingsButton", left, y, btnW, bh, TopLeft, "SETTINGS", "Sensitivity, FOV, crosshair & audio", false); y -= bh + gap;
            TacticalButton bControls = InstantiateTacticalButton(buttonPrefab, contentRoot, "ControlsButton", left, y, btnW, bh, TopLeft, "CONTROLS MANUAL", "Keybindings & tactical mechanics", false); y -= bh + gap;
            TacticalButton bMenu = InstantiateTacticalButton(buttonPrefab, contentRoot, "MainMenuButton", left, y, btnW, bh, TopLeft, "RETURN TO MAIN MENU", "Exit match to title screen", false); y -= bh + gap;
            TacticalButton bQuit = InstantiateTacticalButton(buttonPrefab, contentRoot, "QuitButton", left, y, btnW, bh, TopLeft, "QUIT GAME", "Exit Project Retake to desktop", false);

            RectTransform[] stagger =
            {
                bResume.GetComponent<RectTransform>(),
                bRestart.GetComponent<RectTransform>(),
                bSettings.GetComponent<RectTransform>(),
                bControls.GetComponent<RectTransform>(),
                bMenu.GetComponent<RectTransform>(),
                bQuit.GetComponent<RectTransform>()
            };

            view.WireReferences(theme, frame, roundTmp, ctTmp, tTmp,
                bResume, bRestart, bSettings, bControls, bMenu, bQuit, stagger);
            return view;
        }

        #endregion

        #region 5. Tab Scoreboard Screen

        private static ScoreboardView BuildScoreboardScreen(Transform parent, UIThemeConfig theme)
        {
            GameObject screenGo = CreateUIObject("Scoreboard_Screen", parent);
            StretchFull(screenGo.GetComponent<RectTransform>());
            CanvasGroup rootCg = screenGo.AddComponent<CanvasGroup>();
            rootCg.blocksRaycasts = false;
            rootCg.interactable = false;
            ScoreboardView view = screenGo.AddComponent<ScoreboardView>();

            // Floating Glass Panel (no full-screen scrim so arena remains visible around edges!)
            GameObject panelGo = CreateUIObject("ScoreboardPanel", screenGo.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            SetCenterRect(panelRt, 0f, 16f, 1160f, 512f);

            UnityEngine.UI.Image panelBg = panelGo.AddComponent<UnityEngine.UI.Image>();
            panelBg.sprite = theme.chamferPanelSprite;
            panelBg.type = UnityEngine.UI.Image.Type.Sliced;
            panelBg.color = new Color32(15, 18, 22, 244);
            panelBg.raycastTarget = false;

            UIEffect panelFx = panelGo.AddComponent<UIEffect>();
            panelFx.gradationMode = GradationMode.VerticalGradient;
            panelFx.gradationColorFilter = GradationColorFilter.Multiply;
            panelFx.gradationIntensity = 0.22f;
            panelFx.gradationColor1 = new Color32(255, 240, 220, 255);
            panelFx.gradationColor2 = new Color32(145, 170, 200, 255);

            CreateBorderOverlay(panelGo.transform, theme, new Color(theme.borderStrong.r, theme.borderStrong.g, theme.borderStrong.b, 0.34f));

            // Top amber bar
            GameObject topBar = CreateUIObject("TopAccent", panelGo.transform);
            RectTransform tbRt = topBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.offsetMin = new Vector2(14f, -3.5f);
            tbRt.offsetMax = new Vector2(-14f, 0f);
            UnityEngine.UI.Image tbImg = topBar.AddComponent<UnityEngine.UI.Image>();
            tbImg.color = theme.accentAmber;
            tbImg.raycastTarget = false;

            // Header Block
            TextMeshProUGUI mapTitle = CreateTMP("MapTitle", panelGo.transform, theme.fontDisplayBold, 26f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(mapTitle.rectTransform, 40f, -24f, 280f, 34f);
            mapTitle.characterSpacing = 2.5f;
            mapTitle.text = "DE_INFERNO";

            TextMeshProUGUI fmtTmp = CreateTMP("FormatText", panelGo.transform, theme.fontDisplaySemiBold, 13.5f, theme.accentAmber, TextAlignmentOptions.Left);
            SetTopLeftRect(fmtTmp.rectTransform, 40f, -58f, 260f, 20f);
            fmtTmp.characterSpacing = 2f;
            fmtTmp.text = "FIRST TO 3 WINS";

            // Center Scoreboard Hero
            TextMeshProUGUI ctLabel = CreateTMP("CTLabel", panelGo.transform, theme.fontDisplayBold, 15f, theme.teamCT, TextAlignmentOptions.Right);
            SetCenterRect(ctLabel.rectTransform, -196f, 210f, 140f, 26f);
            ctLabel.characterSpacing = 2f;
            ctLabel.text = "CT (YOU)";

            TextMeshProUGUI ctScore = CreateTMP("CTScore", panelGo.transform, theme.fontDisplayBold, 52f, theme.teamCT, TextAlignmentOptions.Center);
            SetCenterRect(ctScore.rectTransform, -72f, 209f, 72f, 56f);
            ctScore.text = "0";

            TextMeshProUGUI colon = CreateTMP("ScoreColon", panelGo.transform, theme.fontDisplaySemiBold, 34f, theme.textMuted, TextAlignmentOptions.Center);
            SetCenterRect(colon.rectTransform, 0f, 211f, 32f, 44f);
            colon.text = ":";

            TextMeshProUGUI tScore = CreateTMP("TScore", panelGo.transform, theme.fontDisplayBold, 52f, theme.teamT, TextAlignmentOptions.Center);
            SetCenterRect(tScore.rectTransform, 72f, 209f, 72f, 56f);
            tScore.text = "0";

            TextMeshProUGUI tLabel = CreateTMP("TLabel", panelGo.transform, theme.fontDisplayBold, 15f, theme.teamT, TextAlignmentOptions.Left);
            SetCenterRect(tLabel.rectTransform, 196f, 210f, 140f, 26f);
            tLabel.characterSpacing = 2f;
            tLabel.text = "T (BOTS)";

            // Round Win Pips (up to 9 each side)
            UnityEngine.UI.Image[] ctPips = CreateScorePips(panelGo.transform, "CTPips", -196f, 174f, 9, alignRight: true, theme.teamCT);
            UnityEngine.UI.Image[] tPips = CreateScorePips(panelGo.transform, "TPips", 196f, 174f, 9, alignRight: false, theme.teamT);

            // Right Round Badge
            TextMeshProUGUI roundTmp = CreateTMP("RoundText", panelGo.transform, theme.fontDisplayBold, 22f, theme.textPrimary, TextAlignmentOptions.Right);
            RectTransform rndRt = roundTmp.rectTransform;
            rndRt.anchorMin = new Vector2(1f, 1f);
            rndRt.anchorMax = new Vector2(1f, 1f);
            rndRt.pivot = new Vector2(1f, 1f);
            rndRt.anchoredPosition = new Vector2(-40f, -26f);
            rndRt.sizeDelta = new Vector2(200f, 28f);
            roundTmp.characterSpacing = 2f;
            roundTmp.text = "ROUND 1";

            TextMeshProUGUI tabHint = CreateTMP("TabHint", panelGo.transform, theme.fontDisplaySemiBold, 12.5f, theme.textMuted, TextAlignmentOptions.Right);
            RectTransform thRt = tabHint.rectTransform;
            thRt.anchorMin = new Vector2(1f, 1f);
            thRt.anchorMax = new Vector2(1f, 1f);
            thRt.pivot = new Vector2(1f, 1f);
            thRt.anchoredPosition = new Vector2(-40f, -58f);
            thRt.sizeDelta = new Vector2(220f, 20f);
            tabHint.characterSpacing = 1.6f;
            tabHint.text = "RELEASE [TAB] TO CLOSE";

            // Header Divider
            GameObject hDiv = CreateAnchoredBox("HeaderDivider", panelGo.transform, 40f, -104f, 1080f, 1.5f, TopLeft);
            hDiv.AddComponent<UnityEngine.UI.Image>().color = theme.borderSubtle;
            hDiv.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            // CT TEAM SECTION
            BuildTeamTableHeader(panelGo.transform, theme, 40f, -124f, 1080f, "COUNTER-TERRORISTS  //  DEFEND", theme.teamCT, "HP", "CASH");

            GameObject ctRow = CreateAnchoredBox("CT_PlayerRow", panelGo.transform, 40f, -162f, 1080f, 64f, TopLeft);
            UnityEngine.UI.Image ctRowBg = ctRow.AddComponent<UnityEngine.UI.Image>();
            ctRowBg.sprite = theme.chamferPanelSprite;
            ctRowBg.type = UnityEngine.UI.Image.Type.Sliced;
            ctRowBg.color = new Color(theme.teamCT.r, theme.teamCT.g, theme.teamCT.b, 0.14f);
            ctRowBg.raycastTarget = false;
            CreateBorderOverlay(ctRow.transform, theme, new Color(theme.teamCT.r, theme.teamCT.g, theme.teamCT.b, 0.42f));
            UnityEngine.UI.Image ctStripe = CreateAnchoredBox("Stripe", ctRow.transform, 0f, -12f, 5f, 40f, TopLeft).AddComponent<UnityEngine.UI.Image>();
            ctStripe.color = theme.teamCT;
            ctStripe.raycastTarget = false;

            TextMeshProUGUI pName = CreateTMP("NameText", ctRow.transform, theme.fontDisplayBold, 18f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(pName.rectTransform, 24f, -16f, 280f, 32f);
            pName.characterSpacing = 1.2f;
            pName.text = "YOU  —  OPERATOR";

            GameObject helmBadge = CreateSmallChip(ctRow.transform, theme, "HelmBadge", 312f, -20f, 64f, 24f, "HELM", theme.teamCT);
            GameObject kitBadge = CreateSmallChip(ctRow.transform, theme, "KitBadge", 384f, -20f, 52f, 24f, "KIT", theme.accentAmber);

            TextMeshProUGUI pStatus = CreateTMP("StatusText", ctRow.transform, theme.fontDisplayBold, 14f, theme.stateSuccess, TextAlignmentOptions.Center);
            SetTopLeftRect(pStatus.rectTransform, 470f, -18f, 110f, 28f);
            pStatus.text = "ALIVE";

            TextMeshProUGUI pK = CreateStatCell(ctRow.transform, theme, "KillsText", 596f, 72f, "0", theme.textPrimary);
            TextMeshProUGUI pD = CreateStatCell(ctRow.transform, theme, "DeathsText", 676f, 72f, "0", theme.textPrimary);
            TextMeshProUGUI pHs = CreateStatCell(ctRow.transform, theme, "HSText", 756f, 72f, "0", theme.accentAmber);
            TextMeshProUGUI pHp = CreateStatCell(ctRow.transform, theme, "HPText", 836f, 88f, "100", theme.textPrimary);
            TextMeshProUGUI pCash = CreateStatCell(ctRow.transform, theme, "CashText", 936f, 128f, "$800", theme.stateSuccess);
            pCash.alignment = TextAlignmentOptions.Right;

            // T TEAM SECTION
            BuildTeamTableHeader(panelGo.transform, theme, 40f, -258f, 1080f, "TERRORISTS  //  ATTACK", theme.teamT, "DIFF", "");

            ScoreboardView.BotRowUI[] botRows = new ScoreboardView.BotRowUI[2];
            for (int i = 0; i < 2; i++)
            {
                float ry = -296f - i * 74f;
                botRows[i] = BuildBotRow(panelGo.transform, theme, i, 40f, ry, 1080f);
            }

            // Bottom Truth Note
            TextMeshProUGUI footerNote = CreateTMP("FooterNote", panelGo.transform, theme.fontBodyRegular, 13.5f, theme.textMuted, TextAlignmentOptions.Center);
            RectTransform fnRt = footerNote.rectTransform;
            fnRt.anchorMin = new Vector2(0f, 0f);
            fnRt.anchorMax = new Vector2(1f, 0f);
            fnRt.pivot = new Vector2(0.5f, 0f);
            fnRt.anchoredPosition = new Vector2(0f, 20f);
            fnRt.sizeDelta = new Vector2(0f, 24f);
            footerNote.text = "Enemy HP is hidden during active rounds  ·  Statistics update live";

            view.WireReferences(theme, rootCg, panelRt, fmtTmp, roundTmp, ctScore, tScore, ctPips, tPips,
                pStatus, helmBadge, kitBadge, pK, pD, pHs, pHp, pCash, botRows);
            return view;
        }

        private static UnityEngine.UI.Image[] CreateScorePips(Transform parent, string name, float centerX, float centerY, int maxCount, bool alignRight, Color color)
        {
            GameObject row = CreateUIObject(name, parent);
            SetCenterRect(row.GetComponent<RectTransform>(), centerX, centerY, maxCount * 16f, 8f);
            var pips = new UnityEngine.UI.Image[maxCount];
            for (int i = 0; i < maxCount; i++)
            {
                GameObject p = CreateUIObject("Pip_" + i, row.transform);
                RectTransform rt = p.GetComponent<RectTransform>();
                float offset = i * 16f;
                if (alignRight)
                {
                    rt.anchorMin = new Vector2(1f, 0.5f);
                    rt.anchorMax = new Vector2(1f, 0.5f);
                    rt.pivot = new Vector2(1f, 0.5f);
                    rt.anchoredPosition = new Vector2(-offset, 0f);
                }
                else
                {
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(0f, 0.5f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.anchoredPosition = new Vector2(offset, 0f);
                }
                rt.sizeDelta = new Vector2(11f, 6f);
                UnityEngine.UI.Image img = p.AddComponent<UnityEngine.UI.Image>();
                img.color = color;
                img.raycastTarget = false;
                pips[i] = img;
            }
            return pips;
        }

        private static void BuildTeamTableHeader(Transform parent, UIThemeConfig theme, float x, float y, float w, string teamTitle, Color teamColor, string col6, string col7)
        {
            GameObject bar = CreateAnchoredBox("Header_" + teamTitle.Substring(0, 2), parent, x, y, w, 30f, TopLeft);
            UnityEngine.UI.Image stripe = CreateAnchoredBox("Dot", bar.transform, 0f, -9f, 4f, 14f, TopLeft).AddComponent<UnityEngine.UI.Image>();
            stripe.color = teamColor;
            stripe.raycastTarget = false;

            TextMeshProUGUI title = CreateTMP("TeamTitle", bar.transform, theme.fontDisplayBold, 13f, teamColor, TextAlignmentOptions.Left);
            SetTopLeftRect(title.rectTransform, 14f, -4f, 400f, 22f);
            title.characterSpacing = 2.2f;
            title.text = teamTitle;

            CreateColLabel(bar.transform, theme, "STATUS", 470f, 110f, TextAlignmentOptions.Center);
            CreateColLabel(bar.transform, theme, "K", 596f, 72f, TextAlignmentOptions.Center);
            CreateColLabel(bar.transform, theme, "D", 676f, 72f, TextAlignmentOptions.Center);
            CreateColLabel(bar.transform, theme, "HS", 756f, 72f, TextAlignmentOptions.Center);
            CreateColLabel(bar.transform, theme, col6, 836f, 88f, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(col7))
            {
                CreateColLabel(bar.transform, theme, col7, 936f, 128f, TextAlignmentOptions.Right);
            }
        }

        private static void CreateColLabel(Transform parent, UIThemeConfig theme, string label, float x, float w, TextAlignmentOptions align)
        {
            TextMeshProUGUI tmp = CreateTMP("Col_" + label, parent, theme.fontDisplaySemiBold, 12f, theme.textMuted, align);
            SetTopLeftRect(tmp.rectTransform, x, -4f, w, 22f);
            tmp.characterSpacing = 1.6f;
            tmp.text = label;
        }

        private static ScoreboardView.BotRowUI BuildBotRow(Transform parent, UIThemeConfig theme, int index, float x, float y, float w)
        {
            GameObject row = CreateAnchoredBox("T_BotRow_" + index, parent, x, y, w, 60f, TopLeft);
            UnityEngine.UI.Image bg = row.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferPanelSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(theme.teamT.r, theme.teamT.g, theme.teamT.b, 0.11f);
            bg.raycastTarget = false;
            CreateBorderOverlay(row.transform, theme, new Color(theme.teamT.r, theme.teamT.g, theme.teamT.b, 0.30f));
            UnityEngine.UI.Image stripe = CreateAnchoredBox("Stripe", row.transform, 0f, -12f, 4.5f, 36f, TopLeft).AddComponent<UnityEngine.UI.Image>();
            stripe.color = theme.teamT;
            stripe.raycastTarget = false;

            TextMeshProUGUI name = CreateTMP("NameText", row.transform, theme.fontDisplayBold, 17f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(name.rectTransform, 24f, -15f, 300f, 30f);
            name.characterSpacing = 1.2f;
            name.text = index == 0 ? "BOT A  //  TERRORIST" : "BOT B  //  TERRORIST";

            GameObject c4Chip = CreateSmallChip(row.transform, theme, "C4Badge", 342f, -18f, 52f, 24f, "C4", theme.accentAmber);
            c4Chip.SetActive(false);

            TextMeshProUGUI status = CreateTMP("StatusText", row.transform, theme.fontDisplayBold, 14f, theme.stateSuccess, TextAlignmentOptions.Center);
            SetTopLeftRect(status.rectTransform, 470f, -16f, 110f, 28f);
            status.text = "ALIVE";

            TextMeshProUGUI k = CreateStatCell(row.transform, theme, "KillsText", 596f, 72f, "0", theme.textPrimary);
            TextMeshProUGUI d = CreateStatCell(row.transform, theme, "DeathsText", 676f, 72f, "0", theme.textPrimary);
            TextMeshProUGUI hs = CreateStatCell(row.transform, theme, "HSText", 756f, 72f, "—", theme.textMuted);
            TextMeshProUGUI diff = CreateTMP("DiffText", row.transform, theme.fontDisplayBold, 13.5f, theme.teamCT, TextAlignmentOptions.Center);
            SetTopLeftRect(diff.rectTransform, 836f, -16f, 88f, 28f);
            diff.characterSpacing = 1.2f;
            diff.text = "TACTICAL";

            return new ScoreboardView.BotRowUI
            {
                root = row,
                nameText = name,
                statusText = status,
                c4Badge = c4Chip,
                killsText = k,
                deathsText = d,
                headshotsText = hs,
                diffText = diff
            };
        }

        private static TextMeshProUGUI CreateStatCell(Transform parent, UIThemeConfig theme, string name, float x, float w, string initial, Color col)
        {
            TextMeshProUGUI tmp = CreateTMP(name, parent, theme.fontDisplayBold, 20f, col, TextAlignmentOptions.Center);
            SetTopLeftRect(tmp.rectTransform, x, -15f, w, 30f);
            tmp.text = initial;
            return tmp;
        }

        private static GameObject CreateSmallChip(Transform parent, UIThemeConfig theme, string name, float x, float y, float w, float h, string label, Color accent)
        {
            GameObject go = CreateAnchoredBox(name, parent, x, y, w, h, TopLeft);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferBadgeSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(accent.r, accent.g, accent.b, 0.22f);
            bg.raycastTarget = false;
            CreateBorderOverlay(go.transform, theme, new Color(accent.r, accent.g, accent.b, 0.72f));

            TextMeshProUGUI txt = CreateTMP("Text", go.transform, theme.fontDisplayBold, 11.5f, accent, TextAlignmentOptions.Center);
            StretchFull(txt.rectTransform);
            txt.characterSpacing = 1.2f;
            txt.text = label;
            return go;
        }

        #endregion

        #region Shared Reusable Builders

        private static TacticalModalFrame BuildModalFrame(
            GameObject screenGo,
            UIThemeConfig theme,
            Vector2 panelSize,
            string title,
            string badge,
            bool showCloseBtn,
            out RectTransform contentRoot)
        {
            TacticalModalFrame frame = screenGo.AddComponent<TacticalModalFrame>();

            // Scrim
            GameObject scrimGo = CreateUIObject("Scrim", screenGo.transform);
            StretchFull(scrimGo.GetComponent<RectTransform>());
            CanvasGroup scrimCg = scrimGo.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image scrimImg = scrimGo.AddComponent<UnityEngine.UI.Image>();
            scrimImg.color = new Color32(10, 13, 17, 192);
            scrimImg.raycastTarget = true;

            // Panel
            GameObject panelGo = CreateUIObject("ModalPanel", screenGo.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            SetCenterRect(panelRt, 0f, 0f, panelSize.x, panelSize.y);
            CanvasGroup panelCg = panelGo.AddComponent<CanvasGroup>();

            UnityEngine.UI.Image panelBg = panelGo.AddComponent<UnityEngine.UI.Image>();
            panelBg.sprite = theme.chamferPanelSprite;
            panelBg.type = UnityEngine.UI.Image.Type.Sliced;
            panelBg.color = new Color32(15, 18, 22, 236);
            panelBg.raycastTarget = true;

            UIEffect panelFx = panelGo.AddComponent<UIEffect>();
            panelFx.gradationMode = GradationMode.VerticalGradient;
            panelFx.gradationColorFilter = GradationColorFilter.Multiply;
            panelFx.gradationIntensity = 0.20f;
            panelFx.gradationColor1 = new Color32(255, 240, 220, 255);
            panelFx.gradationColor2 = new Color32(145, 170, 200, 255);

            CreateBorderOverlay(panelGo.transform, theme, new Color(theme.borderStrong.r, theme.borderStrong.g, theme.borderStrong.b, 0.30f));

            // Top amber bar
            GameObject topBar = CreateUIObject("TopAccentBar", panelGo.transform);
            RectTransform tbRt = topBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.offsetMin = new Vector2(14f, -3.5f);
            tbRt.offsetMax = new Vector2(-14f, 0f);
            UnityEngine.UI.Image tbImg = topBar.AddComponent<UnityEngine.UI.Image>();
            tbImg.color = theme.accentAmber;
            tbImg.raycastTarget = false;

            // Header bar (height 78px)
            GameObject headerGo = CreateUIObject("Header", panelGo.transform);
            RectTransform hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.offsetMin = new Vector2(0f, -78f);
            hRt.offsetMax = Vector2.zero;

            GameObject hAccent = CreateAnchoredBox("HeaderAccent", headerGo.transform, 44f, -24f, 4.5f, 30f, TopLeft);
            hAccent.AddComponent<UnityEngine.UI.Image>().color = theme.accentAmber;
            hAccent.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            float badgeReserve = !string.IsNullOrEmpty(badge) ? Mathf.Max(148f, badge.Length * 9.5f + 28f) + 24f : 0f;
            float titleRightReserve = (showCloseBtn ? 156f : 44f) + badgeReserve;
            float titleW = Mathf.Max(220f, panelSize.x - 62f - titleRightReserve);
            TextMeshProUGUI titleTmp = CreateTMP("TitleText", headerGo.transform, theme.fontDisplayBold, 25f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(titleTmp.rectTransform, 62f, -20f, titleW, 38f);
            titleTmp.characterSpacing = 2.0f;
            titleTmp.text = title;

            // Optional badge pill (left of close button)
            TextMeshProUGUI badgeTmp = null;
            if (!string.IsNullOrEmpty(badge))
            {
                float badgeW = Mathf.Max(160f, badge.Length * 10.6f + 40f);
                float badgeRight = showCloseBtn ? -144f : -44f;
                GameObject badgeGo = CreateUIObject("HeaderBadge", headerGo.transform);
                RectTransform bRt = badgeGo.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(1f, 0.5f);
                bRt.anchorMax = new Vector2(1f, 0.5f);
                bRt.pivot = new Vector2(1f, 0.5f);
                bRt.anchoredPosition = new Vector2(badgeRight, 0f);
                bRt.sizeDelta = new Vector2(badgeW, 32f);
                UnityEngine.UI.Image bBg = badgeGo.AddComponent<UnityEngine.UI.Image>();
                bBg.sprite = theme.chamferBadgeSprite;
                bBg.type = UnityEngine.UI.Image.Type.Sliced;
                bBg.color = new Color(theme.accentAmber.r, theme.accentAmber.g, theme.accentAmber.b, 0.14f);
                bBg.raycastTarget = false;
                CreateBorderOverlay(badgeGo.transform, theme, new Color(theme.accentAmber.r, theme.accentAmber.g, theme.accentAmber.b, 0.56f));

                badgeTmp = CreateTMP("BadgeText", badgeGo.transform, theme.fontDisplaySemiBold, 12.5f, theme.accentAmber, TextAlignmentOptions.Center);
                StretchPadding(badgeTmp.rectTransform, 14f, 0f, 14f, 0f);
                badgeTmp.characterSpacing = 1.4f;
                badgeTmp.text = badge;
            }

            // Close [ESC] Button
            UnityEngine.UI.Button closeBtn = null;
            UnityEngine.UI.Image closeBg = null;
            TextMeshProUGUI closeTxt = null;
            if (showCloseBtn)
            {
                GameObject cbGo = CreateUIObject("CloseButton", headerGo.transform);
                RectTransform cbRt = cbGo.GetComponent<RectTransform>();
                cbRt.anchorMin = new Vector2(1f, 0.5f);
                cbRt.anchorMax = new Vector2(1f, 0.5f);
                cbRt.pivot = new Vector2(1f, 0.5f);
                cbRt.anchoredPosition = new Vector2(-44f, 0f);
                cbRt.sizeDelta = new Vector2(84f, 34f);

                closeBg = cbGo.AddComponent<UnityEngine.UI.Image>();
                closeBg.sprite = theme.chamferBadgeSprite;
                closeBg.type = UnityEngine.UI.Image.Type.Sliced;
                closeBg.color = theme.glassButtonNormal;
                closeBg.raycastTarget = true;
                CreateBorderOverlay(cbGo.transform, theme, theme.borderSubtle);

                closeBtn = cbGo.AddComponent<UnityEngine.UI.Button>();
                var colors = closeBtn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.25f, 1.15f, 1f, 1f);
                colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                closeBtn.colors = colors;
                closeBtn.targetGraphic = closeBg;

                closeTxt = CreateTMP("Text", cbGo.transform, theme.fontDisplayBold, 13f, theme.textPrimary, TextAlignmentOptions.Center);
                StretchFull(closeTxt.rectTransform);
                closeTxt.characterSpacing = 1.6f;
                closeTxt.text = "ESC";
            }

            // Header divider line
            GameObject hLine = CreateUIObject("HeaderDivider", panelGo.transform);
            RectTransform hlRt = hLine.GetComponent<RectTransform>();
            hlRt.anchorMin = new Vector2(0f, 1f);
            hlRt.anchorMax = new Vector2(1f, 1f);
            hlRt.pivot = new Vector2(0.5f, 1f);
            hlRt.offsetMin = new Vector2(44f, -79.5f);
            hlRt.offsetMax = new Vector2(-44f, -78f);
            hLine.AddComponent<UnityEngine.UI.Image>().color = theme.borderSubtle;
            hLine.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            // Content container below header
            GameObject contentGo = CreateUIObject("Content", panelGo.transform);
            contentRoot = contentGo.GetComponent<RectTransform>();
            contentRoot.anchorMin = Vector2.zero;
            contentRoot.anchorMax = Vector2.one;
            contentRoot.offsetMin = Vector2.zero;
            contentRoot.offsetMax = new Vector2(0f, -80f);

            frame.WireReferences(theme, scrimCg, panelRt, panelCg, titleTmp, badgeTmp, closeBtn, closeBg, closeTxt);
            return frame;
        }

        private static void CreateSectionHeader(Transform parent, UIThemeConfig theme, float x, float y, float w, string title, string rightTag)
        {
            TextMeshProUGUI t = CreateTMP("Sec_" + title.Substring(0, 2), parent, theme.fontDisplayBold, 14f, theme.accentAmber, TextAlignmentOptions.Left);
            SetTopLeftRect(t.rectTransform, x, y, w * 0.72f, 22f);
            t.characterSpacing = 2.4f;
            t.text = title;

            if (!string.IsNullOrEmpty(rightTag))
            {
                TextMeshProUGUI r = CreateTMP("SecTag_" + title.Substring(0, 2), parent, theme.fontDisplaySemiBold, 12f, theme.textMuted, TextAlignmentOptions.Right);
                SetTopLeftRect(r.rectTransform, x + w * 0.6f, y + 1f, w * 0.4f, 20f);
                r.characterSpacing = 1.8f;
                r.text = rightTag;
            }

            GameObject rule = CreateAnchoredBox("SecRule_" + title.Substring(0, 2), parent, x, y - 26f, w, 1.2f, TopLeft);
            rule.AddComponent<UnityEngine.UI.Image>().color = new Color(theme.accentAmber.r, theme.accentAmber.g, theme.accentAmber.b, 0.30f);
            rule.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        }

        private static TacticalOptionCard BuildOptionCard(
            Transform parent,
            UIThemeConfig theme,
            string name,
            float x,
            float y,
            float w,
            float h,
            string title,
            string subtitle,
            string tag,
            Color accent)
        {
            GameObject go = CreateAnchoredBox(name, parent, x, y, w, h, TopLeft);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferPanelSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = theme.glassButtonNormal;
            bg.raycastTarget = true;

            UnityEngine.UI.Image border = CreateBorderOverlay(go.transform, theme, theme.borderSubtle);

            GameObject bar = CreateAnchoredBox("LeftBar", go.transform, 0f, -16f, 5f, h - 32f, TopLeft);
            bar.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            bar.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -h * 0.5f);
            UnityEngine.UI.Image barImg = bar.AddComponent<UnityEngine.UI.Image>();
            barImg.color = accent;
            barImg.raycastTarget = false;

            GameObject dot = CreateUIObject("SelectedDot", go.transform);
            RectTransform dRt = dot.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(1f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(-18f, -18f);
            dRt.sizeDelta = new Vector2(9f, 9f);
            UnityEngine.UI.Image dotImg = dot.AddComponent<UnityEngine.UI.Image>();
            dotImg.color = accent;
            dotImg.raycastTarget = false;
            dotImg.enabled = false;

            TextMeshProUGUI tagTmp = CreateTMP("TagText", go.transform, theme.fontDisplaySemiBold, 12f, theme.textMuted, TextAlignmentOptions.Left);
            SetTopLeftRect(tagTmp.rectTransform, 24f, -16f, w - 58f, 18f);
            tagTmp.characterSpacing = 1.8f;
            tagTmp.text = tag;

            TextMeshProUGUI titleTmp = CreateTMP("TitleText", go.transform, theme.fontDisplayBold, 23f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(titleTmp.rectTransform, 24f, -38f, w - 42f, 34f);
            titleTmp.characterSpacing = 1.8f;
            titleTmp.text = title;

            TextMeshProUGUI subTmp = CreateTMP("SubtitleText", go.transform, theme.fontBodyMedium, 14f, theme.textMuted, TextAlignmentOptions.Left);
            SetTopLeftRect(subTmp.rectTransform, 24f, -74f, w - 42f, 22f);
            subTmp.text = subtitle;

            TacticalOptionCard card = go.AddComponent<TacticalOptionCard>();
            card.WireReferences(theme, bg, border, barImg, dotImg, titleTmp, subTmp, tagTmp, accent);
            return card;
        }

        private static TacticalSlider BuildSliderRow(
            Transform parent,
            UIThemeConfig theme,
            string name,
            float x,
            float y,
            float w,
            string label,
            float min,
            float max,
            float step,
            TacticalSliderFormat fmt,
            float initial)
        {
            GameObject row = CreateAnchoredBox(name, parent, x, y, w, 62f, TopLeft);

            TextMeshProUGUI lbl = CreateTMP("LabelText", row.transform, theme.fontDisplaySemiBold, 15f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(lbl.rectTransform, 0f, -2f, w - 120f, 22f);
            lbl.characterSpacing = 1.2f;
            lbl.text = label;

            TextMeshProUGUI val = CreateTMP("ValueText", row.transform, theme.fontDisplayBold, 16f, theme.textPrimary, TextAlignmentOptions.Right);
            RectTransform vRt = val.rectTransform;
            vRt.anchorMin = new Vector2(1f, 1f);
            vRt.anchorMax = new Vector2(1f, 1f);
            vRt.pivot = new Vector2(1f, 1f);
            vRt.anchoredPosition = new Vector2(0f, -2f);
            vRt.sizeDelta = new Vector2(110f, 24f);
            val.text = "100%";

            // Unity Slider Area
            GameObject slGo = CreateUIObject("Slider", row.transform);
            RectTransform slRt = slGo.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(0f, 0f);
            slRt.anchorMax = new Vector2(1f, 0f);
            slRt.pivot = new Vector2(0.5f, 0f);
            slRt.offsetMin = new Vector2(0f, 6f);
            slRt.offsetMax = new Vector2(0f, 34f);

            UnityEngine.UI.Image hitArea = slGo.AddComponent<UnityEngine.UI.Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0.001f); // invisible raycast strip for easy drag
            hitArea.raycastTarget = true;

            // Track background (thin 8px bar)
            GameObject trackBgGo = CreateUIObject("TrackBg", slGo.transform);
            RectTransform tbRt = trackBgGo.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 0.5f);
            tbRt.anchorMax = new Vector2(1f, 0.5f);
            tbRt.offsetMin = new Vector2(0f, -4f);
            tbRt.offsetMax = new Vector2(0f, 4f);
            UnityEngine.UI.Image trackBg = trackBgGo.AddComponent<UnityEngine.UI.Image>();
            trackBg.color = new Color32(34, 41, 51, 255);
            trackBg.raycastTarget = false;

            // Fill Area
            GameObject fillAreaGo = CreateUIObject("Fill Area", slGo.transform);
            RectTransform faRt = fillAreaGo.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.offsetMin = new Vector2(0f, -4f);
            faRt.offsetMax = new Vector2(0f, 4f);

            GameObject fillGo = CreateUIObject("Fill", fillAreaGo.transform);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
            fillImg.color = theme.accentAmber;
            fillImg.raycastTarget = false;

            // Handle Slide Area
            GameObject handleAreaGo = CreateUIObject("Handle Slide Area", slGo.transform);
            RectTransform haRt = handleAreaGo.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f);
            haRt.offsetMax = new Vector2(-8f, 0f);

            GameObject handleGo = CreateUIObject("Handle", handleAreaGo.transform);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            // Handle Slide Area already stretches height=28px (anchorMin.y=0, anchorMax.y=1),
            // so negative sizeDelta.y shrinks handle cleanly to 24px tall instead of adding to 28px!
            hRt.sizeDelta = new Vector2(14f, -4f);
            UnityEngine.UI.Image handleImg = handleGo.AddComponent<UnityEngine.UI.Image>();
            handleImg.sprite = theme.chamferBadgeSprite;
            handleImg.type = UnityEngine.UI.Image.Type.Sliced;
            handleImg.color = theme.textPrimary;
            handleImg.raycastTarget = true;

            UnityEngine.UI.Slider slider = slGo.AddComponent<UnityEngine.UI.Slider>();
            slider.transition = Selectable.Transition.None;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = (fmt == TacticalSliderFormat.Degrees);
            slider.value = initial;

            TacticalSlider ctrl = row.AddComponent<TacticalSlider>();
            ctrl.WireReferences(theme, slider, lbl, val, trackBg, fillImg, handleImg, hRt);
            ctrl.Configure(label, min, max, step, fmt);
            ctrl.SetValueWithoutNotify(initial);
            return ctrl;
        }

        private static TacticalToggle BuildToggleRow(Transform parent, UIThemeConfig theme, string name, float x, float y, float w, string label, bool initial)
        {
            GameObject row = CreateAnchoredBox(name, parent, x, y, w, 48f, TopLeft);
            UnityEngine.UI.Image hit = row.AddComponent<UnityEngine.UI.Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            hit.raycastTarget = true;

            TextMeshProUGUI lbl = CreateTMP("LabelText", row.transform, theme.fontDisplaySemiBold, 15f, theme.textPrimary, TextAlignmentOptions.Left);
            SetTopLeftRect(lbl.rectTransform, 0f, -12f, w - 150f, 24f);
            lbl.characterSpacing = 1.2f;
            lbl.text = label;

            TextMeshProUGUI stateTmp = CreateTMP("StateText", row.transform, theme.fontDisplayBold, 13.5f, theme.textMuted, TextAlignmentOptions.Right);
            RectTransform stRt = stateTmp.rectTransform;
            stRt.anchorMin = new Vector2(1f, 0.5f);
            stRt.anchorMax = new Vector2(1f, 0.5f);
            stRt.pivot = new Vector2(1f, 0.5f);
            stRt.anchoredPosition = new Vector2(-84f, 0f);
            stRt.sizeDelta = new Vector2(56f, 22f);
            stateTmp.text = "OFF";

            GameObject trackGo = CreateUIObject("Track", row.transform);
            RectTransform tRt = trackGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(1f, 0.5f);
            tRt.anchorMax = new Vector2(1f, 0.5f);
            tRt.pivot = new Vector2(1f, 0.5f);
            tRt.anchoredPosition = Vector2.zero;
            tRt.sizeDelta = new Vector2(68f, 30f);

            UnityEngine.UI.Image trackBg = trackGo.AddComponent<UnityEngine.UI.Image>();
            trackBg.sprite = theme.chamferBadgeSprite;
            trackBg.type = UnityEngine.UI.Image.Type.Sliced;
            trackBg.color = theme.glassElevated;
            trackBg.raycastTarget = false;
            UnityEngine.UI.Image trackBorder = CreateBorderOverlay(trackGo.transform, theme, theme.borderSubtle);

            GameObject knobGo = CreateUIObject("Knob", trackGo.transform);
            RectTransform kRt = knobGo.GetComponent<RectTransform>();
            SetCenterRect(kRt, -17f, 0f, 24f, 20f);
            UnityEngine.UI.Image knobImg = knobGo.AddComponent<UnityEngine.UI.Image>();
            knobImg.sprite = theme.chamferBadgeSprite;
            knobImg.type = UnityEngine.UI.Image.Type.Sliced;
            knobImg.color = theme.textMuted;
            knobImg.raycastTarget = false;

            TacticalToggle toggle = row.AddComponent<TacticalToggle>();
            toggle.WireReferences(theme, lbl, stateTmp, trackBg, trackBorder, kRt, knobImg);
            toggle.SetLabel(label);
            toggle.SetIsOnWithoutNotify(initial);
            return toggle;
        }

        private static SettingsView.CrosshairSwatchSlot BuildCrosshairSwatch(Transform parent, UIThemeConfig theme, int index, float x, float y, Color col)
        {
            GameObject go = CreateAnchoredBox("Swatch_" + index, parent, x, y, 48f, 48f, TopLeft);
            UnityEngine.UI.Image fill = go.AddComponent<UnityEngine.UI.Image>();
            fill.sprite = theme.chamferBadgeSprite;
            fill.type = UnityEngine.UI.Image.Type.Sliced;
            fill.color = col;
            fill.raycastTarget = true;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = fill;

            GameObject selBorderGo = CreateUIObject("SelectionBorder", go.transform);
            RectTransform sbRt = selBorderGo.GetComponent<RectTransform>();
            sbRt.anchorMin = Vector2.zero;
            sbRt.anchorMax = Vector2.one;
            sbRt.offsetMin = new Vector2(-4f, -4f);
            sbRt.offsetMax = new Vector2(4f, 4f);
            UnityEngine.UI.Image selBorder = selBorderGo.AddComponent<UnityEngine.UI.Image>();
            selBorder.sprite = theme.chamferBorderSprite;
            selBorder.type = UnityEngine.UI.Image.Type.Sliced;
            selBorder.color = theme.accentAmber;
            selBorder.raycastTarget = false;
            selBorder.enabled = (index == 0);

            return new SettingsView.CrosshairSwatchSlot
            {
                button = btn,
                swatchFill = fill,
                selectionBorder = selBorder
            };
        }

        private static UnityEngine.UI.Image CreateCrosshairLine(Transform parent, string name, float x, float y, float w, float h, Color col)
        {
            GameObject go = CreateUIObject(name, parent);
            SetCenterRect(go.GetComponent<RectTransform>(), x, y, w, h);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private static void BuildGuideCard(
            Transform parent,
            UIThemeConfig theme,
            string name,
            float x,
            float y,
            float w,
            float h,
            string title,
            Color accent,
            (string key, string desc)[] rows)
        {
            GameObject card = CreateAnchoredBox(name, parent, x, y, w, h, TopLeft);
            UnityEngine.UI.Image bg = card.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = theme.chamferPanelSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color32(24, 30, 38, 206);
            bg.raycastTarget = false;
            CreateBorderOverlay(card.transform, theme, theme.borderSubtle);

            GameObject bar = CreateAnchoredBox("CardBar", card.transform, 10f, -4f, w - 20f, 34f, TopLeft);
            UnityEngine.UI.Image barBg = bar.AddComponent<UnityEngine.UI.Image>();
            barBg.color = new Color(accent.r, accent.g, accent.b, 0.14f);
            barBg.raycastTarget = false;

            UnityEngine.UI.Image leftTick = CreateAnchoredBox("LeftTick", bar.transform, 0f, 0f, 4f, 34f, TopLeft).AddComponent<UnityEngine.UI.Image>();
            leftTick.color = accent;
            leftTick.raycastTarget = false;

            TextMeshProUGUI hdr = CreateTMP("CardTitle", bar.transform, theme.fontDisplayBold, 14f, accent, TextAlignmentOptions.Left);
            SetTopLeftRect(hdr.rectTransform, 14f, -6f, w - 44f, 22f);
            hdr.characterSpacing = 2.2f;
            hdr.text = title;

            float rowY = -44f;
            float rowStep = 33f;
            for (int i = 0; i < rows.Length; i++)
            {
                GameObject rowGo = CreateAnchoredBox("Row_" + i, card.transform, 18f, rowY - i * rowStep, w - 36f, 28f, TopLeft);
                TacticalKeyRow keyRow = rowGo.AddComponent<TacticalKeyRow>();

                GameObject kc = CreateAnchoredBox("Keycap", rowGo.transform, 0f, -1f, 122f, 26f, TopLeft);
                UnityEngine.UI.Image kcBg = kc.AddComponent<UnityEngine.UI.Image>();
                kcBg.sprite = theme.keycapBgSprite;
                kcBg.type = UnityEngine.UI.Image.Type.Sliced;
                kcBg.color = new Color32(12, 15, 20, 240);
                kcBg.raycastTarget = false;
                UnityEngine.UI.Image kcBorder = CreateBorderOverlay(kc.transform, theme, new Color(accent.r, accent.g, accent.b, 0.45f));

                TextMeshProUGUI kTmp = CreateTMP("KeyText", kc.transform, theme.fontDisplayBold, 12.5f, accent, TextAlignmentOptions.Center);
                StretchFull(kTmp.rectTransform);
                kTmp.characterSpacing = 1f;

                TextMeshProUGUI dTmp = CreateTMP("DescText", rowGo.transform, theme.fontBodyRegular, 14.5f, theme.textPrimary, TextAlignmentOptions.Left);
                SetTopLeftRect(dTmp.rectTransform, 138f, -2f, w - 174f, 24f);

                keyRow.WireReferences(kcBg, kcBorder, kTmp, dTmp);
                keyRow.SetRow(rows[i].key, rows[i].desc, accent);
            }
        }

        private static TacticalButton InstantiateTacticalButton(
            GameObject buttonPrefab,
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            Vector2 anchorPivot,
            string title,
            string subtitle,
            bool isPrimary)
        {
            GameObject go = PrefabUtility.InstantiatePrefab(buttonPrefab, parent) as GameObject;
            go.name = name;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorPivot;
            rt.anchorMax = anchorPivot;
            rt.pivot = anchorPivot;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);

            TacticalButton btn = go.GetComponent<TacticalButton>();
            btn.IsPrimary = isPrimary;
            btn.SetLabels(title, subtitle);
            return btn;
        }

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        private static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);

        private static UnityEngine.UI.Image CreateBorderOverlay(Transform parent, UIThemeConfig theme, Color col)
        {
            GameObject b = CreateUIObject("Border", parent);
            StretchFull(b.GetComponent<RectTransform>());
            UnityEngine.UI.Image img = b.AddComponent<UnityEngine.UI.Image>();
            img.sprite = theme.chamferBorderSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreateAnchoredBox(string name, Transform parent, float x, float y, float w, float h, Vector2 anchorPivot)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorPivot;
            rt.anchorMax = anchorPivot;
            rt.pivot = anchorPivot;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return go;
        }

        private static void SetTopLeftRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = TopLeft;
            rt.anchorMax = TopLeft;
            rt.pivot = TopLeft;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetCenterRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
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

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableAutoSizing = false;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static void SetChildrenActive(Transform parent, bool active)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                parent.GetChild(i).gameObject.SetActive(active);
            }
        }

        #endregion
    }
}
#endif
