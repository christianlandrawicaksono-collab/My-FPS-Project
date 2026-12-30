using UnityEngine;

namespace FPSFramework.UI
{
    /// <summary>
    /// Layar Controls & Field Manual ("Tactical Tuscan Glass"):
    /// - Grid 2x2 dengan konten 100% sinkron terhadap mekanik kode aktual.
    /// </summary>
    [DisallowMultipleComponent]
    public class ControlsManualView : MonoBehaviour
    {
        [Header("Core")]
        [SerializeField] private TacticalModalFrame modalFrame;
        [SerializeField] private TacticalButton backButton;

        private bool _isShown;
        private bool _bound;

        private void Awake()
        {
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

        public void WireReferences(TacticalModalFrame frame, TacticalButton backBtn)
        {
            modalFrame = frame;
            backButton = backBtn;
            _bound = false;
            BindEvents();
        }

        private void BindEvents()
        {
            if (_bound) return;
            _bound = true;
            if (modalFrame != null) modalFrame.OnCloseRequested += HandleBack;
            if (backButton != null) backButton.onClick.AddListener(HandleBack);
        }

        private void UnbindEvents()
        {
            if (!_bound) return;
            _bound = false;
            if (modalFrame != null) modalFrame.OnCloseRequested -= HandleBack;
            if (backButton != null) backButton.onClick.RemoveListener(HandleBack);
        }

        private void Update()
        {
            FPSMenuManager mm = FPSMenuManager.Instance;
            bool shouldShow = mm != null && mm.CurrentState == MenuState.Controls && !mm.IsTransitioningFlyIn;

            if (shouldShow != _isShown)
            {
                _isShown = shouldShow;
                if (shouldShow) modalFrame?.Show(false);
                else modalFrame?.Hide(false);
            }
        }

        private void HandleBack() => FPSMenuManager.Instance?.ReturnFromSubmenu();
    }
}
