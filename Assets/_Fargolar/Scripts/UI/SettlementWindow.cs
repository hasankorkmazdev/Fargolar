using System;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Yerleşim menüsü: birlik bir yerleşime girince solda açılır. Yukarıdan aşağı: ad, kenardan kenara resim,
    /// küçük yazıyla açıklama, belirgin bir çizgi ve altında seçenekler. Kipli değil: harita açık kalır,
    /// haritaya tıklamak birliği yola çıkarır ve menü kapanır. Yapı UI/Arayuz.uxml'de ("yerlesim").
    /// Resmin boyunu flexbox ayarlar (Ortak.uss: .yerlesim__resim): yazı ve seçeneklerden artan yeri alır.
    /// </summary>
    public class SettlementWindow : UiWindow
    {
        readonly Label title;
        readonly VisualElement image;
        readonly Label subtitle;
        readonly Label body;
        readonly VisualElement options;

        public Settlement Current { get; private set; }
        /// <summary>"Burada bekle" seçildi: menü açıkken de zaman akar.</summary>
        public bool Waiting { get; private set; }

        public override bool PausesTime => !Waiting;

        public SettlementWindow(VisualElement root) : base(root)
        {
            title = root.Need<Label>("yerlesim-baslik");
            image = root.Need("yerlesim-resim");
            subtitle = root.Need<Label>("yerlesim-alt-baslik");
            body = root.Need<Label>("yerlesim-metin");
            options = root.Need("yerlesim-secenekler");
        }

        /// <summary>Yerleşimi gösterir; menü açıksa içeriği değiştirir.</summary>
        public void Show(Settlement settlement)
        {
            if (!settlement) return;
            if (settlement != Current && Waiting)
            {
                Waiting = false;
                if (IsOpen) Manager.Refresh(this);
            }
            Current = settlement;
            Open();
            Refresh();
        }

        protected internal override void OnOpened()
        {
            if (Party.Instance) Party.Instance.StateChanged += OnPartyStateChanged;
            if (GameTime.Instance) GameTime.Instance.HourPassed += OnHourPassed;
        }

        protected internal override void OnClosed()
        {
            if (Party.Instance) Party.Instance.StateChanged -= OnPartyStateChanged;
            if (GameTime.Instance) GameTime.Instance.HourPassed -= OnHourPassed;
            Current = null;
            Waiting = false;
        }

        /// <summary>Beklerken depo ve yük değişir; bilgiler saat başı tazelenir.</summary>
        void OnHourPassed()
        {
            if (Waiting) Refresh();
        }

        void SetWaiting(bool waiting)
        {
            if (Waiting == waiting) return;
            Waiting = waiting;
            MessageLog.Post(waiting ? $"Bekleniyor: {Current.DisplayName}" : "Beklemeye son verildi.");
            Manager.Refresh(this); // zaman durdurma yeniden hesaplanır
            Refresh();
        }

        /// <summary>Birlik yola ya da ava çıkınca yerleşimden ayrılmış olur; menü kapanır.</summary>
        void OnPartyStateChanged()
        {
            var p = Party.Instance;
            if (p.State != PartyState.Bekliyor || p.CurrentSettlement != Current) Close();
        }

        public void Refresh()
        {
            var s = Current;
            var p = Party.Instance;
            if (!s || !p) return;

            var village = s.GetComponent<Village>();
            title.text = s.DisplayName;
            subtitle.text = $"{s.TypeName} · {s.Faction}";
            options.Clear();

            var sb = new StringBuilder();
            sb.AppendLine(s.Description);

            if (village)
            {
                bool here = p.CurrentSettlement == s && p.State == PartyState.Bekliyor;
                sb.AppendLine();
                sb.AppendLine($"<b>Nüfus:</b> {village.Population} kişi (köyde {village.Residents}, birlikte {p.Members})");
                sb.AppendLine($"<b>Köy deposu:</b> {village.Food:0} erzak · günde {village.DailyNeed:0} gider");
                sb.AppendLine($"<b>Birliğin yükü:</b> {p.CarriedFood:0} erzak");
                sb.AppendLine();
                sb.AppendLine($"<b>Aşama: {village.StageName}</b>");
                foreach (var need in village.SurvivalNeeds())
                {
                    string mark = need.Met ? "<color=#9fd37a>[Var]</color>" : "<color=#e8906e>[Yok]</color>";
                    sb.AppendLine($"{mark} {need.Name}: {need.Status}");
                }
                if (!here) sb.AppendLine().AppendLine("<i>Depo işlemleri için birlik köyde beklemeli.</i>");

                AddOption("Erzakı depoya bırak (birlikte 2 günlük kalır)", () =>
                {
                    float amount = p.UnloadToVillage(village, 2f);
                    MessageLog.Post(amount >= 0.5f ? $"Köy deposuna {amount:0} erzak bırakıldı." : "Bırakılacak fazla erzak yok.");
                    Refresh();
                }, here && p.CarriedFood > p.Members * 2f + 0.5f);

                AddOption("Depodan 3 günlük erzak al", () =>
                {
                    float amount = p.LoadFromVillage(village, 3f);
                    MessageLog.Post($"Depodan {amount:0} erzak alındı.");
                    Refresh();
                }, here && village.Food >= 1f);

                AddOption("Ava çık", () => Decisions.StartHunt(p), here && p.CanHunt);

                if (Waiting && here) sb.AppendLine().AppendLine("<i>Köyde bekleniyor; zaman akıyor.</i>");
                AddOption(Waiting ? "Beklemeyi bırak" : "Burada bekle", () => SetWaiting(!Waiting), here);
            }
            else
            {
                AddOption("Ticaret yap (henüz yok)", null, false);
            }

            AddOption("Ayrıl", Close, true);
            body.text = sb.ToString().TrimEnd();
            ShowVisitImage(s);
        }

        /// <summary>
        /// Yerleşimin resmi, en-boy oranı bozulmadan alanı doldurur (background-size: cover), taşan kısım kırpılır.
        /// VisitImageFocus dikeyde hangi kısmın görüneceğini seçer: 0 alt, 0.5 orta, 1 üst.
        /// </summary>
        void ShowVisitImage(Settlement s)
        {
            var texture = s.VisitImage;
            image.Show(texture);
            if (!texture) return;
            image.style.backgroundImage = new StyleBackground(texture);
            image.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top,
                Length.Percent((1f - s.VisitImageFocus) * 100f));
        }

        void AddOption(string label, Action action, bool enabled)
        {
            var button = UiKit.Button(options, label, action, "yerlesim__secenek");
            button.SetEnabled(enabled);
        }
    }
}
