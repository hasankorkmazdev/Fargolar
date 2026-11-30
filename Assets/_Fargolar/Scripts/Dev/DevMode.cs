using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fargolar
{
    /// <summary>
    /// Developer mode. Toggled with F3 (on from the start if the game is launched with "-dev").
    /// Next to the cursor it shows the world coordinate, the map ratio (top left is 0,0; same as --yerlesim in the
    /// map generator) and the terrain. C: copies the coordinate to the clipboard and writes it to the log.
    /// On the map, impassable areas show in red, passes in yellow, bridges in blue. Ctrl + click teleports the party (WorldInput).
    /// R: cycles through the resource fields (Wood, Wildlife, ..., off); the cursor box also lists the resources there.
    /// The cursor box is the "dev-cursor" label in UI/GameUI.uxml; Hud adds this component to its own object.
    /// </summary>
    public class DevMode : MonoBehaviour
    {
        public static bool Active { get; private set; }

        /// <summary>Offset of the box from the cursor (UI units; to the right and down).</summary>
        const float CursorOffset = 22f;
        static Vector2? testScreenPos;
        static int resourceOverlay = -1; // -1 = off, otherwise a ResourceType

        /// <summary>For the automated test: behave as if the cursor were at this screen point (null = off).</summary>
        public static void TestAt(Vector2? screenPos)
        {
            testScreenPos = screenPos;
            Active = screenPos.HasValue;
        }

        /// <summary>For the automated test: show this resource's field (null = off).</summary>
        public static void TestResourceOverlay(ResourceType? type) => resourceOverlay = type.HasValue ? (int)type.Value : -1;

        VisualElement root;
        Label box;
        string lastLine;

        void Awake()
        {
            root = GetComponent<Hud>().Root;
            box = root.Need<Label>("dev-cursor");
            box.Show(false);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-dev") >= 0) Active = true;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame)
            {
                Active = !Active;
                MessageLog.Post(Active ? "Dev mode on (F3 turns it off, C copies the coordinate, R resource fields, Ctrl + click teleports)." : "Dev mode off.");
            }
            if (Active && kb != null && kb.rKey.wasPressedThisFrame)
            {
                resourceOverlay = resourceOverlay + 1 >= ResourceTable.Count ? -1 : resourceOverlay + 1;
                MessageLog.Post(resourceOverlay < 0 ? "Resource fields hidden." : "Resource field: " + ResourceTable.Name((ResourceType)resourceOverlay));
            }

            var map = BiomeMap.Instance;
            // While a resource field is shown, the walkability overlay is hidden so the colours do not mix.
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
            lastLine = string.Format(inv, "x {0:0.00}  y {1:0.00}  ratio {2:0.000},{3:0.000}", w.x, w.y, fx, fy);
            box.text =
                string.Format(inv, "x {0:0.00}   y {1:0.00}\n", w.x, w.y) +
                string.Format(inv, "ratio {0:0.000}, {1:0.000}\n", fx, fy) +
                $"{BiomeTable.Name(biome)} · speed {BiomeTable.Speed(biome) * 100f:0}%" +
                (painted != biome ? "\nin mask: " + BiomeTable.Name(painted) : "") +
                (resources ? "\nresources: " + OrDash(resources.Describe(w)) : "");

            if (kb != null && kb.cKey.wasPressedThisFrame)
            {
                GUIUtility.systemCopyBuffer = lastLine;
                MessageLog.Post("Coordinate copied: " + lastLine);
            }

            PlaceNear(screen.Value);
        }

        static string OrDash(string s) => string.IsNullOrEmpty(s) ? "—" : s;

        /// <summary>
        /// Places the box below and to the right of the cursor; near a screen edge it flips to the other side of the cursor.
        /// Screen coordinates start at the bottom left, the UI panel's at the top left: y is flipped.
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
