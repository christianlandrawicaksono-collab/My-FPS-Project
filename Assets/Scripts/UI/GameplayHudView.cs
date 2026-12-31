using System;
using Coffee.UIEffects;
using Cysharp.Text;
using FPSFramework.Combat;
using FPSFramework.Player;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Controller HUD in-game uGUI terpadu ("Tactical Tuscan Glass") untuk Fase 5.2 Batch 5.2.3.
    /// Menggantikan seluruh widget gameplay OnGUI legacy (FPSTacticalHUD & FlyInHint) dengan zero-GC ZString,
    /// animasi PrimeTween (ammo punch, killfeed slide-in, [HS] pop, cash delta, blur->sharp UIEffect banner).
    /// </summary>
    [DisallowMultipleComponent]
    public class GameplayHudView : MonoBehaviour
    {
        [Serializable]
        public class KillfeedRowUI
        {
            public RectTransform root;
            public CanvasGroup group;
            public UnityEngine.UI.Image accentStripe;
            public TextMeshProUGUI attackerText;
            public TextMeshProUGUI weaponText;
            public RectTransform hsBadgeRoot;
            public UnityEngine.UI.Image hsIcon;
            public TextMeshProUGUI victimText;
        }

        [Serializable]
        public class WeaponSlotPillUI
        {
            public RectTransform root;
            public UnityEngine.UI.Image bg;
            public UnityEngine.UI.Image border;
            public TextMeshProUGUI label;
        }

        [Serializable]
        public class CrosshairArmUI
        {
            public RectTransform outlineRect;
            public UnityEngine.UI.Image outlineImg;
            public RectTransform fillRect;
            public UnityEngine.UI.Image fillImg;
        }

        [Header("Core & Theme")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private CanvasGroup hudMasterGroup;
        [SerializeField] private RectTransform canvasRootRect;

        [Header("Screen Vignettes")]
        [SerializeField] private UnityEngine.UI.Image damageFlashImage;
        [SerializeField] private UnityEngine.UI.Image lowHpVignetteImage;

        [Header("Top-Center Esports Scoreboard")]
        [SerializeField] private RectTransform scoreboardRoot;
        [SerializeField] private TextMeshProUGUI sbCTScoreText;
        [SerializeField] private TextMeshProUGUI sbTScoreText;
        [SerializeField] private TextMeshProUGUI sbTimerText;
        [SerializeField] private TextMeshProUGUI sbRoundLabelText;
        [SerializeField] private UnityEngine.UI.Image[] sbCTPips;
        [SerializeField] private UnityEngine.UI.Image[] sbTPips;

        [Header("Bottom-Left — Status & Economy")]
        [SerializeField] private RectTransform hpCardRoot;
        [SerializeField] private UnityEngine.UI.Image hpAccentStripe;
        [SerializeField] private TextMeshProUGUI hpValueText;
        [SerializeField] private UnityEngine.UI.Image hpBarFill;
        [SerializeField] private UnityEngine.UI.Image hpLowGlow;
        [SerializeField] private TextMeshProUGUI armorValueText;
        [SerializeField] private UnityEngine.UI.Image armorBarFill;
        [SerializeField] private GameObject helmetBadge;
        [SerializeField] private GameObject kitBadge;
        [SerializeField] private TextMeshProUGUI cashValueText;
        [SerializeField] private RectTransform buyHintPill;
        [SerializeField] private TextMeshProUGUI buyHintText;
        [SerializeField] private RectTransform cashDeltaRoot;
        [SerializeField] private CanvasGroup cashDeltaGroup;
        [SerializeField] private TextMeshProUGUI cashDeltaText;

        [Header("Bottom-Right — Loadout & Ammo")]
        [SerializeField] private WeaponSlotPillUI[] slotPills; // 0..4 (slot 5 C4 optional)
        [SerializeField] private UnityEngine.UI.Image ammoAccentStripe;
        [SerializeField] private UnityEngine.UI.Image weaponIconImage;
        [SerializeField] private TextMeshProUGUI weaponNameText;
        [SerializeField] private RectTransform ammoMainNumRect;
        [SerializeField] private TextMeshProUGUI ammoMainText;
        [SerializeField] private TextMeshProUGUI ammoReserveText;
        [SerializeField] private TextMeshProUGUI ammoPromptText;
        [SerializeField] private GameObject reloadBarRoot;
        [SerializeField] private UnityEngine.UI.Image reloadBarFill;

        [Header("Crosshair, Reload Ring & Hitmarker")]
        [SerializeField] private RectTransform crosshairRoot;
        [SerializeField] private CrosshairArmUI[] crosshairArms; // 0=Left, 1=Right, 2=Top, 3=Bottom
        [SerializeField] private RectTransform crosshairDotOutlineRect;
        [SerializeField] private UnityEngine.UI.Image crosshairDotOutlineImg;
        [SerializeField] private RectTransform crosshairDotFillRect;
        [SerializeField] private UnityEngine.UI.Image crosshairDotFillImg;
        [SerializeField] private UnityEngine.UI.Image reloadRingFill;
        [SerializeField] private UnityEngine.UI.Image reloadRingBg;
        [SerializeField] private RectTransform hitmarkerRoot;
        [SerializeField] private UnityEngine.UI.Image[] hitmarkerLines;

        [Header("AWP Sniper Scope Overlay")]
        [SerializeField] private GameObject scopeOverlayRoot;
        [SerializeField] private UnityEngine.UI.Image scopeApertureImage;
        [SerializeField] private RectTransform scopeCrossH;
        [SerializeField] private RectTransform scopeCrossV;
        [SerializeField] private UnityEngine.UI.Image scopeCrossHImg;
        [SerializeField] private UnityEngine.UI.Image scopeCrossVImg;
        [SerializeField] private RectTransform scopeCenterDotRect;
        [SerializeField] private UnityEngine.UI.Image scopeCenterDotImg;
        [SerializeField] private TextMeshProUGUI scopeMagText;
        [SerializeField] private TextMeshProUGUI scopeStatusText;

        [Header("Killfeed (Top-Right, 4 rows)")]
        [SerializeField] private RectTransform killfeedContainer;
        [SerializeField] private KillfeedRowUI[] killfeedRows;

        [Header("Objective Prompts (Defuse / Dropped C4)")]
        [SerializeField] private GameObject droppedC4Banner;
        [SerializeField] private GameObject defusePromptRoot;
        [SerializeField] private RectTransform defuseKeycapRect;
        [SerializeField] private UnityEngine.UI.Image defuseRingBg;
        [SerializeField] private UnityEngine.UI.Image defuseRingFill;
        [SerializeField] private TextMeshProUGUI defuseTitleText;
        [SerializeField] private TextMeshProUGUI defuseTimerText;

        [Header("Banners & Hints")]
        [SerializeField] private RectTransform eliminationBannerRoot;
        [SerializeField] private CanvasGroup eliminationBannerGroup;
        [SerializeField] private UnityEngine.UI.Image eliminationBannerBorder;
        [SerializeField] private UnityEngine.UI.Image eliminationBannerStripe;
        [SerializeField] private TextMeshProUGUI eliminationBannerText;

        [SerializeField] private GameObject freezeBannerRoot;
        [SerializeField] private TextMeshProUGUI freezeTitleText;
        [SerializeField] private TextMeshProUGUI freezeSubText;

        [SerializeField] private GameObject roundEndBannerRoot;
        [SerializeField] private CanvasGroup roundEndBannerGroup;
        [SerializeField] private UnityEngine.UI.Image roundEndBackdropImg;
        [SerializeField] private UIEffect roundEndBlurEffect;
        [SerializeField] private UnityEngine.UI.Image roundEndBorder;
        [SerializeField] private UnityEngine.UI.Image roundEndStripe;
        [SerializeField] private TextMeshProUGUI roundEndTitleText;
        [SerializeField] private TextMeshProUGUI roundEndScoreText;

        [SerializeField] private GameObject matchOverBannerRoot;
        [SerializeField] private CanvasGroup matchOverBannerGroup;
        [SerializeField] private UnityEngine.UI.Image matchOverBackdropImg;
        [SerializeField] private UIEffect matchOverBlurEffect;
        [SerializeField] private UnityEngine.UI.Image matchOverBorder;
        [SerializeField] private TextMeshProUGUI matchOverTitleText;
        [SerializeField] private TextMeshProUGUI matchOverScoreText;
        [SerializeField] private TextMeshProUGUI matchOverStatsText;

        [SerializeField] private GameObject deathBannerRoot;
        [SerializeField] private CanvasGroup deathBannerGroup;

        [SerializeField] private GameObject flyInHintRoot;

        // Settings state (synced by FPSMenuManager.ApplySettingsToSystems)
        private Color _crosshairBaseColor = new Color32(0, 242, 255, 255);
        private bool _crosshairDotEnabled = true;
        private bool _crosshairOutlineEnabled = true;

        // Runtime cached references
        private PlayerHealth _playerHealth;
        private FPSMovementController _movement;
        private Camera _cachedCam;

        // Cached values for zero-GC updates
        private int _lastHp = int.MinValue;
        private int _lastArmor = int.MinValue;
        private bool _lastHelmet;
        private bool _lastKit;
        private int _lastCash = int.MinValue;
        private int _lastBuySec = int.MinValue;
        private bool _lastBuyActive;
        private int _lastAmmo = int.MinValue;
        private int _lastReserve = int.MinValue;
        private int _lastMag = int.MinValue;
        private WeaponSlot _lastSlot = (WeaponSlot)(-1);
        private FPSWeaponManager.PrimaryWeaponType _lastPrimaryType = (FPSWeaponManager.PrimaryWeaponType)(-1);
        private bool _lastHasC4;
        private int _lastGrenadeCount = int.MinValue;
        private string _lastWeaponName = "";
        private int _lastAmmoMode = -1; // 0=gun, 1=reloading, 2=bolt, 3=knife, 4=nade, 5=c4
        private int _lastCTScore = int.MinValue;
        private int _lastTScore = int.MinValue;
        private int _lastPipCT = int.MinValue;
        private int _lastPipT = int.MinValue;
        private int _lastTargetWins = int.MinValue;
        private int _lastTimerKey = int.MinValue;
        private bool _lastTimerWasBomb;
        private int _lastRoundNum = int.MinValue;
        private RoundState _lastRoundState = (RoundState)(-1);
        private string _lastSiteName = "";
        private int _lastFreezeSec = int.MinValue;
        private int _lastDefuseTenths = int.MinValue;
        private bool _lastDefusing;
        private bool _lastDefuseHasKit;
        private int _lastScopeMagTenths = int.MinValue;
        private SniperScopeStage _lastScopeStage = (SniperScopeStage)(-1);
        private bool _lastScopeMoving;
        private int _lastKillfeedCount;
        private int _lastScreenW;
        private float _lastCrosshairGap = 6f;
        private Vector2 _smoothCrosshairPos;
        private bool _crosshairPosInit;
        private float _cachedTotalSpread;
        private bool _isNearDroppedC4;
        private float _plantedC4Dist = float.MaxValue;

        // Transient timers
        private float _damageFlashTimer;
        private float _hitmarkerTimer;
        private bool _hitmarkerHeadshot;
        private float _elimBannerTimer;
        private float _cashDeltaTimer;
        private float _lastKillTime = -99f;
        private int _killStreak;
        private float _scopeJitter;
        private bool _isHudVisible;
        private bool _isFlyInShown;
        private bool _isDeathBannerShown;
        private RoundState _prevObservedRoundState = (RoundState)(-1);
        private bool _subscribed;

        // Killfeed pool state
        private struct KillfeedItem
        {
            public bool Active;
            public float RemainingTime;
            public float SlideTimer;
            public bool IsHeadshot;
            public bool IsBotAttacker;
            public string Attacker;
            public string WeaponTag;
            public string Victim;
        }
        private KillfeedItem[] _killfeedData;

        // PrimeTween handles
        private Tween _ammoPunchTween;
        private Tween _hpPunchTween;
        private Tween _cashPunchTween;
        private Tween _hitmarkerScaleTween;
        private Tween _elimScaleTween;
        private Tween _roundBlurTween;
        private Tween _matchBlurTween;
        private Tween _deathFadeTween;

        private const float KillfeedDuration = 5.0f;
        private const float KillStreakWindow = 4.5f;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            if (canvasRootRect == null)
            {
                Canvas c = GetComponentInParent<Canvas>();
                if (c != null) canvasRootRect = c.transform as RectTransform;
            }
            InitKillfeedPool();
            SetAllTransientRoots(false);
        }

        private void OnEnable()
        {
            InitKillfeedPool();
            SubscribeEvents();
        }

        private void Start()
        {
            FindPlayerRefs();
            SyncCrosshairSettingsFromMenu();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            StopAllTweens();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            StopAllTweens();
        }

        private void StopAllTweens()
        {
            _ammoPunchTween.Stop();
            _hpPunchTween.Stop();
            _cashPunchTween.Stop();
            _hitmarkerScaleTween.Stop();
            _elimScaleTween.Stop();
            _roundBlurTween.Stop();
            _matchBlurTween.Stop();
            _deathFadeTween.Stop();
        }

        public void ApplyCrosshairSettings(Color baseColor, bool showDot, bool showOutline)
        {
            _crosshairBaseColor = baseColor;
            _crosshairDotEnabled = showDot;
            _crosshairOutlineEnabled = showOutline;
        }

        private void SyncCrosshairSettingsFromMenu()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm == null) return;
            int idx = Mathf.Clamp(mm.CrosshairColorIndex, 0, FPSMenuManager.CrosshairPalette.Length - 1);
            _crosshairBaseColor = FPSMenuManager.CrosshairPalette[idx];
            _crosshairDotEnabled = mm.CrosshairDot;
            _crosshairOutlineEnabled = mm.CrosshairOutline;
        }

        private void FindPlayerRefs()
        {
            if (_cachedCam == null) _cachedCam = Camera.main;
            if (_movement == null) _movement = FindAnyObjectByType<FPSMovementController>();
            if (_playerHealth == null)
            {
                _playerHealth = FindAnyObjectByType<PlayerHealth>();
                if (_playerHealth != null)
                {
                    _playerHealth.OnDamaged -= HandlePlayerDamaged;
                    _playerHealth.OnDamaged += HandlePlayerDamaged;
                }
            }
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;

            FPSWeapon.OnAnyTargetHit += HandleTargetHit;
            EnemyHumanoidAI.OnAnyEnemyEliminated += HandleEnemyEliminated;
            EnemyHumanoidAI.OnAnyBotEliminatedPlayer += HandleBotEliminatedPlayer;
            FPSEconomyManager.OnCashChanged += HandleCashChanged;
            TacticalRoundManager.OnRoundStateChanged += HandleRoundStateChanged;

            if (_playerHealth != null)
            {
                _playerHealth.OnDamaged -= HandlePlayerDamaged;
                _playerHealth.OnDamaged += HandlePlayerDamaged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;

            FPSWeapon.OnAnyTargetHit -= HandleTargetHit;
            EnemyHumanoidAI.OnAnyEnemyEliminated -= HandleEnemyEliminated;
            EnemyHumanoidAI.OnAnyBotEliminatedPlayer -= HandleBotEliminatedPlayer;
            FPSEconomyManager.OnCashChanged -= HandleCashChanged;
            TacticalRoundManager.OnRoundStateChanged -= HandleRoundStateChanged;

            if (_playerHealth != null)
            {
                _playerHealth.OnDamaged -= HandlePlayerDamaged;
            }
        }

        private void InitKillfeedPool()
        {
            if (killfeedRows == null) return;
            if (_killfeedData != null && _killfeedData.Length == killfeedRows.Length) return;

            _killfeedData = new KillfeedItem[killfeedRows.Length];
            for (int i = 0; i < killfeedRows.Length; i++)
            {
                if (killfeedRows[i] != null && killfeedRows[i].root != null)
                {
                    killfeedRows[i].root.gameObject.SetActive(false);
                }
            }
        }

        private void SetAllTransientRoots(bool active)
        {
            if (hudMasterGroup != null)
            {
                hudMasterGroup.alpha = active ? 1f : 0f;
                hudMasterGroup.blocksRaycasts = false;
                hudMasterGroup.interactable = false;
            }
            if (scopeOverlayRoot != null) scopeOverlayRoot.SetActive(false);
            if (droppedC4Banner != null) droppedC4Banner.SetActive(false);
            if (defusePromptRoot != null) defusePromptRoot.SetActive(false);
            if (eliminationBannerRoot != null) eliminationBannerRoot.gameObject.SetActive(false);
            if (freezeBannerRoot != null) freezeBannerRoot.SetActive(false);
            if (roundEndBannerRoot != null) roundEndBannerRoot.SetActive(false);
            if (matchOverBannerRoot != null) matchOverBannerRoot.SetActive(false);
            if (deathBannerRoot != null) deathBannerRoot.SetActive(false);
            if (flyInHintRoot != null) flyInHintRoot.SetActive(false);
            if (cashDeltaRoot != null) cashDeltaRoot.gameObject.SetActive(false);
            if (hitmarkerRoot != null) hitmarkerRoot.gameObject.SetActive(false);
            if (damageFlashImage != null)
            {
                Color c = damageFlashImage.color;
                c.a = 0f;
                damageFlashImage.color = c;
            }
            if (lowHpVignetteImage != null)
            {
                Color c = lowHpVignetteImage.color;
                c.a = 0f;
                lowHpVignetteImage.color = c;
            }
        }

        #region Event Handlers

        private void HandlePlayerDamaged(Vector3 hitDir)
        {
            _damageFlashTimer = 0.35f;
            if (hpCardRoot != null && hpCardRoot.gameObject.activeInHierarchy)
            {
                _hpPunchTween.Stop();
                hpCardRoot.localScale = Vector3.one;
                _hpPunchTween = Tween.PunchScale(hpCardRoot, new Vector3(0.06f, 0.06f, 0f), 0.22f, 8f, useUnscaledTime: true);
            }
        }

        private void HandleTargetHit(bool isHeadshot)
        {
            _hitmarkerTimer = isHeadshot ? 0.22f : 0.16f;
            _hitmarkerHeadshot = isHeadshot;

            if (hitmarkerRoot != null)
            {
                hitmarkerRoot.gameObject.SetActive(true);
                if (hitmarkerRoot.gameObject.activeInHierarchy)
                {
                    _hitmarkerScaleTween.Stop();
                    float start = isHeadshot ? 1.48f : 1.24f;
                    hitmarkerRoot.localScale = new Vector3(start, start, 1f);
                    _hitmarkerScaleTween = Tween.Scale(hitmarkerRoot, Vector3.one, 0.14f, Ease.OutCubic, useUnscaledTime: true);
                }
            }
        }

        private void HandleCashChanged(int newCash, string reason)
        {
            if (cashValueText != null && cashValueText.gameObject.activeInHierarchy)
            {
                _cashPunchTween.Stop();
                cashValueText.rectTransform.localScale = Vector3.one;
                _cashPunchTween = Tween.PunchScale(cashValueText.rectTransform, new Vector3(0.14f, 0.14f, 0f), 0.24f, 6f, useUnscaledTime: true);
            }

            if (!string.IsNullOrEmpty(reason) && cashDeltaRoot != null && cashDeltaText != null)
            {
                cashDeltaText.text = reason;
                cashDeltaRoot.gameObject.SetActive(true);
                _cashDeltaTimer = 2.0f;
                if (cashDeltaGroup != null) cashDeltaGroup.alpha = 1f;
                cashDeltaRoot.anchoredPosition = new Vector2(0f, 38f);
            }
        }

        private void HandleRoundStateChanged(RoundState state)
        {
            if (state == RoundState.FreezeTime)
            {
                _killStreak = 0;
                _elimBannerTimer = 0f;
                _damageFlashTimer = 0f;
                if (eliminationBannerRoot != null) eliminationBannerRoot.gameObject.SetActive(false);
                ClearKillfeed();
            }
        }

        private void HandleEnemyEliminated(EnemyHumanoidAI bot, KillCause cause, bool wasHeadshot)
        {
            // Multi-kill streak tracking
            if (Time.time - _lastKillTime <= KillStreakWindow) _killStreak++;
            else _killStreak = 1;
            _lastKillTime = Time.time;

            string bannerLabel;
            switch (_killStreak)
            {
                case 1: bannerLabel = wasHeadshot ? "HEADSHOT ELIMINATION" : "TARGET ELIMINATED"; break;
                case 2: bannerLabel = wasHeadshot ? "DOUBLE KILL  [HS]" : "DOUBLE KILL"; break;
                case 3: bannerLabel = wasHeadshot ? "TRIPLE KILL  [HS]" : "TRIPLE KILL"; break;
                default:
                    bannerLabel = $"MULTI KILL  x{_killStreak}";
                    break;
            }

            if (eliminationBannerRoot != null && eliminationBannerText != null)
            {
                eliminationBannerText.text = bannerLabel;
                Color accent = wasHeadshot
                    ? (theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255))
                    : (theme != null ? theme.teamCT : new Color32(95, 168, 255, 255));
                eliminationBannerText.color = accent;
                if (eliminationBannerBorder != null) eliminationBannerBorder.color = accent;
                if (eliminationBannerStripe != null) eliminationBannerStripe.color = accent;

                _elimBannerTimer = 2.2f;
                eliminationBannerRoot.gameObject.SetActive(true);
                if (eliminationBannerGroup != null) eliminationBannerGroup.alpha = 1f;
                if (eliminationBannerRoot.gameObject.activeInHierarchy)
                {
                    _elimScaleTween.Stop();
                    eliminationBannerRoot.localScale = new Vector3(0.92f, 0.92f, 1f);
                    _elimScaleTween = Tween.Scale(eliminationBannerRoot, Vector3.one, 0.16f, Ease.OutBack, useUnscaledTime: true);
                }
            }

            // Killfeed weapon tag strictly matches actual KillCause
            string weaponTag;
            switch (cause)
            {
                case KillCause.Knife: weaponTag = "COMBAT KNIFE"; break;
                case KillCause.Grenade: weaponTag = "FRAG GRENADE"; break;
                case KillCause.C4: weaponTag = "C4 EXPLOSION"; break;
                default:
                    FPSWeaponManager wm = FPSWeaponManager.Instance;
                    if (wm != null && wm.ActiveGun != null && !string.IsNullOrEmpty(wm.ActiveGun.WeaponName))
                        weaponTag = wm.ActiveGun.WeaponName.ToUpperInvariant();
                    else
                        weaponTag = "SMG-K TACTICAL";
                    break;
            }

            string victim = bot != null
                ? bot.name.Replace("Enemy_Bot_", "").Replace("Enemy_", "").Replace("_", " ").Trim().ToUpperInvariant()
                : "T-BOT";
            if (string.IsNullOrEmpty(victim)) victim = "T-BOT";

            PushKillfeedEntry(cause == KillCause.C4 ? "C4" : "CT (YOU)", weaponTag, victim, wasHeadshot, cause == KillCause.C4);
        }

        private void HandleBotEliminatedPlayer(EnemyHumanoidAI bot)
        {
            string attacker = bot != null
                ? bot.name.Replace("Enemy_Bot_", "").Replace("Enemy_", "").Replace("_", " ").Trim().ToUpperInvariant()
                : "T-BOT";
            PushKillfeedEntry(attacker, "RIFLE", "CT (YOU)", false, true);
        }

        private void PushKillfeedEntry(string attacker, string weaponTag, string victim, bool isHeadshot, bool isBotAttacker)
        {
            if (_killfeedData == null || _killfeedData.Length == 0) return;

            // Shift existing entries down so newest sits cleanly at bottom or push into FIFO up to max
            int slot = -1;
            for (int i = 0; i < _killfeedData.Length; i++)
            {
                if (!_killfeedData[i].Active) { slot = i; break; }
            }
            if (slot < 0)
            {
                for (int i = 0; i < _killfeedData.Length - 1; i++)
                {
                    _killfeedData[i] = _killfeedData[i + 1];
                }
                slot = _killfeedData.Length - 1;
            }

            _killfeedData[slot] = new KillfeedItem
            {
                Active = true,
                RemainingTime = KillfeedDuration,
                SlideTimer = 0.22f,
                IsHeadshot = isHeadshot,
                IsBotAttacker = isBotAttacker,
                Attacker = attacker,
                WeaponTag = weaponTag,
                Victim = victim
            };
            SyncKillfeedUI(true);
        }

        private void ClearKillfeed()
        {
            if (_killfeedData != null)
            {
                for (int i = 0; i < _killfeedData.Length; i++) _killfeedData[i].Active = false;
            }
            if (killfeedRows != null)
            {
                for (int i = 0; i < killfeedRows.Length; i++)
                {
                    if (killfeedRows[i] != null && killfeedRows[i].root != null)
                    {
                        killfeedRows[i].root.gameObject.SetActive(false);
                    }
                }
            }
            _lastKillfeedCount = 0;
        }

        #endregion

        private void LateUpdate()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool isFlyIn = mm != null && mm.IsTransitioningFlyIn;
            if (isFlyIn != _isFlyInShown)
            {
                _isFlyInShown = isFlyIn;
                if (flyInHintRoot != null) flyInHintRoot.SetActive(isFlyIn);
            }

            bool showHud = mm != null && mm.IsCombatAllowed;
            if (showHud != _isHudVisible)
            {
                _isHudVisible = showHud;
                if (hudMasterGroup != null)
                {
                    hudMasterGroup.alpha = showHud ? 1f : 0f;
                }
                SetMainHudChildrenActive(showHud);
                if (!showHud)
                {
                    if (scopeOverlayRoot != null) scopeOverlayRoot.SetActive(false);
                    if (deathBannerRoot != null) deathBannerRoot.SetActive(false);
                    _isDeathBannerShown = false;
                    return;
                }
            }

            if (!showHud) return;

            if (_cachedCam == null) _cachedCam = Camera.main;
            if (_playerHealth == null || _movement == null) FindPlayerRefs();

            float dt = Time.deltaTime;
            FPSWeaponManager wm = FPSWeaponManager.Instance;
            FPSWeapon curWeapon = (wm != null && wm.ActiveGun != null) ? wm.ActiveGun : null;
            bool isScoped = curWeapon != null && curWeapon.IsScoped;
            bool isDead = _playerHealth != null && _playerHealth.IsDead;

            bool isBuyWheelOpen = RadialBuyWheelView.Instance != null && RadialBuyWheelView.Instance.IsOpen;
            bool isScoreboardOpen = UIRootController.Instance != null
                && UIRootController.Instance.ScoreboardView != null
                && UIRootController.Instance.ScoreboardView.IsShown;

            UpdateDamageAndLowHpVignettes(dt, isDead);
            UpdateTopScoreboard();
            UpdateHealthAndArmor();
            UpdateCash(dt);
            UpdateWeaponSlotsAndAmmo(wm, curWeapon);
            UpdateCrosshairReloadAndHitmarker(dt, curWeapon, isScoped, isBuyWheelOpen, isScoreboardOpen, isDead);
            UpdateScopeOverlay(curWeapon, isScoped, isDead);
            UpdateBombProximityAndDefuse();
            UpdateKillfeed(dt);
            UpdateBanners(dt, isDead);
        }

        private void SetMainHudChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                GameObject ch = transform.GetChild(i).gameObject;
                if (ch == flyInHintRoot) continue;
                // Keep transient overlays explicitly controlled
                if (!active)
                {
                    ch.SetActive(false);
                }
                else
                {
                    if (ch == scopeOverlayRoot || ch == droppedC4Banner || ch == defusePromptRoot
                        || (eliminationBannerRoot != null && ch == eliminationBannerRoot.gameObject)
                        || ch == freezeBannerRoot || ch == roundEndBannerRoot || ch == matchOverBannerRoot
                        || ch == deathBannerRoot)
                    {
                        continue;
                    }
                    ch.SetActive(true);
                }
            }
        }

        private void UpdateDamageAndLowHpVignettes(float dt, bool isDead)
        {
            if (_damageFlashTimer > 0f) _damageFlashTimer = Mathf.Max(0f, _damageFlashTimer - dt);
            if (damageFlashImage != null)
            {
                float a = Mathf.Clamp01(_damageFlashTimer / 0.35f) * 0.42f;
                Color c = damageFlashImage.color;
                c.a = a;
                damageFlashImage.color = c;
            }

            float hp = _playerHealth != null ? _playerHealth.CurrentHealth : 100f;
            bool isLowHp = !isDead && hp > 0f && hp < 30f;
            float pulse = isLowHp ? (0.45f + 0.55f * Mathf.Sin(Time.time * 6.5f)) : 0f;

            if (lowHpVignetteImage != null)
            {
                Color c = lowHpVignetteImage.color;
                c.a = isLowHp ? (0.14f + pulse * 0.16f) : 0f;
                lowHpVignetteImage.color = c;
            }
            if (hpLowGlow != null)
            {
                hpLowGlow.enabled = isLowHp;
                if (isLowHp)
                {
                    Color g = hpLowGlow.color;
                    g.a = 0.25f + pulse * 0.45f;
                    hpLowGlow.color = g;
                }
            }
        }

        private void UpdateTopScoreboard()
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            if (rm == null) return;

            int pScore = rm.PlayerScore;
            int bScore = rm.BotScore;
            int targetWins = Mathf.Max(1, rm.TargetRoundWins);

            if (pScore != _lastCTScore)
            {
                _lastCTScore = pScore;
                if (sbCTScoreText != null) sbCTScoreText.SetText("{0}", pScore);
            }
            if (bScore != _lastTScore)
            {
                _lastTScore = bScore;
                if (sbTScoreText != null) sbTScoreText.SetText("{0}", bScore);
            }

            if (pScore != _lastPipCT || bScore != _lastPipT || targetWins != _lastTargetWins)
            {
                _lastPipCT = pScore;
                _lastPipT = bScore;
                _lastTargetWins = targetWins;
                Color ctCol = theme != null ? theme.teamCT : new Color32(95, 168, 255, 255);
                Color tCol = theme != null ? theme.teamT : new Color32(232, 93, 74, 255);
                Color emptyCol = new Color32(242, 239, 233, 38);

                if (sbCTPips != null)
                {
                    for (int i = 0; i < sbCTPips.Length; i++)
                    {
                        if (sbCTPips[i] == null) continue;
                        bool show = i < targetWins;
                        if (sbCTPips[i].gameObject.activeSelf != show) sbCTPips[i].gameObject.SetActive(show);
                        if (show) sbCTPips[i].color = i < pScore ? ctCol : emptyCol;
                    }
                }
                if (sbTPips != null)
                {
                    for (int i = 0; i < sbTPips.Length; i++)
                    {
                        if (sbTPips[i] == null) continue;
                        bool show = i < targetWins;
                        if (sbTPips[i].gameObject.activeSelf != show) sbTPips[i].gameObject.SetActive(show);
                        if (show) sbTPips[i].color = i < bScore ? tCol : emptyCol;
                    }
                }
            }

            bool isBomb = PlantedC4.ActiveC4 != null;
            string site = isBomb ? PlantedC4.ActiveC4.SiteName : "";
            float timeSec = isBomb ? Mathf.Max(0f, PlantedC4.ActiveC4.RemainingTime) : Mathf.Max(0f, rm.RemainingTime);

            if (isBomb)
            {
                int tenths = Mathf.RoundToInt(timeSec * 10f);
                if (!_lastTimerWasBomb || tenths != _lastTimerKey)
                {
                    _lastTimerWasBomb = true;
                    _lastTimerKey = tenths;
                    if (sbTimerText != null)
                    {
                        using (var sb = ZString.CreateStringBuilder(true))
                        {
                            sb.Append(tenths / 10);
                            sb.Append('.');
                            sb.Append(tenths % 10);
                            sb.Append('s');
                            sbTimerText.SetText(sb.AsSpan());
                        }
                    }
                }
                if (sbTimerText != null)
                {
                    bool blink = Mathf.PingPong(Time.time * 6f, 1f) > 0.4f;
                    sbTimerText.color = blink
                        ? (theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255))
                        : (theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255));
                }
            }
            else
            {
                int dispSec = rm.State == RoundState.FreezeTime ? Mathf.CeilToInt(timeSec) : Mathf.FloorToInt(timeSec);
                if (_lastTimerWasBomb || dispSec != _lastTimerKey)
                {
                    _lastTimerWasBomb = false;
                    _lastTimerKey = dispSec;
                    int mm = dispSec / 60;
                    int ss = dispSec % 60;
                    if (sbTimerText != null)
                    {
                        using (var sb = ZString.CreateStringBuilder(true))
                        {
                            if (mm < 10) sb.Append('0');
                            sb.Append(mm);
                            sb.Append(':');
                            if (ss < 10) sb.Append('0');
                            sb.Append(ss);
                            sbTimerText.SetText(sb.AsSpan());
                        }
                    }
                }
                if (sbTimerText != null)
                {
                    if (rm.State == RoundState.FreezeTime)
                        sbTimerText.color = theme != null ? theme.teamCT : new Color32(95, 168, 255, 255);
                    else if (timeSec <= 15f)
                        sbTimerText.color = theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255);
                    else
                        sbTimerText.color = theme != null ? theme.textPrimary : new Color32(242, 239, 233, 255);
                }
            }

            if (rm.State != _lastRoundState || rm.CurrentRound != _lastRoundNum || site != _lastSiteName)
            {
                _lastRoundState = rm.State;
                _lastRoundNum = rm.CurrentRound;
                _lastSiteName = site;
                if (sbRoundLabelText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        if (isBomb)
                        {
                            sb.Append("BOMB ");
                            sb.Append(string.IsNullOrEmpty(site) ? "ACTIVE" : site.ToUpperInvariant());
                        }
                        else if (rm.State == RoundState.FreezeTime)
                        {
                            sb.Append("PREPARATION");
                        }
                        else
                        {
                            sb.Append("ROUND ");
                            sb.Append(rm.CurrentRound);
                        }
                        sbRoundLabelText.SetText(sb.AsSpan());
                    }
                }
            }
        }

        private void UpdateHealthAndArmor()
        {
            float hp = _playerHealth != null ? _playerHealth.CurrentHealth : 100f;
            float maxHp = _playerHealth != null ? Mathf.Max(1f, _playerHealth.MaxHealth) : 100f;
            int hpInt = Mathf.CeilToInt(hp);
            float hpRatio = Mathf.Clamp01(hp / maxHp);

            Color hpCol;
            if (hpInt <= 29) hpCol = theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255);
            else if (hpInt <= 50) hpCol = theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255);
            else hpCol = theme != null ? theme.stateSuccess : new Color32(61, 220, 132, 255);

            if (hpInt != _lastHp)
            {
                _lastHp = hpInt;
                if (hpValueText != null)
                {
                    hpValueText.SetText("{0}", hpInt);
                }
            }
            if (hpValueText != null) hpValueText.color = hpInt < 30 && Mathf.PingPong(Time.time * 6f, 1f) > 0.5f ? Color.white : hpCol;
            if (hpAccentStripe != null) hpAccentStripe.color = hpCol;
            if (hpBarFill != null)
            {
                hpBarFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
                hpBarFill.rectTransform.offsetMax = Vector2.zero;
                hpBarFill.color = hpCol;
            }

            float armor = _playerHealth != null ? _playerHealth.CurrentArmor : 0f;
            float maxArmor = _playerHealth != null ? Mathf.Max(1f, _playerHealth.MaxArmor) : 100f;
            int armorInt = Mathf.CeilToInt(armor);
            bool hasHelmet = _playerHealth != null && _playerHealth.HasHelmet;
            bool hasKit = FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.HasDefuseKit;

            if (armorInt != _lastArmor)
            {
                _lastArmor = armorInt;
                if (armorValueText != null)
                {
                    armorValueText.SetText("{0}", armorInt);
                    armorValueText.color = armorInt > 0
                        ? (theme != null ? theme.teamCT : new Color32(95, 168, 255, 255))
                        : (theme != null ? theme.textMuted : new Color32(156, 166, 178, 255));
                }
                if (armorBarFill != null)
                {
                    armorBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(armor / maxArmor), 1f);
                    armorBarFill.rectTransform.offsetMax = Vector2.zero;
                }
            }
            if (hasHelmet != _lastHelmet)
            {
                _lastHelmet = hasHelmet;
                if (helmetBadge != null) helmetBadge.SetActive(hasHelmet);
            }
            if (hasKit != _lastKit)
            {
                _lastKit = hasKit;
                if (kitBadge != null) kitBadge.SetActive(hasKit);
            }
        }

        private void UpdateCash(float dt)
        {
            FPSEconomyManager eco = FPSEconomyManager.Instance;
            int cash = eco != null ? eco.CurrentCash : 800;
            if (cash != _lastCash)
            {
                _lastCash = cash;
                if (cashValueText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append('$');
                        sb.Append(cash, "N0");
                        cashValueText.SetText(sb.AsSpan());
                    }
                }
            }

            bool buyActive = eco != null && eco.IsBuyPeriodActive;
            int buySec = eco != null ? Mathf.CeilToInt(eco.BuyTimeRemaining) : 0;
            if (buyActive != _lastBuyActive)
            {
                _lastBuyActive = buyActive;
                if (buyHintPill != null) buyHintPill.gameObject.SetActive(buyActive);
            }
            if (buyActive && buySec != _lastBuySec)
            {
                _lastBuySec = buySec;
                if (buyHintText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append("[B] BUY · ");
                        sb.Append(buySec);
                        sb.Append('s');
                        buyHintText.SetText(sb.AsSpan());
                    }
                }
            }

            if (_cashDeltaTimer > 0f)
            {
                _cashDeltaTimer -= dt;
                if (cashDeltaRoot != null)
                {
                    Vector2 ap = cashDeltaRoot.anchoredPosition;
                    ap.y += 18f * dt;
                    cashDeltaRoot.anchoredPosition = ap;
                }
                if (cashDeltaGroup != null)
                {
                    cashDeltaGroup.alpha = _cashDeltaTimer < 0.5f ? Mathf.Clamp01(_cashDeltaTimer / 0.5f) : 1f;
                }
                if (_cashDeltaTimer <= 0f && cashDeltaRoot != null)
                {
                    cashDeltaRoot.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateWeaponSlotsAndAmmo(FPSWeaponManager wm, FPSWeapon curWeapon)
        {
            WeaponSlot activeSlot = wm != null ? wm.ActiveSlot : WeaponSlot.Primary;
            FPSWeaponManager.PrimaryWeaponType pType = wm != null ? wm.CurrentPrimaryType : FPSWeaponManager.PrimaryWeaponType.Rifle;
            bool hasC4 = wm != null && wm.HasC4;
            int nadeCount = wm != null ? wm.FragGrenades : 0;

            if (activeSlot != _lastSlot || pType != _lastPrimaryType || hasC4 != _lastHasC4 || nadeCount != _lastGrenadeCount)
            {
                _lastSlot = activeSlot;
                _lastPrimaryType = pType;
                _lastHasC4 = hasC4;
                _lastGrenadeCount = nadeCount;

                if (slotPills != null)
                {
                    Color amber = theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255);
                    Color subtleBorder = theme != null ? theme.borderSubtle : new Color32(242, 239, 233, 36);
                    Color activeBg = new Color32(34, 41, 51, 232);
                    Color idleBg = new Color32(15, 18, 22, 176);
                    Color textPrimary = theme != null ? theme.textPrimary : new Color32(242, 239, 233, 255);
                    Color textMuted = theme != null ? theme.textMuted : new Color32(156, 166, 178, 255);

                    for (int i = 0; i < slotPills.Length; i++)
                    {
                        WeaponSlotPillUI pill = slotPills[i];
                        if (pill == null || pill.root == null) continue;

                        if (i == 4 && !hasC4)
                        {
                            pill.root.gameObject.SetActive(false);
                            continue;
                        }
                        pill.root.gameObject.SetActive(true);

                        WeaponSlot slotEnum = (WeaponSlot)(i + 1);
                        bool isActive = activeSlot == slotEnum;
                        bool emptyNade = (slotEnum == WeaponSlot.Grenade && nadeCount <= 0);

                        if (pill.bg != null) pill.bg.color = isActive ? activeBg : idleBg;
                        if (pill.border != null) pill.border.color = isActive ? amber : (emptyNade ? new Color32(242, 239, 233, 18) : subtleBorder);
                        if (pill.label != null)
                        {
                            pill.label.color = isActive ? textPrimary : (emptyNade ? new Color32(110, 118, 128, 120) : textMuted);
                            if (i == 0)
                                pill.label.text = pType == FPSWeaponManager.PrimaryWeaponType.Sniper ? "1 AWP" : "1 SMG";
                        }
                        pill.root.localScale = isActive ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
                    }
                }
            }

            // Equipment vs Firearm Ammo Panel
            Color amberCol = theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255);
            Color ctCol = theme != null ? theme.teamCT : new Color32(95, 168, 255, 255);
            Color dangerCol = theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255);
            Color primaryTxt = theme != null ? theme.textPrimary : new Color32(242, 239, 233, 255);
            Color mutedTxt = theme != null ? theme.textMuted : new Color32(156, 166, 178, 255);

            if (wm != null && (activeSlot == WeaponSlot.Melee || activeSlot == WeaponSlot.Grenade || activeSlot == WeaponSlot.C4))
            {
                int mode = activeSlot == WeaponSlot.Melee ? 3 : (activeSlot == WeaponSlot.Grenade ? 4 : 5);
                if (reloadBarRoot != null && reloadBarRoot.activeSelf) reloadBarRoot.SetActive(false);

                if (mode != _lastAmmoMode || (mode == 4 && nadeCount != _lastAmmo))
                {
                    _lastAmmoMode = mode;
                    _lastAmmo = mode == 4 ? nadeCount : 1;
                    _lastReserve = -1;

                    if (mode == 3)
                    {
                        if (ammoAccentStripe != null) ammoAccentStripe.color = ctCol;
                        if (weaponIconImage != null && theme != null) weaponIconImage.sprite = theme.iconKnife;
                        if (weaponNameText != null) weaponNameText.text = "COMBAT KNIFE";
                        if (ammoMainText != null) { ammoMainText.text = "MELEE"; ammoMainText.color = primaryTxt; }
                        if (ammoReserveText != null) ammoReserveText.text = "";
                        if (ammoPromptText != null) { ammoPromptText.text = "[LMB] SLASH  ·  [RMB] STAB"; ammoPromptText.color = mutedTxt; }
                    }
                    else if (mode == 4)
                    {
                        if (ammoAccentStripe != null) ammoAccentStripe.color = nadeCount > 0 ? amberCol : dangerCol;
                        if (weaponIconImage != null && theme != null) weaponIconImage.sprite = theme.iconGrenade;
                        if (weaponNameText != null) weaponNameText.text = "FRAG GRENADE";
                        if (ammoMainText != null) { ammoMainText.SetText("{0}", nadeCount); ammoMainText.color = nadeCount > 0 ? primaryTxt : dangerCol; }
                        if (ammoReserveText != null) ammoReserveText.text = "/ 1";
                        if (ammoPromptText != null) { ammoPromptText.text = nadeCount > 0 ? "[LMB/RMB] THROW" : "EMPTY"; ammoPromptText.color = nadeCount > 0 ? mutedTxt : dangerCol; }
                    }
                    else
                    {
                        if (ammoAccentStripe != null) ammoAccentStripe.color = dangerCol;
                        if (weaponIconImage != null && theme != null) weaponIconImage.sprite = theme.iconC4;
                        if (weaponNameText != null) weaponNameText.text = "C4 EXPLOSIVE";
                        if (ammoMainText != null) { ammoMainText.text = "1"; ammoMainText.color = primaryTxt; }
                        if (ammoReserveText != null) ammoReserveText.text = "/ 1";
                        if (ammoPromptText != null) { ammoPromptText.text = "HOLD [LMB] IN SITE"; ammoPromptText.color = amberCol; }
                    }
                }
                return;
            }

            if (curWeapon == null) return;

            if (curWeapon.WeaponName != _lastWeaponName || _lastAmmoMode >= 3)
            {
                _lastWeaponName = curWeapon.WeaponName;
                if (weaponNameText != null) weaponNameText.text = string.IsNullOrEmpty(_lastWeaponName) ? "" : _lastWeaponName.ToUpperInvariant();
                if (weaponIconImage != null && theme != null)
                {
                    if (curWeapon.IsSniper) weaponIconImage.sprite = theme.iconAWP;
                    else if (activeSlot == WeaponSlot.Secondary) weaponIconImage.sprite = theme.iconPistol;
                    else weaponIconImage.sprite = theme.iconSMG;
                }
                if (ammoAccentStripe != null) ammoAccentStripe.color = ctCol;
            }

            if (curWeapon.IsReloading)
            {
                _lastAmmoMode = 1;
                if (reloadBarRoot != null && !reloadBarRoot.activeSelf) reloadBarRoot.SetActive(true);
                if (reloadBarFill != null)
                {
                    reloadBarFill.rectTransform.anchorMax = new Vector2(curWeapon.ReloadProgress, 1f);
                    reloadBarFill.rectTransform.offsetMax = Vector2.zero;
                }
                if (ammoMainText != null) { ammoMainText.text = "RLD"; ammoMainText.color = amberCol; }
                if (ammoReserveText != null) ammoReserveText.text = "";
                if (ammoPromptText != null) { ammoPromptText.text = "RELOADING..."; ammoPromptText.color = amberCol; }
                return;
            }

            if (curWeapon.IsBoltCycling)
            {
                _lastAmmoMode = 2;
                if (reloadBarRoot != null && reloadBarRoot.activeSelf) reloadBarRoot.SetActive(false);
                if (ammoMainText != null) { ammoMainText.text = "BLT"; ammoMainText.color = amberCol; }
                if (ammoReserveText != null) ammoReserveText.text = "";
                if (ammoPromptText != null) { ammoPromptText.text = "CYCLING BOLT..."; ammoPromptText.color = amberCol; }
                return;
            }

            if (reloadBarRoot != null && reloadBarRoot.activeSelf) reloadBarRoot.SetActive(false);

            int curAmmo = curWeapon.CurrentAmmo;
            int reserve = curWeapon.ReserveAmmo;
            int magSize = curWeapon.MagazineSize;
            int lowThreshold = Mathf.Max(1, Mathf.CeilToInt(magSize * 0.25f));
            bool isLow = curAmmo <= lowThreshold;

            if (curAmmo != _lastAmmo || _lastAmmoMode != 0)
            {
                bool fired = _lastAmmoMode == 0 && curAmmo < _lastAmmo && magSize == _lastMag;
                _lastAmmo = curAmmo;
                _lastMag = magSize;
                _lastAmmoMode = 0;

                if (ammoMainText != null) ammoMainText.SetText("{0}", curAmmo);

                if (fired && ammoMainNumRect != null && ammoMainNumRect.gameObject.activeInHierarchy)
                {
                    _ammoPunchTween.Stop();
                    ammoMainNumRect.localScale = new Vector3(1.16f, 1.16f, 1f);
                    _ammoPunchTween = Tween.Scale(ammoMainNumRect, Vector3.one, 0.14f, Ease.OutCubic, useUnscaledTime: true);
                }
            }

            if (reserve != _lastReserve)
            {
                _lastReserve = reserve;
                if (ammoReserveText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append("/ ");
                        sb.Append(reserve);
                        ammoReserveText.SetText(sb.AsSpan());
                    }
                }
            }

            if (ammoMainText != null)
            {
                if (curAmmo == 0)
                    ammoMainText.color = dangerCol;
                else if (isLow)
                    ammoMainText.color = Mathf.PingPong(Time.time * 5f, 1f) > 0.45f ? amberCol : dangerCol;
                else
                    ammoMainText.color = primaryTxt;
            }

            if (ammoPromptText != null)
            {
                if (curAmmo == 0) { ammoPromptText.text = "EMPTY  [R]"; ammoPromptText.color = dangerCol; }
                else if (isLow) { ammoPromptText.text = "RELOAD  [R]"; ammoPromptText.color = dangerCol; }
                else ammoPromptText.text = "";
            }
        }

        private void UpdateCrosshairReloadAndHitmarker(float dt, FPSWeapon curWeapon, bool isScoped, bool isBuyOpen, bool isScoreboardOpen, bool isDead)
        {
            if (crosshairRoot == null) return;

            bool showCrosshair = !isScoped && !isBuyOpen && !isScoreboardOpen && !isDead;
            if (crosshairRoot.gameObject.activeSelf != showCrosshair)
            {
                crosshairRoot.gameObject.SetActive(showCrosshair);
            }

            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer = Mathf.Max(0f, _hitmarkerTimer - dt);
                if (hitmarkerRoot != null && hitmarkerLines != null)
                {
                    float alpha = Mathf.Clamp01(_hitmarkerTimer / 0.18f);
                    Color hc = _hitmarkerHeadshot
                        ? (theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255))
                        : Color.white;
                    hc.a = alpha;
                    for (int i = 0; i < hitmarkerLines.Length; i++)
                    {
                        if (hitmarkerLines[i] != null) hitmarkerLines[i].color = hc;
                    }
                }
                if (_hitmarkerTimer <= 0f && hitmarkerRoot != null)
                {
                    hitmarkerRoot.gameObject.SetActive(false);
                }
            }

            if (!showCrosshair) return;

            float inaccuracy = _movement != null ? _movement.InaccuracyModifier : 0f;
            float spread = inaccuracy;
            if (curWeapon != null)
            {
                spread += (curWeapon.CurrentSpread * 15f) + (curWeapon.BurstBulletIndex * 0.035f);
            }
            _cachedTotalSpread = spread;

            float targetGap = 7f + spread * 24f;
            if (dt > 0f)
            {
                _lastCrosshairGap = Mathf.Lerp(_lastCrosshairGap, targetGap, 1f - Mathf.Exp(-22f * dt));
            }

            // Follow recoil position in Canvas local coords
            Vector2 targetLocal = Vector2.zero;
            if (curWeapon != null && _cachedCam != null && canvasRootRect != null)
            {
                Vector3 aimPt = curWeapon.GetCurrentRecoilAimPoint(30f);
                Vector3 screenPt = _cachedCam.WorldToScreenPoint(aimPt);
                if (screenPt.z > 0f)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRootRect, new Vector2(screenPt.x, screenPt.y), null, out targetLocal);
                }
            }

            if (!_crosshairPosInit)
            {
                _smoothCrosshairPos = targetLocal;
                _crosshairPosInit = true;
            }
            else if (dt > 0f)
            {
                _smoothCrosshairPos = Vector2.Lerp(_smoothCrosshairPos, targetLocal, 1f - Mathf.Exp(-30f * dt));
            }
            crosshairRoot.anchoredPosition = _smoothCrosshairPos;

            Color chCol = _cachedTotalSpread < 0.12f
                ? _crosshairBaseColor
                : (_cachedTotalSpread < 0.50f
                    ? (theme != null ? theme.accentAmber : Color.yellow)
                    : (theme != null ? theme.stateDanger : Color.red));

            const float armLen = 11f;
            const float armThick = 2.4f;
            const float outPad = 1.6f;

            if (crosshairArms != null && crosshairArms.Length == 4)
            {
                float g = _lastCrosshairGap;
                UpdateArm(crosshairArms[0], new Vector2(-(g + armLen * 0.5f), 0f), new Vector2(armLen, armThick), chCol, outPad);
                UpdateArm(crosshairArms[1], new Vector2(g + armLen * 0.5f, 0f), new Vector2(armLen, armThick), chCol, outPad);
                UpdateArm(crosshairArms[2], new Vector2(0f, g + armLen * 0.5f), new Vector2(armThick, armLen), chCol, outPad);
                UpdateArm(crosshairArms[3], new Vector2(0f, -(g + armLen * 0.5f)), new Vector2(armThick, armLen), chCol, outPad);
            }

            if (crosshairDotFillImg != null)
            {
                crosshairDotFillImg.enabled = _crosshairDotEnabled;
                crosshairDotFillImg.color = chCol;
            }
            if (crosshairDotOutlineImg != null)
            {
                crosshairDotOutlineImg.enabled = _crosshairDotEnabled && _crosshairOutlineEnabled;
            }

            // Reload progress ring around crosshair
            bool reloading = curWeapon != null && curWeapon.IsReloading;
            if (reloadRingBg != null) reloadRingBg.enabled = reloading;
            if (reloadRingFill != null)
            {
                reloadRingFill.enabled = reloading;
                if (reloading) reloadRingFill.fillAmount = curWeapon.ReloadProgress;
            }
        }

        private void UpdateArm(CrosshairArmUI arm, Vector2 pos, Vector2 size, Color fillColor, float outPad)
        {
            if (arm == null) return;
            if (arm.fillRect != null)
            {
                arm.fillRect.anchoredPosition = pos;
                arm.fillRect.sizeDelta = size;
            }
            if (arm.fillImg != null) arm.fillImg.color = fillColor;
            if (arm.outlineRect != null)
            {
                arm.outlineRect.anchoredPosition = pos;
                arm.outlineRect.sizeDelta = new Vector2(size.x + outPad * 2f, size.y + outPad * 2f);
            }
            if (arm.outlineImg != null) arm.outlineImg.enabled = _crosshairOutlineEnabled;
        }

        private void UpdateScopeOverlay(FPSWeapon curWeapon, bool isScoped, bool isDead)
        {
            if (scopeOverlayRoot == null) return;
            bool show = isScoped && !isDead;
            if (scopeOverlayRoot.activeSelf != show) scopeOverlayRoot.SetActive(show);
            if (!show || curWeapon == null) return;

            bool isMoving = _movement != null && _movement.InaccuracyModifier > 0.04f;
            _scopeJitter = isMoving ? UnityEngine.Random.Range(-1.8f, 1.8f) : 0f;

            if (scopeCrossH != null) scopeCrossH.anchoredPosition = new Vector2(0f, _scopeJitter);
            if (scopeCrossV != null) scopeCrossV.anchoredPosition = new Vector2(_scopeJitter, 0f);
            if (scopeCenterDotRect != null) scopeCenterDotRect.anchoredPosition = new Vector2(_scopeJitter, _scopeJitter);

            Color lineCol = isMoving ? new Color(0.12f, 0.12f, 0.12f, 0.72f) : new Color(0.04f, 0.04f, 0.04f, 0.96f);
            if (scopeCrossHImg != null) scopeCrossHImg.color = lineCol;
            if (scopeCrossVImg != null) scopeCrossVImg.color = lineCol;
            if (scopeCenterDotImg != null) scopeCenterDotImg.color = isMoving ? Color.red : Color.black;

            int magTenths = Mathf.RoundToInt(curWeapon.CurrentScopeMagnification * 10f);
            if (curWeapon.CurrentScopeStage != _lastScopeStage || magTenths != _lastScopeMagTenths)
            {
                _lastScopeStage = curWeapon.CurrentScopeStage;
                _lastScopeMagTenths = magTenths;
                if (scopeMagText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append("MAG: ");
                        sb.Append(magTenths / 10);
                        sb.Append('.');
                        sb.Append(magTenths % 10);
                        sb.Append(curWeapon.CurrentScopeStage == SniperScopeStage.Zoom2 ? "x [MAX]" : "x [WIDE]");
                        scopeMagText.SetText(sb.AsSpan());
                    }
                }
            }

            if (isMoving != _lastScopeMoving)
            {
                _lastScopeMoving = isMoving;
                if (scopeStatusText != null)
                {
                    scopeStatusText.text = isMoving ? "[MOVING - SPREAD ACTIVE]" : "PIN-POINT READY";
                    scopeStatusText.color = isMoving
                        ? (theme != null ? theme.stateDanger : new Color32(255, 77, 79, 255))
                        : (theme != null ? theme.stateSuccess : new Color32(61, 220, 132, 255));
                }
            }
        }

        private void UpdateBombProximityAndDefuse()
        {
            if (_cachedCam == null) return;
            Vector3 camPos = _cachedCam.transform.position;

            PlantedC4 planted = PlantedC4.ActiveC4;
            if (planted == null)
            {
                GameObject dropped = EnemyHumanoidAI.ActiveDroppedC4;
                _isNearDroppedC4 = dropped != null && Vector3.Distance(camPos, dropped.transform.position) <= 12f;
                if (droppedC4Banner != null && droppedC4Banner.activeSelf != _isNearDroppedC4)
                {
                    droppedC4Banner.SetActive(_isNearDroppedC4);
                }
                if (defusePromptRoot != null && defusePromptRoot.activeSelf) defusePromptRoot.SetActive(false);
                return;
            }

            if (droppedC4Banner != null && droppedC4Banner.activeSelf) droppedC4Banner.SetActive(false);
            _plantedC4Dist = Vector3.Distance(camPos, planted.transform.position);

            bool defusing = planted.IsBeingDefused;
            bool showPrompt = defusing || _plantedC4Dist <= 2.8f;
            if (defusePromptRoot != null && defusePromptRoot.activeSelf != showPrompt)
            {
                defusePromptRoot.SetActive(showPrompt);
            }
            if (!showPrompt) return;

            bool hasKit = FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.HasDefuseKit;
            if (defusing)
            {
                float req = Mathf.Max(0.1f, planted.RequiredDefuseTime);
                float ratio = Mathf.Clamp01(planted.CurrentDefuseProgress / req);
                float left = Mathf.Max(0f, req - planted.CurrentDefuseProgress);
                int tenths = Mathf.RoundToInt(left * 10f);

                if (defuseRingBg != null) defuseRingBg.enabled = true;
                if (defuseRingFill != null)
                {
                    defuseRingFill.enabled = true;
                    defuseRingFill.fillAmount = ratio;
                }
                if (defuseKeycapRect != null) defuseKeycapRect.localScale = new Vector3(0.88f, 0.88f, 1f);

                if (defusing != _lastDefusing || hasKit != _lastDefuseHasKit)
                {
                    _lastDefusing = defusing;
                    _lastDefuseHasKit = hasKit;
                    if (defuseTitleText != null)
                    {
                        defuseTitleText.text = hasKit ? "DEFUSING WITH KIT" : "DEFUSING BOMB";
                    }
                }
                if (tenths != _lastDefuseTenths)
                {
                    _lastDefuseTenths = tenths;
                    if (defuseTimerText != null)
                    {
                        using (var sb = ZString.CreateStringBuilder(true))
                        {
                            sb.Append(tenths / 10);
                            sb.Append('.');
                            sb.Append(tenths % 10);
                            sb.Append('s');
                            defuseTimerText.SetText(sb.AsSpan());
                        }
                    }
                }
            }
            else
            {
                if (defuseRingBg != null) defuseRingBg.enabled = false;
                if (defuseRingFill != null) { defuseRingFill.enabled = false; defuseRingFill.fillAmount = 0f; }
                if (defuseKeycapRect != null) defuseKeycapRect.localScale = Vector3.one;

                if (defusing != _lastDefusing)
                {
                    _lastDefusing = defusing;
                    if (defuseTitleText != null) defuseTitleText.text = "HOLD TO DEFUSE BOMB";
                    if (defuseTimerText != null) defuseTimerText.text = hasKit ? "5.0s" : "10.0s";
                }
            }
        }

        private void UpdateKillfeed(float dt)
        {
            if (_killfeedData == null || killfeedRows == null) return;

            bool changed = false;
            int activeCount = 0;

            for (int i = 0; i < _killfeedData.Length; i++)
            {
                if (!_killfeedData[i].Active) continue;

                _killfeedData[i].RemainingTime -= dt;
                if (_killfeedData[i].SlideTimer > 0f) _killfeedData[i].SlideTimer = Mathf.Max(0f, _killfeedData[i].SlideTimer - dt);

                if (_killfeedData[i].RemainingTime <= 0f)
                {
                    _killfeedData[i].Active = false;
                    changed = true;
                    continue;
                }
                activeCount++;

                KillfeedRowUI row = killfeedRows[i];
                if (row == null) continue;
                if (row.group != null)
                {
                    row.group.alpha = _killfeedData[i].RemainingTime < 0.6f
                        ? Mathf.Clamp01(_killfeedData[i].RemainingTime / 0.6f)
                        : 1f;
                }
                if (row.root != null)
                {
                    float slide = (_killfeedData[i].SlideTimer / 0.22f) * 64f;
                    row.root.anchoredPosition = new Vector2(slide, -activeCount * 38f + 38f);
                }
            }

            if (changed || activeCount != _lastKillfeedCount)
            {
                SyncKillfeedUI(false);
            }

            // Narrow viewport check: drop killfeed below top-center scoreboard at narrow aspect
            if (killfeedContainer != null && Screen.width != _lastScreenW)
            {
                _lastScreenW = Screen.width;
                float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.777f;
                float topY = aspect < 1.55f ? -104f : -24f;
                killfeedContainer.anchoredPosition = new Vector2(-28f, topY);
            }
        }

        private void SyncKillfeedUI(bool popNewestHs)
        {
            if (_killfeedData == null || killfeedRows == null) return;

            Color ctCol = theme != null ? theme.teamCT : new Color32(95, 168, 255, 255);
            Color tCol = theme != null ? theme.teamT : new Color32(232, 93, 74, 255);
            Color amberCol = theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255);

            int active = 0;
            int lastActive = -1;
            for (int i = 0; i < _killfeedData.Length; i++)
            {
                KillfeedRowUI row = killfeedRows[i];
                if (row == null || row.root == null) continue;

                if (!_killfeedData[i].Active)
                {
                    row.root.gameObject.SetActive(false);
                    continue;
                }

                active++;
                lastActive = i;
                row.root.gameObject.SetActive(true);
                row.root.anchoredPosition = new Vector2((_killfeedData[i].SlideTimer / 0.22f) * 64f, -(active - 1) * 38f);
                KillfeedItem d = _killfeedData[i];

                if (row.accentStripe != null) row.accentStripe.color = d.IsBotAttacker ? tCol : ctCol;
                if (row.attackerText != null)
                {
                    row.attackerText.text = d.Attacker;
                    row.attackerText.color = d.IsBotAttacker ? tCol : ctCol;
                }
                if (row.weaponText != null) row.weaponText.text = d.WeaponTag;
                if (row.victimText != null)
                {
                    row.victimText.text = d.Victim;
                    row.victimText.color = d.IsBotAttacker ? ctCol : tCol;
                }
                if (row.hsBadgeRoot != null)
                {
                    row.hsBadgeRoot.gameObject.SetActive(d.IsHeadshot);
                    if (row.hsIcon != null) row.hsIcon.color = amberCol;
                }
            }

            if (popNewestHs && lastActive >= 0 && _killfeedData[lastActive].IsHeadshot)
            {
                RectTransform hsRt = killfeedRows[lastActive].hsBadgeRoot;
                if (hsRt != null && hsRt.gameObject.activeInHierarchy)
                {
                    hsRt.localScale = new Vector3(1.42f, 1.42f, 1f);
                    Tween.Scale(hsRt, Vector3.one, 0.2f, Ease.OutBack, useUnscaledTime: true);
                }
            }

            _lastKillfeedCount = active;
        }

        private void UpdateBanners(float dt, bool isDead)
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            RoundState rState = rm != null ? rm.State : RoundState.RoundActive;

            // 1. Elimination Banner (positioned cleanly below FreezeTime banner if active)
            if (_elimBannerTimer > 0f)
            {
                _elimBannerTimer -= dt;
                if (eliminationBannerRoot != null)
                {
                    float targetY = rState == RoundState.FreezeTime ? -168f : -106f;
                    eliminationBannerRoot.anchoredPosition = new Vector2(0f, targetY);
                }
                if (eliminationBannerGroup != null)
                {
                    eliminationBannerGroup.alpha = _elimBannerTimer < 0.45f ? Mathf.Clamp01(_elimBannerTimer / 0.45f) : 1f;
                }
                if (_elimBannerTimer <= 0f && eliminationBannerRoot != null)
                {
                    eliminationBannerRoot.gameObject.SetActive(false);
                }
            }

            // 2. FreezeTime Banner
            bool showFreeze = rState == RoundState.FreezeTime && !isDead;
            if (freezeBannerRoot != null && freezeBannerRoot.activeSelf != showFreeze)
            {
                freezeBannerRoot.SetActive(showFreeze);
            }
            if (showFreeze && rm != null)
            {
                int sec = Mathf.CeilToInt(Mathf.Max(0f, rm.RemainingTime));
                if (sec != _lastFreezeSec)
                {
                    _lastFreezeSec = sec;
                    if (freezeTitleText != null)
                    {
                        using (var sb = ZString.CreateStringBuilder(true))
                        {
                            sb.Append("ROUND ");
                            sb.Append(rm.CurrentRound);
                            sb.Append("  —  PREPARE");
                            freezeTitleText.SetText(sb.AsSpan());
                        }
                    }
                    if (freezeSubText != null)
                    {
                        using (var sb = ZString.CreateStringBuilder(true))
                        {
                            sb.Append("COMBAT STARTS IN ");
                            sb.Append(sec);
                            sb.Append(" SECONDS  ·  [B] BUY");
                            freezeSubText.SetText(sb.AsSpan());
                        }
                    }
                }
            }

            // 3. RoundEnd Banner (blur -> sharp UIEffect transition!)
            bool showRoundEnd = rState == RoundState.RoundEnd && rm != null;
            if (roundEndBannerRoot != null && roundEndBannerRoot.activeSelf != showRoundEnd)
            {
                roundEndBannerRoot.SetActive(showRoundEnd);
                if (showRoundEnd) PlayBlurToSharpBanner(roundEndBlurEffect, roundEndBannerGroup, true);
            }
            if (showRoundEnd && rState != _prevObservedRoundState && rm != null)
            {
                bool won = rm.DidPlayerWinLastRound;
                Color c = won
                    ? (theme != null ? theme.stateSuccess : new Color32(61, 220, 132, 255))
                    : (theme != null ? theme.teamT : new Color32(232, 93, 74, 255));
                if (roundEndTitleText != null) { roundEndTitleText.text = rm.LastRoundWinnerMessage; roundEndTitleText.color = c; }
                if (roundEndBorder != null) roundEndBorder.color = c;
                if (roundEndStripe != null) roundEndStripe.color = c;
                if (roundEndScoreText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append("CT (YOU)  ");
                        sb.Append(rm.PlayerScore);
                        sb.Append("  –  ");
                        sb.Append(rm.BotScore);
                        sb.Append("  T (BOTS)");
                        roundEndScoreText.SetText(sb.AsSpan());
                    }
                }
            }

            // 4. MatchOver Banner (blur -> sharp UIEffect transition!)
            bool showMatchOver = rState == RoundState.MatchOver && rm != null;
            if (matchOverBannerRoot != null && matchOverBannerRoot.activeSelf != showMatchOver)
            {
                matchOverBannerRoot.SetActive(showMatchOver);
                if (showMatchOver) PlayBlurToSharpBanner(matchOverBlurEffect, matchOverBannerGroup, false);
            }
            if (showMatchOver && rState != _prevObservedRoundState && rm != null)
            {
                bool wonMatch = rm.PlayerScore >= rm.TargetRoundWins;
                Color c = wonMatch
                    ? (theme != null ? theme.teamCT : new Color32(95, 168, 255, 255))
                    : (theme != null ? theme.teamT : new Color32(232, 93, 74, 255));
                if (matchOverTitleText != null) { matchOverTitleText.text = wonMatch ? "MATCH VICTORY" : "MATCH DEFEATED"; matchOverTitleText.color = c; }
                if (matchOverBorder != null) matchOverBorder.color = c;
                if (matchOverScoreText != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append("FINAL SCORE:  CT ");
                        sb.Append(rm.PlayerScore);
                        sb.Append("  –  ");
                        sb.Append(rm.BotScore);
                        sb.Append("  T");
                        matchOverScoreText.SetText(sb.AsSpan());
                    }
                }
                MatchStatsTracker stats = MatchStatsTracker.ExistingInstance;
                if (matchOverStatsText != null && stats != null)
                {
                    using (var sb = ZString.CreateStringBuilder(true))
                    {
                        sb.Append("KILLS ");
                        sb.Append(stats.PlayerKills);
                        sb.Append("   ·   DEATHS ");
                        sb.Append(stats.PlayerDeaths);
                        sb.Append("   ·   HEADSHOTS ");
                        sb.Append(stats.PlayerHeadshots);
                        matchOverStatsText.SetText(sb.AsSpan());
                    }
                }
            }

            // 5. Death Banner (pairs with URP DeathStatePostFX grayscale Volume; hide once RoundEnd/MatchOver takes over)
            bool showDeath = isDead && rState != RoundState.RoundEnd && rState != RoundState.MatchOver;
            if (showDeath != _isDeathBannerShown)
            {
                _isDeathBannerShown = showDeath;
                if (deathBannerRoot != null) deathBannerRoot.SetActive(showDeath);
                if (showDeath && deathBannerGroup != null && deathBannerGroup.gameObject.activeInHierarchy)
                {
                    _deathFadeTween.Stop();
                    deathBannerGroup.alpha = 0f;
                    _deathFadeTween = Tween.Alpha(deathBannerGroup, 1f, 0.35f, Ease.OutCubic, useUnscaledTime: true);
                }
            }

            _prevObservedRoundState = rState;
        }

        private void PlayBlurToSharpBanner(UIEffect blurFx, CanvasGroup cg, bool isRoundEnd)
        {
            if (cg != null && cg.gameObject.activeInHierarchy)
            {
                cg.alpha = 0f;
                Tween.Alpha(cg, 1f, 0.24f, Ease.OutCubic, useUnscaledTime: true);
            }
            if (blurFx != null && blurFx.gameObject.activeInHierarchy)
            {
                blurFx.samplingFilter = SamplingFilter.BlurFast;
                blurFx.samplingIntensity = 0.85f;
                if (isRoundEnd)
                {
                    _roundBlurTween.Stop();
                    _roundBlurTween = Tween.Custom(blurFx, 0.85f, 0f, 0.36f, static (target, val) =>
                    {
                        if (target != null) target.samplingIntensity = val;
                    }, Ease.OutCubic, useUnscaledTime: true);
                }
                else
                {
                    _matchBlurTween.Stop();
                    _matchBlurTween = Tween.Custom(blurFx, 0.85f, 0f, 0.42f, static (target, val) =>
                    {
                        if (target != null) target.samplingIntensity = val;
                    }, Ease.OutCubic, useUnscaledTime: true);
                }
            }
        }
    }
}
