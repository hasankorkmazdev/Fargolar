using System;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Settlement menu: opens on the left when the party enters a settlement. Top to bottom: name, edge-to-edge
    /// image, description in small text, a clear divider and the options below it. Not modal: the map stays usable;
    /// clicking the map sends the party on its way and the menu closes. Structure in UI/GameUI.uxml ("settlement").
    /// Flexbox sets the image height (Common.uss: .settlement__image): it takes the space left by the text and options.
    /// </summary>
    public class SettlementWindow : UiWindow
    {
        readonly Label title;
        readonly VisualElement image;
        readonly Label subtitle;
        readonly Label body;
        readonly VisualElement options;

        public Settlement Current { get; private set; }
        /// <summary>"Burada bekle" (wait here) was chosen: time keeps flowing while the menu is open.</summary>
        public bool Waiting { get; private set; }

        public override bool PausesTime => !Waiting;

        public SettlementWindow(VisualElement root) : base(root)
        {
            title = root.Need<Label>("settlement-title");
            image = root.Need("settlement-image");
            subtitle = root.Need<Label>("settlement-subtitle");
            body = root.Need<Label>("settlement-text");
            options = root.Need("settlement-options");
        }

        /// <summary>Shows the settlement; if the menu is already open, replaces its content.</summary>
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

        /// <summary>While waiting, the depot and the carried load change; the info is refreshed every hour.</summary>
        void OnHourPassed()
        {
            if (Waiting) Refresh();
        }

        void SetWaiting(bool waiting)
        {
            if (Waiting == waiting) return;
            Waiting = waiting;
            MessageLog.Post(waiting ? $"Bekleniyor: {Current.DisplayName}" : "Beklemeye son verildi.");
            Manager.Refresh(this); // the time pause is recalculated
            Refresh();
        }

        /// <summary>When the party sets off travelling or hunting it has left the settlement; the menu closes.</summary>
        void OnPartyStateChanged()
        {
            var p = Party.Instance;
            if (p.State != PartyState.Idle || p.CurrentSettlement != Current) Close();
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
                bool here = p.CurrentSettlement == s && p.State == PartyState.Idle;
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
        /// The settlement image fills the area without distorting its aspect ratio (background-size: cover); the overflow is cropped.
        /// VisitImageFocus picks which part stays visible vertically: 0 bottom, 0.5 middle, 1 top.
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
            var button = UiKit.Button(options, label, action, "settlement__option");
            button.SetEnabled(enabled);
        }
    }
}
