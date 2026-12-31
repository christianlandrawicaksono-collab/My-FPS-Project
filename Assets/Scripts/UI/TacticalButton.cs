using Coffee.UIEffects;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Komponen tombol taktis reusable "Tactical Tuscan Glass":
    /// - Mendukung Normal, Hover, Pressed, Selected, Disabled.
    /// - Garis aksen amber kiri (scaleX 0 -> 1 saat hover), geser teks +6px,
    ///   press punch 0.96 -> 1.02 -> 1.0, shine sweep via UIEffect (pada Image backdrop),
    ///   dan SFX otomatis via UIAudioPlayer (grup mixer UI).
    /// </summary>
    [DisallowMultipleComponent]
    public class TacticalButton : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler,
        ISubmitHandler
    {
        [Header("Core References")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private UnityEngine.UI.Image borderImage;
        [SerializeField] private UnityEngine.UI.Image leftAccentBar;
        [SerializeField] private UnityEngine.UI.Image shineOverlayImage;
        [SerializeField] private UIEffect shineUIEffect;
        [SerializeField] private RectTransform contentGroup;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("State & Style")]
        [SerializeField] private bool isPrimary = false;
        [SerializeField] private bool isInteractable = true;
        [SerializeField] private bool isSelected = false;
        [SerializeField] private float hoverTextShiftPx = 6f;

        [Header("Events")]
        public UnityEvent onClick = new UnityEvent();

        private bool _isHovered;
        private bool _isPressed;
        private bool _isFocused;
        private float _baseContentX;
        private bool _baseCaptured;

        private Tween _bgColorTween;
        private Tween _borderColorTween;
        private Tween _accentScaleTween;
        private Tween _contentShiftTween;
        private Tween _scaleTween;
        private Sequence _scaleSequence;
        private Tween _shineTween;

        public bool Interactable
        {
            get => isInteractable;
            set
            {
                isInteractable = value;
                if (!value)
                {
                    _isHovered = false;
                    _isPressed = false;
                }
                ApplyInteractableAlpha();
                ApplyVisualState(true);
            }
        }

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                isSelected = value;
                ApplyVisualState(false);
            }
        }

        public bool IsPrimary
        {
            get => isPrimary;
            set
            {
                isPrimary = value;
                ApplyVisualState(true);
            }
        }

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            if (rootRect == null) rootRect = GetComponent<RectTransform>();
            CaptureBasePosition();
            EnsureAccentPivot();
            ApplyInteractableAlpha();
        }

        private void OnEnable()
        {
            CaptureBasePosition();
            ApplyVisualState(true);
            if (shineUIEffect != null)
            {
                shineUIEffect.transitionRate = 0f;
            }
        }

        private void OnDisable()
        {
            StopAllTweens();
            _isHovered = false;
            _isPressed = false;
            _isFocused = false;
            if (rootRect != null) rootRect.localScale = Vector3.one;
        }

        public void SetLabels(string title, string subtitle = "")
        {
            if (titleText != null) titleText.text = title;
            bool hasSub = !string.IsNullOrEmpty(subtitle);
            if (subtitleText != null)
            {
                subtitleText.gameObject.SetActive(hasSub);
                if (hasSub) subtitleText.text = subtitle;
            }
            if (titleText != null)
            {
                RectTransform tRt = titleText.rectTransform;
                tRt.anchorMin = new Vector2(0f, hasSub ? 0.44f : 0f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                titleText.alignment = hasSub ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            }
        }

        public void WireReferences(
            UIThemeConfig config,
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image border,
            UnityEngine.UI.Image accent,
            UnityEngine.UI.Image shineImg,
            UIEffect shineFx,
            RectTransform content,
            TextMeshProUGUI title,
            TextMeshProUGUI subtitle,
            CanvasGroup group)
        {
            theme = config;
            rootRect = GetComponent<RectTransform>();
            backgroundImage = bg;
            borderImage = border;
            leftAccentBar = accent;
            shineOverlayImage = shineImg;
            shineUIEffect = shineFx;
            contentGroup = content;
            titleText = title;
            subtitleText = subtitle;
            canvasGroup = group;
            _baseCaptured = false;
            CaptureBasePosition();
            EnsureAccentPivot();
            ApplyInteractableAlpha();
            ApplyVisualState(true);
        }

        private void CaptureBasePosition()
        {
            if (!_baseCaptured && contentGroup != null)
            {
                _baseContentX = contentGroup.anchoredPosition.x;
                _baseCaptured = true;
            }
        }

        private void EnsureAccentPivot()
        {
            if (leftAccentBar != null)
            {
                RectTransform rt = leftAccentBar.rectTransform;
                rt.pivot = new Vector2(0f, 0.5f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!isInteractable) return;
            _isHovered = true;
            UIAudioPlayer.Instance?.PlayHoverTick();
            ApplyVisualState(false);
            TriggerShineSweep();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
            ApplyVisualState(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!isInteractable || eventData.button != PointerEventData.InputButton.Left) return;
            _isPressed = true;
            ApplyVisualState(false);
            PlayPressDownScale();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isInteractable || eventData.button != PointerEventData.InputButton.Left) return;
            bool wasPressed = _isPressed;
            _isPressed = false;
            ApplyVisualState(false);

            if (wasPressed && _isHovered)
            {
                InvokeClick();
            }
            else if (rootRect != null)
            {
                _scaleTween.Stop();
                _scaleTween = Tween.Scale(rootRect, Vector3.one, 0.10f, Ease.OutQuad, useUnscaledTime: true);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!isInteractable) return;
            _isFocused = true;
            ApplyVisualState(false);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isFocused = false;
            ApplyVisualState(false);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!isInteractable) return;
            InvokeClick();
        }

        private void InvokeClick()
        {
            UIAudioPlayer.Instance?.PlayClickConfirm();
            PlayClickPunch();
            onClick?.Invoke();
        }

        private void PlayPressDownScale()
        {
            if (rootRect == null) return;
            _scaleTween.Stop();
            _scaleTween = Tween.Scale(rootRect, new Vector3(0.96f, 0.96f, 1f), 0.06f, Ease.OutQuad, useUnscaledTime: true);
        }

        private void PlayClickPunch()
        {
            if (rootRect == null) return;
            _scaleTween.Stop();
            _scaleSequence.Stop();
            float total = theme != null ? theme.pressPunchDuration : 0.16f;
            _scaleSequence = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Scale(rootRect, new Vector3(1.02f, 1.02f, 1f), total * 0.45f, Ease.OutCubic, useUnscaledTime: true))
                .Chain(Tween.Scale(rootRect, Vector3.one, total * 0.55f, Ease.OutQuad, useUnscaledTime: true));
        }

        private void TriggerShineSweep()
        {
            if (shineUIEffect == null || shineOverlayImage == null) return;
            _shineTween.Stop();
            shineOverlayImage.enabled = true;
            shineUIEffect.transitionRate = 0f;
            _shineTween = Tween.Custom(shineUIEffect, 0f, 1f, 0.36f,
                static (fx, val) => fx.transitionRate = val,
                Ease.OutCubic, useUnscaledTime: true)
                .OnComplete(shineOverlayImage, static img => img.enabled = false);
        }

        private void ApplyVisualState(bool instant)
        {
            UIThemeConfig cfg = theme != null ? theme : UIThemeConfig.Current;
            bool highlighted = isInteractable && (_isHovered || _isFocused || isSelected);
            float dur = instant ? 0f : (cfg != null ? cfg.hoverDuration : 0.14f);

            Color bgCol;
            Color borderCol;
            Color titleCol;
            Color subCol;
            float accentScaleX;
            float targetShift;

            if (cfg != null)
            {
                if (!isInteractable)
                {
                    bgCol = cfg.glassButtonDisabled;
                    borderCol = new Color(cfg.borderSubtle.r, cfg.borderSubtle.g, cfg.borderSubtle.b, 0.08f);
                    titleCol = cfg.textDisabled;
                    subCol = cfg.textDisabled;
                    accentScaleX = 0f;
                    targetShift = 0f;
                }
                else if (_isPressed)
                {
                    bgCol = isPrimary
                        ? Color.Lerp(cfg.accentAmber, cfg.glassDark, 0.52f)
                        : cfg.glassButtonPressed;
                    borderCol = cfg.accentAmber;
                    titleCol = cfg.textPrimary;
                    subCol = cfg.textPrimary;
                    accentScaleX = 1.0f;
                    targetShift = hoverTextShiftPx * 0.7f;
                }
                else if (highlighted)
                {
                    bgCol = isPrimary
                        ? Color.Lerp(cfg.accentAmber, cfg.glassElevated, 0.62f)
                        : cfg.glassButtonHover;
                    borderCol = cfg.accentAmber;
                    titleCol = cfg.textPrimary;
                    subCol = isPrimary ? cfg.textPrimary : Color.Lerp(cfg.textMuted, cfg.textPrimary, 0.45f);
                    accentScaleX = 1.0f;
                    targetShift = hoverTextShiftPx;
                }
                else
                {
                    bgCol = isPrimary
                        ? Color.Lerp(cfg.accentAmber, cfg.glassDark, 0.78f)
                        : cfg.glassButtonNormal;
                    borderCol = isPrimary
                        ? new Color(cfg.accentAmber.r, cfg.accentAmber.g, cfg.accentAmber.b, 0.55f)
                        : cfg.borderSubtle;
                    titleCol = cfg.textPrimary;
                    subCol = isPrimary ? Color.Lerp(cfg.textMuted, cfg.textPrimary, 0.3f) : cfg.textMuted;
                    accentScaleX = isPrimary ? 0.55f : 0f;
                    targetShift = 0f;
                }
            }
            else
            {
                bgCol = highlighted ? new Color(0.2f, 0.23f, 0.28f, 0.92f) : new Color(0.08f, 0.1f, 0.13f, 0.8f);
                borderCol = highlighted ? new Color(0.96f, 0.65f, 0.14f, 1f) : new Color(1f, 1f, 1f, 0.14f);
                titleCol = Color.white;
                subCol = new Color(0.65f, 0.7f, 0.75f, 1f);
                accentScaleX = highlighted ? 1f : (isPrimary ? 0.55f : 0f);
                targetShift = highlighted ? hoverTextShiftPx : 0f;
            }

            if (titleText != null) titleText.color = titleCol;
            if (subtitleText != null) subtitleText.color = subCol;

            if (backgroundImage != null)
            {
                _bgColorTween.Stop();
                if (instant) backgroundImage.color = bgCol;
                else if (backgroundImage.color != bgCol) _bgColorTween = Tween.Color(backgroundImage, bgCol, dur, Ease.OutQuad, useUnscaledTime: true);
            }

            if (borderImage != null)
            {
                _borderColorTween.Stop();
                if (instant) borderImage.color = borderCol;
                else if (borderImage.color != borderCol) _borderColorTween = Tween.Color(borderImage, borderCol, dur, Ease.OutQuad, useUnscaledTime: true);
            }

            if (leftAccentBar != null)
            {
                if (cfg != null) leftAccentBar.color = isInteractable ? cfg.accentAmber : cfg.textDisabled;
                _accentScaleTween.Stop();
                Vector3 targetScale = new Vector3(accentScaleX, 1f, 1f);
                if (instant) leftAccentBar.rectTransform.localScale = targetScale;
                else if ((leftAccentBar.rectTransform.localScale - targetScale).sqrMagnitude > 0.0001f)
                    _accentScaleTween = Tween.Scale(leftAccentBar.rectTransform, targetScale, dur, Ease.OutCubic, useUnscaledTime: true);
            }

            if (contentGroup != null)
            {
                _contentShiftTween.Stop();
                float targetX = _baseContentX + targetShift;
                if (instant)
                {
                    Vector2 p = contentGroup.anchoredPosition;
                    p.x = targetX;
                    contentGroup.anchoredPosition = p;
                }
                else if (Mathf.Abs(contentGroup.anchoredPosition.x - targetX) > 0.05f)
                {
                    _contentShiftTween = Tween.UIAnchoredPositionX(contentGroup, targetX, dur, Ease.OutCubic, useUnscaledTime: true);
                }
            }
        }

        private void ApplyInteractableAlpha()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = isInteractable ? 1f : 0.62f;
            }
        }

        private void StopAllTweens()
        {
            _bgColorTween.Stop();
            _borderColorTween.Stop();
            _accentScaleTween.Stop();
            _contentShiftTween.Stop();
            _scaleTween.Stop();
            _scaleSequence.Stop();
            _shineTween.Stop();
        }
    }
}
