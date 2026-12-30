using System;
using System.Collections.Generic;
using Cysharp.Text;
using FPSFramework.Combat;
using FPSFramework.Player;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    public enum BuyWheelTier
    {
        Categories,
        Gear,
        Primary,
        Ammo,
        Utility
    }

    /// <summary>
    /// CS:GO-style 2-Tier Radial Buy Wheel ("Tactical Tuscan Glass"):
    /// - Tier 1: GEAR (1/Top), PRIMARY (2/Right), AMMO (3/Bottom), UTILITY (4/Left).
    /// - Tier 2: exact mapping ke seluruh katalog FPSEconomyManager (Kevlar, Helmet, Defuse Kit, SMG-K, AWP, Ammo, Frag Grenade).
    /// - Deteksi sudut Mathf.Atan2 (deadzone tengah akurat seperti CS:GO) + shortcut keyboard 1-4, RMB back, ESC back/close.
    /// - Hub preview tengah + radial countdown Buy Time (20s) + rolling $CASH counter (ZString zero-GC) + animasi PrimeTween.
    /// </summary>
    public class RadialBuyWheelView : MonoBehaviour
    {
        public static RadialBuyWheelView Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        [Serializable]
        public class WedgeSlotUI
        {
            public RectTransform container;
            public CanvasGroup canvasGroup;
            public RadialWedgeGraphic wedgeGraphic;
            public RectTransform contentAnchor;
            public UnityEngine.UI.Image iconImage;
            public UnityEngine.UI.Image keycapBg;
            public TextMeshProUGUI keyText;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI priceText;
            [NonSerialized] public float BaseStartDeg;
            [NonSerialized] public float BaseSweepDeg;
            [NonSerialized] public Vector2 BaseDir;
            [NonSerialized] public Tween OffsetTween;
            [NonSerialized] public Tween ColorTween;
            [NonSerialized] public Tween FadeTween;
            [NonSerialized] public Tween ShakeTween;
            [NonSerialized] public bool IsHoveredVisual;
            [NonSerialized] public bool FlashRed;
        }

        private struct WheelOption
        {
            public string KeyLabel;
            public string Title;
            public string ShortPrice;
            public string DetailStat;
            public Sprite Icon;
            public int Cost;
            public bool IsCategory;
            public BuyWheelTier TargetTier;
            public bool IsLockedPlaceholder;
            public bool IsOwned;
            public bool IsFull;
            public bool CanPurchase;
            public string StatusBadge;
            public Func<bool> ExecutePurchase;
            public int ItemId; // 0..10 for refresh mapping
        }

        private const int MaxWedges = 4;
        private const float InnerRatio = 0.43f;
        private const float OuterRatio = 0.94f;
        private const float WedgeGapPx = 9f;
        private const float DeadzoneRadiusRatio = 0.36f;

        [Header("Theme & Containers")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private CanvasGroup rootCanvasGroup;
        [SerializeField] private UnityEngine.UI.Image backdropImage;
        [SerializeField] private RectTransform wheelContainer;
        [SerializeField] private RectTransform wedgesRoot;
        [SerializeField] private RadialWedgeGraphic timerRingBg;
        [SerializeField] private RadialWedgeGraphic timerRingFill;
        [SerializeField] private UnityEngine.UI.Image pulseRingImage;
        [SerializeField] private RectTransform hubRoot;
        [SerializeField] private CanvasGroup hubPreviewGroup;

        [Header("Hub Elements")]
        [SerializeField] private TextMeshProUGUI breadcrumbText;
        [SerializeField] private UnityEngine.UI.Image hubIconImage;
        [SerializeField] private TextMeshProUGUI hubTitleText;
        [SerializeField] private TextMeshProUGUI hubStatText;
        [SerializeField] private TextMeshProUGUI hubPriceBadgeText;
        [SerializeField] private UnityEngine.UI.Image hubPriceBadgeBg;
        [SerializeField] private TextMeshProUGUI hubCashText;
        [SerializeField] private TextMeshProUGUI hubBuyTimeText;

        [Header("Quick Buy & Hints")]
        [SerializeField] private TacticalButton quickBuyButton;
        [SerializeField] private TextMeshProUGUI quickBuyPriceText;
        [SerializeField] private TextMeshProUGUI footerHintText;

        [Header("4 Reusable Radial Wedge Slots")]
        [SerializeField] private WedgeSlotUI[] wedgeSlots = new WedgeSlotUI[MaxWedges];

        public bool IsOpen => _isOpen;
        public BuyWheelTier CurrentTier => _currentTier;
        public int HoveredIndex => _hoveredIndex;

        private readonly List<WheelOption> _activeOptions = new List<WheelOption>(MaxWedges);
        private BuyWheelTier _currentTier = BuyWheelTier.Categories;
        private bool _isOpen;
        private int _hoveredIndex = -1;
        private float _displayedCash;
        private int _lastDisplayedCashInt = int.MinValue;
        private int _lastBuyTimeSec = int.MinValue;
        private int _lastQuickBuyCost = int.MinValue;
        private int _targetCash;
        private int _lastHoveredPreviewId = -1;
        private BuyWheelTier _lastHoveredPreviewTier = (BuyWheelTier)(-1);
        private Camera _eventCamera;

        private Tween _rootFadeTween;
        private Tween _wheelScaleTween;
        private Tween _wheelRotTween;
        private Tween _pulseScaleTween;
        private Tween _pulseAlphaTween;
        private Tween _cashRollTween;
        private Tween _hubCrossfadeTween;
        private PlayerHealth _cachedPlayerHealth;
        private Canvas _rootCanvas;
        private bool _quickBuyBound;
        private bool _lastFrameBuyMenuOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (theme == null) theme = UIThemeConfig.Current;
            _rootCanvas = GetComponentInParent<Canvas>();
            if (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                _eventCamera = _rootCanvas.worldCamera;
            }

            BindQuickBuy();
            SetHiddenImmediate();
        }

        private void OnEnable()
        {
            FPSEconomyManager.OnBuyMenuToggled += HandleBuyMenuToggled;
            FPSEconomyManager.OnCashChanged += HandleCashChanged;
            BindQuickBuy();
        }

        private void OnDisable()
        {
            FPSEconomyManager.OnBuyMenuToggled -= HandleBuyMenuToggled;
            FPSEconomyManager.OnCashChanged -= HandleCashChanged;
            StopAllTweens();
        }

        private void OnDestroy()
        {
            UnbindQuickBuy();
            if (Instance == this) Instance = null;
        }

        private void BindQuickBuy()
        {
            if (_quickBuyBound || quickBuyButton == null) return;
            _quickBuyBound = true;
            quickBuyButton.onClick.AddListener(ExecuteQuickBuy);
        }

        private void UnbindQuickBuy()
        {
            if (!_quickBuyBound || quickBuyButton == null) return;
            _quickBuyBound = false;
            quickBuyButton.onClick.RemoveListener(ExecuteQuickBuy);
        }

        public void WireReferences(
            UIThemeConfig config,
            CanvasGroup rootGroup,
            UnityEngine.UI.Image backdrop,
            RectTransform wheel,
            RectTransform wedgesContainer,
            RadialWedgeGraphic ringBg,
            RadialWedgeGraphic ringFill,
            UnityEngine.UI.Image pulseImg,
            RectTransform hub,
            CanvasGroup hubPreview,
            TextMeshProUGUI breadcrumb,
            UnityEngine.UI.Image hubIcon,
            TextMeshProUGUI hubTitle,
            TextMeshProUGUI hubStat,
            TextMeshProUGUI hubPriceBadge,
            UnityEngine.UI.Image hubPriceBg,
            TextMeshProUGUI hubCash,
            TextMeshProUGUI hubBuyTime,
            TacticalButton quickBtn,
            TextMeshProUGUI quickPrice,
            TextMeshProUGUI footerHint,
            WedgeSlotUI[] slots)
        {
            theme = config;
            rootCanvasGroup = rootGroup;
            backdropImage = backdrop;
            wheelContainer = wheel;
            wedgesRoot = wedgesContainer;
            timerRingBg = ringBg;
            timerRingFill = ringFill;
            pulseRingImage = pulseImg;
            hubRoot = hub;
            hubPreviewGroup = hubPreview;
            breadcrumbText = breadcrumb;
            hubIconImage = hubIcon;
            hubTitleText = hubTitle;
            hubStatText = hubStat;
            hubPriceBadgeText = hubPriceBadge;
            hubPriceBadgeBg = hubPriceBg;
            hubCashText = hubCash;
            hubBuyTimeText = hubBuyTime;
            quickBuyButton = quickBtn;
            quickBuyPriceText = quickPrice;
            footerHintText = footerHint;
            wedgeSlots = slots;
            BindQuickBuy();
            SetHiddenImmediate();
        }

        /// <summary>
        /// Dipanggil oleh FPSMenuManager sebelum menutup BuyMenu saat tombol ESC ditekan:
        /// jika sedang di Tier 2, kembali ke Tier 1 terlebih dahulu (return true = sudah dikonsumsi).
        /// </summary>
        public bool TryHandleCancel()
        {
            if (!_isOpen) return false;
            if (_currentTier != BuyWheelTier.Categories)
            {
                GoBackToCategories();
                return true;
            }
            return false;
        }

        private void HandleBuyMenuToggled(bool isOpen)
        {
            if (isOpen) OpenWheel();
            else CloseWheel();
        }

        private void HandleCashChanged(int newCash, string reason)
        {
            _targetCash = newCash;
            if (!_isOpen)
            {
                _displayedCash = newCash;
                UpdateCashText(newCash);
                return;
            }

            AnimateCashCounter(newCash);
            RebuildCurrentTier(playFanOut: false);
            UpdateQuickBuySummary();
            RefreshHubPreview(false);
        }

        private void Update()
        {
            // Keep Defensive sync on an active object: subscribe via OnEnable even if hidden!
            SyncEconomyState();

            if (!_isOpen) return;

            FPSEconomyManager eco = FPSEconomyManager.Instance;
            if (eco == null) return;

            UpdateBuyTimerRing(eco);
            HandlePointerAndFlick();
            HandleKeyboardShortcuts();
        }

        private void SyncEconomyState()
        {
            FPSEconomyManager eco = FPSEconomyManager.Instance;
            bool ecoOpen = eco != null && eco.IsBuyMenuOpen;
            if (ecoOpen != _lastFrameBuyMenuOpen)
            {
                _lastFrameBuyMenuOpen = ecoOpen;
                if (ecoOpen && !_isOpen) OpenWheel();
                else if (!ecoOpen && _isOpen) CloseWheel();
            }
        }

        public void OpenWheel()
        {
            _isOpen = true;
            _lastFrameBuyMenuOpen = true;
            SetChildrenActive(true);
            _currentTier = BuyWheelTier.Categories;
            _hoveredIndex = -1;
            _lastHoveredPreviewId = -999;

            if (_cachedPlayerHealth == null) _cachedPlayerHealth = FindAnyObjectByType<PlayerHealth>();

            FPSEconomyManager eco = FPSEconomyManager.Instance;
            _targetCash = eco != null ? eco.CurrentCash : 800;
            _displayedCash = _targetCash;
            UpdateCashText(_targetCash);

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = true;
                rootCanvasGroup.interactable = true;
                _rootFadeTween.Stop();
                rootCanvasGroup.alpha = 0f;
                _rootFadeTween = Tween.Alpha(rootCanvasGroup, 1f, 0.14f, Ease.OutQuad, useUnscaledTime: true);
            }

            if (wheelContainer != null)
            {
                float dur = theme != null ? theme.wheelOpenDuration : 0.18f;
                _wheelScaleTween.Stop();
                _wheelRotTween.Stop();
                wheelContainer.localScale = new Vector3(0.82f, 0.82f, 1f);
                wheelContainer.localEulerAngles = new Vector3(0f, 0f, -18f);
                _wheelScaleTween = Tween.Scale(wheelContainer, Vector3.one, dur, Ease.OutCubic, useUnscaledTime: true);
                _wheelRotTween = Tween.LocalEulerAngles(wheelContainer, new Vector3(0f, 0f, -18f), Vector3.zero, dur, Ease.OutCubic, useUnscaledTime: true);
            }

            if (pulseRingImage != null)
            {
                Color c = pulseRingImage.color;
                c.a = 0f;
                pulseRingImage.color = c;
            }

            RebuildCurrentTier(playFanOut: true);
            UpdateQuickBuySummary();
            RefreshHubPreview(true);
            UIAudioPlayer.Instance?.PlayWheelTick(0);
        }

        public void CloseWheel()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _lastFrameBuyMenuOpen = false;
            _hoveredIndex = -1;

            StopAllTweens();
            UIAudioPlayer.Instance?.PlayBackCancel();

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
                _rootFadeTween = Tween.Alpha(rootCanvasGroup, 0f, 0.12f, Ease.OutQuad, useUnscaledTime: true)
                    .OnComplete(this, static self =>
                    {
                        if (!self._isOpen && self != null)
                        {
                            self.SetChildrenActive(false);
                        }
                    });
            }
            else
            {
                SetChildrenActive(false);
            }
        }

        public void SelectTier(BuyWheelTier tier)
        {
            if (!_isOpen || tier == _currentTier) return;
            _currentTier = tier;
            _hoveredIndex = -1;
            _lastHoveredPreviewId = -999;

            if (wheelContainer != null)
            {
                float dur = theme != null ? theme.wheelTierDuration : 0.16f;
                _wheelRotTween.Stop();
                wheelContainer.localEulerAngles = new Vector3(0f, 0f, 25f);
                _wheelRotTween = Tween.LocalEulerAngles(wheelContainer, new Vector3(0f, 0f, 25f), Vector3.zero, dur, Ease.OutCubic, useUnscaledTime: true);
            }

            RebuildCurrentTier(playFanOut: true);
            RefreshHubPreview(true);
            UIAudioPlayer.Instance?.PlayClickConfirm();
        }

        public void GoBackToCategories()
        {
            if (_currentTier == BuyWheelTier.Categories)
            {
                FPSEconomyManager.Instance?.CloseBuyMenu();
                return;
            }

            _currentTier = BuyWheelTier.Categories;
            _hoveredIndex = -1;
            _lastHoveredPreviewId = -999;

            if (wheelContainer != null)
            {
                float dur = theme != null ? theme.wheelTierDuration : 0.16f;
                _wheelRotTween.Stop();
                wheelContainer.localEulerAngles = new Vector3(0f, 0f, -22f);
                _wheelRotTween = Tween.LocalEulerAngles(wheelContainer, new Vector3(0f, 0f, -22f), Vector3.zero, dur, Ease.OutCubic, useUnscaledTime: true);
            }

            RebuildCurrentTier(playFanOut: true);
            RefreshHubPreview(true);
            UIAudioPlayer.Instance?.PlayBackCancel();
        }

        public void ExecuteSlot(int index)
        {
            if (!_isOpen || index < 0 || index >= _activeOptions.Count) return;

            WheelOption opt = _activeOptions[index];
            if (opt.IsLockedPlaceholder)
            {
                TriggerDeniedFeedback(index);
                return;
            }

            if (opt.IsCategory)
            {
                SelectTier(opt.TargetTier);
                return;
            }

            if (opt.IsOwned || opt.IsFull || !opt.CanPurchase)
            {
                TriggerDeniedFeedback(index);
                return;
            }

            bool ok = opt.ExecutePurchase != null && opt.ExecutePurchase();
            if (ok)
            {
                TriggerSuccessFeedback();
                RebuildCurrentTier(playFanOut: false);
                UpdateQuickBuySummary();
                RefreshHubPreview(false);
            }
            else
            {
                TriggerDeniedFeedback(index);
            }
        }

        public void ExecuteQuickBuy()
        {
            FPSEconomyManager eco = FPSEconomyManager.Instance;
            if (!_isOpen || eco == null) return;

            bool boughtAnything = false;

            if (_cachedPlayerHealth == null) _cachedPlayerHealth = FindAnyObjectByType<PlayerHealth>();
            if (_cachedPlayerHealth != null && (_cachedPlayerHealth.CurrentArmor < 100f || !_cachedPlayerHealth.HasHelmet))
            {
                boughtAnything |= eco.TryBuyFullKevlarAndHelmet();
            }
            if (!eco.HasDefuseKit)
            {
                boughtAnything |= eco.TryBuyDefuseKit();
            }

            FPSWeaponManager wm = FPSWeaponManager.Instance;
            if (wm != null)
            {
                if (wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Sniper && wm.SniperGun != null && !wm.SniperGun.IsAmmoFull())
                {
                    boughtAnything |= eco.TryBuyAWPAmmo();
                }
                else if (wm.RifleGun != null && !wm.RifleGun.IsAmmoFull())
                {
                    boughtAnything |= eco.TryBuySMGAmmo();
                }

                if (wm.SecondaryGun != null && !wm.SecondaryGun.IsAmmoFull())
                {
                    boughtAnything |= eco.TryBuyPistolAmmo();
                }
            }

            if (boughtAnything)
            {
                TriggerSuccessFeedback();
                RebuildCurrentTier(playFanOut: false);
                UpdateQuickBuySummary();
                RefreshHubPreview(false);
            }
            else
            {
                UIAudioPlayer.Instance?.PlayBuyDenied();
            }
        }

        private void HandlePointerAndFlick()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || wedgesRoot == null) return;

            // RMB = back 1 tier -> close wheel
            if (mouse.rightButton.wasPressedThisFrame)
            {
                GoBackToCategories();
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(wedgesRoot, screenPos, _eventCamera, out Vector2 localPt))
            {
                SetHoveredIndex(-1);
                return;
            }

            float radiusMax = Mathf.Min(wedgesRoot.rect.width, wedgesRoot.rect.height) * 0.5f;
            float dist = localPt.magnitude;

            // Deadzone tengah & terlalu jauh di luar wheel
            if (dist < radiusMax * DeadzoneRadiusRatio || dist > radiusMax * 1.18f)
            {
                SetHoveredIndex(-1);
                return;
            }

            // Atan2 konvensi jam 12 (+Y) searah jarum jam: [0, 360)
            float angleDeg = Mathf.Atan2(localPt.x, localPt.y) * Mathf.Rad2Deg;
            if (angleDeg < 0f) angleDeg += 360f;

            int detected = -1;
            for (int i = 0; i < _activeOptions.Count && i < wedgeSlots.Length; i++)
            {
                WedgeSlotUI slot = wedgeSlots[i];
                if (slot == null || slot.container == null || !slot.container.gameObject.activeSelf) continue;

                float start = NormalizeAngle360(slot.BaseStartDeg);
                float rel = NormalizeAngle360(angleDeg - start);
                if (rel <= slot.BaseSweepDeg)
                {
                    detected = i;
                    break;
                }
            }

            SetHoveredIndex(detected);

            if (mouse.leftButton.wasPressedThisFrame && detected >= 0)
            {
                ExecuteSlot(detected);
            }
        }

        private void HandleKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            int pressed = 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) pressed = 1;
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) pressed = 2;
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) pressed = 3;
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) pressed = 4;

            if (pressed > 0)
            {
                int idx = pressed - 1;
                if (idx >= 0 && idx < _activeOptions.Count)
                {
                    SetHoveredIndex(idx);
                    ExecuteSlot(idx);
                }
            }
            else if (kb.qKey.wasPressedThisFrame)
            {
                ExecuteQuickBuy();
            }
        }

        private void SetHoveredIndex(int newIdx)
        {
            if (newIdx == _hoveredIndex) return;
            _hoveredIndex = newIdx;

            for (int i = 0; i < _activeOptions.Count && i < wedgeSlots.Length; i++)
            {
                ApplyWedgeVisual(i, i == _hoveredIndex, instant: false);
            }

            if (newIdx >= 0)
            {
                UIAudioPlayer.Instance?.PlayWheelTick(newIdx);
            }

            RefreshHubPreview(false);
        }

        private void RebuildCurrentTier(bool playFanOut)
        {
            _activeOptions.Clear();
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            FPSEconomyManager eco = FPSEconomyManager.Instance;
            int cash = eco != null ? eco.CurrentCash : 0;
            bool hasKit = eco != null && eco.HasDefuseKit;
            if (_cachedPlayerHealth == null) _cachedPlayerHealth = FindAnyObjectByType<PlayerHealth>();
            float armor = _cachedPlayerHealth != null ? _cachedPlayerHealth.CurrentArmor : 0f;
            bool hasHelmet = _cachedPlayerHealth != null && _cachedPlayerHealth.HasHelmet;
            FPSWeaponManager wm = FPSWeaponManager.Instance;

            switch (_currentTier)
            {
                case BuyWheelTier.Categories:
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "1",
                        Title = "GEAR",
                        ShortPrice = "DEFENSE",
                        DetailStat = "Kevlar 65%  ·  Helm 70%  ·  Kit 5s",
                        Icon = cfg != null ? cfg.iconGear : null,
                        IsCategory = true,
                        TargetTier = BuyWheelTier.Gear,
                        CanPurchase = true,
                        StatusBadge = "TIER 1",
                        ItemId = 100
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "2",
                        Title = "PRIMARY",
                        ShortPrice = "RIFLE / AWP",
                        DetailStat = "SMG-K ($1,500)  ·  AWP ($4,750)",
                        Icon = cfg != null ? cfg.iconSMG : null,
                        IsCategory = true,
                        TargetTier = BuyWheelTier.Primary,
                        CanPurchase = true,
                        StatusBadge = "TIER 1",
                        ItemId = 101
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "3",
                        Title = "AMMO",
                        ShortPrice = "RESERVES",
                        DetailStat = "Pistol $100  ·  SMG $200  ·  AWP $300",
                        Icon = cfg != null ? cfg.iconAmmo : null,
                        IsCategory = true,
                        TargetTier = BuyWheelTier.Ammo,
                        CanPurchase = true,
                        StatusBadge = "TIER 1",
                        ItemId = 102
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "4",
                        Title = "UTILITY",
                        ShortPrice = "GRENADES",
                        DetailStat = "Frag Grenade ($300) · Max 1",
                        Icon = cfg != null ? cfg.iconGrenade : null,
                        IsCategory = true,
                        TargetTier = BuyWheelTier.Utility,
                        CanPurchase = true,
                        StatusBadge = "TIER 1",
                        ItemId = 103
                    });
                    break;

                case BuyWheelTier.Gear:
                {
                    bool vestFull = armor >= 100f;
                    bool fullGearOwned = vestFull && hasHelmet;
                    int comboCost = vestFull ? FPSEconomyManager.CostHelmet : (hasHelmet ? FPSEconomyManager.CostKevlarVest : FPSEconomyManager.CostFullKevlarHelmet);
                    string comboTitle = vestFull && !hasHelmet ? "HELMET" : "KEVLAR + HELM";

                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "1",
                        Title = "KEVLAR VEST",
                        ShortPrice = "$650",
                        DetailStat = "Body mitigation: 65% absorbed",
                        Icon = cfg != null ? cfg.iconKevlar : null,
                        Cost = FPSEconomyManager.CostKevlarVest,
                        IsOwned = vestFull,
                        CanPurchase = !vestFull && cash >= FPSEconomyManager.CostKevlarVest,
                        StatusBadge = vestFull ? "OWNED" : (cash >= FPSEconomyManager.CostKevlarVest ? "$650" : "NEED $" + (FPSEconomyManager.CostKevlarVest - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyKevlarVest(),
                        ItemId = 200
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "2",
                        Title = comboTitle,
                        ShortPrice = "$" + comboCost.ToString("N0"),
                        DetailStat = "65% body  ·  70% helmet mitigation",
                        Icon = cfg != null ? (vestFull && !hasHelmet ? cfg.iconHelmet : cfg.iconKevlarHelmet) : null,
                        Cost = comboCost,
                        IsOwned = fullGearOwned,
                        CanPurchase = !fullGearOwned && cash >= comboCost,
                        StatusBadge = fullGearOwned ? "OWNED" : (cash >= comboCost ? "$" + comboCost.ToString("N0") : "NEED $" + (comboCost - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyFullKevlarAndHelmet(),
                        ItemId = 201
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "3",
                        Title = "DEFUSE KIT",
                        ShortPrice = "$400",
                        DetailStat = "Cuts C4 defuse time: 10s -> 5s",
                        Icon = cfg != null ? cfg.iconDefuseKit : null,
                        Cost = FPSEconomyManager.CostDefuseKit,
                        IsOwned = hasKit,
                        CanPurchase = !hasKit && cash >= FPSEconomyManager.CostDefuseKit,
                        StatusBadge = hasKit ? "OWNED" : (cash >= FPSEconomyManager.CostDefuseKit ? "$400" : "NEED $" + (FPSEconomyManager.CostDefuseKit - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyDefuseKit(),
                        ItemId = 202
                    });
                    break;
                }

                case BuyWheelTier.Primary:
                {
                    bool holdingSmg = wm != null && wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Rifle;
                    bool holdingAwp = wm != null && wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Sniper;

                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "1",
                        Title = "SMG-K",
                        ShortPrice = "$1,500",
                        DetailStat = "Full-auto tactical SMG  ·  30 / 90",
                        Icon = cfg != null ? cfg.iconSMG : null,
                        Cost = FPSEconomyManager.CostSMGK,
                        IsOwned = holdingSmg,
                        CanPurchase = !holdingSmg && cash >= FPSEconomyManager.CostSMGK,
                        StatusBadge = holdingSmg ? "OWNED" : (cash >= FPSEconomyManager.CostSMGK ? "$1,500" : "NEED $" + (FPSEconomyManager.CostSMGK - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuySMGK(),
                        ItemId = 300
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "2",
                        Title = "AWP MAGNUM",
                        ShortPrice = "$4,750",
                        DetailStat = "1-shot bolt-action sniper  ·  5 / 30",
                        Icon = cfg != null ? cfg.iconAWP : null,
                        Cost = FPSEconomyManager.CostAWP,
                        IsOwned = holdingAwp,
                        CanPurchase = !holdingAwp && cash >= FPSEconomyManager.CostAWP,
                        StatusBadge = holdingAwp ? "OWNED" : (cash >= FPSEconomyManager.CostAWP ? "$4,750" : "NEED $" + (FPSEconomyManager.CostAWP - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyAWP(),
                        ItemId = 301
                    });
                    break;
                }

                case BuyWheelTier.Ammo:
                {
                    bool pistolFull = wm != null && wm.SecondaryGun != null && wm.SecondaryGun.IsAmmoFull();
                    bool smgFull = wm != null && wm.RifleGun != null && wm.RifleGun.IsAmmoFull();
                    bool awpFull = wm != null && wm.SniperGun != null && wm.SniperGun.IsAmmoFull();

                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "1",
                        Title = "PISTOL AMMO",
                        ShortPrice = "$100",
                        DetailStat = "Refill Pistol-A reserve (12 / 36)",
                        Icon = cfg != null ? cfg.iconPistol : null,
                        Cost = FPSEconomyManager.CostPistolAmmo,
                        IsFull = pistolFull,
                        CanPurchase = !pistolFull && cash >= FPSEconomyManager.CostPistolAmmo,
                        StatusBadge = pistolFull ? "FULL" : (cash >= FPSEconomyManager.CostPistolAmmo ? "$100" : "NEED $" + (FPSEconomyManager.CostPistolAmmo - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyPistolAmmo(),
                        ItemId = 400
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "2",
                        Title = "SMG AMMO",
                        ShortPrice = "$200",
                        DetailStat = "Refill SMG-K reserve (30 / 90)",
                        Icon = cfg != null ? cfg.iconAmmo : null,
                        Cost = FPSEconomyManager.CostSMGAmmo,
                        IsFull = smgFull,
                        CanPurchase = !smgFull && cash >= FPSEconomyManager.CostSMGAmmo,
                        StatusBadge = smgFull ? "FULL" : (cash >= FPSEconomyManager.CostSMGAmmo ? "$200" : "NEED $" + (FPSEconomyManager.CostSMGAmmo - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuySMGAmmo(),
                        ItemId = 401
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "3",
                        Title = "AWP AMMO",
                        ShortPrice = "$300",
                        DetailStat = "Refill AWP reserve (5 / 30)",
                        Icon = cfg != null ? cfg.iconAWP : null,
                        Cost = FPSEconomyManager.CostAWPAmmo,
                        IsFull = awpFull,
                        CanPurchase = !awpFull && cash >= FPSEconomyManager.CostAWPAmmo,
                        StatusBadge = awpFull ? "FULL" : (cash >= FPSEconomyManager.CostAWPAmmo ? "$300" : "NEED $" + (FPSEconomyManager.CostAWPAmmo - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyAWPAmmo(),
                        ItemId = 402
                    });
                    break;
                }

                case BuyWheelTier.Utility:
                {
                    int fragCount = wm != null ? wm.FragGrenades : 0;
                    bool hasFrag = fragCount >= 1;

                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "1",
                        Title = "FRAG GRENADE",
                        ShortPrice = "$300",
                        DetailStat = "High-explosive blast  ·  Max 1",
                        Icon = cfg != null ? cfg.iconGrenade : null,
                        Cost = FPSEconomyManager.CostFragGrenade,
                        IsOwned = hasFrag,
                        CanPurchase = !hasFrag && cash >= FPSEconomyManager.CostFragGrenade,
                        StatusBadge = hasFrag ? "OWNED" : (cash >= FPSEconomyManager.CostFragGrenade ? "$300" : "NEED $" + (FPSEconomyManager.CostFragGrenade - cash)),
                        ExecutePurchase = () => FPSEconomyManager.Instance != null && FPSEconomyManager.Instance.TryBuyFragGrenade(),
                        ItemId = 500
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "2",
                        Title = "SLOT LOCKED",
                        ShortPrice = "SOON",
                        DetailStat = "Reserved for future utility (Phase 6)",
                        Icon = cfg != null ? cfg.iconLock : null,
                        IsLockedPlaceholder = true,
                        StatusBadge = "LOCKED",
                        ItemId = 501
                    });
                    _activeOptions.Add(new WheelOption
                    {
                        KeyLabel = "3",
                        Title = "SLOT LOCKED",
                        ShortPrice = "SOON",
                        DetailStat = "Reserved for future utility (Phase 6)",
                        Icon = cfg != null ? cfg.iconLock : null,
                        IsLockedPlaceholder = true,
                        StatusBadge = "LOCKED",
                        ItemId = 502
                    });
                    break;
                }
            }

            LayoutWedgeGeometry(playFanOut);
            UpdateBreadcrumb();
        }

        private void LayoutWedgeGeometry(bool playFanOut)
        {
            int count = _activeOptions.Count;
            if (wedgeSlots == null || wedgesRoot == null) return;

            float radiusMax = Mathf.Min(wedgesRoot.rect.width, wedgesRoot.rect.height) * 0.5f;
            float contentRadius = radiusMax * ((InnerRatio + OuterRatio) * 0.5f);

            // Sudut awal terpusat di jam 12 (0°) untuk 4 & 3 wedges, dan Kiri/Kanan simetris untuk 2 wedges
            float sweep = count > 0 ? 360f / count : 90f;
            float firstStartDeg = count == 2 ? -180f : -sweep * 0.5f;

            for (int i = 0; i < wedgeSlots.Length; i++)
            {
                WedgeSlotUI slot = wedgeSlots[i];
                if (slot == null || slot.container == null) continue;

                bool active = i < count;
                slot.container.gameObject.SetActive(active);
                if (!active) continue;

                WheelOption opt = _activeOptions[i];
                float startDeg = firstStartDeg + i * sweep;
                slot.BaseStartDeg = startDeg;
                slot.BaseSweepDeg = sweep;

                float midRad = (startDeg + sweep * 0.5f) * Mathf.Deg2Rad;
                slot.BaseDir = new Vector2(Mathf.Sin(midRad), Mathf.Cos(midRad));

                if (slot.wedgeGraphic != null)
                {
                    slot.wedgeGraphic.Configure(InnerRatio, OuterRatio, startDeg, sweep, WedgeGapPx, count == 2 ? 72 : 48);
                    slot.wedgeGraphic.DrawOuterAccent = true;
                    slot.wedgeGraphic.AccentThicknessPx = 4f;
                }

                if (slot.contentAnchor != null)
                {
                    slot.contentAnchor.anchoredPosition = slot.BaseDir * contentRadius;
                }

                if (slot.iconImage != null)
                {
                    slot.iconImage.sprite = opt.Icon;
                    slot.iconImage.enabled = opt.Icon != null;
                }
                if (slot.keyText != null) slot.keyText.text = opt.KeyLabel;
                if (slot.titleText != null) slot.titleText.text = opt.Title;
                if (slot.priceText != null)
                {
                    slot.priceText.text = (opt.IsOwned || opt.IsFull) ? opt.StatusBadge : opt.ShortPrice;
                }

                ApplyWedgeVisual(i, i == _hoveredIndex, instant: !playFanOut);

                if (playFanOut)
                {
                    slot.OffsetTween.Stop();
                    slot.FadeTween.Stop();
                    slot.container.anchoredPosition = slot.BaseDir * -18f;
                    if (slot.canvasGroup != null) slot.canvasGroup.alpha = 0f;

                    float delay = i * 0.025f;
                    slot.OffsetTween = Tween.UIAnchoredPosition(slot.container, i == _hoveredIndex ? slot.BaseDir * (theme != null ? theme.wedgeHoverOffset : 10f) : Vector2.zero, 0.16f, Ease.OutCubic, startDelay: delay, useUnscaledTime: true);
                    if (slot.canvasGroup != null)
                    {
                        slot.FadeTween = Tween.Alpha(slot.canvasGroup, opt.IsLockedPlaceholder ? 0.52f : 1f, 0.14f, Ease.OutQuad, startDelay: delay, useUnscaledTime: true);
                    }
                }
                else
                {
                    slot.container.anchoredPosition = i == _hoveredIndex ? slot.BaseDir * (theme != null ? theme.wedgeHoverOffset : 10f) : Vector2.zero;
                    if (slot.canvasGroup != null) slot.canvasGroup.alpha = opt.IsLockedPlaceholder ? 0.52f : 1f;
                }
            }
        }

        private void ApplyWedgeVisual(int index, bool isHovered, bool instant)
        {
            if (index < 0 || index >= _activeOptions.Count || index >= wedgeSlots.Length) return;
            WedgeSlotUI slot = wedgeSlots[index];
            WheelOption opt = _activeOptions[index];
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;

            Color bgCol;
            Color accentCol;
            Color textCol;
            Color subCol;
            Color iconCol;

            if (cfg != null)
            {
                if (slot.FlashRed)
                {
                    bgCol = Color.Lerp(cfg.stateDanger, cfg.glassDark, 0.45f);
                    accentCol = cfg.stateDanger;
                    textCol = cfg.textPrimary;
                    subCol = cfg.stateDanger;
                    iconCol = cfg.stateDanger;
                }
                else if (opt.IsLockedPlaceholder)
                {
                    bgCol = cfg.glassButtonDisabled;
                    accentCol = new Color(cfg.borderSubtle.r, cfg.borderSubtle.g, cfg.borderSubtle.b, 0.12f);
                    textCol = cfg.textDisabled;
                    subCol = cfg.textDisabled;
                    iconCol = cfg.textDisabled;
                }
                else if (opt.IsOwned || opt.IsFull)
                {
                    bgCol = isHovered ? new Color32(22, 42, 34, 224) : new Color32(16, 30, 26, 196);
                    accentCol = isHovered ? cfg.stateSuccess : new Color(cfg.stateSuccess.r, cfg.stateSuccess.g, cfg.stateSuccess.b, 0.58f);
                    textCol = cfg.textPrimary;
                    subCol = cfg.stateSuccess;
                    iconCol = cfg.stateSuccess;
                }
                else if (!opt.IsCategory && !opt.CanPurchase)
                {
                    bgCol = isHovered ? new Color32(34, 20, 22, 214) : new Color32(18, 16, 20, 178);
                    accentCol = isHovered ? cfg.stateDanger : new Color(cfg.stateDanger.r, cfg.stateDanger.g, cfg.stateDanger.b, 0.35f);
                    textCol = cfg.textMuted;
                    subCol = cfg.stateDanger;
                    iconCol = cfg.textDisabled;
                }
                else if (isHovered)
                {
                    bgCol = Color.Lerp(cfg.accentAmber, cfg.glassElevated, 0.68f);
                    accentCol = cfg.accentAmber;
                    textCol = cfg.textPrimary;
                    subCol = cfg.accentAmber;
                    iconCol = cfg.accentAmber;
                }
                else
                {
                    bgCol = cfg.glassDark;
                    accentCol = new Color(cfg.borderSubtle.r, cfg.borderSubtle.g, cfg.borderSubtle.b, 0.25f);
                    textCol = cfg.textPrimary;
                    subCol = opt.IsCategory ? cfg.textMuted : cfg.stateSuccess;
                    iconCol = cfg.textPrimary;
                }
            }
            else
            {
                bgCol = isHovered ? new Color(0.26f, 0.22f, 0.14f, 0.9f) : new Color(0.06f, 0.07f, 0.09f, 0.78f);
                accentCol = isHovered ? new Color(0.96f, 0.65f, 0.14f, 1f) : new Color(1f, 1f, 1f, 0.2f);
                textCol = Color.white;
                subCol = accentCol;
                iconCol = Color.white;
            }

            if (slot.titleText != null) slot.titleText.color = textCol;
            if (slot.priceText != null) slot.priceText.color = subCol;
            if (slot.iconImage != null) slot.iconImage.color = iconCol;
            if (slot.keycapBg != null) slot.keycapBg.color = isHovered ? accentCol : (cfg != null ? cfg.glassElevated : Color.gray);
            if (slot.keyText != null) slot.keyText.color = isHovered && !opt.IsLockedPlaceholder && !slot.FlashRed ? new Color32(15, 18, 22, 255) : textCol;

            if (slot.wedgeGraphic != null)
            {
                slot.wedgeGraphic.AccentColor = accentCol;
                slot.wedgeGraphic.SetVerticesDirty();
                slot.ColorTween.Stop();
                if (instant) slot.wedgeGraphic.color = bgCol;
                else if (slot.wedgeGraphic.color != bgCol) slot.ColorTween = Tween.Color(slot.wedgeGraphic, bgCol, 0.11f, Ease.OutQuad, useUnscaledTime: true);
            }

            float hoverDist = isHovered && !opt.IsLockedPlaceholder ? (theme != null ? theme.wedgeHoverOffset : 10f) : 0f;
            if (!instant && slot.container != null)
            {
                slot.OffsetTween.Stop();
                Vector2 targetOffset = slot.BaseDir * hoverDist;
                if ((slot.container.anchoredPosition - targetOffset).sqrMagnitude > 0.01f)
                {
                    slot.OffsetTween = Tween.UIAnchoredPosition(slot.container, targetOffset, 0.13f, Ease.OutCubic, useUnscaledTime: true);
                }
            }
            slot.IsHoveredVisual = isHovered;
        }

        private void RefreshHubPreview(bool instant)
        {
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            int idx = (_hoveredIndex >= 0 && _hoveredIndex < _activeOptions.Count) ? _hoveredIndex : -1;
            int previewId = idx >= 0 ? _activeOptions[idx].ItemId : -1;

            if (!instant && previewId == _lastHoveredPreviewId && _currentTier == _lastHoveredPreviewTier && idx < 0) return;
            _lastHoveredPreviewId = previewId;
            _lastHoveredPreviewTier = _currentTier;

            if (hubPreviewGroup != null && !instant)
            {
                _hubCrossfadeTween.Stop();
                hubPreviewGroup.alpha = 0.55f;
                _hubCrossfadeTween = Tween.Alpha(hubPreviewGroup, 1f, 0.14f, Ease.OutQuad, useUnscaledTime: true);
            }

            if (idx >= 0)
            {
                WheelOption opt = _activeOptions[idx];
                if (hubIconImage != null)
                {
                    hubIconImage.sprite = opt.Icon;
                    hubIconImage.enabled = opt.Icon != null;
                    hubIconImage.color = opt.IsLockedPlaceholder ? (cfg != null ? cfg.textDisabled : Color.gray)
                        : (opt.IsOwned || opt.IsFull ? (cfg != null ? cfg.stateSuccess : Color.green)
                        : (cfg != null ? cfg.accentAmber : Color.yellow));
                }
                if (hubTitleText != null) hubTitleText.text = opt.Title;
                if (hubStatText != null) hubStatText.text = opt.DetailStat;
                if (hubPriceBadgeText != null)
                {
                    hubPriceBadgeText.text = opt.StatusBadge;
                    Color badgeTextCol = opt.IsOwned || opt.IsFull ? (cfg != null ? cfg.stateSuccess : Color.green)
                        : (opt.IsLockedPlaceholder ? (cfg != null ? cfg.textDisabled : Color.gray)
                        : (!opt.IsCategory && !opt.CanPurchase ? (cfg != null ? cfg.stateDanger : Color.red)
                        : (cfg != null ? cfg.accentAmber : Color.yellow)));
                    hubPriceBadgeText.color = badgeTextCol;
                }
                if (hubPriceBadgeBg != null)
                {
                    Color bg = opt.IsOwned || opt.IsFull ? new Color(0.24f, 0.86f, 0.52f, 0.18f)
                        : (opt.IsLockedPlaceholder ? new Color(1f, 1f, 1f, 0.06f)
                        : (!opt.IsCategory && !opt.CanPurchase ? new Color(1f, 0.30f, 0.31f, 0.18f)
                        : new Color(0.96f, 0.65f, 0.14f, 0.18f)));
                    hubPriceBadgeBg.color = bg;
                }
            }
            else
            {
                if (hubIconImage != null)
                {
                    Sprite tierIcon = _currentTier switch
                    {
                        BuyWheelTier.Primary => cfg != null ? cfg.iconSMG : null,
                        BuyWheelTier.Ammo => cfg != null ? cfg.iconAmmo : null,
                        BuyWheelTier.Utility => cfg != null ? cfg.iconGrenade : null,
                        _ => cfg != null ? cfg.iconGear : null
                    };
                    hubIconImage.sprite = tierIcon;
                    hubIconImage.enabled = tierIcon != null;
                    hubIconImage.color = cfg != null ? cfg.textMuted : Color.gray;
                }
                if (hubTitleText != null) hubTitleText.text = _currentTier == BuyWheelTier.Categories ? "BUY MENU" : _currentTier.ToString().ToUpper();
                if (hubStatText != null) hubStatText.text = _currentTier == BuyWheelTier.Categories ? "Flick mouse or press 1–4" : "Press 1–4 · RMB to return";
                if (hubPriceBadgeText != null)
                {
                    hubPriceBadgeText.text = _currentTier == BuyWheelTier.Categories ? "TACTICAL LOADOUT" : "RMB BACK";
                    hubPriceBadgeText.color = cfg != null ? cfg.textMuted : Color.gray;
                }
                if (hubPriceBadgeBg != null) hubPriceBadgeBg.color = new Color(1f, 1f, 1f, 0.06f);
            }
        }

        private void UpdateBreadcrumb()
        {
            if (breadcrumbText == null) return;
            breadcrumbText.text = _currentTier switch
            {
                BuyWheelTier.Gear => "BUY  //  GEAR",
                BuyWheelTier.Primary => "BUY  //  PRIMARY",
                BuyWheelTier.Ammo => "BUY  //  AMMO",
                BuyWheelTier.Utility => "BUY  //  UTILITY",
                _ => "PROJECT RETAKE  //  BUY"
            };

            if (footerHintText != null)
            {
                footerHintText.text = _currentTier == BuyWheelTier.Categories
                    ? "[1–4] CATEGORY   ·   [Q] QUICK BUY   ·   [B / ESC] CLOSE"
                    : "[1–4] PURCHASE   ·   [RMB / ESC] BACK   ·   [B] CLOSE";
            }
        }

        private void UpdateBuyTimerRing(FPSEconomyManager eco)
        {
            float rem = Mathf.Max(0f, eco.BuyTimeRemaining);
            float ratio = Mathf.Clamp01(rem / 20f);
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;

            Color ringCol;
            if (rem <= 5f) ringCol = cfg != null ? cfg.stateDanger : Color.red;
            else if (rem <= 8f) ringCol = cfg != null ? cfg.accentAmber : Color.yellow;
            else ringCol = cfg != null ? cfg.teamCT : Color.cyan;

            if (timerRingFill != null)
            {
                timerRingFill.SweepAngleDeg = ratio * 360f;
                timerRingFill.color = ringCol;
            }

            int sec = Mathf.CeilToInt(rem);
            if (sec != _lastBuyTimeSec && hubBuyTimeText != null)
            {
                _lastBuyTimeSec = sec;
                using var sb = ZString.CreateStringBuilder();
                sb.Append(sec);
                sb.Append('s');
                hubBuyTimeText.SetText(sb.AsSpan());
                hubBuyTimeText.color = ringCol;
            }
        }

        private void AnimateCashCounter(int newCash)
        {
            _cashRollTween.Stop();
            float dur = theme != null ? theme.cashRollDuration : 0.28f;
            float startVal = _displayedCash;
            _cashRollTween = Tween.Custom(this, startVal, (float)newCash, dur,
                static (self, val) =>
                {
                    self._displayedCash = val;
                    self.UpdateCashText(Mathf.RoundToInt(val));
                }, Ease.OutCubic, useUnscaledTime: true);
        }

        private void UpdateCashText(int cash)
        {
            if (hubCashText == null || cash == _lastDisplayedCashInt) return;
            _lastDisplayedCashInt = cash;
            using var sb = ZString.CreateStringBuilder();
            sb.Append('$');
            if (cash >= 1000)
            {
                sb.Append(cash / 1000);
                sb.Append(',');
                int rem = cash % 1000;
                if (rem < 100) sb.Append('0');
                if (rem < 10) sb.Append('0');
                sb.Append(rem);
            }
            else
            {
                sb.Append(cash);
            }
            hubCashText.SetText(sb.AsSpan());
        }

        private void UpdateQuickBuySummary()
        {
            if (quickBuyButton == null || quickBuyPriceText == null) return;
            FPSEconomyManager eco = FPSEconomyManager.Instance;
            if (eco == null) return;

            int estimate = 0;
            if (_cachedPlayerHealth == null) _cachedPlayerHealth = FindAnyObjectByType<PlayerHealth>();
            if (_cachedPlayerHealth != null)
            {
                if (_cachedPlayerHealth.CurrentArmor < 100f || !_cachedPlayerHealth.HasHelmet)
                {
                    estimate += _cachedPlayerHealth.CurrentArmor >= 100f
                        ? FPSEconomyManager.CostHelmet
                        : (_cachedPlayerHealth.HasHelmet ? FPSEconomyManager.CostKevlarVest : FPSEconomyManager.CostFullKevlarHelmet);
                }
            }
            if (!eco.HasDefuseKit) estimate += FPSEconomyManager.CostDefuseKit;

            FPSWeaponManager wm = FPSWeaponManager.Instance;
            if (wm != null)
            {
                if (wm.CurrentPrimaryType == FPSWeaponManager.PrimaryWeaponType.Sniper && wm.SniperGun != null && !wm.SniperGun.IsAmmoFull())
                    estimate += FPSEconomyManager.CostAWPAmmo;
                else if (wm.RifleGun != null && !wm.RifleGun.IsAmmoFull())
                    estimate += FPSEconomyManager.CostSMGAmmo;
                if (wm.SecondaryGun != null && !wm.SecondaryGun.IsAmmoFull())
                    estimate += FPSEconomyManager.CostPistolAmmo;
            }

            bool hasItems = estimate > 0;
            quickBuyButton.Interactable = hasItems && eco.CurrentCash >= 100;

            if (estimate != _lastQuickBuyCost)
            {
                _lastQuickBuyCost = estimate;
                if (!hasItems)
                {
                    quickBuyPriceText.text = "EQUIPPED";
                }
                else
                {
                    using var sb = ZString.CreateStringBuilder();
                    sb.Append('$');
                    sb.Append(estimate);
                    quickBuyPriceText.SetText(sb.AsSpan());
                }
            }
        }

        private void TriggerSuccessFeedback()
        {
            UIAudioPlayer.Instance?.PlayBuySuccess();
            if (pulseRingImage == null) return;

            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            Color amber = cfg != null ? cfg.accentAmber : new Color32(245, 166, 35, 255);
            amber.a = 0.85f;
            pulseRingImage.color = amber;
            pulseRingImage.rectTransform.localScale = new Vector3(0.84f, 0.84f, 1f);

            _pulseScaleTween.Stop();
            _pulseAlphaTween.Stop();
            _pulseScaleTween = Tween.Scale(pulseRingImage.rectTransform, new Vector3(1.28f, 1.28f, 1f), 0.34f, Ease.OutCubic, useUnscaledTime: true);
            _pulseAlphaTween = Tween.Alpha(pulseRingImage, 0f, 0.34f, Ease.OutQuad, useUnscaledTime: true);
        }

        private void TriggerDeniedFeedback(int index)
        {
            UIAudioPlayer.Instance?.PlayBuyDenied();
            if (index < 0 || index >= wedgeSlots.Length) return;

            WedgeSlotUI slot = wedgeSlots[index];
            if (slot == null || slot.container == null) return;

            slot.FlashRed = true;
            ApplyWedgeVisual(index, index == _hoveredIndex, instant: true);

            slot.ShakeTween.Stop();
            Vector2 basePos = index == _hoveredIndex ? slot.BaseDir * (theme != null ? theme.wedgeHoverOffset : 10f) : Vector2.zero;
            slot.container.anchoredPosition = basePos;
            slot.ShakeTween = Tween.ShakeLocalPosition(slot.container, new Vector3(9f, 9f, 0f), 0.24f, frequency: 24f, useUnscaledTime: true)
                .OnComplete(this, state =>
                {
                    if (index >= 0 && index < state.wedgeSlots.Length)
                    {
                        WedgeSlotUI s = state.wedgeSlots[index];
                        if (s != null)
                        {
                            s.FlashRed = false;
                            if (s.container != null)
                            {
                                s.container.anchoredPosition = index == state._hoveredIndex
                                    ? s.BaseDir * (state.theme != null ? state.theme.wedgeHoverOffset : 10f)
                                    : Vector2.zero;
                            }
                            state.ApplyWedgeVisual(index, index == state._hoveredIndex, instant: false);
                        }
                    }
                });
        }

        private void SetHiddenImmediate()
        {
            _isOpen = false;
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.alpha = 0f;
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }
            SetChildrenActive(false);
        }

        private void SetChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }

        private void StopAllTweens()
        {
            _rootFadeTween.Stop();
            _wheelScaleTween.Stop();
            _wheelRotTween.Stop();
            _pulseScaleTween.Stop();
            _pulseAlphaTween.Stop();
            _cashRollTween.Stop();
            _hubCrossfadeTween.Stop();

            if (wedgeSlots != null)
            {
                for (int i = 0; i < wedgeSlots.Length; i++)
                {
                    WedgeSlotUI s = wedgeSlots[i];
                    if (s == null) continue;
                    s.OffsetTween.Stop();
                    s.ColorTween.Stop();
                    s.FadeTween.Stop();
                    s.ShakeTween.Stop();
                    s.FlashRed = false;
                }
            }
        }

        private static float NormalizeAngle360(float deg)
        {
            deg %= 360f;
            if (deg < 0f) deg += 360f;
            return deg;
        }
    }
}
