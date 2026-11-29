using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Fargolar
{
    /// <summary>
    /// Karar penceresi: başlık, metin ve seçenekler (ava çıkma, teklifler, olaylar). Oyundaki tek kipli
    /// pencere türü: arkası kararır, harita tıklanmaz, zaman durur. Seçenek pencereyi kapatıp işini yapar.
    /// Dışarı tıklamak kapatmaz; Esc yalnız <see cref="Cancelable"/> ise kapatır (hiçbir seçenek çalışmaz).
    /// Görünüm parşömen: kâğıt arka plan, üstte ve altta rulo, mühür (Docs/ArayuzResimleri.md).
    /// Resimler yoksa düz krem renkle çizilir.
    /// </summary>
    public class Dialog : UiWindow
    {
        static readonly Color ParchmentColor = new Color(0.89f, 0.83f, 0.69f, 1f);
        static readonly Color InkColor = new Color(0.23f, 0.16f, 0.10f, 1f);

        const float PaperWidth = 640f;
        /// <summary>Kâğıt resminin kenar payları ekranda ne kadar küçülsün (büyük = ince kenar).</summary>
        const float PaperBorderScale = 2f;
        const float RollHeight = 64f;
        /// <summary>Rulonun kâğıttan iki yana taşan kısmı (çubuk ve tokmak).</summary>
        const float RollOverhang = 56f;
        const float SealSize = 76f;
        const int SidePadding = 48;

        TextMeshProUGUI title;
        TextMeshProUGUI body;
        RectTransform buttons;

        /// <summary>false: oyuncu bir seçenek seçmek zorunda.</summary>
        public bool Cancelable { get; set; } = true;

        public override bool Modal => true;
        public override bool CloseOnBack => Cancelable;
        public override bool CloseOnOutsideClick => false;
        public override bool DestroyOnClose => true;
        protected override float Width => PaperWidth;
        protected override Color Background => ParchmentColor;

        /// <summary>
        /// Örnek: <c>Dialog.Show("Ava çık", "...", ("Ava çık", party.StartHunt), ("Vazgeç", null));</c>
        /// Seçenek verilmezse tek bir "Tamam" çıkar. İki seçenek yan yana, daha fazlası alt alta dizilir.
        /// </summary>
        public static Dialog Show(string title, string body, params (string label, Action onChoose)[] options)
        {
            var dialog = WindowManager.Instance.Create<Dialog>();
            dialog.title.text = title;
            dialog.body.text = body;
            dialog.body.gameObject.SetActive(!string.IsNullOrEmpty(body));
            if (options == null || options.Length == 0) options = new[] { ("Tamam", (Action)null) };

            if (options.Length <= 2) UiKit.HLayout(dialog.buttons.gameObject, 0, 12f).childForceExpandWidth = true;
            else UiKit.VLayout(dialog.buttons.gameObject, 0, 8f);
            foreach (var (label, onChoose) in options)
            {
                var button = UiKit.Button(dialog.buttons, label, () =>
                {
                    dialog.Close();
                    onChoose?.Invoke();
                });
                StyleButton(button);
            }

            dialog.Open();
            return dialog;
        }

        protected override void Build()
        {
            bool parchment = UiArt.Paper && UiArt.Roll;
            var content = AddContent(32, 14f);
            title = UiKit.Text(content, "", 34f, TextAlignmentOptions.Top, FontStyles.Bold);
            title.color = InkColor;
            body = UiKit.Text(content, "", 23f);
            body.color = InkColor;
            buttons = UiKit.Rect("Butonlar", content);
            if (!parchment) return;

            BackgroundImage.sprite = UiArt.Paper;
            BackgroundImage.type = Image.Type.Sliced;
            BackgroundImage.pixelsPerUnitMultiplier = PaperBorderScale;
            BackgroundImage.color = Color.white;

            // Yazı rulolara ve mühre değmesin
            float top = UiArt.Seal ? RollHeight * 0.3f + SealSize + 12f : RollHeight * 0.5f + 20f;
            content.GetComponent<VerticalLayoutGroup>().padding =
                new RectOffset(SidePadding, SidePadding, Mathf.RoundToInt(top), Mathf.RoundToInt(RollHeight * 0.5f + 20f));

            // Süsler en son eklenir ki kâğıdın ve yazının üstünde çizilsin
            AddRoll("RuloUst", 1f);
            AddRoll("RuloAlt", 0f);
            if (UiArt.Seal) AddSeal();
        }

        /// <summary>Rulo kâğıdın üst ya da alt kenarına ortalanır; iki yana taşar, boyu kâğıda göre esner.</summary>
        void AddRoll(string name, float edge)
        {
            var roll = AddDecoration(name, UiArt.Roll);
            var image = roll.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = UiArt.Roll.rect.height / RollHeight;
            roll.anchorMin = new Vector2(0f, edge);
            roll.anchorMax = new Vector2(1f, edge);
            roll.pivot = new Vector2(0.5f, 0.5f);
            roll.anchoredPosition = Vector2.zero;
            roll.sizeDelta = new Vector2(RollOverhang * 2f, RollHeight);
        }

        /// <summary>Mühür üst rulonun hemen altında, ortada.</summary>
        void AddSeal()
        {
            var seal = AddDecoration("Muhur", UiArt.Seal);
            seal.GetComponent<Image>().preserveAspect = true;
            seal.anchorMin = seal.anchorMax = new Vector2(0.5f, 1f);
            seal.pivot = new Vector2(0.5f, 1f);
            seal.anchoredPosition = new Vector2(0f, -RollHeight * 0.3f);
            seal.sizeDelta = new Vector2(SealSize, SealSize);
        }

        /// <summary>Dizilime katılmayan, tıklamayı engellemeyen süs resmi.</summary>
        RectTransform AddDecoration(string name, Sprite sprite)
        {
            var rect = UiKit.Rect(name, transform);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return rect;
        }

        /// <summary>Buton resmi varsa ahşap butona çevirir; üstüne gelme ve basma hâllerini renk tonu verir.</summary>
        static void StyleButton(Button button)
        {
            var sprite = UiArt.Button;
            if (!sprite || !(button.targetGraphic is Image image)) return;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = sprite.rect.height / Mathf.Max(1f, LayoutUtility.GetPreferredHeight(image.rectTransform));
            image.color = Color.white;
        }
    }
}
