using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Geliştirici modu. F3 ile açılır/kapanır (oyun "-dev" ile başlatılırsa açık gelir).
    /// İmlecin yanında dünya koordinatı, harita oranı (sol üst 0,0; harita üreticideki
    /// --yerlesim ile aynı) ve arazi görünür. C: koordinatı panoya kopyalar ve günlüğe yazar.
    /// Haritada geçilmez yerler kırmızı, geçitler sarı, köprüler mavi görünür. Ctrl + tık birliği ışınlar (WorldInput).
    /// R: kaynak sahalarını sırayla gösterir (Ağaç, Hayvan, ... , kapalı); imleç kutusu oradaki kaynakları da yazar.
    /// İmleç kutusu UI/Arayuz.uxml'deki "dev-imlec" etiketidir; Hud bu bileşeni kendi nesnesine ekler.
    /// </summary>
    public class DevMode : MonoBehaviour
    {
        public static bool Active { get; private set; }

        /// <summary>Kutunun imleçten uzaklığı (arayüz birimi; sağa ve aşağı).</summary>
        const float CursorOffset = 22f;
        static Vector2? testScreenPos;
        static int resourceOverlay = -1; // -1 = kapalı, yoksa ResourceType

        /// <summary>Otomatik test için: imleç bu ekran noktasındaymış gibi göster (null = kapat).</summary>
        public static void TestAt(Vector2? screenPos)
        {
            testScreenPos = screenPos;
            Active = screenPos.HasValue;
        }

        /// <summary>Otomatik test için: bu kaynağın sahasını göster (null = kapat).</summary>
        public static void TestResourceOverlay(ResourceType? type) => resourceOverlay = type.HasValue ? (int)type.Value : -1;

        VisualElement root;
        Label box;
        string lastLine;

        void Awake()
        {
            root = GetComponent<Hud>().Root;
            box = root.Need<Label>("dev-imlec");
            box.Show(false);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-dev") >= 0) Active = true;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame)
            {
                Active = !Active;
                MessageLog.Post(Active ? "Dev modu açık (F3 kapatır, C koordinatı kopyalar, R kaynak sahaları, Ctrl + tık ışınlar)." : "Dev modu kapalı.");
            }
            if (Active && kb != null && kb.rKey.wasPressedThisFrame)
            {
                resourceOverlay = resourceOverlay + 1 >= ResourceTable.Count ? -1 : resourceOverlay + 1;
                MessageLog.Post(resourceOverlay < 0 ? "Kaynak sahaları gizlendi." : "Kaynak sahası: " + ResourceTable.Name((ResourceType)resourceOverlay));
            }

            var map = BiomeMap.Instance;
            // Kaynak sahası gösterilirken yürünebilirlik katmanı gizlenir; renkler karışmasın.
            if (map) map.SetWalkOverlay(Active && resourceOverlay < 0);
            var resources = ResourceMap.Instance;
            if (resources) resources.ShowOverlay(Active && resourceOverlay >= 0 ? (ResourceType?)resourceOverlay : null);
            var pointer = Pointer.current;
            var cc = CameraController.Instance;
            Vector2? screen = testScreenPos ?? pointer?.position.ReadValue();
            Vector2? world = testScreenPos.HasValue && cc
                ? (Vector2)cc.Cam.ScreenToWorldPoint(testScreenPos.Value)
                : WorldInput.Instance ? WorldInput.Instance.HoverWorld : null;
            bool show = Active && map && screen.HasValue && world.HasValue && map.Contains(world.Value);
            box.Show(show);
            if (!show) return;

            Vector2 w = world.Value;
            Rect r = map.WorldRect;
            float fx = (w.x - r.xMin) / r.width;
            float fy = 1f - (w.y - r.yMin) / r.height;
            Biome biome = map.GetBiome(w);
            Biome painted = map.GetMaskBiome(w);
            var inv = CultureInfo.InvariantCulture;
            lastLine = string.Format(inv, "x {0:0.00}  y {1:0.00}  oran {2:0.000},{3:0.000}", w.x, w.y, fx, fy);
            box.text =
                string.Format(inv, "x {0:0.00}   y {1:0.00}\n", w.x, w.y) +
                string.Format(inv, "oran {0:0.000}, {1:0.000}\n", fx, fy) +
                $"{BiomeTable.Name(biome)} · hız %{BiomeTable.Speed(biome) * 100f:0}" +
                (painted != biome ? "\nmaskede: " + BiomeTable.Name(painted) : "") +
                (resources ? "\nkaynak: " + OrDash(resources.Describe(w)) : "");

            if (kb != null && kb.cKey.wasPressedThisFrame)
            {
                GUIUtility.systemCopyBuffer = lastLine;
                MessageLog.Post("Koordinat kopyalandı: " + lastLine);
            }

            PlaceNear(screen.Value);
        }

        static string OrDash(string s) => string.IsNullOrEmpty(s) ? "—" : s;

        /// <summary>
        /// Kutuyu imlecin sağ altına koyar; ekran kenarına yaklaşınca imlecin öbür yanına geçer.
        /// Ekran koordinatının kökü sol alt, arayüzünki (panel) sol üst: y ters çevrilir.
        /// </summary>
        void PlaceNear(Vector2 screenPos)
        {
            if (box.panel == null) return;
            Vector2 local = RuntimePanelUtils.ScreenToPanel(box.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            Rect area = root.worldBound;
            float width = box.resolvedStyle.width;
            float height = box.resolvedStyle.height;
            bool flipX = local.x + CursorOffset + width > area.xMax;
            bool flipY = local.y + CursorOffset + height > area.yMax;
            box.style.left = flipX ? local.x - CursorOffset - width : local.x + CursorOffset;
            box.style.top = flipY ? local.y - CursorOffset - height : local.y + CursorOffset;
        }
    }
}
