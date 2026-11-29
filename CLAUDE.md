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
Arayüz resimleri (parşömen): [Docs/ArayuzResimleri.md](Docs/ArayuzResimleri.md)
Hikâye: [Docs/Hikaye.md](Docs/Hikaye.md) — `[KÖŞELİ_PARANTEZ]` içindeki isimler henüz belirlenmedi, isim uydurma.

## Proje
- Unity 6000.3.11f1, URP 2D, Input System. Önce masaüstü (Windows), sonra mobil.
- Sahne: `Assets/Scenes/DunyaHaritasi.unity`. Kod: `Assets/_Fargolar/Scripts` (namespace `Fargolar`). Editör araçları: `Assets/_Fargolar/Editor`, Unity'de **Fargolar** menüsü.
- Harita görselleri Python ile üretilir: `python Tools/HaritaUretici/harita_uret.py --azgaar Tools/HaritaUretici/kaynak/Bateland.svg` (numpy, scipy; yaklaşık 2 dakika). Şekil kullanıcının Azgaar haritasından gelir, arazi aşınmayla oluşturulur. Harita gerçekçi görünmeli; şematik/düz renkli harita istenmiyor.
- Kullanıcı `IklimMaskesi.png`'yi elle boyayabilir; üretici farkı `Tools/HaritaUretici/kaynak/Bateland_IklimDuzeltme.png`'ye kaydedip her üretimde uygular. Bu katmanı ve maskedeki elle değişiklikleri silme.
- Yerleşim resimleri (Gemini çıktısı) `Tools/YerlesimResimleri/kaynak/`'ta durur; `python Tools/YerlesimResimleri/yerlesim_resmi.py` (Pillow gerekir) simgelerin magenta arka planını silip hepsini `Assets/_Fargolar/Sprites/Yerlesim/`'e yazar.
- Arayüz resimleri (parşömen, rulo, mühür, buton) `Tools/ArayuzResimleri/kaynak/`'ta durur; `python Tools/ArayuzResimleri/arayuz_resmi.py` arka planı silip `Assets/_Fargolar/Resources/Arayuz/`'a yazar. İçe aktarma ve 9-slice payları `Editor/ArayuzResmiAyari.cs`'te kendiliğinden uygulanır; kod resimleri `UiArt` ile yükler.
- Yer adı fontu: `Assets/_Fargolar/Fonts/FargolarSC SDF.asset` (hazır TextMeshPro varlığı; kurulum onu yeniden üretmez, dokunma). Kaynağı `FargolarSC-Regular.ttf`: `python Tools/Font/font_yamala.py` (fonttools gerekir) Almendra SC'ye eksik Türkçe harfleri (ğ ş İ, noktalı small caps i) ekler. OFL lisansı gereği yamalı fontun adında "Almendra" geçmez.
- Kaynak sahaları (Ağaç, Hayvan, Tarım, Meyve, Maden, Taş) elle boyanır: *Fargolar > Kaynak Sahalarını Boya* → `Assets/_Fargolar/Map/Kaynaklar/*.png` (gri tonlu, 0 = yok). Kullanıcının boyadığı sahaları silme; rastgele saha üretme. İlk taslak iklim maskesinden çıkarıldı: `python Tools/KaynakSahalari/kaynak_sahalari.py` (var olanı korur, yalnız ekler; sonra pencerede *Diskten yükle*).
- Sahne ve simgeler kurulum betiğiyle üretilir (*Fargolar > Her Şeyi Baştan Kur*). Elle yapılan sahne değişiklikleri bu komutla silinir.
- Girdi `Pointer` üzerinden okunur ki mobilde dokunma da çalışsın; arayüz 1920x1080 referansla ölçeklenir.
- Pencereler `UiWindow`'dan türer, `WindowManager.Create<T>()` ile kurulur; yığın, karartma ve zaman durdurma yöneticidedir. Yalnız karar pencereleri kiplidir: `Decisions` içinden `Dialog.Show(...)` ile açılır. Ekran kenarında sürekli duran yarı saydam bilgi panelleri `HudPanel`'den türer, `Hud.RightColumn.Add<T>()` ile kurulur (ilki `QuestPanel`; görevler `Objectives`'ten gelir).
- Otomatik deneme: derlenmiş oyun `-otomatikTest <klasör>` ile açılırsa akışı kendi oynar ve ekran görüntüsü alır (`Scripts/Dev/AutoTest.cs`).
- Dev modu: oyunda F3 (ya da `-dev` ile başlat). İmleçte dünya koordinatı, harita oranı (`--yerlesim` ile aynı) ve arazi görünür; C kopyalar. Haritada geçilmez yerler kırmızı, geçitler sarı, köprüler mavi görünür; R kaynak sahalarını gösterir; Ctrl + tık birliği ışınlar (`Scripts/Dev/DevMode.cs`, `WorldInput.cs`).

## Kurallar
- Şu aşama **prototip**: grafikler yer tutucu, sayılar geçici (GDD > Prototip).
- Dokümanlar ve oyun içi metinler Türkçe; dokümanlar kısa yazılır.
- Savaş mekaniği ve görsel stil henüz belirlenmedi; bunlar hakkında karar uydurma, sor.
- Yeni bir karar alınınca `Docs/GDD.md` güncellenir.
- Sonuç odaklılık yerine kalite ön planda olacak.
- Sektör standartlarına uygun bir yapı ile geliştirme sürdürülecek.
- 
