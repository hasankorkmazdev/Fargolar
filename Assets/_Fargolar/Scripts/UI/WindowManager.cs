using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fargolar
{
    /// <summary>
    /// Pencereleri yığın olarak yönetir: son açılan en üstte. Kipli (modal) pencere açıkken arkası kararır,
    /// harita girdisi kapanır; zaman durduran bir pencere açık kaldıkça zaman durur.
    /// Esc / geri tuşu ya da karartmaya tıklamak en üstteki pencereyi kapatır (pencere izin veriyorsa).
    /// </summary>
    public class WindowManager : MonoBehaviour, IPointerClickHandler
    {
        public static WindowManager Instance { get; private set; }

        static readonly Color DimmerColor = new Color(0f, 0f, 0f, 0.55f);

        readonly List<UiWindow> stack = new List<UiWindow>(); // sondaki en üstte
        RectTransform dimmer;
        bool holdingPause;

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

        /// <summary>Arayüzün üstüne tüm ekranı kaplayan pencere katmanı kurar.</summary>
        public static WindowManager CreateLayer(Transform canvas)
        {
            var layer = UiKit.Rect("Pencereler", canvas);
            UiKit.Stretch(layer);
            return layer.gameObject.AddComponent<WindowManager>();
        }

        void Awake()
        {
            Instance = this;
            dimmer = UiKit.Panel("Karartma", transform, DimmerColor);
            UiKit.Stretch(dimmer);
            dimmer.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (holdingPause && GameTime.Instance) GameTime.Instance.PopModalPause();
            if (Instance == this) Instance = null;
        }

        /// <summary>Pencereyi kurar; kapalı başlar.</summary>
        public T Create<T>() where T : UiWindow
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var window = go.AddComponent<T>();
            window.Setup(this);
            go.SetActive(false);
            return window;
        }

        public bool IsOpen(UiWindow window) => stack.Contains(window);

        /// <summary>Açar; zaten açıksa öne getirir.</summary>
        public void Open(UiWindow window)
        {
            if (!window) return;
            if (stack.Remove(window))
            {
                stack.Add(window);
            }
            else
            {
                stack.Add(window);
                window.gameObject.SetActive(true);
                window.OnOpened();
            }
            Arrange();
        }

        public void Close(UiWindow window)
        {
            if (!window || !stack.Remove(window)) return;
            window.gameObject.SetActive(false);
            window.OnClosed();
            if (window.DestroyOnClose) Destroy(window.gameObject);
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
            if (!top) return false;
            if (top.CloseOnBack) Close(top);
            return true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // Pencere içindeki boş yerlere tıklamalar da buraya çıkar; yalnız karartmaya basılıp bırakılanı say.
            if (eventData.rawPointerPress != dimmer.gameObject) return;
            if (eventData.pointerCurrentRaycast.gameObject != dimmer.gameObject) return;
            var target = TopModal();
            if (target && target.CloseOnOutsideClick) Close(target);
        }

        UiWindow TopModal()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
                if (stack[i].Modal) return stack[i];
            return null;
        }

        /// <summary>Görünüm sırasını yığına uydurur, karartmayı en üstteki kipli pencerenin altına koyar.</summary>
        void Arrange()
        {
            var topModal = TopModal();
            bool pause = false;
            foreach (var w in stack)
            {
                if (w == topModal) dimmer.SetAsLastSibling();
                w.transform.SetAsLastSibling();
                pause |= w.PausesTime;
            }
            dimmer.gameObject.SetActive(topModal);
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
