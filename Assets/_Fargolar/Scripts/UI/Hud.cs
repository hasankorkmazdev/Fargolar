using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Controller of the game UI (UI Toolkit). Structure lives in UI/GameUI.uxml, styling in UI/Theme/; this class
    /// finds elements by name, fills them with data and wires up button behaviour: clock and speed, party panel,
    /// message log, HUD panels on the right (<see cref="HudPanel"/>). Windows (settlement menu, skills, modals)
    /// live in <see cref="WindowManager"/>. In the scene it sits on the same object as the UIDocument (built by ProjectSetup).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(100)] // run after UIDocument has built the visual tree
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        const int MaxLogLines = 7;

        [Tooltip("Modal template (UI/Templates/Modal.uxml).")]
        [SerializeField] VisualTreeAsset modalTemplate;
        [Tooltip("HUD panel template (UI/Templates/HudPanel.uxml).")]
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

        /// <summary>Root element of the UI ("game-ui" in the UXML).</summary>
        public VisualElement Root { get; private set; }
        public WindowManager Windows { get; private set; }
        public SettlementWindow SettlementWindow { get; private set; }
        public SkillsWindow SkillsWindow { get; private set; }
        /// <summary>HUD panel column on the right edge.</summary>
        public HudColumn RightColumn { get; private set; }
        public QuestPanel QuestPanel { get; private set; }

        void Awake()
        {
            Instance = this;
            EnsureEventSystem();
            Build();
            gameObject.AddComponent<DevMode>(); // F3: coordinates at the cursor
            MessageLog.Posted += OnMessage;
        }

        /// <summary>
        /// EventSystem for UI input. The UI Toolkit panel also receives clicks through it; WorldInput asks the same
        /// EventSystem whether the pointer is over the UI. InputSystemUIInputModule sets up its default actions
        /// (mouse, touch, keyboard) by itself.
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

        // ---------------------------------------------------------------- Build

        /// <summary>Finds the UXML elements, wires up the buttons, and builds the windows and panels.</summary>
        void Build()
        {
            Root = GetComponent<UIDocument>().rootVisualElement.Need("game-ui");

            clockText = Root.Need<Label>("clock");
            hoverText = Root.Need<Label>("cursor-info");
            speedButtons = new[]
            {
                Root.Need<Button>("speed-pause"), Root.Need<Button>("speed-0"), Root.Need<Button>("speed-1"), Root.Need<Button>("speed-2"),
            };
            speedButtons[0].clicked += () => GameTime.Instance.TogglePause();
            for (int i = 1; i < speedButtons.Length; i++)
            {
                int index = i - 1;
                speedButtons[i].clicked += () => GameTime.Instance.SetSpeed(index);
            }

            logText = Root.Need<Label>("log");
            logText.Show(false);
            partyTitle = Root.Need<Label>("party-title");
            partyText = Root.Need<Label>("party-text");
            huntButton = Root.Need<Button>("hunt-button");
            huntButton.clicked += OnHuntButton;
            Root.Need<Button>("skills-button").clicked += () => SkillsWindow.Toggle();

            // Top right: HUD panels (quests; more will be stacked below later)
            RightColumn = new HudColumn(Root.Need("right-column"), hudPanelTemplate);
            QuestPanel = RightColumn.Add<QuestPanel>();

            // Windows. The settlement menu shares a row with the left column: when it opens, the left column shifts right by itself.
            Windows = new WindowManager(Root.Need("windows"), Root.Need("backdrop"), modalTemplate);
            SettlementWindow = Windows.Add(new SettlementWindow(Root.Need("settlement")));
            SkillsWindow = Windows.Add(new SkillsWindow(Root.Need("skills-frame")));
        }

        // ---------------------------------------------------------------- Refresh

        void RefreshTopBar()
        {
            var time = GameTime.Instance;
            if (!time) return;
            // Time stops both when the player pauses and while a menu is open; show it in both cases.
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

            huntButton.text = p.State == PartyState.Hunting ? "Avı bırak" : "Avlan";
            // Clickable outside a hunting ground too: it writes to the log why hunting is not possible.
            huntButton.SetEnabled(p.State == PartyState.Hunting || p.CanHunt || p.State == PartyState.Idle);
        }

        static string OrDash(string s) => string.IsNullOrEmpty(s) ? "—" : s;

        static string StateText(Party p)
        {
            switch (p.State)
            {
                case PartyState.Traveling:
                    return p.Destination ? "Yolda → " + p.Destination.DisplayName : "Yolda";
                case PartyState.Hunting:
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

        static void SetActiveLook(Button button, bool active) => button.EnableInClassList("top-bar__button--active", active);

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
            if (p.State == PartyState.Hunting) p.StopHunt();
            else Decisions.StartHunt(p);
        }
    }
}
