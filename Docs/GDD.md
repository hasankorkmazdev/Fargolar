# Fargolar – Oyun Tasarım Dokümanı

## Özet
- **Tür:** Strateji / simülasyon
- **Görünüm:** 2D, tepeden (top-down)
- **Motor:** Unity 6 (6000.3), URP 2D; arayüz UI Toolkit (UXML + USS)
- **Platform:** Önce masaüstü (Windows), sonra mobil
- **Dönem:** Orta çağ
- **Harita:** Kurgu, şekli Azgaar'da çizildi. Ortada iç deniz, çevresinde ana kara, kuzeyde adalar. Gerçekçi kabartmalı görünüm. Ayaz, Dağlık, Ormanlık, Çöl ve Ova. Ayrıntı: [Harita.md](Harita.md)
- **Zaman:** Gerçek zamanlı, duraklatılabilir ve hızlandırılabilir

## Oyun Akışı
1. **Köy:** Sencer, terk edilmiş köyden başlar. Köy gelişim bölgesidir; önce köyün ihtiyaçları giderilir.
2. **Fetih:** Ardından bölgeler tek tek ele geçirilir.

## Köy İhtiyaçları
Bir aşama tamamlanınca sonraki açılır.
1. **Hayatta kalma:** Yiyecek, su, barınma, yakacak
2. **Güvenlik:** Savunma (çit, nöbet kulesi), asker
3. **Büyüme:** Malzeme (odun, taş), para, nüfus

## Erzak
1 erzak = 1 kişinin 1 günlük yiyeceği.

| Kaynak | Erzak |
|---|---|
| İnek | 250 |
| Domuz | 80 |
| 1 sepet meyve | 1 |

## Başlangıç Nüfusu
| Grup | Kişi | Not |
|---|---|---|
| Aile | 5 | Sencer, Blue, 3 kardeş |
| Sadık adamlar | 6 | Gora'nın isyandan sağ çıkan silahlı adamları |
| Hizmetkârlar | 5 | Özel yetenekleri yok |
| Diğerleri | 9 | Köylü aileler, zanaatkârlar |
| **Toplam** | **25** | |

Başlangıç erzakı: 175 (25 kişi × 7 gün)

## Görevler
### 1. Av
- Sencer, 2 adamıyla avlanmaya çıkar.
- 1-2 gün avlanır, köy için yiyecek elde eder.
- Avcılık yeteneği artar.

## Temel Döngü

## Sistemler
| Sistem | Kapsam | Durum |
|---|---|---|
| Dünya haritası | Hareket, yerleşimler, zaman akışı, iklim bölgeleri. Ayrıntı: [Harita.md](Harita.md) | Prototip |
| Yerleşimler | Şehir, kale, köy; menü tabanlı ziyaret. Haritada simgesi ve ziyaret penceresinde resmi olur; resim türe ve iklime göre değişir. Ayrıntı: [YerlesimResimleri.md](YerlesimResimleri.md) | Prototip (dört yerleşimin resmi var) |
| Köy | İhtiyaçlar, gelişim aşamaları | Prototip (yalnız yiyecek) |
| Kaynaklar | Yapı malzemeleri: odun, taş. Kaynak sahaları (Ağaç, Hayvan, Tarım, Meyve, Maden, Taş) haritada elle boyanır. Ayrıntı: [Kaynaklar.md](Kaynaklar.md) | Prototip (yalnız sahalar; av ve meyve bağlı) |
| Yetenekler | Kullandıkça artar. Ayrıntı: [Skill.md](Skill.md) | Prototip (Avcılık, Yol bulma, Lojistik) |
| Birlik | Asker, moral, erzak, maaş | Prototip (yalnız erzak) |
| Taraflar | Krallıklar, ilişkiler, diplomasi | Taslak |
| Ekonomi | Ticaret, fiyatlar, gelir/gider | Taslak |
| Savaş | — | **Belirlenmedi** |

## Prototip (Geçici Değerler)
İlk oynanabilir sürüm: haritada yürüme, av, köy deposu, yetenekler. Grafikler yer tutucudur. Aşağıdaki sayılar denemelik; oynadıkça değişecek.

| Konu | Değer |
|---|---|
| Zaman | 1x'te 1 oyun günü = 60 sn. Hızlar 1x / 3x / 8x. Menü açıkken zaman durur. |
| Pencereler | Yalnız karar pencereleri (örn. ava çıkma) kiplidir: arkası kararır, seçim yapılmadan harita tıklanmaz, görünümü parşömen ([ArayuzResimleri.md](ArayuzResimleri.md)). Yerleşim menüsü solda açılır: ad, resim, küçük yazıyla açıklama, çizgi, altında seçenekler; haritaya tıklamak birliği yola çıkarır. Menü açıkken zaman durur; köyde "Burada bekle" seçilirse menü açık kalır ve zaman akar ("Beklemeyi bırak" ya da menüyü kapatmak durdurur). Yetenekler, ticaret gibi pencereler kipli değildir. Esc (mobilde geri) en üsttekini kapatır. |
| HUD panelleri | Ekranın sağında sürekli duran, hafif saydam paneller; oyunu durdurmaz, başlığa tıklayınca katlanır. İlki Görevler: o anki görevler madde madde, tamamlanan üstü çizili. Görev sistemi henüz yok; şimdilik köyün aşaması ve ihtiyaçları görev olarak görünür. |
| Birlik | Sencer + 2 adam. 9 erzak taşır (3 gün). Köy deposunda 166 erzak (toplam 175). |
| Av | Yalnız Hayvan sahasında yapılır. 24-48 saat sürer. Avcı başına günlük domuz şansı araziye göre değişir (en yüksek Ormanlık %35). Meyve yalnız Meyve sahasında toplanır. |
| Kaynak sahaları | Elle boyanır, rastgele değil. Tükenme yok; şimdilik var/yok (yoğunluk ileride). Ayrıntı: [Kaynaklar.md](Kaynaklar.md) |
| Avcılık | Her seviye av şansını %10 artırır |
| Yol bulma | Her seviye zor arazinin yavaşlatmasını %5 azaltır (en çok %50) |
| Lojistik | Her seviye erzak tüketimini %3 azaltır (en çok %30) |
| Yetenek seviyesi | 0-10. Kullandıkça deneyim gelir. |
| Yürünebilirlik | Dağlık ve nehir geçilmez; dağ yalnız geçitten (%35), nehir yalnız köprüden (%100) geçilir. Geçit ve köprüleri harita üreticisi koyar, maskede elle düzeltilir. Geçitte dağ oyulur ve patika çizilir; birlik köprünün ve patikanın üstünden yürür. Ayrıntı: [Harita.md](Harita.md) |
| Orman | Haritada ağaçların sık olduğu yer Ormanlık sayılır: küçük dağınık korular, karanın ~%18'i. Ayazda ve yüksek yamaçlarda uzun çamlar sık. Ayrıntı: [Harita.md](Harita.md) |
| Köy | Kuzeydeki adada (ayaz). Ada ana karaya bağlı değil; diğer yerleşimlere henüz gidilemiyor. |
| Yerleşim resmi | Simge haritada köyde 1.3, şehirde 1.6 birim genişlikte. Ziyaret resmi menüde 560 genişlikte, 160-340 yükseklikte. |
| Dev modu | F3: imleçte koordinat, arazi ve kaynak, haritada yürünebilirlik katmanı; R kaynak sahalarını sırayla gösterir; Ctrl + tık birliği ışınlar. Yalnız geliştirme için. |

Henüz yok: barınma ve yakacak, ticaret, diplomasi, moral, maaş, kayıt/yükleme, mevsimler, deniz yolculuğu (adalara gidilemiyor).

## Açık Kararlar
- Savaş mekaniği
- Görsel stil (harita ve yerleşim resimleri tepeden, gerçekçi; yerleşim resimleri yapay zekâyla üretilir; haritadaki yer adları Almendra SC yazı tipiyle; karar pencereleri parşömen, başlıkları FargolarSC; arayüz metinleri LiberationSans. Arayüzün geri kalanının görünümü ve karakterler belirlenmedi.)
- Tarafların kültürü ve mimarisi (yerleşim resimleri şimdilik yalnız iklime göre farklı)
- Dönem ayrıntısı (erken mi, geç orta çağ mı)
- Harita büyüklüğü ve mevsimler. Ayrıntı: [Harita.md](Harita.md)
