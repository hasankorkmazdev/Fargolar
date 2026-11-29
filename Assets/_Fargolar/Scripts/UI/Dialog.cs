using System;
using TMPro;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Karar penceresi: başlık, metin ve seçenekler (ava çıkma, teklifler, olaylar). Oyundaki tek kipli
    /// pencere türü: arkası kararır, harita tıklanmaz, zaman durur. Seçenek pencereyi kapatıp işini yapar.
    /// Dışarı tıklamak kapatmaz; Esc yalnız <see cref="Cancelable"/> ise kapatır (hiçbir seçenek çalışmaz).
    /// Görünüm parşömen olacak (Docs/ArayuzResimleri.md); resimler gelene kadar düz renkli yer tutucu.
    /// </summary>
    public class Dialog : UiWindow
    {
        static readonly Color ParchmentColor = new Color(0.89f, 0.83f, 0.69f, 1f);
        static readonly Color InkColor = new Color(0.23f, 0.16f, 0.10f, 1f);

        TextMeshProUGUI title;
        TextMeshProUGUI body;
        RectTransform buttons;

        /// <summary>false: oyuncu bir seçenek seçmek zorunda.</summary>
        public bool Cancelable { get; set; } = true;

        public override bool Modal => true;
        public override bool CloseOnBack => Cancelable;
        public override bool CloseOnOutsideClick => false;
        public override bool DestroyOnClose => true;
        protected override float Width => 640f;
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
                UiKit.Button(dialog.buttons, label, () =>
                {
                    dialog.Close();
                    onChoose?.Invoke();
                });
            }

            dialog.Open();
            return dialog;
        }

        protected override void Build()
        {
            var content = AddContent(32, 14f);
            title = UiKit.Text(content, "", 34f, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            title.color = InkColor;
            body = UiKit.Text(content, "", 23f);
            body.color = InkColor;
            buttons = UiKit.Rect("Butonlar", content);
        }
    }
}
