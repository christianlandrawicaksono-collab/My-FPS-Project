using Cysharp.Text;
using FPSFramework.Combat;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace FPSFramework.UI
{
    /// <summary>
    /// Layar Pause Menu ("Tactical Tuscan Glass"):
    /// - Menampilkan badge live ROUND X // CT X - X T (ZString zero-GC).
    /// - 6 tombol TacticalButton dengan stagger entrance 30ms/item (useUnscaledTime: true).
    /// </summary>
    [DisallowMultipleComponent]
    public class PauseMenuView : MonoBehaviour
    {
        [Header("Core")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private TacticalModalFrame modalFrame;

        [Header("Live Match Badge")]
        [SerializeField] private TextMeshProUGUI roundText;
        [SerializeField] private TextMeshProUGUI ctScoreText;
        [SerializeField] private TextMeshProUGUI tScoreText;

        [Header("Buttons (Stagger Order)")]
        [SerializeField] private TacticalButton resumeButton;
        [SerializeField] private TacticalButton restartButton;
        [SerializeField] private TacticalButton settingsButton;
        [SerializeField] private TacticalButton controlsButton;
        [SerializeField] private TacticalButton mainMenuButton;
        [SerializeField] private TacticalButton quitButton;
        [SerializeField] private RectTransform[] staggerTargets;

        private bool _isShown;
        private bool _bound;
        private int _cachedRound = -1;
        private int _cachedCT = -1;
        private int _cachedT = -1;
        private float[] _baseX;
        private CanvasGroup[] _groups;
        private Tween[] _posTweens;
        private Tween[] _fadeTweens;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            CacheStagger();
            BindEvents();
        }

        private void OnEnable()
        {
            CacheStagger();
            BindEvents();
        }

        private void OnDestroy()
        {
            StopStaggerTweens();
            UnbindEvents();
        }

        public void WireReferences(
            UIThemeConfig config,
            TacticalModalFrame frame,
            TextMeshProUGUI roundTmp,
            TextMeshProUGUI ctTmp,
            TextMeshProUGUI tTmp,
            TacticalButton resumeBtn,
            TacticalButton restartBtn,
            TacticalButton settingsBtn,
            TacticalButton controlsBtn,
            TacticalButton mainMenuBtn,
            TacticalButton quitBtn,
            RectTransform[] staggerList)
        {
            theme = config;
            modalFrame = frame;
            roundText = roundTmp;
            ctScoreText = ctTmp;
            tScoreText = tTmp;
            resumeButton = resumeBtn;
            restartButton = restartBtn;
            settingsButton = settingsBtn;
            controlsButton = controlsBtn;
            mainMenuButton = mainMenuBtn;
            quitButton = quitBtn;
            staggerTargets = staggerList;
            _baseX = null;
            CacheStagger();
            _bound = false;
            BindEvents();
        }

        private void CacheStagger()
        {
            if (staggerTargets == null || staggerTargets.Length == 0) return;
            if (_baseX != null && _baseX.Length == staggerTargets.Length) return;

            _baseX = new float[staggerTargets.Length];
            _groups = new CanvasGroup[staggerTargets.Length];
            _posTweens = new Tween[staggerTargets.Length];
            _fadeTweens = new Tween[staggerTargets.Length];

            for (int i = 0; i < staggerTargets.Length; i++)
            {
                RectTransform rt = staggerTargets[i];
                if (rt == null) continue;
                _baseX[i] = rt.anchoredPosition.x;
                CanvasGroup cg = rt.GetComponent<CanvasGroup>();
                if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
                _groups[i] = cg;
            }
        }

        private void BindEvents()
        {
            if (_bound) return;
            _bound = true;

            if (modalFrame != null) modalFrame.OnCloseRequested += HandleResume;
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResume);
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettings);
            if (controlsButton != null) controlsButton.onClick.AddListener(HandleControls);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenu);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuit);
        }

        private void UnbindEvents()
        {
            if (!_bound) return;
            _bound = false;

            if (modalFrame != null) modalFrame.OnCloseRequested -= HandleResume;
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResume);
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestart);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(HandleSettings);
            if (controlsButton != null) controlsButton.onClick.RemoveListener(HandleControls);
            if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(HandleMainMenu);
            if (quitButton != null) quitButton.onClick.RemoveListener(HandleQuit);
        }

        private void Update()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool shouldShow = mm != null && mm.CurrentState == MenuState.Paused && !mm.IsTransitioningFlyIn;

            if (shouldShow != _isShown)
            {
                _isShown = shouldShow;
                if (shouldShow)
                {
                    RefreshScoreBadge(true);
                    modalFrame?.Show(false);
                    PlayStagger();
                }
                else
                {
                    StopStaggerTweens();
                    modalFrame?.Hide(false);
                }
            }

            if (shouldShow)
            {
                RefreshScoreBadge(false);
            }
        }

        private void RefreshScoreBadge(bool force)
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            int round = rm != null ? rm.CurrentRound : 1;
            int ct = rm != null ? rm.PlayerScore : 0;
            int t = rm != null ? rm.BotScore : 0;

            if (!force && round == _cachedRound && ct == _cachedCT && t == _cachedT) return;
            _cachedRound = round;
            _cachedCT = ct;
            _cachedT = t;

            if (roundText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append("ROUND ");
                sb.Append(round);
                roundText.SetText(sb.AsSpan());
            }

            if (ctScoreText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append("CT  ");
                sb.Append(ct);
                ctScoreText.SetText(sb.AsSpan());
            }

            if (tScoreText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append(t);
                sb.Append("  T");
                tScoreText.SetText(sb.AsSpan());
            }
        }

        private void PlayStagger()
        {
            CacheStagger();
            if (staggerTargets == null || _baseX == null) return;

            for (int i = 0; i < staggerTargets.Length; i++)
            {
                RectTransform rt = staggerTargets[i];
                CanvasGroup cg = _groups[i];
                if (rt == null || cg == null) continue;

                _posTweens[i].Stop();
                _fadeTweens[i].Stop();

                Vector2 pos = rt.anchoredPosition;
                pos.x = _baseX[i] - 18f;
                rt.anchoredPosition = pos;
                cg.alpha = 0f;

                float delay = 0.03f + i * 0.03f;
                _posTweens[i] = Tween.UIAnchoredPositionX(rt, _baseX[i], 0.20f, Ease.OutCubic, startDelay: delay, useUnscaledTime: true);
                _fadeTweens[i] = Tween.Alpha(cg, 1f, 0.16f, Ease.OutQuad, startDelay: delay, useUnscaledTime: true);
            }
        }

        private void StopStaggerTweens()
        {
            if (_posTweens != null)
            {
                for (int i = 0; i < _posTweens.Length; i++) _posTweens[i].Stop();
            }
            if (_fadeTweens != null)
            {
                for (int i = 0; i < _fadeTweens.Length; i++) _fadeTweens[i].Stop();
            }
        }

        private void HandleResume() => FPSMenuManager.Instance?.ResumeMatch();
        private void HandleRestart() => FPSMenuManager.Instance?.RestartMatch();
        private void HandleSettings() => FPSMenuManager.Instance?.OpenSettings();
        private void HandleControls() => FPSMenuManager.Instance?.OpenControls();
        private void HandleMainMenu() => FPSMenuManager.Instance?.ReturnToMainMenu();
        private void HandleQuit() => FPSMenuManager.Instance?.QuitGame();
    }
}
