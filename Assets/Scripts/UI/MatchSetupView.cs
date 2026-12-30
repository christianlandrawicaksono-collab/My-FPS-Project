using FPSFramework.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Layar Match Setup ("Tactical Tuscan Glass"):
    /// - Format turnamen: FT3 / FT5 / FT9.
    /// - Kesulitan bot: Recruit (#3DDC84) / Tactical (#5FA8FF) / Veteran (#E85D4A).
    /// - Intel Summary Strip 100% sinkron dengan nilai aktual EnemyHumanoidAI.SetDifficulty.
    /// </summary>
    [DisallowMultipleComponent]
    public class MatchSetupView : MonoBehaviour
    {
        [Header("Core")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private TacticalModalFrame modalFrame;

        [Header("Format Cards")]
        [SerializeField] private TacticalOptionCard cardFT3;
        [SerializeField] private TacticalOptionCard cardFT5;
        [SerializeField] private TacticalOptionCard cardFT9;
        [SerializeField] private TextMeshProUGUI formatInfoText;

        [Header("Difficulty Cards")]
        [SerializeField] private TacticalOptionCard cardRecruit;
        [SerializeField] private TacticalOptionCard cardTactical;
        [SerializeField] private TacticalOptionCard cardVeteran;

        [Header("Intel Strip")]
        [SerializeField] private UnityEngine.UI.Image intelBg;
        [SerializeField] private UnityEngine.UI.Image intelBorder;
        [SerializeField] private UnityEngine.UI.Image intelStripe;
        [SerializeField] private TextMeshProUGUI intelLabelText;
        [SerializeField] private TextMeshProUGUI intelStatsText;

        [Header("Footer Buttons")]
        [SerializeField] private TacticalButton backButton;
        [SerializeField] private TacticalButton deployButton;

        private bool _isShown;
        private bool _bound;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            BindEvents();
        }

        private void OnEnable()
        {
            BindEvents();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        public void WireReferences(
            UIThemeConfig config,
            TacticalModalFrame frame,
            TacticalOptionCard ft3,
            TacticalOptionCard ft5,
            TacticalOptionCard ft9,
            TextMeshProUGUI fmtInfo,
            TacticalOptionCard recruit,
            TacticalOptionCard tactical,
            TacticalOptionCard veteran,
            UnityEngine.UI.Image intelBgImg,
            UnityEngine.UI.Image intelBorderImg,
            UnityEngine.UI.Image intelStripeImg,
            TextMeshProUGUI intelLabel,
            TextMeshProUGUI intelStats,
            TacticalButton backBtn,
            TacticalButton deployBtn)
        {
            theme = config;
            modalFrame = frame;
            cardFT3 = ft3;
            cardFT5 = ft5;
            cardFT9 = ft9;
            formatInfoText = fmtInfo;
            cardRecruit = recruit;
            cardTactical = tactical;
            cardVeteran = veteran;
            intelBg = intelBgImg;
            intelBorder = intelBorderImg;
            intelStripe = intelStripeImg;
            intelLabelText = intelLabel;
            intelStatsText = intelStats;
            backButton = backBtn;
            deployButton = deployBtn;
            _bound = false;
            BindEvents();
        }

        private void BindEvents()
        {
            if (_bound) return;
            _bound = true;

            if (modalFrame != null) modalFrame.OnCloseRequested += HandleBack;
            if (cardFT3 != null) cardFT3.onClicked += HandleSelectFT3;
            if (cardFT5 != null) cardFT5.onClicked += HandleSelectFT5;
            if (cardFT9 != null) cardFT9.onClicked += HandleSelectFT9;
            if (cardRecruit != null) cardRecruit.onClicked += HandleSelectRecruit;
            if (cardTactical != null) cardTactical.onClicked += HandleSelectTactical;
            if (cardVeteran != null) cardVeteran.onClicked += HandleSelectVeteran;
            if (backButton != null) backButton.onClick.AddListener(HandleBack);
            if (deployButton != null) deployButton.onClick.AddListener(HandleDeploy);
        }

        private void UnbindEvents()
        {
            if (!_bound) return;
            _bound = false;

            if (modalFrame != null) modalFrame.OnCloseRequested -= HandleBack;
            if (cardFT3 != null) cardFT3.onClicked -= HandleSelectFT3;
            if (cardFT5 != null) cardFT5.onClicked -= HandleSelectFT5;
            if (cardFT9 != null) cardFT9.onClicked -= HandleSelectFT9;
            if (cardRecruit != null) cardRecruit.onClicked -= HandleSelectRecruit;
            if (cardTactical != null) cardTactical.onClicked -= HandleSelectTactical;
            if (cardVeteran != null) cardVeteran.onClicked -= HandleSelectVeteran;
            if (backButton != null) backButton.onClick.RemoveListener(HandleBack);
            if (deployButton != null) deployButton.onClick.RemoveListener(HandleDeploy);
        }

        private void Update()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool shouldShow = mm != null && mm.CurrentState == MenuState.MatchSetup && !mm.IsTransitioningFlyIn;

            if (shouldShow != _isShown)
            {
                _isShown = shouldShow;
                if (shouldShow)
                {
                    RefreshFromManager(true);
                    modalFrame?.Show(false);
                }
                else
                {
                    modalFrame?.Hide(false);
                }
            }
        }

        private void RefreshFromManager(bool instant)
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm == null) return;

            int wins = mm.TempTargetWins;
            BotDifficulty diff = mm.TempBotDifficulty;

            cardFT3?.SetSelected(wins == 3, instant);
            cardFT5?.SetSelected(wins == 5, instant);
            cardFT9?.SetSelected(wins == 9, instant);

            if (formatInfoText != null)
            {
                formatInfoText.text = wins switch
                {
                    5 => "EST. 10–15 MIN  ·  Standard competitive balance with full round economy management.",
                    9 => "EST. 20–30 MIN  ·  Marathon tournament testing endurance, retakes & eco rounds.",
                    _ => "EST. 5–8 MIN  ·  Fast-paced skirmish ideal for warmups, reflexes & aim practice."
                };
            }

            cardRecruit?.SetSelected(diff == BotDifficulty.Recruit, instant);
            cardTactical?.SetSelected(diff == BotDifficulty.Tactical, instant);
            cardVeteran?.SetSelected(diff == BotDifficulty.Veteran, instant);

            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            Color accent = diff switch
            {
                BotDifficulty.Recruit => cfg != null ? cfg.stateSuccess : new Color32(61, 220, 132, 255),
                BotDifficulty.Veteran => cfg != null ? cfg.teamT : new Color32(232, 93, 74, 255),
                _ => cfg != null ? cfg.teamCT : new Color32(95, 168, 255, 255)
            };

            if (intelBg != null) intelBg.color = new Color(accent.r, accent.g, accent.b, 0.10f);
            if (intelBorder != null) intelBorder.color = new Color(accent.r, accent.g, accent.b, 0.48f);
            if (intelStripe != null) intelStripe.color = accent;

            if (intelLabelText != null)
            {
                intelLabelText.color = accent;
                intelLabelText.text = diff switch
                {
                    BotDifficulty.Recruit => "T-BOT INTEL  //  RECRUIT PROFILE",
                    BotDifficulty.Veteran => "T-BOT INTEL  //  VETERAN PROFILE",
                    _ => "T-BOT INTEL  //  TACTICAL PROFILE"
                };
            }

            // Sinkron 100% dengan EnemyHumanoidAI.SetDifficulty (seluruh tembakan bot = HitboxType.Body)
            if (intelStatsText != null)
            {
                intelStatsText.text = diff switch
                {
                    BotDifficulty.Recruit => "REACTION 0.48s   ·   BURST 2 SHOTS   ·   COOLDOWN 1.8s   ·   SPREAD 0.080   ·   10 DMG / HIT (BODY)",
                    BotDifficulty.Veteran => "REACTION 0.16s   ·   BURST 4 SHOTS   ·   COOLDOWN 0.9s   ·   SPREAD 0.018   ·   16 DMG / HIT (BODY)",
                    _ => "REACTION 0.35s   ·   BURST 3 SHOTS   ·   COOLDOWN 1.3s   ·   SPREAD 0.045   ·   14 DMG / HIT (BODY)"
                };
            }
        }

        private void HandleSelectFT3() { if (FPSMenuManager.Instance != null) { FPSMenuManager.Instance.TempTargetWins = 3; RefreshFromManager(false); } }
        private void HandleSelectFT5() { if (FPSMenuManager.Instance != null) { FPSMenuManager.Instance.TempTargetWins = 5; RefreshFromManager(false); } }
        private void HandleSelectFT9() { if (FPSMenuManager.Instance != null) { FPSMenuManager.Instance.TempTargetWins = 9; RefreshFromManager(false); } }

        private void HandleSelectRecruit() { if (FPSMenuManager.Instance != null) { FPSMenuManager.Instance.TempBotDifficulty = BotDifficulty.Recruit; RefreshFromManager(false); } }
        private void HandleSelectTactical() { if (FPSMenuManager.Instance != null) { FPSMenuManager.Instance.TempBotDifficulty = BotDifficulty.Tactical; RefreshFromManager(false); } }
        private void HandleSelectVeteran() { if (FPSMenuManager.Instance != null) { FPSMenuManager.Instance.TempBotDifficulty = BotDifficulty.Veteran; RefreshFromManager(false); } }

        private void HandleBack() => FPSMenuManager.Instance?.ReturnFromSubmenu();
        private void HandleDeploy() => FPSMenuManager.Instance?.DeployMatchWithSelectedConfig();
    }
}
