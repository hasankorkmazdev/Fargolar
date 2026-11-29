using UnityEngine;
using UnityEngine.UI;

namespace Fargolar
{
    /// <summary>
    /// Ekranın ortasında açılan pencerelerin temeli. Pencere <see cref="WindowManager.Create{T}"/> ile
    /// bir kez kurulur, Open/Close ile açılıp kapanır. Sıralama, karartma ve zamanı durdurma yöneticidedir;
    /// pencere yalnız içeriğini kurar ve davranışını aşağıdaki özelliklerle seçer.
    /// </summary>
    public abstract class UiWindow : MonoBehaviour
    {
        /// <summary>
        /// Arkası kararır; harita ve arkadaki arayüz tıklanmaz. Yalnız oyuncudan karar isteyen pencereler
        /// (<see cref="Dialog"/>) kiplidir; yerleşim, yetenekler gibi pencereler haritayı kapatmaz.
        /// </summary>
        public virtual bool Modal => false;
        /// <summary>Açıkken oyun zamanı durur.</summary>
        public virtual bool PausesTime => true;
        /// <summary>Esc (mobilde geri tuşu) kapatır.</summary>
        public virtual bool CloseOnBack => true;
        /// <summary>Kipli pencerede: dışarıya (karartmaya) tıklamak kapatır.</summary>
        public virtual bool CloseOnOutsideClick => true;
        /// <summary>Kapanınca yok edilir (tek seferlik pencereler için, örn. <see cref="Dialog"/>).</summary>
        public virtual bool DestroyOnClose => false;
        protected virtual float Width => 760f;

        public bool IsOpen => Manager && Manager.IsOpen(this);
        protected WindowManager Manager { get; private set; }
        /// <summary>Pencerelerin yerleştiği alan (tüm ekran, arayüz ölçeğinde).</summary>
        protected Rect Area => ((RectTransform)transform.parent).rect;

        /// <summary>Arka plan. Opak: arkadaki harita yazıları pencerenin arkasından görünmesin.</summary>
        protected virtual Color Background => new Color(UiKit.PanelColor.r, UiKit.PanelColor.g, UiKit.PanelColor.b, 1f);

        /// <summary>Pencerenin arka plan resmi; alt sınıf Build içinde sprite verebilir.</summary>
        protected Image BackgroundImage { get; private set; }

        internal void Setup(WindowManager manager)
        {
            Manager = manager;
            BackgroundImage = gameObject.AddComponent<Image>();
            BackgroundImage.color = Background;
            UiKit.VLayout(gameObject, 0, 0f);
            Place((RectTransform)transform);
            Build();
        }

        /// <summary>Pencerenin ekrandaki yeri. Varsayılan: ortada, Width genişliğinde, boyu içeriğe göre.</summary>
        protected virtual void Place(RectTransform rect)
        {
            var center = new Vector2(0.5f, 0.5f);
            UiKit.Place(rect, center, center, center, Vector2.zero, new Vector2(Width, 0f));
            UiKit.FitHeight(gameObject);
        }

        /// <summary>İçeriği bir kez kurar. Pencerenin kendisi dikey dizilir, boşluksuzdur.</summary>
        protected abstract void Build();
        /// <summary>Pencere açıldığında (zaten açıkken öne getirilince çağrılmaz).</summary>
        protected internal virtual void OnOpened() { }
        protected internal virtual void OnClosed() { }

        public void Open() => Manager.Open(this);
        public void Close() => Manager.Close(this);

        /// <summary>En üstteyse kapatır; değilse açar ya da öne getirir.</summary>
        public void Toggle()
        {
            if (Manager.Top == this) Close();
            else Open();
        }

        /// <summary>Kenar boşluklu içerik alanı ekler.</summary>
        protected RectTransform AddContent(int padding = 28, float spacing = 12f)
        {
            var content = UiKit.Rect("Icerik", transform);
            UiKit.VLayout(content.gameObject, padding, spacing);
            return content;
        }
    }
}
