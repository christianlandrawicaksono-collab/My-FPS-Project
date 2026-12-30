using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Kartu pilihan reusable untuk Match Setup (FT3/FT5/FT9 & Recruit/Tactical/Veteran):
    /// - Mendukung warna aksen semantik per opsi (#F5A623, #3DDC84, #5FA8FF, #E85D4A).
    /// - Animasi hover/select/punch unscaled (aman saat Time.timeScale = 0).
    /// </summary>
    [DisallowMultipleComponent]
    public class TacticalOptionCard : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [Header("References")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private UnityEngine.UI.Image bgImage;
        [SerializeField] private UnityEngine.UI.Image borderImage;
        [SerializeField] private UnityEngine.UI.Image leftBarImage;
        [SerializeField] private UnityEngine.UI.Image selectedDot;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private TextMeshProUGUI tagText;

        [Header("Style")]
        [SerializeField] private Color accentColor = new Color32(245, 166, 35, 255);
        [SerializeField] private bool isSelected;

        public event Action onClicked;
        public bool IsSelected => isSelected;

        private bool _isHovered;
        private bool _isPressed;
        private Tween _bgTween;
        private Tween _borderTween;
        private Tween _barScaleTween;
        private Sequence _punchSeq;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            if (rootRect == null) rootRect = GetComponent<RectTransform>();
            if (leftBarImage != null) leftBarImage.rectTransform.pivot = new Vector2(0f, 0.5f);
            ApplyVisual(true);
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isPressed = false;
            StopTweens();
            if (rootRect != null) rootRect.localScale = Vector3.one;
        }

        public void WireReferences(
            UIThemeConfig config,
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image border,
            UnityEngine.UI.Image leftBar,
            UnityEngine.UI.Image dot,
            TextMeshProUGUI title,
            TextMeshProUGUI subtitle,
            TextMeshProUGUI tag,
            Color accent)
        {
            theme = config;
            rootRect = GetComponent<RectTransform>();
            bgImage = bg;
            borderImage = border;
            leftBarImage = leftBar;
            selectedDot = dot;
            titleText = title;
            subtitleText = subtitle;
            tagText = tag;
            accentColor = accent;
            if (leftBarImage != null) leftBarImage.rectTransform.pivot = new Vector2(0f, 0.5f);
            ApplyVisual(true);
        }

        public void SetContent(string title, string subtitle, string tag, Color accent)
        {
            accentColor = accent;
            if (titleText != null) titleText.text = title;
            if (subtitleText != null) subtitleText.text = subtitle;
            if (tagText != null)
            {
                bool show = !string.IsNullOrEmpty(tag);
                tagText.gameObject.SetActive(show);
                if (show) tagText.text = tag;
            }
            ApplyVisual(true);
        }

        public void SetSelected(bool selected, bool instant = false)
        {
            if (isSelected == selected && !instant) return;
            isSelected = selected;
            ApplyVisual(instant);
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
            if (rootRect != null)
            {
                _punchSeq.Stop();
                rootRect.localScale = new Vector3(0.97f, 0.97f, 1f);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            bool trigger = _isPressed && _isHovered;
            _isPressed = false;

            if (rootRect != null)
            {
                _punchSeq.Stop();
                _punchSeq = Sequence.Create(useUnscaledTime: true)
                    .Chain(Tween.Scale(rootRect, new Vector3(1.015f, 1.015f, 1f), 0.07f, Ease.OutCubic, useUnscaledTime: true))
                    .Chain(Tween.Scale(rootRect, Vector3.one, 0.09f, Ease.OutQuad, useUnscaledTime: true));
            }

            if (trigger)
            {
                UIAudioPlayer.Instance?.PlayClickConfirm();
                onClicked?.Invoke();
            }
        }

        private void ApplyVisual(bool instant)
        {
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            Color baseDark = cfg != null ? cfg.glassButtonNormal : new Color32(18, 23, 30, 192);
            Color baseHover = cfg != null ? cfg.glassButtonHover : new Color32(34, 41, 51, 226);
            Color textPrimary = cfg != null ? cfg.textPrimary : Color.white;
            Color textMuted = cfg != null ? cfg.textMuted : Color.gray;
            Color borderSub = cfg != null ? cfg.borderSubtle : new Color(1f, 1f, 1f, 0.14f);

            Color bgCol = isSelected
                ? Color.Lerp(baseDark, accentColor, 0.22f)
                : (_isHovered ? baseHover : baseDark);

            Color borderCol = isSelected
                ? accentColor
                : (_isHovered ? new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f) : borderSub);

            float barScaleX = isSelected ? 1.0f : (_isHovered ? 0.65f : 0f);
            float dur = instant ? 0f : 0.13f;

            if (leftBarImage != null)
            {
                leftBarImage.color = accentColor;
                _barScaleTween.Stop();
                Vector3 s = new Vector3(barScaleX, 1f, 1f);
                if (instant) leftBarImage.rectTransform.localScale = s;
                else _barScaleTween = Tween.Scale(leftBarImage.rectTransform, s, dur, Ease.OutCubic, useUnscaledTime: true);
            }

            if (selectedDot != null)
            {
                selectedDot.enabled = isSelected;
                selectedDot.color = accentColor;
            }

            if (titleText != null)
            {
                titleText.color = (isSelected || _isHovered) ? textPrimary : Color.Lerp(textMuted, textPrimary, 0.65f);
            }
            if (subtitleText != null)
            {
                subtitleText.color = isSelected ? Color.Lerp(textPrimary, accentColor, 0.25f) : textMuted;
            }
            if (tagText != null)
            {
                tagText.color = isSelected ? accentColor : textMuted;
            }

            if (bgImage != null)
            {
                _bgTween.Stop();
                if (instant) bgImage.color = bgCol;
                else _bgTween = Tween.Color(bgImage, bgCol, dur, Ease.OutQuad, useUnscaledTime: true);
            }

            if (borderImage != null)
            {
                _borderTween.Stop();
                if (instant) borderImage.color = borderCol;
                else _borderTween = Tween.Color(borderImage, borderCol, dur, Ease.OutQuad, useUnscaledTime: true);
            }
        }

        private void StopTweens()
        {
            _bgTween.Stop();
            _borderTween.Stop();
            _barScaleTween.Stop();
            _punchSeq.Stop();
        }
    }
}
