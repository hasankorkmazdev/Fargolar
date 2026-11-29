using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Fargolar
{
    /// <summary>
    /// Oyun arayüzü: saat ve hız, birlik paneli, mesaj günlüğü, sağda HUD panelleri (<see cref="HudPanel"/>).
    /// Arayüz koddan kurulur.
    /// Pencereler (yerleşim menüsü, yetenekler, karar pencereleri) <see cref="WindowManager"/>'da.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        /// <summary>Üst çubuğun yüksekliği; sol paneller bunun altından başlar.</summary>
        public const float TopBarHeight = 64f;
        const int MaxLogLines = 7;
        const float Margin = 16f;

        TextMeshProUGUI clockText;
        TextMeshProUGUI hoverText;
        TextMeshProUGUI partyTitle;
        TextMeshProUGUI partyText;
        TextMeshProUGUI logText;
        Button[] speedButtons;
        Button huntButton;
        RectTransform logPanel;
        RectTransform leftColumn;

        readonly List<string> logLines = new List<string>();
        float refreshTimer;

        public WindowManager Windows { get; private set; }
        public SettlementWindow SettlementWindow { get; private set; }
        public SkillsWindow SkillsWindow { get; private set; }
        /// <summary>Sağ kenardaki HUD paneli sütunu.</summary>
        public HudColumn RightColumn { get; private set; }
        public QuestPanel QuestPanel { get; private set; }

        void Awake()
        {
            Instance = this;
            EnsureEventSystem();
            Build();
            gameObject.AddComponent<DevMode>(); // F3: imleçte koordinat
            MessageLog.Posted += OnMessage;
        }

        /// <summary>
        /// Arayüz girdisi için EventSystem. Koddan eklenen InputSystemUIInputModule
        /// varsayılan eylemleri (fare, dokunma, klavye) kendisi alır.
        /// </summary>
        static void EnsureEventSystem()
        {
            if (EventSystem.current) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        void Start()
        {
            if (Party.Instance) Party.Instance.ArrivedAtSettlement += SettlementWindow.Show;
            if (GameTime.Instance) GameTime.Instance.Changed += RefreshSpeedButtons;
            RefreshSpeedButtons();
            RefreshTopBar();
            RefreshParty();

            MessageLog.Post("Sencer ve halkı ıssız vadideki terk edilmiş köye yerleşti. Depodaki erzak bir haftaya yetiyor.");
            MessageLog.Post("Haritaya tıkla: birlik oraya yürür. Avlanıp erzak topla, köye dönüp depoya bırak.");
        }

        void OnDestroy()
        {
            MessageLog.Posted -= OnMessage;
            if (Party.Instance) Party.Instance.ArrivedAtSettlement -= SettlementWindow.Show;
            if (GameTime.Instance) GameTime.Instance.Changed -= RefreshSpeedButtons;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.1f;
            RefreshTopBar();
            RefreshParty();
        }

        // ---------------------------------------------------------------- Kurulum

        void Build()
        {
            // Üst çubuk: saat, hız, imleçteki arazi
            var top = UiKit.Panel("UstCubuk", transform, UiKit.PanelColor);
            UiKit.Place(top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, TopBarHeight));

            clockText = UiKit.Text(top, "", 28f, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            UiKit.Place(clockText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(420f, 0f));

            var speedRow = UiKit.Rect("Hiz", top);
            UiKit.Place(speedRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 0f));
            UiKit.HLayout(speedRow.gameObject, 6, 8);
            speedButtons = new Button[4];
            speedButtons[0] = UiKit.Button(speedRow, "Dur", () => GameTime.Instance.TogglePause(), 48f, 96f);
            for (int i = 1; i < speedButtons.Length; i++)
            {
                int index = i - 1;
                speedButtons[i] = UiKit.Button(speedRow, "", () => GameTime.Instance.SetSpeed(index), 48f, 96f);
            }

            hoverText = UiKit.Text(top, "", 24f, TextAlignmentOptions.MidlineRight);
            UiKit.Place(hoverText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(420f, 0f));

            // Sol alt: mesaj günlüğü ve birlik paneli
            var column = leftColumn = UiKit.Rect("SolSutun", transform);
            UiKit.Place(column, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(Margin, Margin), new Vector2(620f, 0f));
            UiKit.VLayout(column.gameObject, 0, 12f, TextAnchor.LowerLeft);
            UiKit.FitHeight(column.gameObject);

            logPanel = UiKit.Panel("Gunluk", column, new Color(0f, 0f, 0f, 0.5f), raycast: false);
            UiKit.VLayout(logPanel.gameObject, 14, 4f);
            logText = UiKit.Text(logPanel, "", 21f);
            logPanel.gameObject.SetActive(false);

            var partyPanel = UiKit.Panel("BirlikPaneli", column, UiKit.PanelColor);
            UiKit.VLayout(partyPanel.gameObject, 18, 10f);
            partyTitle = UiKit.Text(partyPanel, "", 28f, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            partyText = UiKit.Text(partyPanel, "", 23f);
            var buttonRow = UiKit.Rect("Butonlar", partyPanel);
            UiKit.HLayout(buttonRow.gameObject, 0, 10f).childForceExpandWidth = true;
            huntButton = UiKit.Button(buttonRow, "Avlan", OnHuntButton);
            UiKit.Button(buttonRow, "Yetenekler (K)", () => SkillsWindow.Toggle());

            // Sağ üst: HUD panelleri (görevler; ileride başkaları da alt alta eklenir)
            RightColumn = HudColumn.Create(transform, "SagSutun", right: true, width: 420f, top: TopBarHeight + Margin, margin: Margin);
            QuestPanel = RightColumn.Add<QuestPanel>();

            // Pencereler en üstte (dev modu kutusu hariç)
            Windows = WindowManager.CreateLayer(transform);
            SettlementWindow = Windows.Create<SettlementWindow>();
            SkillsWindow = Windows.Create<SkillsWindow>();
            Windows.Changed += PlaceLeftColumn;
        }

        /// <summary>Yerleşim menüsü solda açıkken birlik paneli ve günlük onun sağına kayar.</summary>
        void PlaceLeftColumn()
        {
            float x = SettlementWindow.IsOpen ? SettlementWindow.PanelWidth + Margin : Margin;
            leftColumn.anchoredPosition = new Vector2(x, Margin);
        }

        // ---------------------------------------------------------------- Yenileme

        void RefreshTopBar()
        {
            var time = GameTime.Instance;
            if (!time) return;
            // Zaman oyuncu durdurunca da, menü açıkken de durur; ikisinde de görünsün.
            clockText.text = time.IsPaused ? time.ClockText + "  <color=#e0a050>(durdu)</color>" : time.ClockText;

            var map = BiomeMap.Instance;
            Vector2? hover = WorldInput.Instance ? WorldInput.Instance.HoverWorld : null;
            hoverText.text = map && hover.HasValue && map.Contains(hover.Value)
                ? "İmleç: " + BiomeTable.Name(map.GetBiome(hover.Value))
                : "";
        }

        void RefreshParty()
        {
            var p = Party.Instance;
            if (!p) return;

            float days = p.DailyNeed > 0f ? p.CarriedFood / p.DailyNeed : 0f;
            Biome biome = p.CurrentBiome;
            partyTitle.text = $"{p.LeaderName} ve adamları";
            partyText.text =
                $"Kişi: {p.Members}\n" +
                $"Erzak: {p.CarriedFood:0} ({days:0.#} gün)\n" +
                $"Durum: {StateText(p)}\n" +
                $"Arazi: {BiomeTable.Name(biome)} · hız %{p.SpeedFactor(biome) * 100f:0}" +
                (ResourceMap.Instance ? $"\nKaynak: {OrDash(ResourceMap.Instance.Describe(p.transform.position))}" : "");

            UiKit.LabelOf(huntButton).text = p.State == PartyState.Avda ? "Avı bırak" : "Avlan";
            // Av sahası dışında da tıklanır: neden avlanamadığını günlüğe yazar.
            huntButton.interactable = p.State == PartyState.Avda || p.CanHunt || p.State == PartyState.Bekliyor;
        }

        static string OrDash(string s) => string.IsNullOrEmpty(s) ? "—" : s;

        static string StateText(Party p)
        {
            switch (p.State)
            {
                case PartyState.Yolda:
                    return p.Destination ? "Yolda → " + p.Destination.DisplayName : "Yolda";
                case PartyState.Avda:
                    return $"Avda ({GameTime.FormatHours(p.HuntHoursLeft)} kaldı)";
                default:
                    return p.CurrentSettlement ? "Bekliyor: " + p.CurrentSettlement.DisplayName : "Bekliyor";
            }
        }

        void RefreshSpeedButtons()
        {
            var time = GameTime.Instance;
            if (!time) return;

            UiKit.SetActiveLook(speedButtons[0], time.UserPaused);
            for (int i = 1; i < speedButtons.Length; i++)
            {
                bool exists = i - 1 < time.SpeedCount;
                speedButtons[i].gameObject.SetActive(exists);
                if (!exists) continue;
                UiKit.LabelOf(speedButtons[i]).text = time.SpeedLabel(i - 1);
                UiKit.SetActiveLook(speedButtons[i], !time.UserPaused && time.SpeedIndex == i - 1);
            }
        }

        void OnMessage(string message)
        {
            string stamp = GameTime.Instance ? GameTime.Instance.ClockText : "";
            logLines.Add($"<color=#d9b870>{stamp}</color>  {message}");
            while (logLines.Count > MaxLogLines) logLines.RemoveAt(0);
            logText.text = string.Join("\n", logLines);
            logPanel.gameObject.SetActive(true);
        }

        void OnHuntButton()
        {
            var p = Party.Instance;
            if (!p) return;
            if (p.State == PartyState.Avda) p.StopHunt();
            else Decisions.StartHunt(p);
        }
    }
}
