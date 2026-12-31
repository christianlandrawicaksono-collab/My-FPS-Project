using Cysharp.Text;
using FPSFramework.Combat;
using FPSFramework.Player;
using TMPro;
using UnityEngine;

namespace FPSFramework.UI
{
    /// <summary>
    /// Pool uGUI zero-GC untuk Floating Damage Numbers (menggantikan OnGUI FPSTacticalHUD).
    /// - Mendukung toggle Settings_DamageNumbers (default ON).
    /// - Scale punch awal (1.35 -> 1.0), drift ke atas, dan fade-out halus.
    /// - Otomatis dibersihkan saat FreezeTime, MainMenu, atau Disable.
    /// </summary>
    [DisallowMultipleComponent]
    public class DamageNumbersPoolView : MonoBehaviour
    {
        private struct ActivePopup
        {
            public bool Active;
            public Vector3 WorldPos;
            public Vector3 Velocity;
            public float RemainingTime;
            public float MaxDuration;
            public bool IsHeadshot;
            public TextMeshProUGUI Label;
            public RectTransform Rect;
        }

        [Header("Pool & Styling")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private RectTransform layerRect;
        [SerializeField] private TextMeshProUGUI[] pooledLabels;
        [SerializeField] private bool enableDamageNumbers = true;
        [SerializeField] private float duration = 0.85f;
        [SerializeField] private float floatUpSpeed = 1.35f;
        [SerializeField] private Color bodyColor = new Color32(242, 239, 233, 255);
        [SerializeField] private Color headshotColor = new Color32(255, 77, 79, 255);

        public bool EnableDamageNumbers
        {
            get => enableDamageNumbers;
            set
            {
                enableDamageNumbers = value;
                if (!value) ClearAll();
            }
        }

        public int ActiveCount
        {
            get
            {
                int count = 0;
                if (_items == null) return 0;
                for (int i = 0; i < _items.Length; i++)
                {
                    if (_items[i].Active) count++;
                }
                return count;
            }
        }

        private ActivePopup[] _items;
        private Camera _cachedCam;
        private int _nextSlot;
        private bool _subscribed;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            if (layerRect == null) layerRect = transform as RectTransform;
            InitializePool();
        }

        private void OnEnable()
        {
            InitializePool();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ClearAll();
        }

        public void WireReferences(UIThemeConfig config, RectTransform layer, TextMeshProUGUI[] labels)
        {
            theme = config;
            layerRect = layer;
            pooledLabels = labels;
            _items = null;
            InitializePool();
        }

        private void InitializePool()
        {
            if (_items != null && _items.Length > 0) return;
            if (pooledLabels == null || pooledLabels.Length == 0) return;

            _items = new ActivePopup[pooledLabels.Length];
            for (int i = 0; i < pooledLabels.Length; i++)
            {
                TextMeshProUGUI lbl = pooledLabels[i];
                if (lbl == null) continue;
                lbl.raycastTarget = false;
                lbl.gameObject.SetActive(false);
                _items[i] = new ActivePopup
                {
                    Active = false,
                    Label = lbl,
                    Rect = lbl.rectTransform
                };
            }
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            FPSWeapon.OnAnyDamageDealt += HandleDamageDealt;
            TacticalRoundManager.OnRoundStateChanged += HandleRoundStateChanged;
            GameStateCoordinator.OnGameStateChanged += HandleGameStateChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            FPSWeapon.OnAnyDamageDealt -= HandleDamageDealt;
            TacticalRoundManager.OnRoundStateChanged -= HandleRoundStateChanged;
            GameStateCoordinator.OnGameStateChanged -= HandleGameStateChanged;
        }

        private void HandleRoundStateChanged(RoundState state)
        {
            if (state == RoundState.FreezeTime)
            {
                ClearAll();
            }
        }

        private void HandleGameStateChanged(GameState prev, GameState next)
        {
            if (next == GameState.MainMenu || next == GameState.Paused)
            {
                ClearAll();
            }
        }

        private void HandleDamageDealt(float damage, bool isHeadshot, Vector3 hitPoint)
        {
            if (!enableDamageNumbers || _items == null || _items.Length == 0) return;

            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm != null && !mm.IsCombatAllowed) return;

            if (_cachedCam == null) _cachedCam = Camera.main;

            // Find an inactive slot or overwrite oldest circular slot
            int slotIndex = -1;
            for (int i = 0; i < _items.Length; i++)
            {
                int idx = (_nextSlot + i) % _items.Length;
                if (!_items[idx].Active && _items[idx].Label != null)
                {
                    slotIndex = idx;
                    break;
                }
            }
            if (slotIndex < 0) slotIndex = _nextSlot % _items.Length;
            _nextSlot = (slotIndex + 1) % _items.Length;

            ref ActivePopup p = ref _items[slotIndex];
            if (p.Label == null) return;

            Vector3 scatter = Random.insideUnitSphere * 0.12f;
            scatter.y = Mathf.Abs(scatter.y);
            Vector3 right = _cachedCam != null ? _cachedCam.transform.right : Vector3.right;

            p.Active = true;
            p.WorldPos = hitPoint + Vector3.up * 0.22f + scatter;
            p.Velocity = Vector3.up * floatUpSpeed + right * Random.Range(-0.28f, 0.28f);
            p.MaxDuration = Mathf.Max(0.25f, duration);
            p.RemainingTime = p.MaxDuration;
            p.IsHeadshot = isHeadshot;

            int roundedDmg = Mathf.Max(0, Mathf.RoundToInt(damage));
            using (var sb = ZString.CreateStringBuilder(true))
            {
                if (isHeadshot)
                {
                    sb.Append("CRIT ");
                    sb.Append(roundedDmg);
                }
                else
                {
                    sb.Append('-');
                    sb.Append(roundedDmg);
                }
                p.Label.SetText(sb.AsSpan());
            }

            p.Label.fontSize = isHeadshot ? 26f : 21f;
            p.Label.color = isHeadshot ? headshotColor : bodyColor;
            p.Rect.localScale = Vector3.one * (isHeadshot ? 1.38f : 1.24f);
            p.Label.gameObject.SetActive(true);
            PositionPopup(ref p);
        }

        private void LateUpdate()
        {
            if (_items == null || layerRect == null) return;
            if (_cachedCam == null) _cachedCam = Camera.main;
            if (_cachedCam == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = 0; i < _items.Length; i++)
            {
                if (!_items[i].Active) continue;

                ref ActivePopup p = ref _items[i];
                p.RemainingTime -= dt;
                if (p.RemainingTime <= 0f)
                {
                    p.Active = false;
                    if (p.Label != null) p.Label.gameObject.SetActive(false);
                    continue;
                }

                p.WorldPos += p.Velocity * dt;
                p.Velocity = Vector3.Lerp(p.Velocity, Vector3.up * 0.35f, 1f - Mathf.Exp(-3.5f * dt));

                float progress = 1f - (p.RemainingTime / p.MaxDuration);
                float alpha = p.RemainingTime < 0.28f ? Mathf.Clamp01(p.RemainingTime / 0.28f) : 1f;
                Color c = p.IsHeadshot ? headshotColor : bodyColor;
                c.a = alpha;
                p.Label.color = c;

                if (progress < 0.20f)
                {
                    float startScale = p.IsHeadshot ? 1.38f : 1.24f;
                    float sc = Mathf.Lerp(startScale, 1.0f, progress / 0.20f);
                    p.Rect.localScale = new Vector3(sc, sc, 1f);
                }
                else
                {
                    p.Rect.localScale = Vector3.one;
                }

                PositionPopup(ref p);
            }
        }

        private void PositionPopup(ref ActivePopup p)
        {
            if (_cachedCam == null || layerRect == null || p.Rect == null) return;

            Vector3 screenPos = _cachedCam.WorldToScreenPoint(p.WorldPos);
            if (screenPos.z <= 0.35f)
            {
                p.Label.enabled = false;
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layerRect, new Vector2(screenPos.x, screenPos.y), null, out Vector2 localPt))
            {
                p.Label.enabled = true;
                p.Rect.anchoredPosition = localPt;
            }
        }

        public void ClearAll()
        {
            if (_items == null) return;
            for (int i = 0; i < _items.Length; i++)
            {
                _items[i].Active = false;
                if (_items[i].Label != null)
                {
                    _items[i].Label.gameObject.SetActive(false);
                }
            }
        }
    }
}
