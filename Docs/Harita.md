# Harita

![Oyundaki harita](HaritaOnizleme.png)

*Oyundaki harita (küçültülmüş). Kırmızı nokta Sencer'in köyü, siyah noktalar diğer yerleşimler.*

## Temel Karar
- Harita **kurgu**. Şekli Azgaar Fantasy Map Generator'da çizildi (`Tools/HaritaUretici/kaynak/Bateland.svg`, yükseklik katmanı).
- Görünüm **gerçekçi**: aşınmış dağ sıraları, karlı zirveler, girintili kıyılar, kıvrılan nehirler, koyu deniz.
- Ortada büyük bir iç deniz var. Ana kara batıdan başlar, güneyden dolaşıp doğuya uzanır. Kuzeyde iki büyük ada, iç denizde küçük adacıklar var.
- Dört iklim bölgesi ve Ova var.
- Bölge ve yer adları belirlenmedi.

## İklim Bölgeleri
| Bölge | Konum | Arazi | Kaynak | Hareket | Zorluk |
|---|---|---|---|---|---|
| Ayaz | Kuzey adaları, kuzeydoğu | Karlı düzlük, buzul, donmuş göl, seyrek çam | Kürk, balık, kereste | Karda yavaş (%55) | Soğuk yüzünden yakacak tüketimi artar. Tipi çıkar. |
| Dağlık | Doğuda kuzey-güney sıradağ, kuzeydoğu, kuzey adası; batıda dağınık dağlar | Zirve, geçit, yayla | Taş, demir, maden | Geçilmez; yalnızca geçitlerden, yavaş (%35) | Çığ, heyelan, dar geçitler |
| Ormanlık | Ağaçların sık olduğu her yer; en çok batıda | Sık orman, nehir, açıklık | Odun, av, şifalı ot | Yolda normal, yol dışında yavaş (%60) | Kaybolma, haydut, vahşi hayvan |
| Çöl | Güneydoğu | Kumul, kayalık, vaha | Tuz, baharat, kervan ticareti | Kumda yavaş, vahadan vahaya (%50) | Su tüketimi artar. Sıcak, kum fırtınası. |
| Ova | Doğu ve güneybatı | Tarla, köy, ana yollar | Tahıl, at, nüfus | Hızlı (%100) | Az |

Parantezdeki yüzdeler prototipteki hız değerleri ve geçici. Nehirler (dereler dahil) geçilmez; yalnızca köprüden geçilir, köprü %100.

## Oyundaki Harita
- Harita `Tools/HaritaUretici/harita_uret.py` ile üretilir:
  `python Tools/HaritaUretici/harita_uret.py --azgaar Tools/HaritaUretici/kaynak/Bateland.svg`
  Ardından Unity'de *Fargolar > Her Şeyi Baştan Kur*.
- Azgaar'dan kıyılar, göller ve yükseklik alınır. Arazi, bu yüksekliğe göre yükselme ve akarsu aşınmasıyla yeniden oluşturulur; dallanan vadiler ve sırtlar buradan gelir. Nehirler suyun akışına göre çizilir.
- Azgaar SVG'sinde iklim yok. İklim kurala göre hesaplanır: kuzey ve yüksek yerler soğuk, güney sıcak, batı ve kıyılar yağışlı.
- **Orman = ağaç.** Haritada ağaçlar tek tek çizilir; ağaçların sık olduğu yer oyunda Ormanlık sayılır. Ormanlar küçük, dağınık korulardır; araları çayır ve açıklık. Güney ve güneybatıda koru daha çok. Dere boylarında ağaç sıraları, çölde vaha olur; ayazda koyu iğne yapraklılar. **Uzun çam:** sivri, dişli tepeli, gölgesi güneydoğuya uzun düşen ağaç; ayazda ve ağaç sınırına yakın yamaçlarda ağaçların yaklaşık %45'i, başka ormanlarda ~%10'u, çölde yok. Ağaç sınırının üstünde ağaç yok. Şu an karanın yaklaşık %18'i orman (batı ~%29, güneybatı ~%35).
- **Maske elle düzenlenebilir.** `Assets/_Fargolar/Map/IklimMaskesi.png`'yi bir boya programında iklim renkleriyle boya (Deniz/göl #BCD7E3, Ova #DFE6B0, Ayaz #EEF3F7, Dağlık #C2AD92, Ormanlık #9CC286, Çöl #EDD596, Nehir #5F9CC0, Geçit #A0522D, Köprü #F4A261), sonra üreticiyi çalıştır. Üretici değişiklikleri bulup `Tools/HaritaUretici/kaynak/Bateland_IklimDuzeltme.png` katmanına kaydeder ve her üretimde uygular. Görünüm de uyar: orman boyanan yere ağaç gelir, başka arazi boyanan yerden ağaç kalkar; çöl, ova, ayaz zemin rengini değiştirir; su göl, nehir dere olarak çizilir. Dereler ve arazi şekli boyamadan etkilenmez. Bir düzeltmeyi geri almak için o yeri eski rengiyle boya.
- Üç çıktı verir: görünüm (`HaritaGorunumu.png`, 4096x2304), oyunun okuduğu iklim maskesi (`IklimMaskesi.png`) ve yerleşim, köprü ve patika konumları (`HaritaBilgisi.json`). Dünya 80x45 birim.
- Yerleşimler, harita üzerindeki hedef noktalarına en yakın uygun yere, hedefin bulunduğu karaya kendiliğinden konur. Hedef değiştirmek için: `--yerlesim granax=0.45,0.7` (harita oranı, sol üst 0,0; oyunda F3 dev modu bu oranı gösterir).
- Yeni bir Azgaar haritası için: Azgaar'da *Layers > Heightmap* açıkken SVG olarak dışa aktar, `--azgaar` ile ver.
- Eski şema düzeni ([Harita.svg](Harita.svg)) hâlâ çalışır: `--azgaar` verilmezse o kullanılır.
- **Geçitler ve köprüler.** Dağlık ve nehir geçilmez; dağ yalnızca Geçit'ten, nehir yalnızca Köprü'den geçilir. Deniz geçilemez; adalara henüz gidilemiyor.
  - Üretici bunları kendisi koyar. Köprüler her nehirde en az 5 birim arayla, nehre dik ve iki kıyıyı bağlayacak yerde olur. Geçitler dağın alçak boyunlarından geçer: önce aynı karadaki bölgeleri birbirine bağlar, sonra dağı dolaşmak geçitten 3 kat uzun sürüyorsa ek geçit açar. Dağın içindeki yerleşimin (Koç) çevresi de açılır. Şu an 33 geçit, 27 köprü var. Taş köprü resmi gelene kadar bütün köprülerde ahşap resim kullanılır.
  - **Patika:** Her geçidin içinden vadiyi izleyen bir patika geçer. Üretici dağı patika boyunca oyar (dağların arasında yol gibi dar bir boyun açılır, kaya dokusu kalır), patikadaki ağaçları temizler ve üstüne silik bir toprak yol çizer. Geçit hücreleri patikaya göre işaretlenir; birlik geçitten patikanın, nehirden köprünün üstünden yürür. Elle boyanan geçide de patika çizilir.
  - Maskeye Geçit ya da Köprü rengi boyanarak yenisi eklenir; Dağlık ya da Nehir rengiyle boyanarak kaldırılır. Elle boyananlar otomatik işaretlerin önüne geçer. Boyanan her köprü kendiliğinden köprü resmi alır.
  - Oyun haritayı yol bulma ızgarasıyla okur: her 4x4 maske pikseli bir hücre (0.16 birim, 512x288 hücre). Hücre boyunu üretici belirler (`HUCRE`) ve HaritaBilgisi.json ile oyuna geçer; 2'nin kuvveti olmalı ki maskeye tam bölünsün. Hücrede köprü pikseli varsa Köprü, nehir pikseli varsa Nehir, ortası geçilebilirse o arazi, ortası Dağlık ve içinde geçit pikseli varsa Geçit sayılır.
  - Oyunda F3 (dev modu): geçilmez yerler kırmızı, geçitler sarı, köprüler mavi görünür; imleç kutusu maskede boyalı rengi de yazar.
  - Köprü resmi iklime göre ahşap (ayaz, ormanlık) ya da taş (ova, dağlık, çöl); ayrıntı [YerlesimResimleri.md](YerlesimResimleri.md).

## Ulaşım
- Ana yollar ovadan geçer ve en hızlı yol bunlardır.
- Dağlar yalnızca geçitlerden aşılır. Geçitler stratejik noktalardır.
- Nehirler yalnızca köprüden geçilir.
- Çölde vahaları birbirine kervan yolları bağlar.

## Yeteneklerle Bağlantı
| Yetenek | Haritadaki etkisi |
|---|---|
| Yol bulma | Zor arazide (geçit dahil) yavaşlamayı azaltır |
| Lojistik | Çölde su, ayazda yakacak tüketimini azaltır |
| Avcılık | Orman ve ayazda av bol, çölde az |
| Hekimlik | Şifalı otlar ormanda bulunur |

## Yerleşim (Öneri)
| Ne | Nerede | Neden |
|---|---|---|
| Sencer'in köyü | Kuzeydeki büyük ada, ayazda bir dere kenarındaki açıklık (oran 0.415, 0.083; kullanıcı seçti). Yanındaki iğne yapraklı koru (35, 42.5)'te. | Ormandan av ve odun, dağdan taş, dereden su çıkar. Ayazda olduğu için yakacak önemli. Ada ana karaya bağlı değil. |
| Granax | Güneyde, iç deniz kıyısındaki ova | Ana krallık, verimli ova |
| Koç Hanedanlığı | Doğudaki sıradağ | Granax'a komşu. İsyanda bu yüzden hızlıca asker gönderebildi. |
| Mavi Bulut Krallığı | Kuzeydoğu, Ayaz | Uzak bir krallık. Blue oradan geldi. |
| Çöl | Belirlenmedi | — |

## Açık Sorular
- Mevsimler olacak mı? (Örneğin kışın geçitler kapanır mı, ayaz güneye doğru genişler mi?)
- Köy adada: ana karaya (Granax, Koç, Mavi Bulut) nasıl gidilecek? Gemi ve liman mı, donan boğaz mı? Şu an yürüyerek gidilemiyor ("Oraya yol yok").
- Kaç fethedilebilir bölge olacak?
- Çölde hangi taraf yaşıyor?
- Sencer'in köyü Granax sınırları içinde mi, yoksa sahipsiz topraklarda mı?
- İklim savaşı nasıl etkileyecek? (Savaş mekaniği belirlenince ele alınacak.)
