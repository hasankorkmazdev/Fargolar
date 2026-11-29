using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Fargolar
{
    /// <summary>
    /// Ekran kenarında sürekli duran, yarı saydam bilgi paneli (HUD paneli): görevler, ileride takipteki
    /// birlikler, olaylar vb. Pencerelerden (<see cref="UiWindow"/>) farkı: oyunu durdurmaz, yığına girmez,
    /// Esc ile kapanmaz. <see cref="HudColumn.Add{T}"/> ile kurulur; aynı sütundaki paneller alt alta dizilir.
    /// Başlığa tıklamak paneli katlar/açar. Alt sınıf <see cref="Build"/>'de içeriği kurar,
    /// <see cref="Refresh"/>'te günceller.
    /// </summary>
    public abstract class HudPanel : MonoBehaviour
    {
        /// <summary>Hafif saydam: arkadaki harita seçilsin, yazı okunsun.</summary>
        public static readonly Color Background = new Color(0.07f, 0.06f, 0.05f, 0.74f); // karlı zeminde de okunsun
        public static readonly Color HeaderColor = new Color(0.07f, 0.06f, 0.05f, 0.88f);

        protected abstract string Title { get; }
        /// <summary>Kaç saniyede bir <see cref="Refresh"/> çağrılır (gerçek zaman). 0: yalnız elle.</summary>
        protected virtual float RefreshInterval => 0.25f;

        /// <summary>İçeriğin kurulduğu alan: dikey dizili, kenar boşluklu.</summary>
        protected RectTransform Body { get; private set; }
        public bool Collapsed { get; private set; }

        TextMeshProUGUI titleText;
        float timer;

        internal void Setup()
        {
            var bg = gameObject.AddComponent<Image>();
            bg.color = Background;
            bg.raycastTarget = true; // panelin üstüne tıklamak haritaya geçmesin
            UiKit.VLayout(gameObject, 0, 0f);

            var header = UiKit.Panel("Baslik", transform, HeaderColor);
            UiKit.HLayout(header.gameObject, 12, 8f, TextAnchor.MiddleLeft).padding = new RectOffset(16, 16, 8, 8);
            var button = header.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SetCollapsed(!Collapsed));
            titleText = UiKit.Text(header, "", 24f, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            titleText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Body = UiKit.Rect("Icerik", transform);
            UiKit.VLayout(Body.gameObject, 16, 6f);

            Build();
            UpdateTitle();
            Refresh();
        }

        protected abstract void Build();
        protected virtual void Refresh() { }

        /// <summary>İçeriği hemen günceller (veri değişince olay üzerinden çağrılabilir).</summary>
        public void RefreshNow() => Refresh();

        public void SetCollapsed(bool collapsed)
        {
            Collapsed = collapsed;
            Body.gameObject.SetActive(!collapsed);
            UpdateTitle();
        }

        /// <summary>Başlığı değiştirir (ör. sayı eklemek için).</summary>
        protected void SetTitle(string text)
        {
            customTitle = text;
            UpdateTitle();
        }

        string customTitle;

        void UpdateTitle()
        {
            string marker = Collapsed ? "+" : "–";
            titleText.text = $"{customTitle ?? Title}  <color=#9c917e>{marker}</color>";
        }

        void Update()
        {
            if (RefreshInterval <= 0f || Collapsed) return;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = RefreshInterval;
            Refresh();
        }

        // ---------------------------------------------------------------- İçerik yardımcıları

        /// <summary>Madde işaretli liste satırları için metin alanı.</summary>
        protected TextMeshProUGUI AddText(float size = 21f)
        {
            var t = UiKit.Text(Body, "", size);
            return t;
        }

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
    /// Ekranın bir kenarındaki HUD paneli sütunu. Paneller eklendiği sırayla alt alta dizilir,
    /// sütunun boyu içeriğe göre uzar.
    /// </summary>
    public class HudColumn : MonoBehaviour
    {
        public static HudColumn Create(Transform parent, string name, bool right, float width, float top, float margin)
        {
            var rt = UiKit.Rect(name, parent);
            float x = right ? 1f : 0f;
            UiKit.Place(rt, new Vector2(x, 1f), new Vector2(x, 1f), new Vector2(x, 1f),
                new Vector2(right ? -margin : margin, -top), new Vector2(width, 0f));
            UiKit.VLayout(rt.gameObject, 0, 10f);
            UiKit.FitHeight(rt.gameObject);
            return rt.gameObject.AddComponent<HudColumn>();
        }

        public T Add<T>() where T : HudPanel
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var panel = go.AddComponent<T>();
            panel.Setup();
            return panel;
        }
    }
}
