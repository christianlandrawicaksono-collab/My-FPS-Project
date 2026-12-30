using FPSFramework.Combat;
using UnityEngine;

namespace FPSFramework.UI
{
    /// <summary>
    /// Pemutar SFX khusus antarmuka uGUI yang otomatis di-route ke grup mixer "UI" pada MainAudioMixer.
    /// Menggunakan pitch variation tipis (±4%) agar hover/tick tidak terasa robotik, serta aman saat Time.timeScale = 0.
    /// </summary>
    public class UIAudioPlayer : MonoBehaviour
    {
        private static UIAudioPlayer _instance;
        public static UIAudioPlayer Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<UIAudioPlayer>();
                }
                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _instance = null;
        }

        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private AudioSource uiSource;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;

            if (theme == null) theme = UIThemeConfig.Current;

            if (uiSource == null)
            {
                uiSource = GetComponent<AudioSource>();
                if (uiSource == null)
                {
                    uiSource = gameObject.AddComponent<AudioSource>();
                }
            }

            uiSource.playOnAwake = false;
            uiSource.loop = false;
            uiSource.spatialBlend = 0f;
            RuntimeAssetCatalog.AssignMixerGroup(uiSource, RuntimeAssetCatalog.UIGroup);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public void SetTheme(UIThemeConfig config)
        {
            theme = config;
        }

        public void PlayHoverTick()
        {
            PlayClip(theme != null ? theme.sfxHoverTick : null, 0.32f, Random.Range(0.97f, 1.04f));
        }

        public void PlayClickConfirm()
        {
            PlayClip(theme != null ? theme.sfxClickConfirm : null, 0.58f, Random.Range(0.98f, 1.03f));
        }

        public void PlayBackCancel()
        {
            PlayClip(theme != null ? theme.sfxBackCancel : null, 0.48f, Random.Range(0.96f, 1.01f));
        }

        public void PlayBuySuccess()
        {
            PlayClip(theme != null ? theme.sfxBuySuccess : null, 0.72f, Random.Range(0.99f, 1.03f));
        }

        public void PlayBuyDenied()
        {
            PlayClip(theme != null ? theme.sfxBuyDenied : null, 0.62f, Random.Range(0.94f, 0.99f));
        }

        public void PlayWheelTick(int wedgeIndex)
        {
            float pitchStep = 0.95f + Mathf.Clamp(wedgeIndex, 0, 6) * 0.032f;
            PlayClip(theme != null ? theme.sfxWheelTick : null, 0.45f, pitchStep + Random.Range(-0.015f, 0.015f));
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || uiSource == null) return;
            // Re-assert mixer group if catalog initialized later
            if (uiSource.outputAudioMixerGroup == null)
            {
                RuntimeAssetCatalog.AssignMixerGroup(uiSource, RuntimeAssetCatalog.UIGroup);
            }
            uiSource.pitch = pitch;
            uiSource.PlayOneShot(clip, volume);
        }
    }
}
