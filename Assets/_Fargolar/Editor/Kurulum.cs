using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// Projenin kurulumu: harita dokularının içe aktarma ayarları, yer tutucu simgeler ve
    /// dünya haritası sahnesi. Harita görselleri Tools/HaritaUretici/harita_uret.py ile üretilir.
    /// Menü: Fargolar. Toplu mod (batchmode) için *Batch metotları kullanılır.
    /// </summary>
    public static class Kurulum
    {
        const string Root = "Assets/_Fargolar";
        const string MapDir = Root + "/Map";
        const string SpriteDir = Root + "/Sprites";
        const string ImageDir = SpriteDir + "/Yerlesim"; // Tools/YerlesimResimleri/yerlesim_resmi.py yazar
        const string FontDir = Root + "/Fonts";
        const string UiDir = Root + "/UI"; // UI Toolkit: UXML (yapı), Tema/ (USS görünüm), Resimler/
        const string PanelSettingsPath = UiDir + "/ArayuzPaneli.asset";
        const string PlaceFontAssetPath = FontDir + "/FargolarSC SDF.asset"; // yer adı fontu (hazır varlık, kurulum üretmez)
        const string PlaceLabelMaterialPath = FontDir + "/YerAdiYazisi.mat";
        const string MapLabelMaterialPath = MapDir + "/HaritaYazisi.mat";
        const string SceneDir = "Assets/Scenes";
        public const string ScenePath = SceneDir + "/DunyaHaritasi.unity";
        const string MaskPath = MapDir + "/IklimMaskesi.png";
        const string ViewPath = MapDir + "/HaritaGorunumu.png";
        const string InfoPath = MapDir + "/HaritaBilgisi.json";
        const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        const string OutlineMaterialPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat";
        const string BuildPath = "Builds/Windows/Fargolar.exe";
        static readonly Color SeaColor = new Color32(18, 30, 47, 255);

        /// <summary>harita_uret.py'nin yazdığı HaritaBilgisi.json.</summary>
        [Serializable]
        class MapInfo
        {
            public float worldWidth = 80f;
            public float worldHeight = 60f;
            public float viewPixelsPerUnit = 51.2f;
            public float maskPixelsPerUnit = 25.6f;
            public int pathCellPixels = 8; // eski json'da yok: o zamanki değer
            public SettlementPos[] settlements = new SettlementPos[0];
            public BridgePos[] bridges = new BridgePos[0];
            public TrailPos[] trails = new TrailPos[0];
        }

        /// <summary>Dağ geçidindeki patika: düz liste x0, y0, x1, y1, ... (dünya birimi).</summary>
        [Serializable]
        class TrailPos
        {
            public float[] points;
        }

        /// <summary>Üreticinin koyduğu köprü: yer, açı (derece, nehre dik), boy (dünya birimi), tür (ahsap/tas).</summary>
        [Serializable]
        class BridgePos
        {
            public float x;
            public float y;
            public float angle;
            public float length;
            public string type;
        }

        [Serializable]
        class SettlementPos
        {
            public string id;
            public float x;
            public float y;
        }

        struct SettlementDef
        {
            public string Id;
            public string Name;
            public SettlementType Type;
            public string Faction;
            public string Description;
            public bool PlayerVillage;
            /// <summary>Resim dosyalarının adı: ImageDir/Image_simge.png ve Image_ziyaret.png. Yoksa yer tutucu simge.</summary>
            public string Image;
            /// <summary>Haritadaki simgenin genişliği (dünya birimi).</summary>
            public float IconSize;
            /// <summary>Ziyaret resmi pencereye sığmazsa görünen kısım: 0 alt, 0.5 orta, 1 üst.</summary>
            public float VisitFocus;
        }

        static readonly SettlementDef[] Settlements =
        {
            new SettlementDef
            {
                Id = "koy", Name = "Sencer'in Köyü", Type = SettlementType.Koy, Faction = "Gora'nın hanedanı (Sencer)",
                Description = "Ormanla dağın birleştiği ıssız vadide terk edilmiş bir köy. Gora idam edilince hanedanı buraya yerleşti.",
                PlayerVillage = true, Image = "koy_ayaz", IconSize = 1.3f, VisitFocus = 0.5f,
            },
            new SettlementDef
            {
                Id = "granax", Name = "Granax Başkenti", Type = SettlementType.Sehir, Faction = "Granax",
                Description = "Granax'ın başkenti. Genç Kral Simox burada hüküm sürüyor; Koç Hanedanlığı'nın nüfuzu giderek artıyor.",
                Image = "sehir_ova", IconSize = 1.6f, VisitFocus = 0.5f,
            },
            new SettlementDef
            {
                Id = "koc", Name = "Koç Hanedanlığı", Type = SettlementType.Sehir, Faction = "Koç Hanedanlığı",
                Description = "Doğu dağlarındaki Koç Hanedanlığı'nın merkezi. Kraliçe Yasmin'in memleketi; isyanda Granax'a asker gönderdi.",
                Image = "sehir_dag", IconSize = 1.6f, VisitFocus = 0.5f,
            },
            new SettlementDef
            {
                Id = "mavibulut", Name = "Mavi Bulut Krallığı", Type = SettlementType.Sehir, Faction = "Mavi Bulut Krallığı",
                Description = "Kuzeyde, ayaz topraklardaki uzak krallık. Sencer'in annesi Blue buradan geldi.",
                Image = "sehir_ayaz", IconSize = 1.6f, VisitFocus = 0.75f, // üstteki deniz görünsün
            },
        };

        static MapInfo LoadMapInfo()
        {
            if (!File.Exists(InfoPath))
                throw new Exception($"{InfoPath} yok. Önce haritayı üret: python Tools/HaritaUretici/harita_uret.py");
            return JsonUtility.FromJson<MapInfo>(File.ReadAllText(InfoPath));
        }

        static Vector2 PositionOf(MapInfo info, string id)
        {
            var p = info.settlements.FirstOrDefault(s => s.id == id)
                    ?? throw new Exception($"HaritaBilgisi.json içinde '{id}' yerleşimi yok.");
            return new Vector2(p.x, p.y);
        }

        // ================================================================ Toplu mod

        /// <summary>TextMeshPro temel kaynaklarını içe aktarır, bitince Unity'yi kapatır.</summary>
        public static void TmpIceAktarBatch()
        {
            const string settingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
            if (File.Exists(settingsPath))
            {
                Debug.Log("[Kurulum] TMP kaynakları zaten var.");
                EditorApplication.Exit(0);
                return;
            }

            bool done = false;
            AssetDatabase.importPackageCompleted += _ => done = true;
            AssetDatabase.importPackageFailed += (_, error) =>
            {
                Debug.LogError("[Kurulum] TMP içe aktarılamadı: " + error);
                EditorApplication.Exit(1);
            };
            TMP_PackageResourceImporter.ImportResources(true, false, false);

            // Toplu modda içe aktarma genellikle eşzamanlı biter.
            if (done || File.Exists(settingsPath))
            {
                AssetDatabase.Refresh();
                Debug.Log("[Kurulum] TMP kaynakları içe aktarıldı.");
                EditorApplication.Exit(0);
                return;
            }

            double start = EditorApplication.timeSinceStartup;
            EditorApplication.update += () =>
            {
                double elapsed = EditorApplication.timeSinceStartup - start;
                if (done || (elapsed > 60 && File.Exists(settingsPath)))
                {
                    AssetDatabase.Refresh();
                    Debug.Log("[Kurulum] TMP kaynakları içe aktarıldı.");
                    EditorApplication.Exit(0);
                }
                else if (elapsed > 300)
                {
                    Debug.LogError("[Kurulum] TMP içe aktarma zaman aşımına uğradı.");
                    EditorApplication.Exit(2);
                }
            };
        }

        public static void KurBatch() => RunBatch(HerSeyiKur);

        public static void WindowsDerleBatch() => RunBatch(() =>
        {
            if (!WindowsDerle()) throw new Exception("Windows derlemesi başarısız.");
        });

        static void RunBatch(Action action)
        {
            try
            {
                action();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ================================================================ Menü

        [MenuItem("Fargolar/Her Şeyi Baştan Kur", priority = 0)]
        public static void HerSeyiKur()
        {
            HaritaAyarlariniUygula();
            SimgeleriOlustur();
            YerlesimResimleriniAyarla();
            SahneyiKur();
        }

        /// <summary>Üreticinin yazdığı harita dokularını doğru ayarlarla içe aktarır.</summary>
        [MenuItem("Fargolar/Harita/Doku Ayarlarını Uygula", priority = 20)]
        public static void HaritaAyarlariniUygula()
        {
            var info = LoadMapInfo();
            AssetDatabase.ImportAsset(MaskPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(ViewPath, ImportAssetOptions.ForceUpdate);

            var mask = (TextureImporter)AssetImporter.GetAtPath(MaskPath);
            mask.textureType = TextureImporterType.Default;
            mask.isReadable = true;
            mask.mipmapEnabled = false;
            mask.filterMode = FilterMode.Point;
            mask.wrapMode = TextureWrapMode.Clamp;
            mask.npotScale = TextureImporterNPOTScale.None;
            mask.textureCompression = TextureImporterCompression.Uncompressed;
            mask.maxTextureSize = 2048;
            mask.SaveAndReimport();

            var view = (TextureImporter)AssetImporter.GetAtPath(ViewPath);
            view.textureType = TextureImporterType.Sprite;
            view.spriteImportMode = SpriteImportMode.Single;
            view.spritePixelsPerUnit = info.viewPixelsPerUnit;
            view.mipmapEnabled = true; // uzaklaşınca titreşmesin
            view.filterMode = FilterMode.Trilinear;
            view.anisoLevel = 4;
            view.wrapMode = TextureWrapMode.Clamp;
            view.textureCompression = TextureImporterCompression.CompressedHQ;
            view.maxTextureSize = 4096;
            var settings = new TextureImporterSettings();
            view.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            view.SetTextureSettings(settings);
            view.SaveAndReimport();
            Debug.Log("[Kurulum] Harita dokuları ayarlandı.");
        }

        [MenuItem("Fargolar/Harita/Yer Tutucu Simgeleri Oluştur", priority = 21)]
        public static void SimgeleriOlustur()
        {
            EnsureFolder(SpriteDir);

            SaveIcon("Daire", (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(32f, 32f));
                return d > 27f ? 0 : d > 22f ? 2 : 1;
            });

            var castle = new[]
            {
                new Vector2(10, 8), new Vector2(54, 8), new Vector2(54, 54), new Vector2(46, 54), new Vector2(46, 46),
                new Vector2(37, 46), new Vector2(37, 54), new Vector2(27, 54), new Vector2(27, 46), new Vector2(18, 46),
                new Vector2(18, 54), new Vector2(10, 54),
            };
            SaveIcon("Kale", (x, y) => PolygonIcon(castle, x, y, 4f));

            var star = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = i % 2 == 0 ? 30f : 13f;
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                star[i] = new Vector2(32f + Mathf.Cos(a) * r, 32f + Mathf.Sin(a) * r);
            }
            SaveIcon("Yildiz", (x, y) => PolygonIcon(star, x, y, 3.5f));
            Debug.Log("[Kurulum] Simgeler oluşturuldu.");
        }

        /// <summary>
        /// Yerleşim resimlerinin içe aktarma ayarları. Simge: 1 birim genişliğinde sprite (boyutunu sahnede ölçek
        /// verir). Ziyaret: pencerede RawImage ile kırpıldığı için en-boy oranı korunur.
        /// </summary>
        [MenuItem("Fargolar/Harita/Yerleşim Resimlerini Ayarla", priority = 22)]
        public static void YerlesimResimleriniAyarla()
        {
            if (!AssetDatabase.IsValidFolder(ImageDir))
            {
                Debug.Log("[Kurulum] Yerleşim resmi yok; yer tutucu simgeler kullanılacak.");
                return;
            }

            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ImageDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                string fileName = Path.GetFileNameWithoutExtension(path);
                bool icon = fileName.EndsWith("_simge") || fileName.StartsWith("kopru");
                ti.textureType = icon ? TextureImporterType.Sprite : TextureImporterType.Default;
                if (icon)
                {
                    ti.GetSourceTextureWidthAndHeight(out int width, out _);
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = width;
                    ti.alphaIsTransparency = true;
                    ti.maxTextureSize = 1024;
                }
                else
                {
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.maxTextureSize = 2048;
                }
                ti.mipmapEnabled = true; // küçülünce titreşmesin
                ti.filterMode = FilterMode.Trilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
                count++;
            }
            Debug.Log($"[Kurulum] {count} yerleşim resmi ayarlandı.");
        }

        [MenuItem("Fargolar/Sahneyi Baştan Kur", priority = 40)]
        public static void SahneyiKur()
        {
            EnsureFolder(SceneDir);
            var info = LoadMapInfo();

            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
            var view = AssetDatabase.LoadAssetAtPath<Sprite>(ViewPath);
            var circle = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/Daire.png");
            var castle = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/Kale.png");
            var star = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/Yildiz.png");
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            var outline = EtiketMalzemesi(AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath), MapLabelMaterialPath);
            var placeFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PlaceFontAssetPath);
            var placeLabel = placeFont ? EtiketMalzemesi(placeFont.material, PlaceLabelMaterialPath) : outline;
            if (!mask || !view || !circle || !castle || !star || !unlit)
                throw new Exception("Kurulum varlıkları eksik. Önce haritayı üret ve Fargolar > Harita menüsündeki adımları çalıştır.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var labelColor = new Color(0.98f, 0.95f, 0.88f, 1f);
            Vector2 start = PositionOf(info, Settlements.First(s => s.PlayerVillage).Id);

            // Kamera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(start.x, start.y, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SeaColor;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 100f;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraController>();

            // Harita
            var mapGo = new GameObject("Harita");
            var mapRenderer = mapGo.AddComponent<SpriteRenderer>();
            mapRenderer.sprite = view;
            mapRenderer.sharedMaterial = unlit;
            mapRenderer.sortingOrder = -100;
            var biomeMap = mapGo.AddComponent<BiomeMap>();
            Set(biomeMap, "mask", mask);
            Set(biomeMap, "pixelsPerUnit", info.maskPixelsPerUnit);
            Set(biomeMap, "pathCellPixels", info.pathCellPixels); // üreticiyle aynı hücre boyu
            // Kaynak sahaları elle boyanır (Fargolar > Kaynak Sahalarını Boya); dosya yoksa boş oluşur.
            KaynakKatmanlari.EnsureFiles();
            var resourceMap = mapGo.AddComponent<ResourceMap>();
            Set(resourceMap, "layers", KaynakKatmanlari.LoadAssets());

            // Oyun sistemleri
            var game = new GameObject("Oyun");
            game.AddComponent<GameTime>();
            game.AddComponent<WorldInput>();
            game.AddComponent<AutoTest>();

            // Yerleşimler
            var settlementsRoot = new GameObject("Yerlesimler");
            Settlement village = null;
            foreach (var def in Settlements)
            {
                var image = AssetDatabase.LoadAssetAtPath<Sprite>($"{ImageDir}/{def.Image}_simge.png");
                var icon = image ? image : def.PlayerVillage ? star : castle;
                var tint = image ? Color.white : def.PlayerVillage ? new Color(0.86f, 0.26f, 0.18f) : new Color(0.93f, 0.89f, 0.78f);
                float size = image ? def.IconSize : def.PlayerVillage ? 1.3f : 1.1f;
                var s = CreateSettlement(settlementsRoot.transform, def, PositionOf(info, def.Id), icon, tint, size, unlit, placeFont, placeLabel, labelColor);
                var visit = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ImageDir}/{def.Image}_ziyaret.png");
                if (visit)
                {
                    Set(s, "visitImage", visit);
                    Set(s, "visitImageFocus", def.VisitFocus);
                }
                if (def.PlayerVillage)
                {
                    s.gameObject.AddComponent<Village>();
                    village = s;
                }
            }

            // Köprüler: yerlerini harita üreticisi seçer, resim iklime göre ahşap ya da taş
            var bridgeSprites = new Dictionary<string, Sprite>
            {
                ["ahsap"] = AssetDatabase.LoadAssetAtPath<Sprite>(ImageDir + "/kopru_ahsap.png"),
                ["tas"] = AssetDatabase.LoadAssetAtPath<Sprite>(ImageDir + "/kopru_tas.png"),
            };
            var anyBridge = bridgeSprites.Values.FirstOrDefault(s => s);
            if (anyBridge)
            {
                var bridgesRoot = new GameObject("Kopruler");
                foreach (var b in info.bridges)
                {
                    var sprite = b.type != null && bridgeSprites.TryGetValue(b.type, out var s) && s ? s : anyBridge;
                    CreateBridge(bridgesRoot.transform, b, sprite, unlit);
                }
            }

            // Patikalar: haritaya oyulup çizildi; birlik dağ geçidinden bunların üstünden yürür
            if (info.trails.Length > 0)
            {
                var trailsRoot = new GameObject("Patikalar");
                foreach (var t in info.trails)
                {
                    if (t.points == null || t.points.Length < 4) continue;
                    var pts = new Vector2[t.points.Length / 2];
                    for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(t.points[2 * i], t.points[2 * i + 1]);
                    var trailGo = new GameObject("Patika");
                    trailGo.transform.SetParent(trailsRoot.transform, false);
                    trailGo.AddComponent<Trail>().SetPoints(pts);
                }
            }

            // Birlik
            var partyGo = new GameObject("Birlik");
            partyGo.transform.position = start;
            var partyVisual = new GameObject("Gorsel");
            partyVisual.transform.SetParent(partyGo.transform, false);
            partyVisual.transform.localScale = Vector3.one * 0.6f;
            var partyRenderer = partyVisual.AddComponent<SpriteRenderer>();
            partyRenderer.sprite = circle;
            partyRenderer.color = new Color(0.98f, 0.78f, 0.22f);
            partyRenderer.sharedMaterial = unlit;
            partyRenderer.sortingOrder = 10;
            WorldLabel(partyGo.transform, "Sencer", new Vector2(0f, 0.7f), 4f, labelColor, 11, FontStyles.Bold, null, outline);
            var party = partyGo.AddComponent<Party>();
            Set(party, "startSettlement", village);

            var lineGo = new GameObject("YolCizgisi");
            var line = lineGo.AddComponent<LineRenderer>();
            line.sharedMaterial = unlit;
            line.widthMultiplier = 0.1f;
            line.startColor = line.endColor = new Color(1f, 0.9f, 0.6f, 0.9f);
            line.sortingOrder = 8;
            line.positionCount = 0;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            Set(party, "pathLine", line);

            // Arayüz (UI Toolkit): UIDocument kök UXML'i kurar, Hud öğeleri bulup davranış bağlar.
            var uiGo = new GameObject("Arayuz");
            var document = uiGo.AddComponent<UIDocument>();
            document.panelSettings = ArayuzPaneli();
            document.visualTreeAsset = LoadUi<VisualTreeAsset>("Arayuz.uxml");
            var hud = uiGo.AddComponent<Hud>();
            Set(hud, "dialogTemplate", LoadUi<VisualTreeAsset>("Pencereler/KararPenceresi.uxml"));
            Set(hud, "hudPanelTemplate", LoadUi<VisualTreeAsset>("Pencereler/HudPaneli.uxml"));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Kurulum] Sahne kuruldu: " + ScenePath);
        }

        /// <summary>
        /// Arayüz panelinin ayarları (PanelSettings; uGUI'deki CanvasScaler'ın karşılığı): 1920x1080 referansla
        /// ölçeklenir, genişlik ve yüksekliğe eşit ağırlık verir; tema UI/Tema/Fargolar.tss. Varlık yoksa üretilir.
        /// </summary>
        static PanelSettings ArayuzPaneli()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }
            settings.themeStyleSheet = LoadUi<ThemeStyleSheet>("Tema/Fargolar.tss");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        static T LoadUi<T>(string relativePath) where T : Object
        {
            string path = UiDir + "/" + relativePath;
            return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception("Arayüz dosyası bulunamadı: " + path);
        }

        [MenuItem("Fargolar/Windows Derlemesi Al", priority = 60)]
        public static bool WindowsDerle()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Debug.Log($"[Kurulum] Derleme sonucu: {summary.result}, {summary.totalErrors} hata, {summary.totalSize / (1024 * 1024)} MB → {BuildPath}");
            return summary.result == BuildResult.Succeeded;
        }

        // ================================================================ Yardımcılar

        static Settlement CreateSettlement(Transform parent, SettlementDef def, Vector2 position, Sprite icon, Color tint,
            float size, Material material, TMP_FontAsset labelFont, Material labelMaterial, Color labelColor)
        {
            var go = new GameObject(def.Name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var s = go.AddComponent<Settlement>();
            Set(s, "displayName", def.Name);
            Set(s, "type", def.Type);
            Set(s, "faction", def.Faction);
            Set(s, "description", def.Description);

            var visual = new GameObject("Gorsel");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * size;
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = icon;
            sr.color = tint;
            sr.sharedMaterial = material;
            sr.sortingOrder = 5;

            // Ad, simgenin görünen (saydam olmayan) üst kenarının hemen üstüne oturur.
            // Simgeler kare kırpıldığı için geniş resimlerde üstte boşluk kalır; bu yüzden
            // resim sınırı yerine sprite ağının (Tight mesh) en üst noktası kullanılır.
            float top = size * 0.5f;
            if (icon)
            {
                float maxY = float.MinValue;
                foreach (var v in icon.vertices) maxY = Mathf.Max(maxY, v.y);
                if (maxY > float.MinValue) top = maxY * size;
            }
            const float labelGap = 0.04f;

            // Yer adı fontu small caps; kalın stil gerekmez
            var label = WorldLabel(go.transform, def.Name, new Vector2(0f, top + labelGap), labelFont ? 5f : 4.5f, labelColor, 6,
                labelFont ? FontStyles.Normal : FontStyles.Bold, labelFont, labelMaterial);
            // Pivot alt kenarda: yazı yüksekliği ne olursa olsun alt çizgisi simgeye yakın durur
            label.alignment = TextAlignmentOptions.Bottom;
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            return s;
        }

        static void CreateBridge(Transform parent, BridgePos b, Sprite sprite, Material material)
        {
            var go = new GameObject("Kopru");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(b.x, b.y, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, b.angle);
            go.transform.localScale = Vector3.one * b.length; // resim 1 birim uzunlukta içe aktarılır
            go.AddComponent<Bridge>(); // yol köprü hücresinden geçerse birlik bunun üstünden yürür
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = material;
            sr.sortingOrder = 2;

            // Gölge resimde yok (köprü dönüyor); haritadaki ışık gibi hep sağ alta düşer
            var shadow = new GameObject("KopruGolgesi");
            shadow.transform.SetParent(parent, false);
            shadow.transform.position = new Vector3(b.x + 0.03f, b.y - 0.03f, 0f);
            shadow.transform.rotation = go.transform.rotation;
            shadow.transform.localScale = go.transform.localScale;
            var ssr = shadow.AddComponent<SpriteRenderer>();
            ssr.sprite = sprite;
            ssr.sharedMaterial = material;
            ssr.color = new Color(0f, 0f, 0f, 0.4f);
            ssr.sortingOrder = 1;
        }

        /// <summary>
        /// Harita yazıları için malzeme: kalın koyu kontur ve hafif gölge, karda da ormanda da okunsun.
        /// Kaynağa (yazı tipinin kendi malzemesine) dokunmadan kopyası verilen yola yazılır.
        /// </summary>
        static Material EtiketMalzemesi(Material kaynak, string yol)
        {
            if (!kaynak) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(yol);
            if (!m)
            {
                m = new Material(kaynak);
                AssetDatabase.CreateAsset(m, yol);
            }
            else
            {
                m.CopyPropertiesFromMaterial(kaynak);
            }
            m.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.04f, 1f));
            m.SetFloat("_OutlineWidth", 0.28f);
            m.SetFloat("_FaceDilate", 0.12f);
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.55f));
            m.SetFloat("_UnderlayOffsetX", 0.6f);
            m.SetFloat("_UnderlayOffsetY", -0.6f);
            m.SetFloat("_UnderlayDilate", 0.3f);
            m.SetFloat("_UnderlaySoftness", 0.4f);
            m.EnableKeyword("OUTLINE_ON");
            ShaderUtilities.UpdateShaderRatios(m); // kontur ve gölge kırpılmasın
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        static TextMeshPro WorldLabel(Transform parent, string text, Vector2 localPos, float fontSize, Color color,
            int sortingOrder, FontStyles style, TMP_FontAsset font, Material material)
        {
            var go = new GameObject("Etiket: " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(20f, 3f);
            if (font) tmp.font = font;
            if (material) tmp.fontSharedMaterial = material;
            tmp.sortingOrder = sortingOrder;
            return tmp;
        }

        /// <summary>Serileştirilmiş (private) bir alanı ayarlar.</summary>
        static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field) ?? throw new Exception($"{target.GetType().Name}.{field} alanı bulunamadı.");
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                case bool b: p.boolValue = b; break;
                case Enum e: p.enumValueIndex = Convert.ToInt32(e); break;
                case Vector2 v: p.vector2Value = v; break;
                case Object[] arr:
                    p.arraySize = arr.Length;
                    for (int i = 0; i < arr.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                    break;
                default: throw new Exception("Desteklenmeyen tür: " + value?.GetType());
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>64x64 beyaz simge (koyu kenarlı). Şekil: 0 = dışarıda, 1 = dolgu, 2 = kenar.</summary>
        static void SaveIcon(string name, Func<float, float, int> shape)
        {
            const int size = 64;
            var px = new Color32[size * size];
            var edge = new Color(0.13f, 0.12f, 0.11f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int fill = 0;
                    int outline = 0;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        for (int sx = 0; sx < 4; sx++)
                        {
                            int v = shape(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f);
                            if (v == 1) fill++;
                            else if (v == 2) outline++;
                        }
                    }
                    int total = fill + outline;
                    if (total == 0) continue;
                    Color c = (Color.white * fill + edge * outline) / total;
                    c.a = total / 16f;
                    px[y * size + x] = c;
                }
            }

            string path = $"{SpriteDir}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = size;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        static int PolygonIcon(Vector2[] poly, float x, float y, float edgeWidth)
        {
            var p = new Vector2(x, y);
            if (!InsidePolygon(poly, p)) return 0;
            float d = float.MaxValue;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Length];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                d = Mathf.Min(d, Vector2.Distance(p, a + ab * t));
            }
            return d <= edgeWidth ? 2 : 1;
        }

        static bool InsidePolygon(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
