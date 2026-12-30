using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Wrapper reusable untuk panel modal "Tactical Tuscan Glass":
    /// - Scrim full-screen dengan raycastTarget = true (blok klik bocor ke belakang).
    /// - Panel chamfer 45° dengan animasi buka/tutup unscaled (aman saat Time.timeScale = 0).
    /// - Menjaga parent GameObject tetap aktif dan hanya toggle child agar listener & Update() hidup.
    /// </summary>
    [DisallowMultipleComponent]
    public class TacticalModalFrame : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private CanvasGroup scrimGroup;
        [SerializeField] private RectTransform panelRect;
        [SerializeField] private CanvasGroup panelGroup;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI badgeText;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Image closeButtonBg;
        [SerializeField] private TextMeshProUGUI closeButtonText;

        public event Action OnCloseRequested;
        public bool IsVisible => _isVisible;

        private bool _isVisible;
        private bool _closeBound;
        private Action _pendingHideCallback;
        private Tween _scrimTween;
        private Tween _panelFadeTween;
        private Tween _panelScaleTween;

        private void Awake()
        {
            if (theme == null) theme = UIThemeConfig.Current;
            BindCloseButton();
        }

        private void OnEnable()
        {
            BindCloseButton();
        }

        private void OnDisable()
        {
            StopTweens();
        }

        private void OnDestroy()
        {
            StopTweens();
            UnbindCloseButton();
        }

        private void BindCloseButton()
        {
            if (_closeBound || closeButton == null) return;
            _closeBound = true;
            closeButton.onClick.AddListener(HandleCloseClicked);
        }

        private void UnbindCloseButton()
        {
            if (!_closeBound || closeButton == null) return;
            _closeBound = false;
            closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        private void HandleCloseClicked()
        {
            UIAudioPlayer.Instance?.PlayBackCancel();
            OnCloseRequested?.Invoke();
        }

        public void WireReferences(
            UIThemeConfig config,
            CanvasGroup scrim,
            RectTransform panel,
            CanvasGroup panelCg,
            TextMeshProUGUI title,
            TextMeshProUGUI badge,
            UnityEngine.UI.Button closeBtn,
            UnityEngine.UI.Image closeBg,
            TextMeshProUGUI closeTxt)
        {
            theme = config;
            scrimGroup = scrim;
            panelRect = panel;
            panelGroup = panelCg;
            titleText = title;
            badgeText = badge;
            closeButton = closeBtn;
            closeButtonBg = closeBg;
            closeButtonText = closeTxt;
            _closeBound = false;
            BindCloseButton();
        }

        public void SetHeader(string title, string badge = null)
        {
            if (titleText != null) titleText.text = title;
            if (badgeText != null)
            {
                bool show = !string.IsNullOrEmpty(badge);
                if (badgeText.transform.parent != null && badgeText.transform.parent != panelRect)
                {
                    badgeText.transform.parent.gameObject.SetActive(show);
                }
                else
                {
                    badgeText.gameObject.SetActive(show);
                }
                if (show) badgeText.text = badge;
            }
        }

        public void Show(bool instant = false)
        {
            _isVisible = true;
            _pendingHideCallback = null;
            StopTweens();
            SetChildrenActive(true);

            // Clear stale focus so hover highlights behave cleanly
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            if (scrimGroup != null)
            {
                scrimGroup.blocksRaycasts = true;
                scrimGroup.interactable = true;
                if (instant)
                {
                    scrimGroup.alpha = 1f;
                }
                else
                {
                    scrimGroup.alpha = 0f;
                    _scrimTween = Tween.Alpha(scrimGroup, 1f, 0.14f, Ease.OutQuad, useUnscaledTime: true);
                }
            }

            if (panelGroup != null)
            {
                panelGroup.blocksRaycasts = true;
                panelGroup.interactable = true;
                if (instant)
                {
                    panelGroup.alpha = 1f;
                }
                else
                {
                    panelGroup.alpha = 0f;
                    _panelFadeTween = Tween.Alpha(panelGroup, 1f, 0.18f, Ease.OutCubic, useUnscaledTime: true);
                }
            }

            if (panelRect != null)
            {
                if (instant)
                {
                    panelRect.localScale = Vector3.one;
                }
                else
                {
                    panelRect.localScale = new Vector3(0.96f, 0.96f, 1f);
                    _panelScaleTween = Tween.Scale(panelRect, Vector3.one, 0.18f, Ease.OutCubic, useUnscaledTime: true);
                }
            }
        }

        public void Hide(bool instant = false, Action onHidden = null)
        {
            _isVisible = false;
            StopTweens();

            if (scrimGroup != null)
            {
                scrimGroup.blocksRaycasts = false;
                scrimGroup.interactable = false;
            }
            if (panelGroup != null)
            {
                panelGroup.blocksRaycasts = false;
                panelGroup.interactable = false;
            }

            if (instant)
            {
                if (scrimGroup != null) scrimGroup.alpha = 0f;
                if (panelGroup != null) panelGroup.alpha = 0f;
                if (panelRect != null) panelRect.localScale = Vector3.one;
                SetChildrenActive(false);
                onHidden?.Invoke();
                return;
            }

            if (scrimGroup != null)
            {
                _scrimTween = Tween.Alpha(scrimGroup, 0f, 0.11f, Ease.OutQuad, useUnscaledTime: true);
            }

            if (panelRect != null)
            {
                _panelScaleTween = Tween.Scale(panelRect, new Vector3(0.97f, 0.97f, 1f), 0.11f, Ease.OutQuad, useUnscaledTime: true);
            }

            if (panelGroup != null)
            {
                _pendingHideCallback = onHidden;
                _panelFadeTween = Tween.Alpha(panelGroup, 0f, 0.11f, Ease.OutQuad, useUnscaledTime: true)
                    .OnComplete(this, static self =>
                    {
                        if (self != null && !self._isVisible)
                        {
                            Action cb = self._pendingHideCallback;
                            self._pendingHideCallback = null;
                            self.SetChildrenActive(false);
                            cb?.Invoke();
                        }
                    });
            }
            else
            {
                SetChildrenActive(false);
                onHidden?.Invoke();
            }
        }

        public void SetChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }

        private void StopTweens()
        {
            _scrimTween.Stop();
            _panelFadeTween.Stop();
            _panelScaleTween.Stop();
        }
    }
}
