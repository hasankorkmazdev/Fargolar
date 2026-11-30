using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Oyun arayüzünün denetleyicisi (UI Toolkit). Yapı UI/Arayuz.uxml'de, görünüm UI/Tema/'da; bu sınıf öğeleri
    /// adlarıyla bulur, verilerle doldurur ve butonlara davranış bağlar: saat ve hız, birlik paneli, mesaj
    /// günlüğü, sağda HUD panelleri (<see cref="HudPanel"/>). Pencereler (yerleşim menüsü, yetenekler, karar
    /// pencereleri) <see cref="WindowManager"/>'da. Sahnede UIDocument ile aynı nesnededir (Kurulum kurar).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(100)] // UIDocument arayüz ağacını kurduktan sonra çalışsın
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        const int MaxLogLines = 7;

        [Tooltip("Karar penceresi şablonu (UI/Pencereler/KararPenceresi.uxml).")]
        [SerializeField] VisualTreeAsset dialogTemplate;
        [Tooltip("HUD paneli şablonu (UI/Pencereler/HudPaneli.uxml).")]
        [SerializeField] VisualTreeAsset hudPanelTemplate;

        Label clockText;
        Label hoverText;
        Label partyTitle;
        Label partyText;
        Label logText;
        Button[] speedButtons;
        Button huntButton;

        readonly List<string> logLines = new List<string>();
        float refreshTimer;

        /// <summary>Arayüzün kök öğesi (UXML'deki "arayuz").</summary>
        public VisualElement Root { get; private set; }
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
        /// Arayüz girdisi için EventSystem. UI Toolkit paneli de bunun üzerinden tıklama alır; WorldInput aynı
        /// EventSystem'e "imleç arayüzün üstünde mi" diye sorar. InputSystemUIInputModule varsayılan eylemleri
        /// (fare, dokunma, klavye) kendisi alır.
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
            Windows?.Dispose();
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

        /// <summary>UXML'deki öğeleri bulur, butonlara davranış bağlar, pencereleri ve panelleri kurar.</summary>
        void Build()
        {
            Root = GetComponent<UIDocument>().rootVisualElement.Need("arayuz");

            clockText = Root.Need<Label>("saat");
            hoverText = Root.Need<Label>("imlec");
            speedButtons = new[]
            {
                Root.Need<Button>("hiz-dur"), Root.Need<Button>("hiz-0"), Root.Need<Button>("hiz-1"), Root.Need<Button>("hiz-2"),
            };
            speedButtons[0].clicked += () => GameTime.Instance.TogglePause();
            for (int i = 1; i < speedButtons.Length; i++)
            {
                int index = i - 1;
                speedButtons[i].clicked += () => GameTime.Instance.SetSpeed(index);
            }

            logText = Root.Need<Label>("gunluk");
            logText.Show(false);
            partyTitle = Root.Need<Label>("birlik-baslik");
            partyText = Root.Need<Label>("birlik-metin");
            huntButton = Root.Need<Button>("avlan");
            huntButton.clicked += OnHuntButton;
            Root.Need<Button>("yetenekler-dugmesi").clicked += () => SkillsWindow.Toggle();

            // Sağ üst: HUD panelleri (görevler; ileride başkaları da alt alta eklenir)
            RightColumn = new HudColumn(Root.Need("sag-sutun"), hudPanelTemplate);
            QuestPanel = RightColumn.Add<QuestPanel>();

            // Pencereler. Yerleşim menüsü sol sütunla aynı satırda: açılınca sol sütun kendiliğinden sağa kayar.
            Windows = new WindowManager(Root.Need("pencereler"), Root.Need("karartma"), dialogTemplate);
            SettlementWindow = Windows.Add(new SettlementWindow(Root.Need("yerlesim")));
            SkillsWindow = Windows.Add(new SkillsWindow(Root.Need("yetenekler-cercevesi")));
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

            huntButton.text = p.State == PartyState.Avda ? "Avı bırak" : "Avlan";
            // Av sahası dışında da tıklanır: neden avlanamadığını günlüğe yazar.
            huntButton.SetEnabled(p.State == PartyState.Avda || p.CanHunt || p.State == PartyState.Bekliyor);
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

            SetActiveLook(speedButtons[0], time.UserPaused);
            for (int i = 1; i < speedButtons.Length; i++)
            {
                bool exists = i - 1 < time.SpeedCount;
                speedButtons[i].Show(exists);
                if (!exists) continue;
                speedButtons[i].text = time.SpeedLabel(i - 1);
                SetActiveLook(speedButtons[i], !time.UserPaused && time.SpeedIndex == i - 1);
            }
        }

        static void SetActiveLook(Button button, bool active) => button.EnableInClassList("ust-cubuk__dugme--etkin", active);

        void OnMessage(string message)
        {
            string stamp = GameTime.Instance ? GameTime.Instance.ClockText : "";
            logLines.Add($"<color=#d9b870>{stamp}</color>  {message}");
            while (logLines.Count > MaxLogLines) logLines.RemoveAt(0);
            logText.text = string.Join("\n", logLines);
            logText.Show(true);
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
