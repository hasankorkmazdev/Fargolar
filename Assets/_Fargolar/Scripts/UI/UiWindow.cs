using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Pencerelerin temeli (View/Controller deseni): arayüzdeki bir öğeyi (<see cref="Root"/>) sarar, içeriğini
    /// doldurur ve davranışını aşağıdaki özelliklerle seçer. Yapı UXML'de, görünüm USS'te durur.
    /// Açma kapama, sıralama, karartma ve zaman durdurma <see cref="WindowManager"/>'dadır.
    /// </summary>
    public abstract class UiWindow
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
        /// <summary>Kapanınca arayüzden çıkarılır (tek seferlik pencereler için, örn. <see cref="Dialog"/>).</summary>
        public virtual bool DestroyOnClose => false;

        /// <summary>Pencerenin arayüzdeki kök öğesi; açılıp kapanan ve öne getirilen budur.</summary>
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
    }
}
