using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FPSFramework.Player;

namespace FPSFramework.Combat
{
    /// <summary>
    /// Tactical Voice Announcer System (Tingkat 1 & Tingkat 2):
    /// - Mengelola narasi taktis militer untuk Round Flow & Outcomes (Tingkat 1) dan Bomb C4 Operations (Tingkat 2).
    /// - Dilengkapi antrean pintar (Smart Priority Queue) agar suara tidak bertabrakan.
    /// - Dilengkapi efek radio headset squelch / click di awal dan akhir transmisi suara.
    /// </summary>
    public class FPSTacticalAnnouncer : MonoBehaviour
    {
        private static FPSTacticalAnnouncer _instance;
        public static FPSTacticalAnnouncer Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<FPSTacticalAnnouncer>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("FPSTacticalAnnouncer");
                        _instance = go.AddComponent<FPSTacticalAnnouncer>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureAnnouncerExists()
        {
            var _ = Instance;
        }

        [Header("Tingkat 1: Round Flow Audio Clips")]
        [SerializeField] private AudioClip roundOneClip;
        [SerializeField] private AudioClip roundTwoClip;
        [SerializeField] private AudioClip roundThreeClip;
        [SerializeField] private AudioClip roundFourClip;
        [SerializeField] private AudioClip roundFiveClip;
        [SerializeField] private AudioClip roundGenericClip;
        [SerializeField] private AudioClip matchPointClip;
        [SerializeField] private AudioClip finalRoundClip;
        [SerializeField] private AudioClip ctWinClip;
        [SerializeField] private AudioClip tWinClip;
        [SerializeField] private AudioClip matchVictoryClip;
        [SerializeField] private AudioClip matchDefeatClip;

        [Header("Tingkat 2: Bomb Operations Audio Clips")]
        [SerializeField] private AudioClip bombPlantedClip;
        [SerializeField] private AudioClip bombDefusedClip;
        [SerializeField] private AudioClip tenSecondsClip;
        [SerializeField] private AudioClip targetDestroyedClip;

        [Header("Tingkat 3: Combat Acclaims & Tactical Comms Audio Clips")]
        [SerializeField] private AudioClip headshotClip;
        [SerializeField] private AudioClip doubleKillClip;
        [SerializeField] private AudioClip aceClip;
        [SerializeField] private AudioClip knifeKillClip;
        [SerializeField] private AudioClip fragOutClip;
        [SerializeField] private AudioClip defusingBombClip;

        // Audio & State
        private AudioSource _audioSource;
        private static AudioClip _sharedRadioClickClip;
        private readonly Queue<AudioClip> _voiceQueue = new Queue<AudioClip>();
        private Coroutine _queueRoutine;
        private bool _tenSecondsTriggered = false;
        private bool _defuseVoiceTriggeredThisRound = false;
        private float _lastKillTime = -99f;
        private int _roundKills = 0;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f; // 2D Full Stereo Audio
            _audioSource.priority = 0;      // Prioritas Tertinggi di Sound Engine
            RuntimeAssetCatalog.AssignMixerGroup(_audioSource, RuntimeAssetCatalog.VoiceGroup);

            if (_sharedRadioClickClip == null) _sharedRadioClickClip = GenerateRadioClick();
            LoadAudioClips();
        }

        private void OnEnable()
        {
            TacticalRoundManager.OnRoundStateChanged += HandleRoundStateChanged;
            PlantedC4.OnAnyC4Planted += HandleC4Planted;
            PlantedC4.OnAnyC4Defused += HandleC4Defused;
            PlantedC4.OnAnyC4Exploded += HandleC4Exploded;
            PlantedC4.OnAnyDefuseStarted += HandleDefuseStarted;
            EnemyHumanoidAI.OnAnyEnemyEliminated += HandleEnemyEliminated;
            FPSWeaponManager.OnAnyGrenadeThrown += HandleGrenadeThrown;
        }

        private void OnDisable()
        {
            TacticalRoundManager.OnRoundStateChanged -= HandleRoundStateChanged;
            PlantedC4.OnAnyC4Planted -= HandleC4Planted;
            PlantedC4.OnAnyC4Defused -= HandleC4Defused;
            PlantedC4.OnAnyC4Exploded -= HandleC4Exploded;
            PlantedC4.OnAnyDefuseStarted -= HandleDefuseStarted;
            EnemyHumanoidAI.OnAnyEnemyEliminated -= HandleEnemyEliminated;
            FPSWeaponManager.OnAnyGrenadeThrown -= HandleGrenadeThrown;
            _queueRoutine = null;
        }

        public void ResetQueueAndState()
        {
            StopAllCoroutines();
            _voiceQueue.Clear();
            _queueRoutine = null;
            _tenSecondsTriggered = false;
            _defuseVoiceTriggeredThisRound = false;
            _roundKills = 0;
            _lastKillTime = -99f;
            if (_audioSource != null) _audioSource.Stop();
        }

        private void Update()
        {
            // Pause/resume audio announcer mengikuti Time.timeScale
            if (_audioSource != null)
            {
                if (Time.timeScale == 0f && _audioSource.isPlaying) _audioSource.Pause();
                else if (Time.timeScale > 0f) _audioSource.UnPause();
            }

            // Deteksi peringatan darurat: 10 detik tersisa sebelum ledakan C4
            if (PlantedC4.ActiveC4 != null && !_tenSecondsTriggered)
            {
                if (PlantedC4.ActiveC4.RemainingTime <= 10.0f && PlantedC4.ActiveC4.RemainingTime > 1.0f)
                {
                    _tenSecondsTriggered = true;
                    PlayVoice(tenSecondsClip);
                }
            }
        }

        private void LoadAudioClips()
        {
            RuntimeAssetCatalog cat = RuntimeAssetCatalog.Current;
            if (cat == null) return;

            if (roundOneClip == null) roundOneClip = cat.roundOneClip;
            if (roundTwoClip == null) roundTwoClip = cat.roundTwoClip;
            if (roundThreeClip == null) roundThreeClip = cat.roundThreeClip;
            if (roundFourClip == null) roundFourClip = cat.roundFourClip;
            if (roundFiveClip == null) roundFiveClip = cat.roundFiveClip;
            if (roundGenericClip == null) roundGenericClip = cat.roundGenericClip;
            if (matchPointClip == null) matchPointClip = cat.matchPointClip;
            if (finalRoundClip == null) finalRoundClip = cat.finalRoundClip;
            if (ctWinClip == null) ctWinClip = cat.ctWinClip;
            if (tWinClip == null) tWinClip = cat.tWinClip;
            if (matchVictoryClip == null) matchVictoryClip = cat.matchVictoryClip;
            if (matchDefeatClip == null) matchDefeatClip = cat.matchDefeatClip;

            if (bombPlantedClip == null) bombPlantedClip = cat.bombPlantedClip;
            if (bombDefusedClip == null) bombDefusedClip = cat.bombDefusedClip;
            if (tenSecondsClip == null) tenSecondsClip = cat.tenSecondsClip;
            if (targetDestroyedClip == null) targetDestroyedClip = cat.targetDestroyedClip;

            if (headshotClip == null) headshotClip = cat.announcerHeadshotClip;
            if (doubleKillClip == null) doubleKillClip = cat.doubleKillClip;
            if (aceClip == null) aceClip = cat.aceClip;
            if (knifeKillClip == null) knifeKillClip = cat.knifeKillClip;
            if (fragOutClip == null) fragOutClip = cat.fragOutClip;
            if (defusingBombClip == null) defusingBombClip = cat.defusingBombClip;
        }

        #region Event Handlers

        private void HandleRoundStateChanged(RoundState newState)
        {
            TacticalRoundManager rm = TacticalRoundManager.Instance;
            if (rm == null) return;

            if (newState == RoundState.FreezeTime)
            {
                ResetQueueAndState();
            }
            else if (newState == RoundState.RoundActive)
            {
                // Evaluasi Round Start
                AnnounceRoundStart(rm);
            }
            else if (newState == RoundState.RoundEnd)
            {
                // Evaluasi Round Winner
                AnnounceRoundWinner(rm);
            }
            else if (newState == RoundState.MatchOver)
            {
                // Evaluasi Match Winner
                AnnounceMatchOver(rm);
            }
        }

        private void AnnounceRoundStart(TacticalRoundManager rm)
        {
            int targetWins = rm.TargetRoundWins;
            bool isMatchPointCT = rm.PlayerScore == targetWins - 1;
            bool isMatchPointT = rm.BotScore == targetWins - 1;

            if (isMatchPointCT && isMatchPointT)
            {
                // Skor seri di ambang kemenangan (Final Round)
                PlayVoice(finalRoundClip);
            }
            else if (isMatchPointCT || isMatchPointT)
            {
                // Salah satu tim berada di Match Point
                PlayVoice(matchPointClip);
            }
            else
            {
                // Ronde reguler
                switch (rm.CurrentRound)
                {
                    case 1: PlayVoice(roundOneClip); break;
                    case 2: PlayVoice(roundTwoClip); break;
                    case 3: PlayVoice(roundThreeClip); break;
                    case 4: PlayVoice(roundFourClip); break;
                    case 5: PlayVoice(roundFiveClip); break;
                    default: PlayVoice(roundGenericClip); break;
                }
            }
        }

        private void AnnounceRoundWinner(TacticalRoundManager rm)
        {
            // Beri sedikit jeda 0.4 detik agar suara tembakan/ledakan terakhir selesai bergaung
            if (rm.DidPlayerWinLastRound)
            {
                PlayVoice(ctWinClip, 0.4f);
            }
            else
            {
                PlayVoice(tWinClip, 0.4f);
            }
        }

        private void AnnounceMatchOver(TacticalRoundManager rm)
        {
            bool playerWon = rm.PlayerScore >= rm.TargetRoundWins;
            if (playerWon)
            {
                PlayVoice(matchVictoryClip, 0.5f);
            }
            else
            {
                PlayVoice(matchDefeatClip, 0.5f);
            }
        }

        private void HandleC4Planted(PlantedC4 c4, string site)
        {
            _tenSecondsTriggered = false;
            PlayVoice(bombPlantedClip);
        }

        private void HandleC4Defused(PlantedC4 c4)
        {
            PlayVoice(bombDefusedClip);
        }

        private void HandleC4Exploded(PlantedC4 c4)
        {
            PlayVoice(targetDestroyedClip, 0.6f);
        }

        private void HandleEnemyEliminated(EnemyHumanoidAI enemy, KillCause cause, bool isHeadshot)
        {
            // Jangan hitung kematian akibat ledakan C4 sebagai kill/ace pemain
            if (cause == KillCause.C4) return;

            _roundKills++;

            if (cause == KillCause.Knife)
            {
                PlayVoice(knifeKillClip);
            }
            else if (isHeadshot)
            {
                PlayVoice(headshotClip);
            }

            // Multi-Kill Tracking (Double Kill dalam <= 4 detik)
            float timeSinceLastKill = Time.time - _lastKillTime;
            if (timeSinceLastKill <= 4.0f && _roundKills >= 2)
            {
                PlayVoice(doubleKillClip, 0.45f);
            }
            _lastKillTime = Time.time;

            // Ace Callout berdasarkan jumlah bot aktual di ronde ini
            int totalBots = TacticalRoundManager.Instance != null ? TacticalRoundManager.Instance.TotalBotsThisRound : 2;
            if (totalBots >= 2 && _roundKills == totalBots)
            {
                PlayVoice(aceClip, 1.0f);
            }
        }

        private void HandleGrenadeThrown()
        {
            PlayVoice(fragOutClip);
        }

        private void HandleDefuseStarted(PlantedC4 c4)
        {
            if (!_defuseVoiceTriggeredThisRound)
            {
                _defuseVoiceTriggeredThisRound = true;
                PlayVoice(defusingBombClip);
            }
        }

        #endregion

        #region Voice Playback & Smart Queue

        /// <summary>
        /// Memasukkan klip suara narator ke dalam antrean pintar dan memutarnya berurutan tanpa bertabrakan.
        /// </summary>
        public void PlayVoice(AudioClip clip, float delay = 0f)
        {
            if (clip == null) return;
            StartCoroutine(EnqueueWithDelay(clip, delay));
        }

        private IEnumerator EnqueueWithDelay(AudioClip clip, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            _voiceQueue.Enqueue(clip);

            if (_queueRoutine == null)
            {
                _queueRoutine = StartCoroutine(ProcessVoiceQueue());
            }
        }

        private IEnumerator ProcessVoiceQueue()
        {
            while (_voiceQueue.Count > 0)
            {
                AudioClip clip = _voiceQueue.Dequeue();
                if (clip != null && _audioSource != null)
                {
                    // 1. Radio Chirp / Click Awal Transmisi
                    if (_sharedRadioClickClip != null)
                    {
                        _audioSource.pitch = Random.Range(0.96f, 1.04f);
                        _audioSource.PlayOneShot(_sharedRadioClickClip, 0.4f);
                        yield return new WaitForSeconds(0.04f);
                    }

                    // 2. Mainkan Suara Announcer
                    _audioSource.pitch = 1.0f;
                    _audioSource.PlayOneShot(clip, 1.0f);

                    // Tunggu hingga klip suara selesai diputar
                    yield return new WaitForSeconds(clip.length + 0.08f);

                    // 3. Radio Chirp / Click Akhir Transmisi
                    if (_sharedRadioClickClip != null)
                    {
                        _audioSource.pitch = Random.Range(0.92f, 0.98f);
                        _audioSource.PlayOneShot(_sharedRadioClickClip, 0.35f);
                        yield return new WaitForSeconds(0.12f);
                    }
                }
            }

            _queueRoutine = null;
        }

        private static AudioClip GenerateRadioClick()
        {
            int sampleRate = 44100;
            int samples = Mathf.CeilToInt(sampleRate * 0.035f); // 35ms burst
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float burst = Mathf.Sin(2f * Mathf.PI * 1600f * (i / (float)sampleRate)) * (1f - t);
                float noise = (Random.value * 2f - 1f) * 0.18f * (1f - t);
                data[i] = (burst + noise) * 0.35f;
            }
            AudioClip clip = AudioClip.Create("RadioClick_Proc", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        #endregion
    }
}
