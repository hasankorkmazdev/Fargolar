using UnityEngine;
using UnityEngine.InputSystem;

namespace Fargolar
{
    /// <summary>Map camera: panning, zooming, focusing on the party. Stays within the map bounds.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance { get; private set; }

        [SerializeField] float minSize = 5f;
        [SerializeField] float maxSize = 30f;
        [Tooltip("Keyboard pan speed (screen heights per second).")]
        [SerializeField] float keyPanSpeed = 0.8f;
        [SerializeField] float zoomStep = 1.15f;

        Camera cam;

        public Camera Cam => cam;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (Party.Instance) FocusOn(Party.Instance.transform.position);
            Clamp();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            Vector2 dir = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
            if (dir != Vector2.zero)
            {
                Vector2 delta = dir.normalized * (cam.orthographicSize * 2f * keyPanSpeed * Time.unscaledDeltaTime);
                transform.position += (Vector3)delta;
                Clamp();
            }

            Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
            if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) ZoomAt(1f, center);
            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) ZoomAt(-1f, center);
            if (kb.fKey.wasPressedThisFrame && Party.Instance) FocusOn(Party.Instance.transform.position);
        }

        public void PanByScreenDelta(Vector2 screenDelta)
        {
            float unitsPerPixel = cam.orthographicSize * 2f / Screen.height;
            transform.position -= (Vector3)(screenDelta * unitsPerPixel);
            Clamp();
        }

        /// <summary>Zooms while keeping the point under the cursor fixed (positive = zoom in).</summary>
        /// <summary>The view must not be wider than the map: the furthest zoom-out is limited by the map size.</summary>
        float MaxSize
        {
            get
            {
                var map = BiomeMap.Instance;
                if (!map) return maxSize;
                Rect r = map.WorldRect;
                return Mathf.Max(minSize, Mathf.Min(maxSize, r.height * 0.5f, r.width * 0.5f / cam.aspect));
            }
        }

        public void ZoomAt(float steps, Vector2 screenPos)
        {
            Vector3 before = cam.ScreenToWorldPoint(screenPos);
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * Mathf.Pow(zoomStep, -steps), minSize, MaxSize);
            Vector3 after = cam.ScreenToWorldPoint(screenPos);
            transform.position += before - after;
            Clamp();
        }

        public void SetZoom(float size)
        {
            cam.orthographicSize = Mathf.Clamp(size, minSize, MaxSize);
            Clamp();
        }

        public void FocusOn(Vector2 point)
        {
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            Clamp();
        }

        void Clamp()
        {
            var map = BiomeMap.Instance;
            if (!map) return;
            if (cam.orthographicSize > MaxSize) cam.orthographicSize = MaxSize; // when the window size changes

            Rect r = map.WorldRect;
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 p = transform.position;
            p.x = r.width > halfW * 2f ? Mathf.Clamp(p.x, r.xMin + halfW, r.xMax - halfW) : r.center.x;
            p.y = r.height > halfH * 2f ? Mathf.Clamp(p.y, r.yMin + halfH, r.yMax - halfH) : r.center.y;
            transform.position = p;
        }
    }
}
