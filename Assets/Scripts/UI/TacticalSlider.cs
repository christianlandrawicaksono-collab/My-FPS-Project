using System;
using Cysharp.Text;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    public enum TacticalSliderFormat
    {
        Sensitivity,
        Degrees,
        Percent
    }

    /// <summary>
    /// Slider taktis kustom "Tactical Tuscan Glass" berbasis UnityEngine.UI.Slider:
    /// - Track gelap 6px, fill amber #F5A623, handle chamfer yang membesar 1.18x saat hover/drag.
    /// - Readout zero-GC via ZString (Chakra Petch SemiBold tabular).
    /// - SFX ui_wheel_tick ter-throttle (>= 55ms) saat berubah.
    /// </summary>
    [DisallowMultipleComponent]
    public class TacticalSlider : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [Header("References")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private UnityEngine.UI.Slider slider;
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private TextMeshProUGUI valueText;
        [SerializeField] private UnityEngine.UI.Image trackBgImage;
        [SerializeField] private UnityEngine.UI.Image fillImage;
        [SerializeField] private UnityEngine.UI.Image handleImage;
        [SerializeField] private RectTransform handleRect;

        [Header("Display Options")]
        [SerializeField] private TacticalSliderFormat format = TacticalSliderFormat.Percent;
        [SerializeField] private float snapStep = 0.01f;

        public event Action<float> onValueChanged;
        public event Action<float> onPointerReleased;

        public float Value => slider != null ? slider.value : 0f;

        private bool _isHovered;
        private bool _isDragging;
        private bool _suppressCallbacks;
        private bool _bound;
        private float _lastTickTime = -10f;
        private int _lastFormattedInt = int.MinValue;
        private Tween _handleScaleTween;
        private Tween _fillColorTween;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            BindSlider();
        }

        private void OnEnable()
        {
            BindSlider();
            UpdateValueLabel(true);
            UpdateVisualState(true);
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isDragging = false;
            _handleScaleTween.Stop();
            _fillColorTween.Stop();
            if (handleRect != null) handleRect.localScale = Vector3.one;
        }

        private void OnDestroy()
        {
            UnbindSlider();
        }

        public void WireReferences(
            UIThemeConfig config,
            UnityEngine.UI.Slider uiSlider,
            TextMeshProUGUI label,
            TextMeshProUGUI value,
            UnityEngine.UI.Image trackBg,
            UnityEngine.UI.Image fill,
            UnityEngine.UI.Image handle,
            RectTransform handleRt)
        {
            theme = config;
            slider = uiSlider;
            labelText = label;
            valueText = value;
            trackBgImage = trackBg;
            fillImage = fill;
            handleImage = handle;
            handleRect = handleRt;
            _bound = false;
            BindSlider();
            UpdateValueLabel(true);
            UpdateVisualState(true);
        }

        public void Configure(string label, float min, float max, float step, TacticalSliderFormat fmt)
        {
            if (labelText != null) labelText.text = label;
            format = fmt;
            snapStep = step;
            if (slider != null)
            {
                _suppressCallbacks = true;
                slider.minValue = min;
                slider.maxValue = max;
                slider.wholeNumbers = (fmt == TacticalSliderFormat.Degrees);
                _suppressCallbacks = false;
            }
            _lastFormattedInt = int.MinValue;
            UpdateValueLabel(true);
        }

        public void SetValueWithoutNotify(float value)
        {
            if (slider == null) return;
            _suppressCallbacks = true;
            float snapped = ApplyStep(value);
            slider.SetValueWithoutNotify(snapped);
            _suppressCallbacks = false;
            UpdateValueLabel(true);
        }

        private void BindSlider()
        {
            if (_bound || slider == null) return;
            _bound = true;
            slider.onValueChanged.AddListener(HandleSliderValueChanged);
        }

        private void UnbindSlider()
        {
            if (!_bound || slider == null) return;
            _bound = false;
            slider.onValueChanged.RemoveListener(HandleSliderValueChanged);
        }

        private float ApplyStep(float raw)
        {
            float clamped = slider != null ? Mathf.Clamp(raw, slider.minValue, slider.maxValue) : raw;
            if (snapStep > 0.0001f)
            {
                return Mathf.Round(clamped / snapStep) * snapStep;
            }
            return clamped;
        }

        private void HandleSliderValueChanged(float raw)
        {
            if (_suppressCallbacks) return;

            float snapped = ApplyStep(raw);
            if (slider != null && Mathf.Abs(snapped - raw) > 0.0001f)
            {
                slider.SetValueWithoutNotify(snapped);
            }

            bool changed = UpdateValueLabel(false);
            if (changed && Time.unscaledTime - _lastTickTime >= 0.055f)
            {
                _lastTickTime = Time.unscaledTime;
                int stepIdx = slider != null && slider.maxValue > slider.minValue
                    ? Mathf.RoundToInt(((snapped - slider.minValue) / (slider.maxValue - slider.minValue)) * 5f)
                    : 0;
                UIAudioPlayer.Instance?.PlayWheelTick(stepIdx);
            }

            onValueChanged?.Invoke(snapped);
        }

        private bool UpdateValueLabel(bool force)
        {
            if (valueText == null || slider == null) return false;

            float val = slider.value;
            int key;
            switch (format)
            {
                case TacticalSliderFormat.Sensitivity:
                    key = Mathf.RoundToInt(val * 100f);
                    if (!force && key == _lastFormattedInt) return false;
                    _lastFormattedInt = key;
                    using (var sb = ZString.CreateStringBuilder())
                    {
                        sb.AppendFormat("{0:F2}x", key * 0.01f);
                        valueText.SetText(sb.AsSpan());
                    }
                    return true;

                case TacticalSliderFormat.Degrees:
                    key = Mathf.RoundToInt(val);
                    if (!force && key == _lastFormattedInt) return false;
                    _lastFormattedInt = key;
                    using (var sb = ZString.CreateStringBuilder())
                    {
                        sb.Append(key);
                        sb.Append(" DEG");
                        valueText.SetText(sb.AsSpan());
                    }
                    return true;

                default:
                    key = Mathf.RoundToInt(val * 100f);
                    if (!force && key == _lastFormattedInt) return false;
                    _lastFormattedInt = key;
                    using (var sb = ZString.CreateStringBuilder())
                    {
                        sb.Append(key);
                        sb.Append('%');
                        valueText.SetText(sb.AsSpan());
                    }
                    return true;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            UIAudioPlayer.Instance?.PlayHoverTick();
            UpdateVisualState(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            UpdateVisualState(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _isDragging = true;
            UpdateVisualState(false);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _isDragging = false;
            UpdateVisualState(false);
            onPointerReleased?.Invoke(Value);
        }

        private void UpdateVisualState(bool instant)
        {
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            bool active = _isHovered || _isDragging;

            float targetScale = _isDragging ? 1.24f : (_isHovered ? 1.16f : 1.0f);
            Color fillCol = cfg != null
                ? (active ? Color.Lerp(cfg.accentAmber, Color.white, 0.14f) : cfg.accentAmber)
                : new Color32(245, 166, 35, 255);

            if (handleImage != null && cfg != null)
            {
                handleImage.color = active ? cfg.textPrimary : new Color32(226, 223, 217, 255);
            }

            if (valueText != null && cfg != null)
            {
                valueText.color = active ? cfg.accentAmber : cfg.textPrimary;
            }

            if (handleRect != null)
            {
                _handleScaleTween.Stop();
                Vector3 scaleVec = new Vector3(targetScale, targetScale, 1f);
                if (instant) handleRect.localScale = scaleVec;
                else _handleScaleTween = Tween.Scale(handleRect, scaleVec, 0.10f, Ease.OutCubic, useUnscaledTime: true);
            }

            if (fillImage != null)
            {
                _fillColorTween.Stop();
                if (instant) fillImage.color = fillCol;
                else _fillColorTween = Tween.Color(fillImage, fillCol, 0.10f, Ease.OutQuad, useUnscaledTime: true);
            }
        }
    }
}
