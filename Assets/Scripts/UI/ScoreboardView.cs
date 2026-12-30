using System;
using System.Collections.Generic;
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
    /// Tab Scoreboard melayang ("Tactical Tuscan Glass", Hold TAB):
    /// - blocksRaycasts = false, interactable = false (tidak pernah mencuri klik gameplay).
    /// - Membaca bot aktif langsung dari TacticalRoundManager.ActiveBots (tanpa FindObjectsByType).
    /// - Tidak membocorkan HP musuh yang masih hidup (hanya ALIVE/DEAD, C4 carrier, DIFF, K/D).
    /// - Zero-GC formatting dengan ZString.
    /// </summary>
    [DisallowMultipleComponent]
    public class ScoreboardView : MonoBehaviour
    {
        [Serializable]
        public class BotRowUI
        {
            public GameObject root;
            public TextMeshProUGUI nameText;
            public TextMeshProUGUI statusText;
            public GameObject c4Badge;
            public TextMeshProUGUI killsText;
            public TextMeshProUGUI deathsText;
            public TextMeshProUGUI headshotsText;
            public TextMeshProUGUI diffText;
        }

        [Header("Core")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private CanvasGroup rootCanvasGroup;
        [SerializeField] private RectTransform panelRect;

        [Header("Header")]
        [SerializeField] private TextMeshProUGUI formatText;
        [SerializeField] private TextMeshProUGUI roundText;
        [SerializeField] private TextMeshProUGUI ctScoreText;
        [SerializeField] private TextMeshProUGUI tScoreText;
        [SerializeField] private UnityEngine.UI.Image[] ctPips;
        [SerializeField] private UnityEngine.UI.Image[] tPips;

        [Header("CT Row (Player)")]
        [SerializeField] private TextMeshProUGUI playerStatusText;
        [SerializeField] private GameObject helmBadge;
        [SerializeField] private GameObject kitBadge;
        [SerializeField] private TextMeshProUGUI playerKillsText;
        [SerializeField] private TextMeshProUGUI playerDeathsText;
        [SerializeField] private TextMeshProUGUI playerHeadshotsText;
        [SerializeField] private TextMeshProUGUI playerHpText;
        [SerializeField] private TextMeshProUGUI playerCashText;

        [Header("T Rows (2 Pre-Allocated Bot Rows)")]
        [SerializeField] private BotRowUI[] botRows;

        public bool IsShown => _isShown;
        private bool _isShown;
        private float _nextRefreshTime;
        private PlayerHealth _cachedPlayerHealth;
        private Tween _fadeTween;
        private Tween _scaleTween;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            // Pastikan tracker sudah hidup sebelum kill/death pertama
            var _ = MatchStatsTracker.Instance;
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }
        }

        private void OnEnable()
        {
            MatchStatsTracker.OnStatsChanged += HandleStatsChanged;
            GameStateCoordinator.OnGameStateChanged += HandleGameStateChanged;
            TacticalRoundManager.OnScoreUpdated += HandleScoreChanged;
        }

        private void OnDisable()
        {
            MatchStatsTracker.OnStatsChanged -= HandleStatsChanged;
            GameStateCoordinator.OnGameStateChanged -= HandleGameStateChanged;
            TacticalRoundManager.OnScoreUpdated -= HandleScoreChanged;
            StopTweens();
        }

        public void WireReferences(
            UIThemeConfig config,
            CanvasGroup rootCg,
            RectTransform panel,
            TextMeshProUGUI fmtTmp,
            TextMeshProUGUI roundTmp,
            TextMeshProUGUI ctScoreTmp,
            TextMeshProUGUI tScoreTmp,
            UnityEngine.UI.Image[] ctPipImgs,
            UnityEngine.UI.Image[] tPipImgs,
            TextMeshProUGUI pStatus,
            GameObject pHelm,
            GameObject pKit,
            TextMeshProUGUI pK,
            TextMeshProUGUI pD,
            TextMeshProUGUI pHs,
            TextMeshProUGUI pHp,
            TextMeshProUGUI pCash,
            BotRowUI[] rows)
        {
            theme = config;
            rootCanvasGroup = rootCg;
            panelRect = panel;
            formatText = fmtTmp;
            roundText = roundTmp;
            ctScoreText = ctScoreTmp;
            tScoreText = tScoreTmp;
            ctPips = ctPipImgs;
            tPips = tPipImgs;
            playerStatusText = pStatus;
            helmBadge = pHelm;
            kitBadge = pKit;
            playerKillsText = pK;
            playerDeathsText = pD;
            playerHeadshotsText = pHs;
            playerHpText = pHp;
            playerCashText = pCash;
            botRows = rows;
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }
        }

        private void HandleStatsChanged()
        {
            if (_isShown) RefreshAll();
        }

        private void HandleScoreChanged(int ct, int t)
        {
            if (_isShown) RefreshAll();
        }

        private void HandleGameStateChanged(GameState prev, GameState next)
        {
            bool allowed = next == GameState.FreezeTime ||
                           next == GameState.Active ||
                           next == GameState.RoundEnd ||
                           next == GameState.Dead ||
                           next == GameState.MatchOver;
            if (!allowed && _isShown)
            {
                Hide(true);
            }
        }

        private void Update()
        {
            FPSInputReader input = FPSInputReader.Instance;
            bool shouldShow = input != null && input.IsScoreboardHeld;

            if (shouldShow != _isShown)
            {
                if (shouldShow) Show();
                else Hide(false);
            }

            if (_isShown && Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + 0.12f;
                RefreshAll();
            }
        }

        public void Show()
        {
            _isShown = true;
            _nextRefreshTime = Time.unscaledTime + 0.12f;
            StopTweens();
            SetChildrenActive(true);
            RefreshAll();

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
                rootCanvasGroup.alpha = 0f;
                _fadeTween = Tween.Alpha(rootCanvasGroup, 1f, 0.09f, Ease.OutCubic, useUnscaledTime: true);
            }

            if (panelRect != null)
            {
                panelRect.localScale = new Vector3(0.97f, 0.97f, 1f);
                _scaleTween = Tween.Scale(panelRect, Vector3.one, 0.09f, Ease.OutCubic, useUnscaledTime: true);
            }
        }

        public void Hide(bool instant)
        {
            _isShown = false;
            StopTweens();

            if (instant || rootCanvasGroup == null)
            {
                if (rootCanvasGroup != null) rootCanvasGroup.alpha = 0f;
                if (panelRect != null) panelRect.localScale = Vector3.one;
                SetChildrenActive(false);
                return;
            }

            _fadeTween = Tween.Alpha(rootCanvasGroup, 0f, 0.08f, Ease.OutQuad, useUnscaledTime: true)
                .OnComplete(this, static self =>
                {
                    if (self != null && !self._isShown)
                    {
                        self.SetChildrenActive(false);
                    }
                });
        }

        private void RefreshAll()
        {
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            Color colCT = cfg != null ? cfg.teamCT : new Color32(95, 168, 255, 255);
            Color colT = cfg != null ? cfg.teamT : new Color32(232, 93, 74, 255);
            Color colSuccess = cfg != null ? cfg.stateSuccess : new Color32(61, 220, 132, 255);
            Color colDanger = cfg != null ? cfg.stateDanger : new Color32(255, 77, 79, 255);
            Color colMuted = cfg != null ? cfg.textMuted : new Color32(156, 166, 178, 255);
            Color pipOff = new Color(1f, 1f, 1f, 0.14f);

            TacticalRoundManager rm = TacticalRoundManager.Instance;
            int targetWins = rm != null ? rm.TargetRoundWins : 3;
            int currentRound = rm != null ? rm.CurrentRound : 1;
            int ctScore = rm != null ? rm.PlayerScore : 0;
            int tScore = rm != null ? rm.BotScore : 0;
            BotDifficulty diff = rm != null ? rm.CurrentBotDifficulty : BotDifficulty.Tactical;

            if (formatText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append("FIRST TO ");
                sb.Append(targetWins);
                sb.Append(" WINS");
                formatText.SetText(sb.AsSpan());
            }

            if (roundText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append("ROUND ");
                sb.Append(currentRound);
                roundText.SetText(sb.AsSpan());
            }

            if (ctScoreText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append(ctScore);
                ctScoreText.SetText(sb.AsSpan());
            }

            if (tScoreText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append(tScore);
                tScoreText.SetText(sb.AsSpan());
            }

            UpdatePips(ctPips, targetWins, ctScore, colCT, pipOff);
            UpdatePips(tPips, targetWins, tScore, colT, pipOff);

            // Player (CT) Row
            if (_cachedPlayerHealth == null) _cachedPlayerHealth = FindAnyObjectByType<PlayerHealth>();
            MatchStatsTracker stats = MatchStatsTracker.ExistingInstance ?? MatchStatsTracker.Instance;
            FPSEconomyManager eco = FPSEconomyManager.Instance;

            bool pAlive = _cachedPlayerHealth == null || !_cachedPlayerHealth.IsDead;
            int pHp = _cachedPlayerHealth != null ? Mathf.CeilToInt(_cachedPlayerHealth.CurrentHealth) : 100;
            bool pHelm = _cachedPlayerHealth != null && _cachedPlayerHealth.HasHelmet && _cachedPlayerHealth.CurrentArmor > 0f;
            bool pKit = eco != null && eco.HasDefuseKit;
            int pCash = eco != null ? eco.CurrentCash : 800;

            if (playerStatusText != null)
            {
                playerStatusText.text = pAlive ? "ALIVE" : "DEAD";
                playerStatusText.color = pAlive ? colSuccess : colDanger;
            }
            if (helmBadge != null) helmBadge.SetActive(pHelm);
            if (kitBadge != null) kitBadge.SetActive(pKit);

            SetIntText(playerKillsText, stats != null ? stats.PlayerKills : 0);
            SetIntText(playerDeathsText, stats != null ? stats.PlayerDeaths : 0);
            SetIntText(playerHeadshotsText, stats != null ? stats.PlayerHeadshots : 0);

            if (playerHpText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append(pAlive ? pHp : 0);
                playerHpText.SetText(sb.AsSpan());
                playerHpText.color = !pAlive ? colMuted : (pHp < 30 ? colDanger : (cfg != null ? cfg.textPrimary : Color.white));
            }

            if (playerCashText != null)
            {
                using var sb = ZString.CreateStringBuilder();
                sb.Append('$');
                sb.AppendFormat("{0:N0}", pCash);
                playerCashText.SetText(sb.AsSpan());
            }

            // Bot (T) Rows — never leak live enemy HP!
            if (botRows != null)
            {
                IReadOnlyList<EnemyHumanoidAI> activeBots = rm != null ? rm.ActiveBots : null;
                string diffLabel = diff switch
                {
                    BotDifficulty.Recruit => "RECRUIT",
                    BotDifficulty.Veteran => "VETERAN",
                    _ => "TACTICAL"
                };
                Color diffCol = diff switch
                {
                    BotDifficulty.Recruit => colSuccess,
                    BotDifficulty.Veteran => colT,
                    _ => colCT
                };

                for (int i = 0; i < botRows.Length; i++)
                {
                    BotRowUI row = botRows[i];
                    if (row == null) continue;

                    EnemyHumanoidAI bot = (activeBots != null && i < activeBots.Count) ? activeBots[i] : null;
                    if (bot != null)
                    {
                        if (row.root != null) row.root.SetActive(true);
                        int bk = 0, bd = 0;
                        string dName = i == 0 ? "BOT A  //  TERRORIST" : "BOT B  //  TERRORIST";
                        if (stats != null) stats.GetBotKD(bot, out dName, out bk, out bd);

                        if (row.nameText != null) row.nameText.text = dName;
                        bool alive = !bot.IsDead;
                        if (row.statusText != null)
                        {
                            row.statusText.text = alive ? "ALIVE" : "DEAD";
                            row.statusText.color = alive ? colSuccess : colMuted;
                        }
                        if (row.c4Badge != null) row.c4Badge.SetActive(alive && bot.HasC4);
                        SetIntText(row.killsText, bk);
                        SetIntText(row.deathsText, bd);
                        if (row.headshotsText != null) row.headshotsText.text = "—";
                        if (row.diffText != null)
                        {
                            row.diffText.text = diffLabel;
                            row.diffText.color = diffCol;
                        }
                    }
                    else if (stats != null && i < stats.BotCount)
                    {
                        if (row.root != null) row.root.SetActive(true);
                        MatchStatsTracker.BotStatsEntry entry = stats.GetBotEntry(i);
                        if (row.nameText != null) row.nameText.text = entry.DisplayName;
                        if (row.statusText != null)
                        {
                            row.statusText.text = "DEAD";
                            row.statusText.color = colMuted;
                        }
                        if (row.c4Badge != null) row.c4Badge.SetActive(false);
                        SetIntText(row.killsText, entry.Kills);
                        SetIntText(row.deathsText, entry.Deaths);
                        if (row.headshotsText != null) row.headshotsText.text = "—";
                        if (row.diffText != null)
                        {
                            row.diffText.text = diffLabel;
                            row.diffText.color = diffCol;
                        }
                    }
                    else
                    {
                        if (row.root != null) row.root.SetActive(true);
                        if (row.nameText != null) row.nameText.text = i == 0 ? "BOT A  //  TERRORIST" : "BOT B  //  TERRORIST";
                        if (row.statusText != null)
                        {
                            row.statusText.text = "STANDBY";
                            row.statusText.color = colMuted;
                        }
                        if (row.c4Badge != null) row.c4Badge.SetActive(false);
                        SetIntText(row.killsText, 0);
                        SetIntText(row.deathsText, 0);
                        if (row.headshotsText != null) row.headshotsText.text = "—";
                        if (row.diffText != null)
                        {
                            row.diffText.text = diffLabel;
                            row.diffText.color = diffCol;
                        }
                    }
                }
            }
        }

        private static void UpdatePips(UnityEngine.UI.Image[] pips, int targetWins, int score, Color activeCol, Color offCol)
        {
            if (pips == null) return;
            for (int i = 0; i < pips.Length; i++)
            {
                if (pips[i] == null) continue;
                bool visible = i < targetWins;
                pips[i].gameObject.SetActive(visible);
                if (visible)
                {
                    pips[i].color = i < score ? activeCol : offCol;
                }
            }
        }

        private static void SetIntText(TextMeshProUGUI tmp, int value)
        {
            if (tmp == null) return;
            using var sb = ZString.CreateStringBuilder();
            sb.Append(value);
            tmp.SetText(sb.AsSpan());
        }

        private void SetChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }

        private void StopTweens()
        {
            _fadeTween.Stop();
            _scaleTween.Stop();
        }
    }
}
