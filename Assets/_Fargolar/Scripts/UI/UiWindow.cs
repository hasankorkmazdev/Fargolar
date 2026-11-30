using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Base of all windows (View/Controller pattern): wraps an element of the UI (<see cref="Root"/>), fills its
    /// content and picks its behaviour through the properties below. Structure lives in UXML, styling in USS.
    /// Opening, closing, ordering, the backdrop and pausing time are handled by <see cref="WindowManager"/>.
    /// </summary>
    public abstract class UiWindow
    {
        /// <summary>
        /// Shows the backdrop behind it; the map and the UI behind it are not clickable. Only windows that ask the
        /// player for a decision (<see cref="Modal"/>) are modal; windows such as settlement or skills do not block the map.
        /// </summary>
        public virtual bool IsModal => false;
        /// <summary>Game time stops while it is open.</summary>
        public virtual bool PausesTime => true;
        /// <summary>Esc (the back button on mobile) closes it.</summary>
        public virtual bool CloseOnBack => true;
        /// <summary>For a modal window: clicking outside it (on the backdrop) closes it.</summary>
        public virtual bool CloseOnOutsideClick => true;
        /// <summary>Removed from the UI when closed (for one-off windows, e.g. <see cref="Modal"/>).</summary>
        public virtual bool DestroyOnClose => false;

        /// <summary>The window's root element in the UI; this is what gets shown, hidden and brought to front.</summary>
        public VisualElement Root { get; }
        public bool IsOpen => Manager != null && Manager.IsOpen(this);
        protected WindowManager Manager { get; private set; }

        protected UiWindow(VisualElement root)
        {
            Root = root;
        }

        internal void Attach(WindowManager manager)
        {
            Manager = manager;
            Root.Show(false);
        }

        /// <summary>When the window opens (not called when an already open window is brought to front).</summary>
        protected internal virtual void OnOpened() { }
        protected internal virtual void OnClosed() { }

        public void Open() => Manager.Open(this);
        public void Close() => Manager.Close(this);

        /// <summary>Closes it if it is on top; otherwise opens it or brings it to front.</summary>
        public void Toggle()
        {
            if (Manager.Top == this) Close();
            else Open();
        }
    }
}
