# Arayüz Resimleri

Karar pencereleri (ava çıkma, teklifler, olaylar) parşömen görünümlü olur: üstte ve altta rulo, ortada eski kâğıt, ahşap butonlar, mum mühür. Yerleşim menüsü, yetenekler gibi paneller bu görünümü kullanmaz.

Kâğıt, rulo ve mühür oyunda. Buton henüz yok (ilk deneme beğenilmedi); gelene kadar düz kahverengi buton çizilir. Bir parça eksikse pencere düz renge döner.

## Neden Parça Parça

Karar penceresinin boyu içeriğe göre değişir (metin uzunluğu, seçenek sayısı). Tek parça resim esnetilince bozulur. Bu yüzden parçalar ayrı üretilir ve oyun bunları **9-slice** (dokuz dilim) ile esnetir: köşeler hiç esnemez, kenarlar tek yönde, orta her yönde esner.

- **Yazı resimde olmaz.** Buton ve başlık yazılarını oyun kendisi basar; yoksa her yeni seçenek için yeni resim gerekir.
- **Butonun tek resmi olur.** Üstüne gelince, basılınca ve pasifken oyun rengini değiştirir; dört ayrı hâli tutarlı üretmek zor.
- **Magenta arka plan:** Gemini saydam arka plan veremiyor (bkz. [YerlesimResimleri.md](YerlesimResimleri.md)).

## Nasıl Üretilir

1. Aşağıdaki komutları Gemini'ye ver. Parçaların birbirine uyması için ilk beğenilen parçayı sonrakilere referans ekle ve sonuna `Match the style, colors and lighting of the attached image.` yaz.
2. Çıkan resmi `Tools/ArayuzResimleri/kaynak/` klasörüne tablodaki adla koy.
3. `python Tools/ArayuzResimleri/arayuz_resmi.py` çalıştır (Pillow, numpy, scipy gerekir). Araç magenta arka planı ve hafif gölgeyi siler, resmi nesnenin sınırından kırpar, `Assets/_Fargolar/UI/Images/`'e yazar.
4. Unity'ye geç: resim kendiliğinden içe aktarılır. 9-slice payları (hangi kısmın esneyeceği) `Assets/_Fargolar/Editor/UiImageImporter.cs`'te; yeni parçanın payı oraya yazılır. Resimleri USS kullanır (`Assets/_Fargolar/UI/Theme/Modal.uss`).


| Parça                          | Dosya adı       |
| --------------------------------- | ------------------ |
| Kâğıt                        | `modal_paper`    |
| Rulo (üstte ve altta aynısı) | `modal_roll`     |
| Buton                           | `modal_button`   |
| Mühür                         | `modal_seal`     |

## Komutlar

**Kâğıt**

```
A single sheet of old medieval parchment seen straight on, filling most of the image: warm cream and beige paper with subtle stains, faint fibres and darker aged edges. The left and right edges are irregular and slightly torn; the top and bottom edges are straight. The middle of the sheet is calm and even, with no strong marks, so dark text stays readable on it. Flat and evenly lit, no perspective, no curl, no shadow. Around the sheet: a plain flat solid magenta (#FF00FF) background, one perfectly uniform color. No magenta or pink on the paper. No text, no writing, no seal, no decorations, no frame. Square 1:1.
```

**Rulo**

```
A single rolled-up parchment scroll lying horizontally across the whole width of the image, seen straight on: a cream paper roll with a dark wooden rod through it; the rod ends stick out on both sides and are capped with turned bronze finials with pointed tips. Flat front view, soft light from the top left, no cast shadow on the background. Around the scroll: a plain flat solid magenta (#FF00FF) background, one perfectly uniform color. No magenta or pink on the scroll. No text, no seal. Wide landscape 21:9.
```

**Buton**

İlk deneme (düz kalas, köşe plakalı demir çerçeve) sandık kapağı gibi durdu: kalın, sade, kalas aralıkları yazının arkasına geliyor. Bu komut ilk öneri resmindeki butona yaklaşır: ince, koyu, tek parça ahşap; iki ucu sivri demir süslü. O resmi referans ekleyip sonuna `Match the button style of the attached image, but leave the plaque completely empty.` yazmak da işe yarar.

```
A single empty medieval game UI button seen straight on: a slim horizontal plaque of dark, slightly polished walnut wood made of one single board with fine grain running lengthwise, no plank seams. It sits in a narrow forged dark-iron frame. The frame is thin along the top and bottom edges; at the left and right ends it widens into decorative wrought-iron end caps shaped like pointed arrowheads that stick out beyond the wood, each fixed with two small round rivets. The plaque is about five times as wide as it is tall. Soft light from the top left gives the wood a subtle bevel; no cast shadow on the background. Completely empty: no text, no letters, no symbols. Around it: a plain flat solid magenta (#FF00FF) background, one perfectly uniform color. No magenta or pink on the button. Landscape 16:9; the button fills about 80% of the image width.
```

**Mühür**

```
A single red wax seal seen straight from above: a round, slightly irregular blob of glossy deep red wax with two or three small drips at its edge, stamped with a simple raised ring, no letters, no symbols. Soft light from the top left, no cast shadow on the background. Around it: a plain flat solid magenta (#FF00FF) background, one perfectly uniform color. No pink or magenta on the wax. Square 1:1.
```
