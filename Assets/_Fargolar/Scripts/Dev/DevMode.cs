using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fargolar
{
    /// <summary>
    /// Geliştirici modu. F3 ile açılır/kapanır (oyun "-dev" ile başlatılırsa açık gelir).
    /// İmlecin yanında dünya koordinatı, harita oranı (sol üst 0,0; harita üreticideki
    /// --yerlesim ile aynı) ve arazi görünür. C: koordinatı panoya kopyalar ve günlüğe yazar.
    /// Haritada geçilmez yerler kırmızı, geçitler sarı, köprüler mavi görünür. Ctrl + tık birliği ışınlar (WorldInput).
    /// R: kaynak sahalarını sırayla gösterir (Ağaç, Hayvan, ... , kapalı); imleç kutusu oradaki kaynakları da yazar.
    /// </summary>
    public class DevMode : MonoBehaviour
    {
        public static bool Active { get; private set; }

        static readonly Vector2 CursorOffset = new Vector2(22f, -22f);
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

        RectTransform canvasRect;
        Canvas canvas;
        RectTransform box;
        TextMeshProUGUI text;
        string lastLine;

        void Awake()
        {
            canvas = GetComponentInParent<Canvas>();
            canvasRect = (RectTransform)canvas.transform;

            box = UiKit.Panel("DevImlec", canvasRect, new Color(0.05f, 0.05f, 0.05f, 0.95f), raycast: false);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            UiKit.VLayout(box.gameObject, 10, 2f);
            UiKit.FitHeight(box.gameObject);
            var fitter = box.gameObject.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            if (fitter) fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            text = UiKit.Text(box, "", 20f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            box.SetAsLastSibling();
            box.gameObject.SetActive(false);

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
            if (box.gameObject.activeSelf != show) box.gameObject.SetActive(show);
            if (!show) return;

            Vector2 w = world.Value;
            Rect r = map.WorldRect;
            float fx = (w.x - r.xMin) / r.width;
            float fy = 1f - (w.y - r.yMin) / r.height;
            Biome biome = map.GetBiome(w);
            Biome painted = map.GetMaskBiome(w);
            var inv = CultureInfo.InvariantCulture;
            lastLine = string.Format(inv, "x {0:0.00}  y {1:0.00}  oran {2:0.000},{3:0.000}", w.x, w.y, fx, fy);
            text.text =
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

        void PlaceNear(Vector2 screenPos)
        {
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, cam, out Vector2 local))
                return;

            // Ekran kenarına yaklaşınca kutu imlecin öbür yanına geçsin
            Vector2 size = box.rect.size;
            Rect area = canvasRect.rect;
            bool flipX = local.x + CursorOffset.x + size.x > area.xMax;
            bool flipY = local.y + CursorOffset.y - size.y < area.yMin;
            box.pivot = new Vector2(flipX ? 1f : 0f, flipY ? 0f : 1f);
            box.anchoredPosition = local + new Vector2(flipX ? -CursorOffset.x : CursorOffset.x,
                                                       flipY ? -CursorOffset.y : CursorOffset.y);
        }

        void OnDestroy()
        {
            if (box) Destroy(box.gameObject);
        }
    }
}
