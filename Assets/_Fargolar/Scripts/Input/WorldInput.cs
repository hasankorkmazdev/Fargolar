using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Fargolar
{
    /// <summary>
    /// Haritadaki girdiler. Pointer (fare veya dokunma) ile:
    /// tıkla/dokun = git, sürükle = kaydır. Fare tekerleği = yakınlaştır. Dev modunda Ctrl + tık = ışınla.
    /// Masaüstü kısayolları: Boşluk, 1-2-3, K, Esc, F, WASD.
    /// Mobil sürümde iki parmakla yakınlaştırma buraya eklenecek.
    /// </summary>
    public class WorldInput : MonoBehaviour
    {
        public static WorldInput Instance { get; private set; }

        [Tooltip("Bu kadar pikselden fazla kayan basış sürükleme sayılır.")]
        [SerializeField] float dragThresholdPixels = 12f;
        [Tooltip("Yerleşim simgesinin çevresinde tıklamayı yine yerleşime sayan pay (ekran pikseli).")]
        [SerializeField] float mouseTolerancePixels = 6f;
        [SerializeField] float touchTolerancePixels = 18f;

        /// <summary>İmlecin dünyadaki yeri; arayüzün üstündeyse null.</summary>
        public Vector2? HoverWorld { get; private set; }

        readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        bool pressing;
        bool dragging;
        bool pressStartedOverUi;
        Vector2 pressPos;
        Vector2 lastPos;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var cc = CameraController.Instance;
            if (!cc) return;

            HandlePointer(cc);
            HandleMouseExtras(cc);
            HandleKeyboard();
        }

        void HandlePointer(CameraController cc)
        {
            var pointer = Pointer.current;
            if (pointer == null) return;

            Vector2 pos = pointer.position.ReadValue();
            bool overUi = IsOverUi(pos);
            HoverWorld = overUi ? (Vector2?)null : (Vector2)cc.Cam.ScreenToWorldPoint(pos);

            if (pointer.press.wasPressedThisFrame)
            {
                pressing = true;
                dragging = false;
                pressStartedOverUi = overUi;
                pressPos = lastPos = pos;
            }
            else if (pressing && pointer.press.isPressed)
            {
                if (!pressStartedOverUi)
                {
                    if (!dragging && (pos - pressPos).magnitude > dragThresholdPixels) dragging = true;
                    if (dragging) cc.PanByScreenDelta(pos - lastPos);
                }
                lastPos = pos;
            }

            if (pressing && pointer.press.wasReleasedThisFrame)
            {
                pressing = false;
                if (!pressStartedOverUi && !dragging && !overUi) Tap(cc.Cam.ScreenToWorldPoint(pos), cc.Cam);
            }
        }

        void HandleMouseExtras(CameraController cc)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 pos = mouse.position.ReadValue();
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !IsOverUi(pos)) cc.ZoomAt(Mathf.Sign(scroll), pos);

            if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
                cc.PanByScreenDelta(mouse.delta.ReadValue());
        }

        void HandleKeyboard()
        {
            var kb = Keyboard.current;
            var time = GameTime.Instance;
            if (kb == null || !time) return;

            if (kb.spaceKey.wasPressedThisFrame) time.TogglePause();
            if (kb.digit1Key.wasPressedThisFrame) time.SetSpeed(0);
            if (kb.digit2Key.wasPressedThisFrame) time.SetSpeed(1);
            if (kb.digit3Key.wasPressedThisFrame) time.SetSpeed(2);

            var hud = Hud.Instance;
            if (!hud) return;
            if (kb.kKey.wasPressedThisFrame) hud.SkillsWindow.Toggle();
            // Esc mobilde geri tuşudur. Açık pencere yoksa ileride oyun menüsünü açabilir.
            if (kb.escapeKey.wasPressedThisFrame) hud.Windows.HandleBack();
        }

        void Tap(Vector2 world, Camera cam)
        {
            var hud = Hud.Instance;
            if (hud && hud.Windows.BlocksWorld) return;

            var party = Party.Instance;
            var map = BiomeMap.Instance;
            if (!party || !map) return;

            // Simgenin çevresinde sabit bir ekran payı: uzaktan bakınca da tıklanır, yakında alan büyümez.
            // Parmak fareden kaba olduğu için dokunmada pay daha geniş.
            float tolerancePx = Pointer.current is Touchscreen ? touchTolerancePixels : mouseTolerancePixels;
            float unitsPerPixel = cam.orthographicSize * 2f / Screen.height;
            var settlement = Settlement.FindAt(world, tolerancePx * unitsPerPixel);

            // Dev modu: Ctrl + tık birliği oraya ışınlar
            var kb = Keyboard.current;
            if (DevMode.Active && kb != null && kb.ctrlKey.isPressed)
            {
                Teleport(party, map, settlement ? settlement.Position : world, settlement);
                return;
            }

            if (settlement)
            {
                if (party.CurrentSettlement == settlement && party.State != PartyState.Yolda)
                {
                    if (hud) hud.SettlementWindow.Show(settlement);
                }
                else
                {
                    party.MoveTo(settlement);
                }
                return;
            }

            if (map.Contains(world)) party.MoveTo(world);
        }

        /// <summary>Dev modu ışınlaması. Geçilmez yere (dağ, nehir, deniz) tıklanırsa en yakın yürünebilir yere konur.</summary>
        static void Teleport(Party party, BiomeMap map, Vector2 target, Settlement settlement)
        {
            if (!map.Contains(target) || !map.Pathfinder.TryGetNearestPassable(target, 3f, out target))
            {
                MessageLog.Post("Dev: oraya ışınlanılamaz, yakında yürünebilir yer yok.");
                return;
            }
            party.TeleportTo(target, settlement);
            MessageLog.Post(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Dev: {0} ışınlandı ({1:0.00}, {2:0.00}){3}.", party.LeaderName, target.x, target.y,
                settlement ? " · " + settlement.DisplayName : ""));
        }

        bool IsOverUi(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (!es) return false;
            var data = new PointerEventData(es) { position = screenPos };
            uiHits.Clear();
            es.RaycastAll(data, uiHits);
            return uiHits.Count > 0;
        }
    }
}
