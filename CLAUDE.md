# Fargolar
Unity ve Oyun dünyasında yeniyim WebApp konusunda deneyimliyim.
Proje geliştirilirken hiç bilmeyen birinin geliştirdiğini unutma ve olabildiğince yaptığın işleri öğreterek ve nasıl yapıldığını veya yapılacağını söyle.
Eğer bir sistem geliştiriyorsak bunu öğrenebilmem için sektördeki adını bana söyle araştırmamı öğrenmemi istersen öğrenirim.
Eğer sormadıysam aşırı detay açıklama yapmaktan kaçın.
C#,OOP,JS,Relationed DB yapılarına hakimim. Aslen Bilgisayar Mühendisiyim bu konular hakkında bilgi vermene gerek yok.




Unity ile 2D tepeden görünümlü, orta çağda geçen strateji/simülasyon oyunu. Harita kurgu (ortada iç deniz; ayaz, dağlık, ormanlık, çöl, ova); zaman gerçek zamanlı akar, duraklatılabilir.
Oyuncu dünya haritasında hareket eder, şehirleri ve kaleleri ziyaret eder, birliğini yönetir, diğer taraflarla etkileşime girer.

Tasarım dokümanı: [Docs/GDD.md](Docs/GDD.md)
Krallıklar ve hanedanlar: [Docs/Taraflar.md](Docs/Taraflar.md)
Yetenekler: [Docs/Skill.md](Docs/Skill.md)
Harita: [Docs/Harita.md](Docs/Harita.md)
Kaynaklar: [Docs/Kaynaklar.md](Docs/Kaynaklar.md)
Yerleşim resimleri (yapay zekâ komutları): [Docs/YerlesimResimleri.md](Docs/YerlesimResimleri.md)
Arayüz resimleri (karar penceresi / modal): [Docs/ArayuzResimleri.md](Docs/ArayuzResimleri.md)
Hikâye: [Docs/Hikaye.md](Docs/Hikaye.md) — `[KÖŞELİ_PARANTEZ]` içindeki isimler henüz belirlenmedi, isim uydurma.

## Proje
- Unity 6000.3.11f1, URP 2D, Input System. Önce masaüstü (Windows), sonra mobil.
- Sahne: `Assets/Scenes/WorldMap.unity`. Kod: `Assets/_Fargolar/Scripts` (namespace `Fargolar`). Editör araçları: `Assets/_Fargolar/Editor`, Unity'de **Fargolar** menüsü.
- Harita görselleri Python ile üretilir: `python Tools/HaritaUretici/harita_uret.py --azgaar Tools/HaritaUretici/kaynak/Bateland.svg` (numpy, scipy; yaklaşık 2 dakika). Şekil kullanıcının Azgaar haritasından gelir, arazi aşınmayla oluşturulur. Harita gerçekçi görünmeli; şematik/düz renkli harita istenmiyor.
- Kullanıcı iklim maskesini (`Assets/_Fargolar/Map/ClimateMask.png`) elle boyayabilir; üretici farkı `Tools/HaritaUretici/kaynak/Bateland_IklimDuzeltme.png`'ye kaydedip her üretimde uygular. Bu katmanı ve maskedeki elle değişiklikleri silme.
- Yerleşim resimleri (Gemini çıktısı) `Tools/YerlesimResimleri/kaynak/`'ta durur; `python Tools/YerlesimResimleri/yerlesim_resmi.py` (Pillow gerekir) simgelerin magenta arka planını silip hepsini `Assets/_Fargolar/Sprites/Settlements/`'e yazar. Dosya adları İngilizce: `<tür>_<iklim>_icon` / `_visit` (ör. `village_tundra_icon`), köprüler `bridge_wood` / `bridge_stone`.
- Modal resimleri (`modal_paper`, `modal_roll`, `modal_seal`, `modal_button`) `Tools/ArayuzResimleri/kaynak/`'ta durur; `python Tools/ArayuzResimleri/arayuz_resmi.py` arka planı silip `Assets/_Fargolar/UI/Images/`'a yazar. İçe aktarma ve 9-slice payları `Editor/UiImageImporter.cs`'te kendiliğinden uygulanır; USS resimlere doğrudan başvurur (`UI/Theme/Modal.uss`).
- Yer adı fontu: `Assets/_Fargolar/Fonts/FargolarSC SDF.asset` (hazır TextMeshPro varlığı; kurulum onu yeniden üretmez, dokunma). Kaynağı `FargolarSC-Regular.ttf`: `python Tools/Font/font_yamala.py` (fonttools gerekir) Almendra SC'ye eksik Türkçe harfleri (ğ ş İ, noktalı small caps i) ekler. OFL lisansı gereği yamalı fontun adında "Almendra" geçmez.
- Kaynak sahaları (Ağaç, Hayvan, Tarım, Meyve, Maden, Taş) elle boyanır: *Fargolar > Paint Resource Fields* → `Assets/_Fargolar/Map/ResourceFields/*.png` (`Wood`, `Wildlife`, `Farmland`, `Fruit`, `Ore`, `Stone`) (gri tonlu, 0 = yok). Kullanıcının boyadığı sahaları silme; rastgele saha üretme. İlk taslak iklim maskesinden çıkarıldı: `python Tools/KaynakSahalari/kaynak_sahalari.py` (var olanı korur, yalnız ekler; sonra pencerede *Load from disk*).
- Sahne ve simgeler kurulum betiğiyle üretilir (*Fargolar > Rebuild Everything*, `Editor/ProjectSetup.cs`). Toplu modda: `-executeMethod Fargolar.EditorTools.ProjectSetup.RebuildBatch`, derleme `BuildWindowsBatch`. Elle yapılan sahne değişiklikleri bu komutla silinir.
- Girdi `Pointer` üzerinden okunur ki mobilde dokunma da çalışsın; arayüz 1920x1080 referansla ölçeklenir.
- Arayüz **UI Toolkit**: yapı `Assets/_Fargolar/UI/GameUI.uxml` (çok örnekli parçalar `UI/Templates/` şablonları), görünüm `UI/Theme/*.uss` (tema `Fargolar.tss`; renkler `Common.uss`'te değişken), davranış `Scripts/UI` (`Hud` öğeleri adıyla bulur). Tek UIDocument + tek PanelSettings (`UI/PanelSettings.asset`, ProjectSetup üretir). Saydam kaplar UXML'de `picking-mode="Ignore"` olmalı, yoksa haritaya tıklama gitmez. UI Builder'da önizleme için tema olarak `Fargolar.tss` seçilir. Metin yazı tipi LiberationSans; FargolarSC yalnız modal başlığında.
- Pencereler `UiWindow`'dan türer (bir arayüz öğesini saran düz C# sınıfı), `Windows.Add(...)` ile bağlanır; yığın, arka karartma (backdrop) ve zaman durdurma yöneticidedir. Yalnız karar pencereleri kiplidir (modal): `Decisions` içinden `Modal.Show(...)` ile açılır. Ekran kenarında sürekli duran yarı saydam bilgi panelleri `HudPanel`'den türer, `Hud.RightColumn.Add<T>()` ile kurulur (ilki `QuestPanel`; görevler `Objectives`'ten gelir).
- Otomatik deneme: derlenmiş oyun `-autotest <klasör>` ile açılırsa akışı kendi oynar ve ekran görüntüsü alır (`Scripts/Dev/AutoTest.cs`).
- Dev modu: oyunda F3 (ya da `-dev` ile başlat). İmleçte dünya koordinatı, harita oranı (`--yerlesim` ile aynı) ve arazi görünür; C kopyalar. Haritada geçilmez yerler kırmızı, geçitler sarı, köprüler mavi görünür; R kaynak sahalarını gösterir; Ctrl + tık birliği ışınlar (`Scripts/Dev/DevMode.cs`, `WorldInput.cs`).

## Kurallar
- Şu aşama **prototip**: grafikler yer tutucu, sayılar geçici (GDD > Prototip).
- Dokümanlar ve oyun içi metinler (oyuncunun gördüğü her şey) Türkçe; dokümanlar kısa yazılır.
- C# ve Unity tarafı İngilizce: tanımlayıcılar, yorumlar, UXML/USS adları, asset ve klasör adları, editör menüleri, loglar, hata mesajları, dev modu ve otomatik test yazıları. Python araçlarının içi Türkçe kalabilir; Unity'ye yazdıkları dosya adları İngilizcedir.
- Savaş mekaniği ve görsel stil henüz belirlenmedi; bunlar hakkında karar uydurma, sor.
- Yeni bir karar alınınca `Docs/GDD.md` güncellenir.
- Sonuç odaklılık yerine kalite ön planda olacak.
- Sektör standartlarına uygun bir yapı ile geliştirme sürdürülecek.
