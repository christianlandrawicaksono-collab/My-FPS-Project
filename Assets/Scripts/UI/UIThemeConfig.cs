using TMPro;
using UnityEngine;

namespace FPSFramework.UI
{
    /// <summary>
    /// Token desain terpusat "Tactical Tuscan Glass" untuk seluruh antarmuka uGUI.
    /// Simpan satu instance utama di Assets/Resources/UIThemeConfig.asset agar aman di standalone build.
    /// </summary>
    [CreateAssetMenu(fileName = "UIThemeConfig", menuName = "Project Retake/UI Theme Config")]
    public class UIThemeConfig : ScriptableObject
    {
        public const string ResourcesPath = "UIThemeConfig";

        private static UIThemeConfig _cached;

        public static UIThemeConfig Current
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Resources.Load<UIThemeConfig>(ResourcesPath);
                }
                return _cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cached = null;
        }

        [Header("Palette — Tactical Tuscan Glass")]
        public Color glassDark = new Color32(15, 18, 22, 184);        // #0F1216 @ ~72%
        public Color glassPanelSolid = new Color32(15, 18, 22, 228);  // #0F1216 @ ~89% (readability fallback)
        public Color glassElevated = new Color32(24, 30, 38, 210);    // #181E26 @ ~82%
        public Color glassButtonNormal = new Color32(18, 23, 30, 192);
        public Color glassButtonHover = new Color32(34, 41, 51, 226);
        public Color glassButtonPressed = new Color32(46, 54, 66, 240);
        public Color glassButtonDisabled = new Color32(15, 18, 22, 118);

        public Color borderSubtle = new Color32(242, 239, 233, 36);   // #F2EFE9 @ ~14%
        public Color borderStrong = new Color32(242, 239, 233, 96);

        public Color textPrimary = new Color32(242, 239, 233, 255);   // #F2EFE9
        public Color textMuted = new Color32(156, 166, 178, 255);     // #9CA6B2
        public Color textDisabled = new Color32(110, 118, 128, 170);

        public Color accentAmber = new Color32(245, 166, 35, 255);    // #F5A623
        public Color accentAmberSoft = new Color32(245, 166, 35, 58);
        public Color teamCT = new Color32(95, 168, 255, 255);         // #5FA8FF
        public Color teamT = new Color32(232, 93, 74, 255);           // #E85D4A
        public Color stateSuccess = new Color32(61, 220, 132, 255);   // #3DDC84
        public Color stateDanger = new Color32(255, 77, 79, 255);     // #FF4D4F

        [Header("Typography (OFL — TMP SDF)")]
        public TMP_FontAsset fontDisplaySemiBold;
        public TMP_FontAsset fontDisplayBold;
        public TMP_FontAsset fontBodyRegular;
        public TMP_FontAsset fontBodyMedium;

        [Header("Type Scale (1920x1080 Reference)")]
        public float sizeCaption = 14f;
        public float sizeBody = 18f;
        public float sizeLabel = 22f;
        public float sizeHeading = 32f;
        public float sizeDisplay = 54f;

        [Header("Structural UI Sprites")]
        public Sprite chamferPanelSprite;
        public Sprite chamferBorderSprite;
        public Sprite chamferBadgeSprite;
        public Sprite radialHubSprite;
        public Sprite radialRingSprite;
        public Sprite softGlowSprite;
        public Sprite gradientLeftPanelSprite;
        public Sprite keycapBgSprite;

        [Header("Icon Silhouettes (Tinted via Image.color)")]
        public Sprite iconGear;
        public Sprite iconKevlar;
        public Sprite iconHelmet;
        public Sprite iconKevlarHelmet;
        public Sprite iconDefuseKit;
        public Sprite iconSMG;
        public Sprite iconAWP;
        public Sprite iconPistol;
        public Sprite iconKnife;
        public Sprite iconAmmo;
        public Sprite iconGrenade;
        public Sprite iconC4;
        public Sprite iconHeadshot;
        public Sprite iconSkull;
        public Sprite iconLock;
        public Sprite iconQuickBuy;

        [Header("Standalone UI Textures (Outside Core Atlas)")]
        public Sprite minimapInfernoSprite;
        public Vector2 minimapWorldCenterXZ = new Vector2(0f, 32.5f);
        public float minimapWorldSize = 86f;
        public Sprite scopeApertureSprite;

        [Header("UI Audio SFX (Routed to Mixer Group 'UI')")]
        public AudioClip sfxHoverTick;
        public AudioClip sfxClickConfirm;
        public AudioClip sfxBackCancel;
        public AudioClip sfxBuySuccess;
        public AudioClip sfxBuyDenied;
        public AudioClip sfxWheelTick;

        [Header("Motion Timings (Seconds, Unscaled)")]
        public float hoverDuration = 0.14f;
        public float pressPunchDuration = 0.16f;
        public float menuStaggerDelay = 0.045f;
        public float wheelOpenDuration = 0.18f;
        public float wheelTierDuration = 0.16f;
        public float wedgeHoverOffset = 10f;
        public float cashRollDuration = 0.28f;
    }
}
