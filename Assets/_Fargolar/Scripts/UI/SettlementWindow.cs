using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fargolar
{
    /// <summary>
    /// Yerleşim menüsü: birlik bir yerleşime girince solda açılır. Yukarıdan aşağı: ad, kenardan kenara resim,
    /// küçük yazıyla açıklama, belirgin bir çizgi ve altında seçenekler. Kipli değil: harita açık kalır,
    /// haritaya tıklamak birliği yola çıkarır ve menü kapanır.
    /// </summary>
    public class SettlementWindow : UiWindow
    {
        /// <summary>Panelin genişliği. Hud, sol alttaki birlik panelini bu kadar sağa kaydırır.</summary>
        public const float PanelWidth = 560f;
        const float MaxImageHeight = 340f;
        const float MinImageHeight = 160f;
        const float DividerThickness = 3f;
        const int Padding = 24;

        RawImage image;
        LayoutElement imageLayout;
        TextMeshProUGUI title;
        TextMeshProUGUI subtitle;
        TextMeshProUGUI body;
        RectTransform options;

        public Settlement Current { get; private set; }
        /// <summary>"Burada bekle" seçildi: menü açıkken de zaman akar.</summary>
        public bool Waiting { get; private set; }

        protected override float Width => PanelWidth;
        public override bool PausesTime => !Waiting;

        /// <summary>Solda, üst çubuğun altından ekranın altına kadar.</summary>
        protected override void Place(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(PanelWidth, -Hud.TopBarHeight);
        }

        protected override void Build()
        {
            var header = AddContent(Padding, 0f);
            title = UiKit.Text(header, "", 36f, TextAlignmentOptions.TopLeft, FontStyles.Bold);

            // Resim kenardan kenara: içerik alanına değil, panelin kendisine eklenir
            image = UiKit.Rect("Resim", transform).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            imageLayout = image.gameObject.AddComponent<LayoutElement>();

            var content = AddContent(Padding, 10f);
            subtitle = UiKit.Text(content, "", 19f, TextAlignmentOptions.TopLeft, FontStyles.Italic);
            subtitle.color = UiKit.MutedTextColor;
            body = UiKit.Text(content, "", 20f);

            // Bilgiyi seçeneklerden ayıran belirgin çizgi
            var line = UiKit.Rect("Cizgi", content);
            UiKit.VLayout(line.gameObject, 0, 0f).padding = new RectOffset(0, 0, 8, 8);
            var divider = UiKit.Panel("Cizgi", line, UiKit.ButtonActiveColor, raycast: false);
            var size = divider.gameObject.AddComponent<LayoutElement>();
            size.minHeight = DividerThickness;
            size.preferredHeight = DividerThickness;

            options = UiKit.Rect("Secenekler", content);
            UiKit.VLayout(options.gameObject, 0, 8f);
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

        void OnDestroy()
        {
            if (Party.Instance) Party.Instance.StateChanged -= OnPartyStateChanged;
            if (GameTime.Instance) GameTime.Instance.HourPassed -= OnHourPassed;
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

            for (int i = options.childCount - 1; i >= 0; i--)
            {
                var child = options.GetChild(i);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }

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
            FitVisitImage(s);
        }

        /// <summary>
        /// Yerleşimin resmini adın altına koyar. Menü ekrana sığsın diye resim, yazı ve seçeneklerden
        /// artan yükseklik kadar olur (MinImageHeight ile MaxImageHeight arası).
        /// </summary>
        void FitVisitImage(Settlement s)
        {
            var texture = s.VisitImage;
            image.gameObject.SetActive(false);
            if (!texture) return;

            var rect = (RectTransform)transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            float free = rect.rect.height - LayoutUtility.GetPreferredHeight(rect);
            float height = Mathf.Clamp(free, MinImageHeight, MaxImageHeight);
            imageLayout.minHeight = height;
            imageLayout.preferredHeight = height;
            image.texture = texture;
            image.uvRect = CropUv(texture, PanelWidth / height, s.VisitImageFocus);
            image.gameObject.SetActive(true);
        }

        /// <summary>
        /// Resmi en-boy oranı bozulmadan alana doldurur, taşan kısmı kırpar.
        /// focus: dikeyde hangi kısım görünsün (0 alt, 0.5 orta, 1 üst).
        /// </summary>
        static Rect CropUv(Texture texture, float targetAspect, float focus)
        {
            float aspect = (float)texture.width / texture.height;
            if (aspect > targetAspect)
            {
                float w = targetAspect / aspect;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            float h = aspect / targetAspect;
            return new Rect(0f, (1f - h) * focus, 1f, h);
        }

        void AddOption(string label, UnityAction action, bool enabled)
        {
            var button = UiKit.Button(options, label, action ?? (() => { }));
            button.interactable = enabled;
        }
    }
}
