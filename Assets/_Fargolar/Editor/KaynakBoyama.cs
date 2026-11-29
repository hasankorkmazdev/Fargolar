using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// Kaynak sahalarını Scene görünümünde haritanın üstüne fırçayla boyama aracı.
    /// Menü: Fargolar > Kaynak Sahalarını Boya. Sol tık seçili kaynağı boyar, Shift + sol tık (ya da Silgi)
    /// görünen bütün kaynakları siler, [ ] fırça boyu,
    /// 1-6 kaynak seçer, Ctrl+Z geri alır. Kaydet'e basınca katmanlar Map/Kaynaklar/*.png olarak yazılır.
    /// </summary>
    public class KaynakBoyama : EditorWindow
    {
        const int SortingOrder = -55; // haritanın (-100) üstünde, yerleşimlerin altında
        const float MinRadius = 0.1f;
        const float MaxRadius = 8f;

        [SerializeField] KaynakKatmanVerisi[] layers;
        [SerializeField] ResourceType active = ResourceType.Agac;
        [SerializeField] float radius = 1f;
        [SerializeField] bool painting = true;
        [SerializeField] bool erase;
        [SerializeField] bool onlyActive = true;
        [SerializeField] bool[] visible;

        GameObject previewRoot;
        Texture2D[] previewTex;
        SpriteRenderer[] previewRenderers;
        Rect mapRect;
        Vector2 lastPaint;
        bool toolsHiddenByUs;
        bool toolsWereHidden;

        [MenuItem("Fargolar/Kaynak Sahalarını Boya", priority = 30)]
        static void Open() => GetWindow<KaynakBoyama>();

        // ---------------------------------------------------------------- Yaşam döngüsü

        void OnEnable()
        {
            titleContent = new GUIContent("Kaynak Sahaları");
            minSize = new Vector2(300f, 360f);
            if (visible == null || visible.Length != ResourceTable.Count)
            {
                visible = new bool[ResourceTable.Count];
                for (int i = 0; i < visible.Length; i++) visible[i] = true;
            }
            if (!LayersLoaded()) Load();

            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            SetToolsHidden(false);
            DestroyPreview();
        }

        void OnDestroy()
        {
            if (AnyDirty() && EditorUtility.DisplayDialog("Kaynak sahaları",
                    "Kaydedilmemiş boyama var. Kaydedilsin mi?", "Kaydet", "Kaydetme"))
                Save();
            if (layers != null)
                foreach (var layer in layers)
                    if (layer) DestroyImmediate(layer);
        }

        void OnPlayModeChanged(PlayModeStateChange change)
        {
            // Önizleme oyunda da görünürdü; oyun sırasında kaldır.
            if (change == PlayModeStateChange.ExitingEditMode) DestroyPreview();
        }

        void OnSceneOpened(UnityEngine.SceneManagement.Scene scene, OpenSceneMode mode) => DestroyPreview();

        void OnUndoRedo()
        {
            RefreshPreviewAll();
            Repaint();
        }

        // ---------------------------------------------------------------- Veri

        bool LayersLoaded()
        {
            if (layers == null || layers.Length != ResourceTable.Count) return false;
            foreach (var layer in layers)
                if (!layer || layer.values == null) return false;
            return true;
        }

        bool AnyDirty()
        {
            if (layers == null) return false;
            foreach (var layer in layers)
                if (layer && layer.dirty) return true;
            return false;
        }

        void Load()
        {
            KaynakKatmanlari.EnsureFiles();
            if (layers != null)
                foreach (var old in layers)
                    if (old) DestroyImmediate(old);

            layers = new KaynakKatmanVerisi[ResourceTable.Count];
            for (int i = 0; i < layers.Length; i++)
            {
                var type = (ResourceType)i;
                var layer = CreateInstance<KaynakKatmanVerisi>();
                layer.hideFlags = HideFlags.DontSave;
                layer.name = ResourceTable.FileName(type);
                layer.type = type;
                if (!KaynakKatmanlari.Read(KaynakKatmanlari.PathOf(type), out layer.values, out layer.width, out layer.height))
                {
                    var size = KaynakKatmanlari.NewLayerSize();
                    layer.width = size.x;
                    layer.height = size.y;
                    layer.values = new byte[size.x * size.y];
                }
                layers[i] = layer;
            }
            DestroyPreview();
        }

        void Save()
        {
            foreach (var layer in layers)
            {
                if (!layer || !layer.dirty) continue;
                string path = KaynakKatmanlari.PathOf(layer.type);
                KaynakKatmanlari.Write(path, layer.values, layer.width, layer.height);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                layer.dirty = false;
            }
            AssignToScene();
            Debug.Log("[Kaynak] Sahalar kaydedildi: " + KaynakKatmanlari.Dir);
        }

        /// <summary>Sahnedeki ResourceMap'in boş katman alanlarını doldurur (Kurulum zaten doldurur; elle kurulmuş sahne için).</summary>
        static void AssignToScene()
        {
            var resourceMap = FindFirstObjectByType<ResourceMap>();
            if (!resourceMap) return;
            var so = new SerializedObject(resourceMap);
            var prop = so.FindProperty("layers");
            var assets = KaynakKatmanlari.LoadAssets();
            if (prop.arraySize != assets.Length) prop.arraySize = assets.Length;
            for (int i = 0; i < assets.Length; i++)
            {
                var element = prop.GetArrayElementAtIndex(i);
                if (!element.objectReferenceValue) element.objectReferenceValue = assets[i];
            }
            if (so.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(resourceMap.gameObject.scene);
        }

        // ---------------------------------------------------------------- Pencere

        void OnGUI()
        {
            var map = FindFirstObjectByType<BiomeMap>();
            if (!map)
            {
                EditorGUILayout.HelpBox("Dünya haritası sahnesini aç: " + Kurulum.ScenePath, MessageType.Info);
                return;
            }
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Oyun çalışırken boyanmaz. Oyunda sahaları görmek için F3, sonra R.", MessageType.Info);
                return;
            }
            if (!LayersLoaded()) Load();
            EnsurePreview();

            EditorGUILayout.HelpBox(
                "Scene görünümünde: sol tık seçili kaynağı boyar, Shift + sol tık görünen bütün kaynakları siler.\n[ ] fırça boyu, 1-6 kaynak seçer, Ctrl+Z geri alır.",
                MessageType.None);

            var paintLabel = painting ? "Boyama açık (sahnede seçim yapılmaz)" : "Boyama kapalı";
            painting = GUILayout.Toggle(painting, paintLabel, "Button", GUILayout.Height(26f));
            EditorGUILayout.Space(6f);

            EditorGUILayout.LabelField("Kaynak", EditorStyles.boldLabel);
            for (int i = 0; i < ResourceTable.Count; i++)
            {
                var type = (ResourceType)i;
                using (new EditorGUILayout.HorizontalScope())
                {
                    var swatch = GUILayoutUtility.GetRect(14f, 18f, GUILayout.Width(14f));
                    EditorGUI.DrawRect(new Rect(swatch.x, swatch.y + 2f, 14f, 14f), ResourceTable.OverlayColor(type));

                    string label = $"{i + 1}. {ResourceTable.Name(type)}{(layers[i].dirty ? " *" : "")}";
                    bool selected = GUILayout.Toggle(active == type, label, "Button");
                    if (selected && active != type)
                    {
                        active = type;
                        UpdateVisibility();
                    }

                    EditorGUI.BeginDisabledGroup(onlyActive);
                    bool v = GUILayout.Toggle(visible[i], "Göster", GUILayout.Width(60f));
                    EditorGUI.EndDisabledGroup();
                    if (v != visible[i])
                    {
                        visible[i] = v;
                        UpdateVisibility();
                    }
                }
            }

            EditorGUILayout.Space(6f);
            bool only = EditorGUILayout.ToggleLeft("Yalnız seçili kaynağı göster", onlyActive);
            if (only != onlyActive)
            {
                onlyActive = only;
                UpdateVisibility();
            }
            radius = EditorGUILayout.Slider("Fırça yarıçapı (birim)", radius, MinRadius, MaxRadius);
            erase = GUILayout.Toggle(erase, erase ? "Silgi açık (görünen kaynakları siler)" : "Silgi", "Button", GUILayout.Height(24f));

            EditorGUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginDisabledGroup(!AnyDirty());
                if (GUILayout.Button("Kaydet", GUILayout.Height(28f))) Save();
                EditorGUI.EndDisabledGroup();
                if (GUILayout.Button("Diskten yükle", GUILayout.Height(28f)) &&
                    (!AnyDirty() || EditorUtility.DisplayDialog("Kaynak sahaları", "Kaydedilmemiş boyama silinecek.", "Yükle", "Vazgeç")))
                {
                    Load();
                    SceneView.RepaintAll();
                }
            }
            if (GUILayout.Button($"{ResourceTable.Name(active)} katmanını temizle") &&
                EditorUtility.DisplayDialog("Kaynak sahaları", $"{ResourceTable.Name(active)} sahalarının hepsi silinsin mi? (Ctrl+Z ile geri alınır.)", "Sil", "Vazgeç"))
            {
                var layer = layers[(int)active];
                Undo.RegisterCompleteObjectUndo(layer, "Kaynak katmanını temizle");
                System.Array.Clear(layer.values, 0, layer.values.Length);
                layer.dirty = true;
                RefreshPreview(layer);
                SceneView.RepaintAll();
            }
        }

        // ---------------------------------------------------------------- Sahne (fırça)

        void OnSceneGUI(SceneView sceneView)
        {
            bool brushOn = painting && !EditorApplication.isPlaying && LayersLoaded();
            SetToolsHidden(brushOn);
            if (!brushOn) return;
            var map = FindFirstObjectByType<BiomeMap>();
            if (!map) return;
            EnsurePreview();
            mapRect = map.WorldRect;

            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            // Varsayılan kontrol bizim olsun: tıklayınca nesne seçilmesin. Alt ile kamera yine döner/kayar.
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);

            Vector2 world = HandleUtility.GUIPointToWorldRay(e.mousePosition).origin;
            bool eraseNow = erase ^ e.shift;
            Color c = ResourceTable.OverlayColor(active);
            Handles.color = eraseNow ? Color.white : c;
            Handles.DrawWireDisc(world, Vector3.forward, radius);
            Handles.Label(world + new Vector2(radius, radius) * 0.75f, eraseNow ? "Sil: görünenler" : ResourceTable.Name(active));

            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && !e.alt:
                    GUIUtility.hotControl = id;
                    Undo.RegisterCompleteObjectUndo(Targets(eraseNow).ToArray(), eraseNow ? "Kaynak silme" : "Kaynak boyama");
                    lastPaint = world;
                    PaintLine(world, world, eraseNow);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    PaintLine(lastPaint, world, eraseNow);
                    lastPaint = world;
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    Undo.IncrementCurrentGroup(); // her fırça darbesi ayrı geri alınsın
                    Repaint(); // pencerede * işareti
                    e.Use();
                    break;
                case EventType.MouseMove:
                    sceneView.Repaint();
                    break;
                case EventType.KeyDown when !e.control && !e.alt:
                    if (HandleKey(e.keyCode))
                    {
                        e.Use();
                        Repaint();
                        sceneView.Repaint();
                    }
                    break;
            }
        }

        /// <summary>
        /// Boyarken seçili nesnenin taşıma/ölçek tutamaçlarını gizler. Yoksa tutamaçların üstüne (ör. seçili
        /// Harita'nın köşe ve kenarları, pivotu) tıklamak boyamak yerine nesneyi tutar.
        /// </summary>
        void SetToolsHidden(bool hide)
        {
            if (hide == toolsHiddenByUs) return;
            if (hide) { toolsWereHidden = Tools.hidden; Tools.hidden = true; }
            else Tools.hidden = toolsWereHidden;
            toolsHiddenByUs = hide;
        }

        bool HandleKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftBracket: radius = Mathf.Max(MinRadius, radius / 1.25f); return true;
                case KeyCode.RightBracket: radius = Mathf.Min(MaxRadius, radius * 1.25f); return true;
            }
            int index = key - KeyCode.Alpha1;
            if (index >= 0 && index < ResourceTable.Count)
            {
                active = (ResourceType)index;
                UpdateVisibility();
                return true;
            }
            return false;
        }

        void PaintLine(Vector2 from, Vector2 to, bool eraseNow)
        {
            float ppu = layers[0].width / mapRect.width;
            float step = Mathf.Max(radius * 0.3f, 1f / ppu);
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / step));
            byte value = eraseNow ? (byte)0 : (byte)255;
            foreach (var layer in Targets(eraseNow))
            {
                bool changed = false;
                for (int i = 0; i <= n; i++) changed |= PaintDisc(layer, Vector2.Lerp(from, to, i / (float)n), value);
                if (!changed) continue;
                layer.dirty = true;
                previewTex[(int)layer.type].Apply(false);
            }
            SceneView.RepaintAll();
        }

        /// <summary>Boyama yalnız seçili katmana yapılır; silgi o an görünen bütün katmanlardan siler.</summary>
        List<KaynakKatmanVerisi> Targets(bool eraseNow)
        {
            var list = new List<KaynakKatmanVerisi>();
            for (int i = 0; i < layers.Length; i++)
                if (eraseNow ? IsShown(i) : (int)active == i) list.Add(layers[i]);
            return list;
        }

        bool IsShown(int i) => onlyActive ? (int)active == i : visible[i];

        bool PaintDisc(KaynakKatmanVerisi layer, Vector2 world, byte value)
        {
            float ppu = layer.width / mapRect.width;
            float px = (world.x - mapRect.xMin) * ppu;
            float py = (world.y - mapRect.yMin) * ppu;
            float rad = radius * ppu;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(px - rad));
            int x1 = Mathf.Min(layer.width - 1, Mathf.CeilToInt(px + rad));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(py - rad));
            int y1 = Mathf.Min(layer.height - 1, Mathf.CeilToInt(py + rad));
            if (x0 > x1 || y0 > y1) return false;

            bool changed = false;
            float rad2 = rad * rad;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - py;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - px;
                    if (dx * dx + dy * dy > rad2) continue;
                    int i = y * layer.width + x;
                    if (layer.values[i] == value) continue;
                    layer.values[i] = value;
                    changed = true;
                }
            }
            if (changed) RefreshPreviewBlock(layer, x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            return changed;
        }

        // ---------------------------------------------------------------- Önizleme

        /// <summary>Katmanları haritanın üstünde yarı saydam gösterir. Sahneye kaydedilmez (HideAndDontSave).</summary>
        void EnsurePreview()
        {
            if (previewRoot || EditorApplication.isPlaying) return;
            var map = FindFirstObjectByType<BiomeMap>();
            if (!map) return;
            Rect r = map.WorldRect;
            if (r.width <= 0f) return;

            previewRoot = new GameObject("KaynakOnizleme") { hideFlags = HideFlags.HideAndDontSave };
            previewRoot.transform.position = new Vector3(r.xMin, r.yMin, 0f);
            previewTex = new Texture2D[ResourceTable.Count];
            previewRenderers = new SpriteRenderer[ResourceTable.Count];
            var mapRenderer = map.GetComponent<SpriteRenderer>();

            for (int i = 0; i < ResourceTable.Count; i++)
            {
                var layer = layers[i];
                var tex = new Texture2D(layer.width, layer.height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                previewTex[i] = tex;
                RefreshPreview(layer);

                // FullRect şart: varsayılan Tight mesh, sprite kurulduğu andaki dolu piksellerin çevresini çizer;
                // sonradan boyanan yerler o şeklin dışında kalır ve önizleme yeniden kurulana dek görünmez.
                var sprite = Sprite.Create(tex, new Rect(0, 0, layer.width, layer.height), Vector2.zero,
                    layer.width / r.width, 0, SpriteMeshType.FullRect);
                sprite.hideFlags = HideFlags.HideAndDontSave;
                var go = new GameObject(layer.name) { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(previewRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = SortingOrder;
                if (mapRenderer) sr.sharedMaterial = mapRenderer.sharedMaterial;
                previewRenderers[i] = sr;
            }
            UpdateVisibility();
        }

        void DestroyPreview()
        {
            if (previewTex != null)
                foreach (var tex in previewTex)
                    if (tex) DestroyImmediate(tex);
            if (previewRenderers != null)
                foreach (var sr in previewRenderers)
                    if (sr && sr.sprite) DestroyImmediate(sr.sprite);
            if (previewRoot) DestroyImmediate(previewRoot);
            previewRoot = null;
            previewTex = null;
            previewRenderers = null;
        }

        void UpdateVisibility()
        {
            if (previewRenderers == null) return;
            for (int i = 0; i < previewRenderers.Length; i++)
            {
                if (!previewRenderers[i]) continue;
                previewRenderers[i].enabled = IsShown(i);
                // Seçili katman öbürlerinin üstünde
                previewRenderers[i].sortingOrder = SortingOrder + ((int)active == i ? 1 : 0);
            }
            SceneView.RepaintAll();
        }

        void RefreshPreviewAll()
        {
            if (previewTex == null || !LayersLoaded()) return;
            foreach (var layer in layers) RefreshPreview(layer);
            SceneView.RepaintAll();
        }

        void RefreshPreview(KaynakKatmanVerisi layer)
        {
            if (previewTex == null) return;
            RefreshPreviewBlock(layer, 0, 0, layer.width, layer.height);
            previewTex[(int)layer.type].Apply(false);
        }

        void RefreshPreviewBlock(KaynakKatmanVerisi layer, int x0, int y0, int w, int h)
        {
            var tex = previewTex?[(int)layer.type];
            if (!tex) return;
            Color32 c = ResourceTable.OverlayColor(layer.type);
            var block = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = (y0 + y) * layer.width + x0;
                for (int x = 0; x < w; x++)
                    block[y * w + x] = new Color32(c.r, c.g, c.b, (byte)(layer.values[row + x] / 2));
            }
            tex.SetPixels32(x0, y0, w, h, block);
        }
    }
}
