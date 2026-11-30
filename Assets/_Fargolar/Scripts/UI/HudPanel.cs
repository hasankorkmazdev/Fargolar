using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Ekran kenarında sürekli duran, yarı saydam bilgi paneli (HUD paneli): görevler, ileride takipteki
    /// birlikler, olaylar vb. Pencerelerden (<see cref="UiWindow"/>) farkı: oyunu durdurmaz, yığına girmez,
    /// Esc ile kapanmaz. <see cref="HudColumn.Add{T}"/> ile kurulur; aynı sütundaki paneller alt alta dizilir.
    /// Başlığa tıklamak paneli katlar/açar. Şablon UI/Pencereler/HudPaneli.uxml; alt sınıf <see cref="Build"/>'de
    /// içeriği kurar, <see cref="Refresh"/>'te günceller.
    /// </summary>
    public abstract class HudPanel
    {
        protected abstract string Title { get; }
        /// <summary>Kaç milisaniyede bir <see cref="Refresh"/> çağrılır (gerçek zaman). 0: yalnız elle.</summary>
        protected virtual long RefreshIntervalMs => 250;

        public VisualElement Root { get; private set; }
        /// <summary>İçeriğin kurulduğu alan: dikey dizili, kenar boşluklu.</summary>
        protected VisualElement Body { get; private set; }
        public bool Collapsed { get; private set; }

        Label titleLabel;
        string customTitle;

        internal void Setup(VisualElement root)
        {
            Root = root;
            titleLabel = root.Need<Label>("baslik");
            Body = root.Need("icerik");
            root.Need("baslik-satiri").RegisterCallback<ClickEvent>(_ => SetCollapsed(!Collapsed));

            Build();
            UpdateTitle();
            Refresh();
            // UI Toolkit'in zamanlayıcısı: panel arayüzde durdukça çalışır (MonoBehaviour.Update gerekmez).
            if (RefreshIntervalMs > 0)
                root.schedule.Execute(() => { if (!Collapsed) Refresh(); }).Every(RefreshIntervalMs);
        }

        protected abstract void Build();
        protected virtual void Refresh() { }

        /// <summary>İçeriği hemen günceller (veri değişince olay üzerinden çağrılabilir).</summary>
        public void RefreshNow() => Refresh();

        public void SetCollapsed(bool collapsed)
        {
            Collapsed = collapsed;
            Body.Show(!collapsed);
            UpdateTitle();
        }

        /// <summary>Başlığı değiştirir (ör. sayı eklemek için).</summary>
        protected void SetTitle(string text)
        {
            customTitle = text;
            UpdateTitle();
        }

        void UpdateTitle()
        {
            string marker = Collapsed ? "+" : "–";
            titleLabel.text = $"{customTitle ?? Title}  <color=#9c917e>{marker}</color>";
        }

        // ---------------------------------------------------------------- İçerik yardımcıları

        /// <summary>Panel metni için etiket.</summary>
        protected Label AddText() => UiKit.Label(Body, "", "hud-panel__metin");

        /// <summary>
        /// "• madde" satırı. Uzun satır kayınca alt satır yazının hizasından devam eder (asılı girinti).
        /// Tamamlanan madde soluk ve üstü çizili görünür.
        /// </summary>
        public static string Bullet(string text, bool done = false, string detail = null)
        {
            string body = done ? $"<color=#a9a190><s>{text}</s></color>" : text;
            if (!string.IsNullOrEmpty(detail))
                body += $"\n<size=85%><color=#cbc1ad>{detail}</color></size>";
            return $"•<indent=1em>{body}</indent>";
        }
    }

    /// <summary>
    /// Ekranın bir kenarındaki HUD paneli sütunu (UXML'deki "sag-sutun"). Paneller eklendiği sırayla alt alta
    /// dizilir, sütunun boyu içeriğe göre uzar.
    /// </summary>
    public class HudColumn
    {
        readonly VisualElement column;
        readonly VisualTreeAsset template;

        public HudColumn(VisualElement column, VisualTreeAsset template)
        {
            this.column = column;
            this.template = template;
        }

        public T Add<T>() where T : HudPanel, new()
        {
            var panel = new T();
            panel.Setup(UiKit.Clone(template, column));
            return panel;
        }
    }
}
