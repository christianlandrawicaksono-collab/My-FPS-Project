using Cysharp.Text;
using FPSFramework.Combat;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace FPSFramework.UI
{
    /// <summary>
    /// Layar Main Menu uGUI bergaya "Tactical Tuscan Glass":
    /// - Panel kaca gelap di sisi kiri (~35% layar) agar 65% kanan menampilkan courtyard de_inferno golden-hour.
    /// - Tipografi Chakra Petch + aksen amber #F5A623 + sudut chamfer 45°.
    /// - Staggered entrance (45ms/item) dengan PrimeTween (unscaled time).
    /// - Terhubung ke FPSMenuManager (OpenMatchSetup, OpenSettings, OpenControls, QuitGame).
    /// </summary>
    public class TacticalMainMenuView : MonoBehaviour
    {
        [Header("Theme & Root")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private CanvasGroup rootCanvasGroup;
        [SerializeField] private RectTransform panelRect;
        [SerializeField] private UnityEngine.UI.Image ambientDot;

        [Header("Header Labels")]
        [SerializeField] private TextMeshProUGUI badgeText;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private TextMeshProUGUI footerText;

        [Header("Navigation Buttons (Staggered Entrance)")]
        [SerializeField] private TacticalButton playMatchButton;
        [SerializeField] private TacticalButton settingsButton;
        [SerializeField] private TacticalButton controlsButton;
        [SerializeField] private TacticalButton quitButton;
        [SerializeField] private RectTransform[] staggerTargets;

        private bool _isShown;
        private bool _listenersBound;
        private int _cachedTargetWins = -1;
        private BotDifficulty _cachedDifficulty = (BotDifficulty)(-1);
        private float[] _staggerBaseX;
        private CanvasGroup[] _staggerGroups;
        private Tween _panelTween;
        private Tween _fadeTween;
        private Tween _dotPulseTween;
        private Tween[] _staggerPosTweens;
        private Tween[] _staggerFadeTweens;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            CacheStaggerState();
            BindButtons();
        }

        private void OnEnable()
        {
            CacheStaggerState();
            BindButtons();
        }

        private void OnDestroy()
        {
            StopAllTweens();
            UnbindButtons();
        }

        private void CacheStaggerState()
        {
            if (staggerTargets == null || staggerTargets.Length == 0) return;
            if (_staggerBaseX != null && _staggerBaseX.Length == staggerTargets.Length) return;

            _staggerBaseX = new float[staggerTargets.Length];
            _staggerGroups = new CanvasGroup[staggerTargets.Length];
            _staggerPosTweens = new Tween[staggerTargets.Length];
            _staggerFadeTweens = new Tween[staggerTargets.Length];

            for (int i = 0; i < staggerTargets.Length; i++)
            {
                RectTransform rt = staggerTargets[i];
                if (rt == null) continue;
                _staggerBaseX[i] = rt.anchoredPosition.x;
                CanvasGroup cg = rt.GetComponent<CanvasGroup>();
                if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
                _staggerGroups[i] = cg;
            }
        }

        private void BindButtons()
        {
            if (_listenersBound) return;
            _listenersBound = true;

            if (playMatchButton != null) playMatchButton.onClick.AddListener(HandlePlayMatch);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleOpenSettings);
            if (controlsButton != null) controlsButton.onClick.AddListener(HandleOpenControls);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuit);
        }

        private void UnbindButtons()
        {
            if (!_listenersBound) return;
            _listenersBound = false;

            if (playMatchButton != null) playMatchButton.onClick.RemoveListener(HandlePlayMatch);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(HandleOpenSettings);
            if (controlsButton != null) controlsButton.onClick.RemoveListener(HandleOpenControls);
            if (quitButton != null) quitButton.onClick.RemoveListener(HandleQuit);
        }

        public void WireReferences(
            UIThemeConfig config,
            CanvasGroup rootGroup,
            RectTransform panel,
            UnityEngine.UI.Image dot,
            TextMeshProUGUI badge,
            TextMeshProUGUI title,
            TextMeshProUGUI subtitle,
            TextMeshProUGUI footer,
            TacticalButton playBtn,
            TacticalButton setBtn,
            TacticalButton ctrlBtn,
            TacticalButton quitBtn,
            RectTransform[] staggerList)
        {
            theme = config;
            rootCanvasGroup = rootGroup;
            panelRect = panel;
            ambientDot = dot;
            badgeText = badge;
            titleText = title;
            subtitleText = subtitle;
            footerText = footer;
            playMatchButton = playBtn;
            settingsButton = setBtn;
            controlsButton = ctrlBtn;
            quitButton = quitBtn;
            staggerTargets = staggerList;
            _staggerBaseX = null;
            CacheStaggerState();
            BindButtons();
        }

        private void Update()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool shouldShow = mm != null
                && mm.CurrentState == MenuState.MainMenu
                && !mm.IsTransitioningFlyIn;

            if (shouldShow != _isShown)
            {
                if (shouldShow) Show();
                else Hide(false);
            }

            if (shouldShow && mm != null)
            {
                RefreshSubtitleIfChanged(mm.SelectedTargetWins, mm.SelectedBotDifficulty);
            }
        }

        public void Show()
        {
            _isShown = true;
            SetChildrenActive(true);
            CacheStaggerState();

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = true;
                rootCanvasGroup.interactable = true;
                _fadeTween.Stop();
                rootCanvasGroup.alpha = 0f;
                _fadeTween = Tween.Alpha(rootCanvasGroup, 1f, 0.24f, Ease.OutCubic, useUnscaledTime: true);
            }

            if (panelRect != null)
            {
                _panelTween.Stop();
                panelRect.anchoredPosition = new Vector2(-42f, 0f);
                _panelTween = Tween.UIAnchoredPositionX(panelRect, 0f, 0.28f, Ease.OutCubic, useUnscaledTime: true);
            }

            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm != null)
            {
                RefreshSubtitleIfChanged(mm.SelectedTargetWins, mm.SelectedBotDifficulty);
            }

            PlayStaggeredEntrance();
            StartAmbientDotPulse();
        }

        public void Hide(bool instant)
        {
            _isShown = false;
            StopAllTweens();

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;

                if (instant)
                {
                    rootCanvasGroup.alpha = 0f;
                    SetChildrenActive(false);
                }
                else
                {
                    _fadeTween = Tween.Alpha(rootCanvasGroup, 0f, 0.14f, Ease.OutQuad, useUnscaledTime: true)
                        .OnComplete(this, static self =>
                        {
                            if (!self._isShown && self != null)
                            {
                                self.SetChildrenActive(false);
                            }
                        });
                }
            }
            else
            {
                SetChildrenActive(false);
            }
        }

        private void SetChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }

        private void PlayStaggeredEntrance()
        {
            if (staggerTargets == null || _staggerBaseX == null) return;
            float delayStep = theme != null ? theme.menuStaggerDelay : 0.045f;

            for (int i = 0; i < staggerTargets.Length; i++)
            {
                RectTransform rt = staggerTargets[i];
                CanvasGroup cg = _staggerGroups[i];
                if (rt == null || cg == null) continue;

                _staggerPosTweens[i].Stop();
                _staggerFadeTweens[i].Stop();

                Vector2 pos = rt.anchoredPosition;
                pos.x = _staggerBaseX[i] - 28f;
                rt.anchoredPosition = pos;
                cg.alpha = 0f;

                float delay = 0.05f + i * delayStep;
                _staggerPosTweens[i] = Tween.UIAnchoredPositionX(rt, _staggerBaseX[i], 0.26f, Ease.OutCubic, startDelay: delay, useUnscaledTime: true);
                _staggerFadeTweens[i] = Tween.Alpha(cg, 1f, 0.22f, Ease.OutQuad, startDelay: delay, useUnscaledTime: true);
            }
        }

        private void StartAmbientDotPulse()
        {
            if (ambientDot == null) return;
            _dotPulseTween.Stop();
            Color baseCol = theme != null ? theme.accentAmber : new Color32(245, 166, 35, 255);
            ambientDot.color = baseCol;
            _dotPulseTween = Tween.Alpha(ambientDot, 0.35f, 1.15f, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo, useUnscaledTime: true);
        }

        private void RefreshSubtitleIfChanged(int targetWins, BotDifficulty difficulty)
        {
            if (subtitleText == null) return;
            if (targetWins == _cachedTargetWins && difficulty == _cachedDifficulty) return;

            _cachedTargetWins = targetWins;
            _cachedDifficulty = difficulty;

            string formatDesc = targetWins switch
            {
                5 => "FIRST TO 5 WINS  ·  STANDARD",
                9 => "FIRST TO 9 WINS  ·  CHAMPIONSHIP",
                _ => "FIRST TO 3 WINS  ·  SHORT MATCH"
            };

            string diffBadge = difficulty switch
            {
                BotDifficulty.Recruit => "BOTS: RECRUIT",
                BotDifficulty.Veteran => "BOTS: VETERAN",
                _ => "BOTS: TACTICAL"
            };

            using var sb = ZString.CreateStringBuilder();
            sb.Append(formatDesc);
            sb.Append("  //  ");
            sb.Append(diffBadge);
            subtitleText.SetText(sb.AsSpan());
        }

        private void HandlePlayMatch() => FPSMenuManager.Instance?.OpenMatchSetup();
        private void HandleOpenSettings() => FPSMenuManager.Instance?.OpenSettings();
        private void HandleOpenControls() => FPSMenuManager.Instance?.OpenControls();
        private void HandleQuit() => FPSMenuManager.Instance?.QuitGame();

        private void StopAllTweens()
        {
            _panelTween.Stop();
            _fadeTween.Stop();
            _dotPulseTween.Stop();

            if (_staggerPosTweens != null)
            {
                for (int i = 0; i < _staggerPosTweens.Length; i++) _staggerPosTweens[i].Stop();
            }
            if (_staggerFadeTweens != null)
            {
                for (int i = 0; i < _staggerFadeTweens.Length; i++) _staggerFadeTweens[i].Stop();
            }
        }
    }
}
