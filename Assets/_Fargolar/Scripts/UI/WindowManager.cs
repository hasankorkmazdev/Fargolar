using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Pencereleri yığın olarak yönetir: son açılan en üstte. Kipli (modal) pencere açıkken arkası kararır,
    /// harita girdisi kapanır; zaman durduran bir pencere açık kaldıkça zaman durur.
    /// Esc / geri tuşu ya da karartmaya tıklamak en üstteki pencereyi kapatır (pencere izin veriyorsa).
    /// Karartma ve ortadaki pencereler UXML'deki pencere katmanındadır ("pencereler").
    /// </summary>
    public class WindowManager
    {
        public static WindowManager Instance { get; private set; }

        readonly List<UiWindow> stack = new List<UiWindow>(); // sondaki en üstte
        readonly VisualElement dimmer;
        bool holdingPause;

        /// <summary>Karar pencerelerinin eklendiği katman.</summary>
        public VisualElement Layer { get; }
        /// <summary>Karar penceresi şablonu (UI/Pencereler/KararPenceresi.uxml).</summary>
        public VisualTreeAsset DialogTemplate { get; }

        public UiWindow Top => stack.Count > 0 ? stack[stack.Count - 1] : null;
        public bool AnyOpen => stack.Count > 0;

        /// <summary>Açık bir kipli pencere varsa harita tıklanmaz.</summary>
        public bool BlocksWorld
        {
            get
            {
                foreach (var w in stack)
                    if (w.Modal) return true;
                return false;
            }
        }

        /// <summary>Bir pencere açılınca, kapanınca ya da öne gelince.</summary>
        public event Action Changed;

        public WindowManager(VisualElement layer, VisualElement dimmer, VisualTreeAsset dialogTemplate)
        {
            Instance = this;
            Layer = layer;
            DialogTemplate = dialogTemplate;
            this.dimmer = dimmer;
            dimmer.Show(false);
            // Basıp aynı yerde bırakmak tıklamadır; yalnız karartmanın kendisine yapılanı say.
            dimmer.RegisterCallback<ClickEvent>(OnDimmerClick);
        }

        /// <summary>Arayüz kapanırken: pencereleri kapatır, tuttuğu zaman durdurmasını bırakır.</summary>
        public void Dispose()
        {
            CloseAll();
            SetPause(false);
            if (Instance == this) Instance = null;
        }

        /// <summary>Pencereyi yöneticiye bağlar; kapalı başlar.</summary>
        public T Add<T>(T window) where T : UiWindow
        {
            window.Attach(this);
            return window;
        }

        public bool IsOpen(UiWindow window) => stack.Contains(window);

        /// <summary>Açar; zaten açıksa öne getirir.</summary>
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

        /// <summary>Açık bir pencerenin davranışı (örn. PausesTime) değişince çağrılır.</summary>
        public void Refresh(UiWindow window)
        {
            if (IsOpen(window)) Arrange();
        }

        public void CloseAll()
        {
            foreach (var w in stack.ToArray()) Close(w);
        }

        /// <summary>
        /// Esc / geri tuşu. En üstteki pencere izin veriyorsa kapanır. Açık pencere varsa tuş
        /// harcanmış sayılır (true); yoksa false döner ve tuş başka işe kullanılabilir.
        /// </summary>
        public bool HandleBack()
        {
            var top = Top;
            if (top == null) return false;
            if (top.CloseOnBack) Close(top);
            return true;
        }

        void OnDimmerClick(ClickEvent e)
        {
            if (e.target != dimmer) return;
            var target = TopModal();
            if (target != null && target.CloseOnOutsideClick) Close(target);
        }

        UiWindow TopModal()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
                if (stack[i].Modal) return stack[i];
            return null;
        }

        /// <summary>
        /// Çizim sırasını yığına uydurur, karartmayı en üstteki kipli pencerenin hemen arkasına koyar.
        /// Yalnız pencere katmanındaki (üst üste duran) pencerelerin sırası değişir: akış içindeki bir pencerenin
        /// (soldaki yerleşim menüsü) kardeş sırası flexbox'ta konumunu da belirler, ona dokunulmaz.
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
            dimmer.Show(topModal != null);
            if (topModal != null && topModal.Root.parent == dimmer.parent) dimmer.PlaceBehind(topModal.Root);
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
