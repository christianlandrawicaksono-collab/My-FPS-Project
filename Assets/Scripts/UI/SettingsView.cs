using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Layar Settings uGUI 2-kolom ("Tactical Tuscan Glass"):
    /// - Kiri: Mouse Sensitivity, Invert Y, FOV, Crosshair Color Swatches + Live Reticle Preview.
    /// - Kanan: 4 Slider MainAudioMixer (Master, SFX, Voice/Announcer, UI SFX) dengan live audible preview.
    /// - Draft vs Save: BACK/ESC membatalkan perubahan & memulihkan volume tersimpan.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettingsView : MonoBehaviour
    {
        [Serializable]
        public class CrosshairSwatchSlot
        {
            public UnityEngine.UI.Button button;
            public UnityEngine.UI.Image swatchFill;
            public UnityEngine.UI.Image selectionBorder;
        }

        [Header("Core")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private TacticalModalFrame modalFrame;

        [Header("Left Column — Input & Optics")]
        [SerializeField] private TacticalSlider sensitivitySlider;
        [SerializeField] private TacticalToggle invertYToggle;
        [SerializeField] private TacticalSlider fovSlider;
        [SerializeField] private CrosshairSwatchSlot[] crosshairSwatches;
        [SerializeField] private TextMeshProUGUI crosshairColorNameText;
        [SerializeField] private UnityEngine.UI.Image[] previewCrosshairLines;
        [SerializeField] private UnityEngine.UI.Image[] previewCrosshairOutlines;
        [SerializeField] private UnityEngine.UI.Image previewCenterDotOutline;
        [SerializeField] private UnityEngine.UI.Image previewCenterDotFill;
        [SerializeField] private TacticalToggle crosshairDotToggle;
        [SerializeField] private TacticalToggle crosshairOutlineToggle;
        [SerializeField] private TacticalToggle damageNumbersToggle;

        [Header("Right Column — Audio Mixer (4 Groups)")]
        [SerializeField] private TacticalSlider masterVolumeSlider;
        [SerializeField] private TacticalSlider sfxVolumeSlider;
        [SerializeField] private TacticalSlider voiceVolumeSlider;
        [SerializeField] private TacticalSlider uiVolumeSlider;

        [Header("Footer Buttons")]
        [SerializeField] private TacticalButton resetButton;
        [SerializeField] private TacticalButton backButton;
        [SerializeField] private TacticalButton saveButton;

        private bool _isShown;
        private bool _bound;
        private UnityEngine.Events.UnityAction[] _swatchActions;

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
            TacticalSlider sens,
            TacticalToggle invertY,
            TacticalSlider fov,
            CrosshairSwatchSlot[] swatches,
            TextMeshProUGUI chName,
            UnityEngine.UI.Image[] chLines,
            TacticalSlider masterVol,
            TacticalSlider sfxVol,
            TacticalSlider voiceVol,
            TacticalSlider uiVol,
            TacticalButton resetBtn,
            TacticalButton backBtn,
            TacticalButton saveBtn)
        {
            theme = config;
            modalFrame = frame;
            sensitivitySlider = sens;
            invertYToggle = invertY;
            fovSlider = fov;
            crosshairSwatches = swatches;
            crosshairColorNameText = chName;
            previewCrosshairLines = chLines;
            masterVolumeSlider = masterVol;
            sfxVolumeSlider = sfxVol;
            voiceVolumeSlider = voiceVol;
            uiVolumeSlider = uiVol;
            resetButton = resetBtn;
            backButton = backBtn;
            saveButton = saveBtn;
            _bound = false;
            BindEvents();
        }

        public void WireGameplayReticleExtras(
            UnityEngine.UI.Image[] outlineLines,
            UnityEngine.UI.Image dotOutline,
            UnityEngine.UI.Image dotFill,
            TacticalToggle chDotToggle,
            TacticalToggle chOutlineToggle,
            TacticalToggle dmgNumToggle)
        {
            previewCrosshairOutlines = outlineLines;
            previewCenterDotOutline = dotOutline;
            previewCenterDotFill = dotFill;
            crosshairDotToggle = chDotToggle;
            crosshairOutlineToggle = chOutlineToggle;
            damageNumbersToggle = dmgNumToggle;
            _bound = false;
            BindEvents();
        }

        private void BindEvents()
        {
            if (_bound) return;
            _bound = true;

            if (modalFrame != null) modalFrame.OnCloseRequested += HandleBack;

            if (sensitivitySlider != null) sensitivitySlider.onValueChanged += HandleSensitivityChanged;
            if (invertYToggle != null) invertYToggle.onValueChanged += HandleInvertYChanged;
            if (fovSlider != null) fovSlider.onValueChanged += HandleFovChanged;
            if (crosshairDotToggle != null) crosshairDotToggle.onValueChanged += HandleCrosshairDotChanged;
            if (crosshairOutlineToggle != null) crosshairOutlineToggle.onValueChanged += HandleCrosshairOutlineChanged;
            if (damageNumbersToggle != null) damageNumbersToggle.onValueChanged += HandleDamageNumbersChanged;

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.onValueChanged += HandleMasterChanged;
                masterVolumeSlider.onPointerReleased += HandleAudioSliderReleased;
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.onValueChanged += HandleSfxChanged;
                sfxVolumeSlider.onPointerReleased += HandleAudioSliderReleased;
            }
            if (voiceVolumeSlider != null)
            {
                voiceVolumeSlider.onValueChanged += HandleVoiceChanged;
                voiceVolumeSlider.onPointerReleased += HandleAudioSliderReleased;
            }
            if (uiVolumeSlider != null)
            {
                uiVolumeSlider.onValueChanged += HandleUiChanged;
                uiVolumeSlider.onPointerReleased += HandleAudioSliderReleased;
            }

            if (crosshairSwatches != null)
            {
                _swatchActions = new UnityEngine.Events.UnityAction[crosshairSwatches.Length];
                for (int i = 0; i < crosshairSwatches.Length; i++)
                {
                    int captured = i;
                    _swatchActions[i] = () => HandleSwatchSelected(captured);
                    if (crosshairSwatches[i] != null && crosshairSwatches[i].button != null)
                    {
                        crosshairSwatches[i].button.onClick.AddListener(_swatchActions[i]);
                    }
                }
            }

            if (resetButton != null) resetButton.onClick.AddListener(HandleReset);
            if (backButton != null) backButton.onClick.AddListener(HandleBack);
            if (saveButton != null) saveButton.onClick.AddListener(HandleSave);
        }

        private void UnbindEvents()
        {
            if (!_bound) return;
            _bound = false;

            if (modalFrame != null) modalFrame.OnCloseRequested -= HandleBack;

            if (sensitivitySlider != null) sensitivitySlider.onValueChanged -= HandleSensitivityChanged;
            if (invertYToggle != null) invertYToggle.onValueChanged -= HandleInvertYChanged;
            if (fovSlider != null) fovSlider.onValueChanged -= HandleFovChanged;
            if (crosshairDotToggle != null) crosshairDotToggle.onValueChanged -= HandleCrosshairDotChanged;
            if (crosshairOutlineToggle != null) crosshairOutlineToggle.onValueChanged -= HandleCrosshairOutlineChanged;
            if (damageNumbersToggle != null) damageNumbersToggle.onValueChanged -= HandleDamageNumbersChanged;

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.onValueChanged -= HandleMasterChanged;
                masterVolumeSlider.onPointerReleased -= HandleAudioSliderReleased;
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.onValueChanged -= HandleSfxChanged;
                sfxVolumeSlider.onPointerReleased -= HandleAudioSliderReleased;
            }
            if (voiceVolumeSlider != null)
            {
                voiceVolumeSlider.onValueChanged -= HandleVoiceChanged;
                voiceVolumeSlider.onPointerReleased -= HandleAudioSliderReleased;
            }
            if (uiVolumeSlider != null)
            {
                uiVolumeSlider.onValueChanged -= HandleUiChanged;
                uiVolumeSlider.onPointerReleased -= HandleAudioSliderReleased;
            }

            if (crosshairSwatches != null && _swatchActions != null)
            {
                int n = Mathf.Min(crosshairSwatches.Length, _swatchActions.Length);
                for (int i = 0; i < n; i++)
                {
                    if (crosshairSwatches[i] != null && crosshairSwatches[i].button != null && _swatchActions[i] != null)
                    {
                        crosshairSwatches[i].button.onClick.RemoveListener(_swatchActions[i]);
                    }
                }
            }

            if (resetButton != null) resetButton.onClick.RemoveListener(HandleReset);
            if (backButton != null) backButton.onClick.RemoveListener(HandleBack);
            if (saveButton != null) saveButton.onClick.RemoveListener(HandleSave);
        }

        private void Update()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool shouldShow = mm != null && mm.CurrentState == MenuState.Settings && !mm.IsTransitioningFlyIn;

            if (shouldShow != _isShown)
            {
                _isShown = shouldShow;
                if (shouldShow)
                {
                    SyncDraftToUI();
                    modalFrame?.Show(false);
                }
                else
                {
                    modalFrame?.Hide(false);
                }
            }
        }

        private void SyncDraftToUI()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm == null) return;

            sensitivitySlider?.SetValueWithoutNotify(mm.TempSensitivity);
            invertYToggle?.SetIsOnWithoutNotify(mm.TempInvertY);
            fovSlider?.SetValueWithoutNotify(mm.TempFOV);
            masterVolumeSlider?.SetValueWithoutNotify(mm.TempMasterVol);
            sfxVolumeSlider?.SetValueWithoutNotify(mm.TempSFXVol);
            voiceVolumeSlider?.SetValueWithoutNotify(mm.TempVoiceVol);
            uiVolumeSlider?.SetValueWithoutNotify(mm.TempUIVol);
            crosshairDotToggle?.SetIsOnWithoutNotify(mm.TempCrosshairDot);
            crosshairOutlineToggle?.SetIsOnWithoutNotify(mm.TempCrosshairOutline);
            damageNumbersToggle?.SetIsOnWithoutNotify(mm.TempDamageNumbers);

            RefreshCrosshairPreview(mm.TempCrosshairColorIdx);
        }

        private void RefreshCrosshairPreview(int idx)
        {
            int clamped = Mathf.Clamp(idx, 0, FPSMenuManager.CrosshairPalette.Length - 1);
            Color c = FPSMenuManager.CrosshairPalette[clamped];
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool showDot = mm == null || mm.TempCrosshairDot;
            bool showOutline = mm == null || mm.TempCrosshairOutline;

            if (crosshairColorNameText != null)
            {
                crosshairColorNameText.text = FPSMenuManager.CrosshairPaletteNames[clamped];
                crosshairColorNameText.color = c;
            }

            if (previewCrosshairLines != null)
            {
                for (int i = 0; i < previewCrosshairLines.Length; i++)
                {
                    if (previewCrosshairLines[i] != null) previewCrosshairLines[i].color = c;
                }
            }

            if (previewCrosshairOutlines != null)
            {
                for (int i = 0; i < previewCrosshairOutlines.Length; i++)
                {
                    if (previewCrosshairOutlines[i] != null) previewCrosshairOutlines[i].enabled = showOutline;
                }
            }

            if (previewCenterDotFill != null)
            {
                previewCenterDotFill.enabled = showDot;
                previewCenterDotFill.color = c;
            }
            if (previewCenterDotOutline != null)
            {
                previewCenterDotOutline.enabled = showDot && showOutline;
            }

            if (crosshairSwatches != null)
            {
                UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
                Color selCol = cfg != null ? cfg.accentAmber : new Color32(245, 166, 35, 255);
                for (int i = 0; i < crosshairSwatches.Length; i++)
                {
                    CrosshairSwatchSlot s = crosshairSwatches[i];
                    if (s == null) continue;
                    if (s.swatchFill != null && i < FPSMenuManager.CrosshairPalette.Length)
                    {
                        s.swatchFill.color = FPSMenuManager.CrosshairPalette[i];
                    }
                    if (s.selectionBorder != null)
                    {
                        bool sel = (i == clamped);
                        s.selectionBorder.enabled = sel;
                        s.selectionBorder.color = sel ? selCol : Color.clear;
                    }
                }
            }
        }

        private void HandleSensitivityChanged(float v) { if (FPSMenuManager.Instance != null) FPSMenuManager.Instance.TempSensitivity = v; }
        private void HandleInvertYChanged(bool v) { if (FPSMenuManager.Instance != null) FPSMenuManager.Instance.TempInvertY = v; }
        private void HandleFovChanged(float v) { if (FPSMenuManager.Instance != null) FPSMenuManager.Instance.TempFOV = v; }
        private void HandleCrosshairDotChanged(bool v)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempCrosshairDot = v;
            RefreshCrosshairPreview(FPSMenuManager.Instance.TempCrosshairColorIdx);
        }
        private void HandleCrosshairOutlineChanged(bool v)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempCrosshairOutline = v;
            RefreshCrosshairPreview(FPSMenuManager.Instance.TempCrosshairColorIdx);
        }
        private void HandleDamageNumbersChanged(bool v)
        {
            if (FPSMenuManager.Instance != null) FPSMenuManager.Instance.TempDamageNumbers = v;
        }

        private void HandleMasterChanged(float v)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempMasterVol = v;
            FPSMenuManager.Instance.PreviewAudioVolumes();
        }

        private void HandleSfxChanged(float v)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempSFXVol = v;
            FPSMenuManager.Instance.PreviewAudioVolumes();
        }

        private void HandleVoiceChanged(float v)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempVoiceVol = v;
            FPSMenuManager.Instance.PreviewAudioVolumes();
        }

        private void HandleUiChanged(float v)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempUIVol = v;
            FPSMenuManager.Instance.PreviewAudioVolumes();
        }

        private void HandleAudioSliderReleased(float _)
        {
            UIAudioPlayer.Instance?.PlayClickConfirm();
        }

        private void HandleSwatchSelected(int idx)
        {
            if (FPSMenuManager.Instance == null) return;
            FPSMenuManager.Instance.TempCrosshairColorIdx = idx;
            UIAudioPlayer.Instance?.PlayClickConfirm();
            RefreshCrosshairPreview(idx);
        }

        private void HandleReset()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            if (mm == null) return;
            mm.ResetSettingsToDefault();
            SyncDraftToUI();
        }

        private void HandleBack() => FPSMenuManager.Instance?.ReturnFromSubmenu();
        private void HandleSave() => FPSMenuManager.Instance?.SaveSettings();
    }
}
