using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Toggle switch taktis chamfer "Tactical Tuscan Glass":
    /// - OFF slate gelap, ON amber #F5A623 dengan indikator geser PrimeTween (unscaled).
    /// </summary>
    [DisallowMultipleComponent]
    public class TacticalToggle : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [Header("References")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private TextMeshProUGUI labelText;
        [SerializeField] private TextMeshProUGUI stateText;
        [SerializeField] private UnityEngine.UI.Image trackBgImage;
        [SerializeField] private UnityEngine.UI.Image trackBorderImage;
        [SerializeField] private RectTransform knobRect;
        [SerializeField] private UnityEngine.UI.Image knobImage;

        [Header("Motion")]
        [SerializeField] private float knobOffX = -17f;
        [SerializeField] private float knobOnX = 17f;

        public event Action<bool> onValueChanged;
        public bool IsOn => _isOn;

        private bool _isOn;
        private bool _isHovered;
        private bool _isPressed;
        private Tween _knobTween;
        private Tween _bgTween;
        private Tween _borderTween;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            ApplyVisual(true);
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isPressed = false;
            StopTweens();
        }

        public void WireReferences(
            UIThemeConfig config,
            TextMeshProUGUI label,
            TextMeshProUGUI state,
            UnityEngine.UI.Image trackBg,
            UnityEngine.UI.Image trackBorder,
            RectTransform knobRt,
            UnityEngine.UI.Image knobImg)
        {
            theme = config;
            labelText = label;
            stateText = state;
            trackBgImage = trackBg;
            trackBorderImage = trackBorder;
            knobRect = knobRt;
            knobImage = knobImg;
            ApplyVisual(true);
        }

        public void SetLabel(string label)
        {
            if (labelText != null) labelText.text = label;
        }

        public void SetIsOnWithoutNotify(bool value)
        {
            _isOn = value;
            ApplyVisual(true);
        }

        public void SetIsOn(bool value)
        {
            if (_isOn == value) return;
            _isOn = value;
            ApplyVisual(false);
            onValueChanged?.Invoke(_isOn);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            UIAudioPlayer.Instance?.PlayHoverTick();
            ApplyVisual(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
            ApplyVisual(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            bool trigger = _isPressed && _isHovered;
            _isPressed = false;
            if (trigger)
            {
                _isOn = !_isOn;
                UIAudioPlayer.Instance?.PlayClickConfirm();
                ApplyVisual(false);
                onValueChanged?.Invoke(_isOn);
            }
        }

        private void ApplyVisual(bool instant)
        {
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            Color onCol = cfg != null ? cfg.accentAmber : new Color32(245, 166, 35, 255);
            Color offCol = cfg != null ? cfg.glassElevated : new Color32(24, 30, 38, 220);
            Color targetBg = _isOn ? new Color(onCol.r, onCol.g, onCol.b, 0.30f) : offCol;
            Color targetBorder = _isOn
                ? onCol
                : (_isHovered && cfg != null ? new Color(cfg.borderStrong.r, cfg.borderStrong.g, cfg.borderStrong.b, 0.72f) : (cfg != null ? cfg.borderSubtle : new Color(1f, 1f, 1f, 0.16f)));
            Color knobCol = _isOn ? onCol : (cfg != null ? cfg.textMuted : Color.gray);

            if (stateText != null)
            {
                stateText.text = _isOn ? "ON" : "OFF";
                stateText.color = _isOn ? onCol : (cfg != null ? cfg.textMuted : Color.gray);
            }

            if (knobImage != null) knobImage.color = knobCol;

            float dur = instant ? 0f : 0.12f;

            if (knobRect != null)
            {
                float targetX = _isOn ? knobOnX : knobOffX;
                _knobTween.Stop();
                if (instant)
                {
                    Vector2 p = knobRect.anchoredPosition;
                    p.x = targetX;
                    knobRect.anchoredPosition = p;
                }
                else
                {
                    _knobTween = Tween.UIAnchoredPositionX(knobRect, targetX, dur, Ease.OutCubic, useUnscaledTime: true);
                }
            }

            if (trackBgImage != null)
            {
                _bgTween.Stop();
                if (instant) trackBgImage.color = targetBg;
                else _bgTween = Tween.Color(trackBgImage, targetBg, dur, Ease.OutQuad, useUnscaledTime: true);
            }

            if (trackBorderImage != null)
            {
                _borderTween.Stop();
                if (instant) trackBorderImage.color = targetBorder;
                else _borderTween = Tween.Color(trackBorderImage, targetBorder, dur, Ease.OutQuad, useUnscaledTime: true);
            }
        }

        private void StopTweens()
        {
            _knobTween.Stop();
            _bgTween.Stop();
            _borderTween.Stop();
        }
    }
}
