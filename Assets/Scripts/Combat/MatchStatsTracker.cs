using System;
using System.Collections.Generic;
using FPSFramework.Player;
using UnityEngine;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Pelacak statistik pertandingan berbasis event (tanpa polling per-frame atau FindObjectsByType di Update).
    /// Melacak K/D/HS pemain serta K/D per bot lintas ronde, dan di-reset bersih saat RestartMatch().
    /// </summary>
    [DisallowMultipleComponent]
    public class MatchStatsTracker : MonoBehaviour
    {
        public struct BotStatsEntry
        {
            public string BotKey;
            public string DisplayName;
            public int Kills;
            public int Deaths;
            public bool IsAlive;
            public bool HasC4;
        }

        private struct MutableBotStats
        {
            public string BotKey;
            public string DisplayName;
            public int Kills;
            public int Deaths;
        }

        private static MatchStatsTracker _instance;
        private static bool _isQuitting;

        public static MatchStatsTracker ExistingInstance => _instance;

        public static MatchStatsTracker Instance
        {
            get
            {
                if (_isQuitting) return null;
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<MatchStatsTracker>();
                    if (_instance == null && Application.isPlaying)
                    {
                        GameObject go = new GameObject("MatchStatsTracker");
                        _instance = go.AddComponent<MatchStatsTracker>();
                    }
                }
                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _isQuitting = false;
            OnStatsChanged = null;
        }

        public static event Action OnStatsChanged;

        public int PlayerKills { get; private set; }
        public int PlayerDeaths { get; private set; }
        public int PlayerHeadshots { get; private set; }
        public int BotCount => _botStats.Count;

        private readonly List<MutableBotStats> _botStats = new List<MutableBotStats>(4);
        private bool _subscribed;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            EnsureSubscribed();
        }

        private void OnEnable()
        {
            EnsureSubscribed();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_instance == this) _instance = null;
        }

        private void EnsureSubscribed()
        {
            if (_subscribed) return;
            _subscribed = true;
            EnemyHumanoidAI.OnAnyEnemyEliminated += HandleEnemyEliminated;
            EnemyHumanoidAI.OnAnyBotEliminatedPlayer += HandleBotEliminatedPlayer;
            PlayerHealth.OnAnyPlayerDied += HandlePlayerDied;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EnemyHumanoidAI.OnAnyEnemyEliminated -= HandleEnemyEliminated;
            EnemyHumanoidAI.OnAnyBotEliminatedPlayer -= HandleBotEliminatedPlayer;
            PlayerHealth.OnAnyPlayerDied -= HandlePlayerDied;
        }

        public void ResetForNewMatch()
        {
            PlayerKills = 0;
            PlayerDeaths = 0;
            PlayerHeadshots = 0;
            _botStats.Clear();
            OnStatsChanged?.Invoke();
        }

        public BotStatsEntry GetBotEntry(int index)
        {
            if (index < 0 || index >= _botStats.Count)
            {
                return default;
            }

            MutableBotStats s = _botStats[index];
            return new BotStatsEntry
            {
                BotKey = s.BotKey,
                DisplayName = s.DisplayName,
                Kills = s.Kills,
                Deaths = s.Deaths
            };
        }

        public void GetBotKD(EnemyHumanoidAI bot, out string displayName, out int kills, out int deaths)
        {
            if (bot == null)
            {
                displayName = "T-BOT";
                kills = 0;
                deaths = 0;
                return;
            }

            string key = NormalizeBotKey(bot.gameObject.name, out displayName);
            int idx = FindBotIndex(key);
            if (idx >= 0)
            {
                kills = _botStats[idx].Kills;
                deaths = _botStats[idx].Deaths;
            }
            else
            {
                kills = 0;
                deaths = 0;
            }
        }

        private void HandleEnemyEliminated(EnemyHumanoidAI bot, KillCause cause, bool wasHeadshot)
        {
            PlayerKills++;
            if (wasHeadshot) PlayerHeadshots++;

            if (bot != null)
            {
                int idx = GetOrCreateBotIndex(bot.gameObject.name);
                MutableBotStats entry = _botStats[idx];
                entry.Deaths++;
                _botStats[idx] = entry;
            }

            OnStatsChanged?.Invoke();
        }

        private void HandleBotEliminatedPlayer(EnemyHumanoidAI killerBot)
        {
            if (killerBot == null) return;
            int idx = GetOrCreateBotIndex(killerBot.gameObject.name);
            MutableBotStats entry = _botStats[idx];
            entry.Kills++;
            _botStats[idx] = entry;
            OnStatsChanged?.Invoke();
        }

        private void HandlePlayerDied()
        {
            PlayerDeaths++;
            OnStatsChanged?.Invoke();
        }

        private int GetOrCreateBotIndex(string rawName)
        {
            string key = NormalizeBotKey(rawName, out string displayName);
            int existing = FindBotIndex(key);
            if (existing >= 0) return existing;

            _botStats.Add(new MutableBotStats
            {
                BotKey = key,
                DisplayName = displayName,
                Kills = 0,
                Deaths = 0
            });
            return _botStats.Count - 1;
        }

        private int FindBotIndex(string key)
        {
            for (int i = 0; i < _botStats.Count; i++)
            {
                if (string.Equals(_botStats[i].BotKey, key, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        public static string NormalizeBotKey(string rawName, out string displayName)
        {
            if (string.IsNullOrEmpty(rawName))
            {
                displayName = "T-BOT";
                return "bot_unknown";
            }

            if (rawName.IndexOf("Soldier_A", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawName.IndexOf("Bot_A", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                displayName = "BOT A  //  TERRORIST";
                return "bot_a";
            }

            if (rawName.IndexOf("Soldier_B", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawName.IndexOf("Bot_B", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                displayName = "BOT B  //  TERRORIST";
                return "bot_b";
            }

            displayName = rawName.Replace("_", " ").ToUpperInvariant();
            return rawName;
        }
    }
}
