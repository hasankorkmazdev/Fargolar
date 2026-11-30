using System;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Karar penceresi: başlık, metin ve seçenekler (ava çıkma, teklifler, olaylar). Oyundaki tek kipli
    /// pencere türü: arkası kararır, harita tıklanmaz, zaman durur. Seçenek pencereyi kapatıp işini yapar.
    /// Dışarı tıklamak kapatmaz; Esc yalnız <see cref="Cancelable"/> ise kapatır (hiçbir seçenek çalışmaz).
    /// Görünüm parşömen (UI/Pencereler/KararPenceresi.uxml, UI/Tema/Parsomen.uss); her karar şablonun yeni bir
    /// kopyasıdır, kapanınca arayüzden çıkarılır.
    /// </summary>
    public class Dialog : UiWindow
    {
        readonly Label title;
        readonly Label body;
        readonly VisualElement options;

        /// <summary>false: oyuncu bir seçenek seçmek zorunda.</summary>
        public bool Cancelable { get; set; } = true;

        public override bool Modal => true;
        public override bool CloseOnBack => Cancelable;
        public override bool CloseOnOutsideClick => false;
        public override bool DestroyOnClose => true;

        Dialog(VisualElement root) : base(root)
        {
            title = root.Need<Label>("baslik");
            body = root.Need<Label>("metin");
            options = root.Need("secenekler");
        }

        /// <summary>
        /// Örnek: <c>Dialog.Show("Ava çık", "...", ("Ava çık", party.StartHunt), ("Vazgeç", null));</c>
        /// Seçenek verilmezse tek bir "Tamam" çıkar. İki seçenek yan yana, daha fazlası alt alta dizilir.
        /// </summary>
        public static Dialog Show(string title, string body, params (string label, Action onChoose)[] options)
        {
            var manager = WindowManager.Instance;
            var dialog = manager.Add(new Dialog(UiKit.Clone(manager.DialogTemplate, manager.Layer)));
            dialog.title.text = title;
            dialog.body.text = body;
            dialog.body.Show(!string.IsNullOrEmpty(body));

            if (options == null || options.Length == 0) options = new[] { ("Tamam", (Action)null) };
            dialog.options.EnableInClassList("parsomen__secenekler--dikey", options.Length > 2);
            foreach (var (label, onChoose) in options)
            {
                UiKit.Button(dialog.options, label, () =>
                {
                    dialog.Close();
                    onChoose?.Invoke();
                }, "parsomen__secenek");
            }

            dialog.Open();
            return dialog;
        }

        /// <summary>Otomatik test için: i. seçeneğin butonuna basılmış gibi (sonuç bir sonraki karede).</summary>
        public void ChooseForTest(int index)
        {
            if (options.childCount > index && options[index] is Button button) UiKit.PressForTest(button);
        }
    }
}
