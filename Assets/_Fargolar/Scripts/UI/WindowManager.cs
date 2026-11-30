using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Manages windows as a stack: the last one opened is on top. While a modal window is open the backdrop
    /// darkens what is behind it and map input is blocked; time stays paused as long as a time-pausing window is open.
    /// Esc / the back button or clicking the backdrop closes the top window (if the window allows it).
    /// The backdrop and the centred windows live in the window layer of the UXML ("windows").
    /// </summary>
    public class WindowManager
    {
        public static WindowManager Instance { get; private set; }

        readonly List<UiWindow> stack = new List<UiWindow>(); // last one is on top
        readonly VisualElement backdrop;
        bool holdingPause;

        /// <summary>Layer that modals are added to.</summary>
        public VisualElement Layer { get; }
        /// <summary>Modal template (UI/Templates/Modal.uxml).</summary>
        public VisualTreeAsset ModalTemplate { get; }

        public UiWindow Top => stack.Count > 0 ? stack[stack.Count - 1] : null;
        public bool AnyOpen => stack.Count > 0;

        /// <summary>The map is not clickable while a modal window is open.</summary>
        public bool BlocksWorld
        {
            get
            {
                foreach (var w in stack)
                    if (w.IsModal) return true;
                return false;
            }
        }

        /// <summary>When a window opens, closes or is brought to front.</summary>
        public event Action Changed;

        public WindowManager(VisualElement layer, VisualElement backdrop, VisualTreeAsset modalTemplate)
        {
            Instance = this;
            Layer = layer;
            ModalTemplate = modalTemplate;
            this.backdrop = backdrop;
            backdrop.Show(false);
            // Pressing and releasing in the same place is a click; only count clicks on the backdrop itself.
            backdrop.RegisterCallback<ClickEvent>(OnBackdropClick);
        }

        /// <summary>When the UI shuts down: closes the windows and releases the time pause it holds.</summary>
        public void Dispose()
        {
            CloseAll();
            SetPause(false);
            if (Instance == this) Instance = null;
        }

        /// <summary>Attaches the window to the manager; it starts closed.</summary>
        public T Add<T>(T window) where T : UiWindow
        {
            window.Attach(this);
            return window;
        }

        public bool IsOpen(UiWindow window) => stack.Contains(window);

        /// <summary>Opens the window; if it is already open, brings it to front.</summary>
        public void Open(UiWindow window)
        {
            if (window == null) return;
            if (stack.Remove(window))
            {
                stack.Add(window);
            }
            else
            {
                stack.Add(window);
                window.Root.Show(true);
                window.OnOpened();
            }
            Arrange();
        }

        public void Close(UiWindow window)
        {
            if (window == null || !stack.Remove(window)) return;
            window.Root.Show(false);
            window.OnClosed();
            if (window.DestroyOnClose) window.Root.RemoveFromHierarchy();
            Arrange();
        }

        /// <summary>Called when the behaviour of an open window (e.g. PausesTime) changes.</summary>
        public void Refresh(UiWindow window)
        {
            if (IsOpen(window)) Arrange();
        }

        public void CloseAll()
        {
            foreach (var w in stack.ToArray()) Close(w);
        }

        /// <summary>
        /// Esc / back button. The top window closes if it allows it. If any window is open the key counts
        /// as consumed (true); otherwise returns false and the key can be used for something else.
        /// </summary>
        public bool HandleBack()
        {
            var top = Top;
            if (top == null) return false;
            if (top.CloseOnBack) Close(top);
            return true;
        }

        void OnBackdropClick(ClickEvent e)
        {
            if (e.target != backdrop) return;
            var target = TopModal();
            if (target != null && target.CloseOnOutsideClick) Close(target);
        }

        UiWindow TopModal()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
                if (stack[i].IsModal) return stack[i];
            return null;
        }

        /// <summary>
        /// Matches the draw order to the stack and puts the backdrop right behind the topmost modal window.
        /// Only windows in the window layer (stacked on top of each other) are reordered: for a window in the layout
        /// flow (the settlement menu on the left) the sibling order also sets its flexbox position, so it is left alone.
        /// </summary>
        void Arrange()
        {
            var topModal = TopModal();
            bool pause = false;
            foreach (var w in stack)
            {
                if (w.Root.parent == Layer) w.Root.BringToFront();
                pause |= w.PausesTime;
            }
            backdrop.Show(topModal != null);
            if (topModal != null && topModal.Root.parent == backdrop.parent) backdrop.PlaceBehind(topModal.Root);
            SetPause(pause);
            Changed?.Invoke();
        }

        void SetPause(bool pause)
        {
            var time = GameTime.Instance;
            if (pause == holdingPause || !time) return;
            holdingPause = pause;
            if (pause) time.PushModalPause();
            else time.PopModalPause();
        }
    }
}
