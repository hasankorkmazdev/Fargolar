# Yerleşim Resimleri

Her yerleşimin iki resmi olur:
- **Simge:** haritada yerleşimin yerinde durur. Kare, arka planı saydam.
- **Ziyaret:** yerleşime girince solda açılan menüde, adın altında görünür. Yatay.

Resimler türe (Köy, Şehir, Kale) ve iklime (Ova, Ayaz, Dağlık, Ormanlık, Çöl) göre değişir. Hepsi tepeden ve gerçekçi. Işık haritayla aynı: güneş sol üstten gelir, gölge sağ alta düşer. Resmi olmayan yerleşimde yer tutucu simge çıkar.

## Nasıl Üretilir
1. Aşağıdaki şablonu al. `{TÜR}` ve `{İKLİM}` yerine tablodaki metni koy, ziyaret resminde `{ÇEVRE}` yerine de yerleşimin haritadaki çevresini yaz.
2. Gemini'ye referans resim ekle:
   - **Simge:** beğenilen bir simge (şu an Granax). Komutun sonuna `Match the style and lighting of the attached image.` yaz.
   - **Ziyaret:** önce o yerleşimin simgesi, sonra beğenilen bir ziyaret resmi (şu an Granax). Komutun sonuna `The first attached image is this same town seen from higher up; show the same town. Match the photographic style and lighting of the second attached image.` yaz.
3. Çıkan resmi olduğu gibi `Tools/YerlesimResimleri/kaynak/` klasörüne `<tür>_<iklim>_icon` ya da `<tür>_<iklim>_visit` adıyla koy (adlar İngilizce, tablolardaki gibi). Örnek: `castle_forest_icon.png`. Uzantı png, webp ya da jpg olabilir.
4. `python Tools/YerlesimResimleri/yerlesim_resmi.py` çalıştır (Pillow gerekir: `pip install pillow`). Araç simgenin magenta arka planını siler, kenarını yumuşatır ve resimleri `Assets/_Fargolar/Sprites/Settlements/`'e yazar.
5. Yerleşimi `Editor/ProjectSetup.cs`'e ekle (resim adı, simge boyu, kırpma yeri), sonra Unity'de *Fargolar > Rebuild Everything*.

## Neden Böyle
- **Magenta arka plan:** Gemini saydam arka plan veremiyor. Komutta "transparent" kelimesi geçmez, çünkü araçlar onu sahte dama deseni olarak çiziyor.
- **Simge haritaya oturmalı:** Zemin, haritada o iklimin göründüğü renkle tarif edilir. Etrafında ağaç halkası ya da geniş zemin olmaz, şekil düzensiz olur. Yoksa simge haritada yapıştırılmış yuvarlak bir çıkartma gibi durur.
- **Açı:** Gemini köyleri tam tepeden çizmekte zorlanıyor, hafif eğik çiziyor. Simge boyutunda bu fark edilmiyor.
- **Kırpma:** Ziyaret resmi menüde 560 genişlikte, en çok 340 yükseklikte görünür; menüde yazı ve seçenek çoksa resim kısalır (en az 160). Sığmayan kısım kırpılır, bu yüzden yerleşim ortada olmalı.
- **Kültür:** Tarafların kültürü ve dönemi henüz belirlenmedi; mimari yalnız iklime göre tarif ediliyor. Kültür belirlenince tablolar güncellenir.

## Şablonlar
**Simge**
```
Satellite-style top-down view, camera pointing straight down at 90 degrees: you see only roofs and the tops of walls, never the sides of buildings; no perspective. {TÜR} {İKLİM} Only two or three trees between the buildings; no ring of trees around the edge. Realistic, like a detailed aerial photograph, but it must stay readable when shrunk to a small map icon: clear rooftops, strong contrast. Sunlight from the upper left (north-west); each building casts a short shadow toward the lower right. Natural, slightly muted colors. The settlement's footprint is a ragged, irregular, elongated shape, not round, with the ground ending right at its outermost buildings and walls. Everything outside it is a plain flat solid magenta (#FF00FF) background: one perfectly uniform color, no gradient, no texture, no drop shadow. No magenta or pink anywhere in the settlement itself. No people. No text, no labels, no flags or banners, no UI, no frame, no border. Square 1:1.
```

**Ziyaret**
```
Top-down aerial view, looking straight down from high above. {TÜR} {İKLİM} {ÇEVRE} Photorealistic and highly detailed, like a high-resolution aerial photograph. The settlement sits in the center and its surrounding land continues to all edges of the image. A few tiny people, carts and animals on the streets and roads. Sunlight from the upper left (north-west); buildings cast short shadows toward the lower right. Natural, slightly muted colors. No text, no labels, no flags or banners, no UI, no frame, no border. Landscape 3:2.
```

## {TÜR}
| Tür | Dosya adında | Metin |
|---|---|---|
| Köy | `village` | `A small medieval village: 8 to 12 simple one-storey houses and barns loosely and irregularly scattered along a trampled dirt track, with a well, fenced animal pens, small vegetable gardens and stacked firewood. No fortifications.` |
| Terk edilmiş köy | `village_<iklim>_abandoned` | `A small abandoned medieval village: 8 to 12 one-storey houses and barns along an overgrown track; several roofs partly collapsed, broken fences, no chimney smoke. No fortifications.` |
| Şehir | `city` | `A walled medieval town: dense rooftops packed inside a defensive wall with round towers and two or three gates, narrow winding streets, a central market square and a lord's keep. The wall outline is irregular and follows the terrain, not a circle. Roads leave the gates, with a few houses just outside them.` |
| Kale | `castle` | `A medieval castle: thick curtain walls with towers and a gatehouse around a courtyard with a large central keep, stables and storehouses, on a raised rocky outcrop with a dry ditch around it, and a small hamlet of a few houses at its foot.` |

## {İKLİM}
Zemin renkleri haritadaki iklimlerin rengine göre seçildi.

| İklim | Dosya adında | Metin |
|---|---|---|
| Ova | `plains` | `Buildings: timber-framed houses with thatched and reddish clay-tile roofs; any fortifications in pale stone. The ground is short dull olive-green grass with small brown ploughed fields and muddy dirt tracks.` |
| Ayaz | `tundra` | `Buildings: dark log houses with steep snow-covered roofs; any fortifications in grey stone dusted with snow. The ground is muted grey-white trampled snow, not bright white, with patches of brown earth showing through and muddy tracks.` |
| Dağlık | `mountain` | `Buildings: rough grey stone houses with dark slate roofs; any fortifications in pale grey stone that stands out clearly against the dark rock. The ground is bare dark grey-brown rock with small patches of dull green grass and narrow terraced plots held by dry-stone walls.` |
| Ormanlık | `forest` | `Buildings: wooden houses with wooden-shingle and thatched roofs; any fortifications in mossy grey stone. The ground is dull olive-green grass with tree stumps, stacked logs and muddy tracks.` |
| Çöl | `desert` | `Buildings: flat-roofed sun-dried mud-brick houses with small inner courtyards; any fortifications in thick sand-coloured mud brick. The ground is pale sandy beige earth, dry and cracked, with a small oasis pool and a few date palms.` |

## Köprü
Nehirler yalnızca köprüden geçilir. Köprüleri harita üreticisi koyar; oyun her köprüye iklimine göre taş ya da ahşap köprü resmini yerleştirir.
- **Boyut:** Köprü nehrin yaklaşık 4.5 katı uzunlukta olur: derelerde en az 0.3, en geniş nehirlerde en çok 0.5 birim (haritadaki nehirler 0.07-0.18 birim genişliğinde). Varsayılan yakınlıkta küçük bir leke gibi, yakınlaşınca köprü olarak görünür; bu yüzden silüet ve renk zıtlığı ayrıntıdan önemli.
- **Yatay ve yalnız köprü:** Su, kıyı ve zemin yok; oyun köprüyü nehrin üstüne, nehre dik olacak şekilde döndürerek koyar.
- **Gölgesiz:** Döndürülünce resimdeki gölge yanlış yöne düşer. Bu yüzden yönlü gölge yok; derinliği taş ve tahta aralarındaki hafif gölgelenme verir, düşen gölgeyi oyun ekler (haritadaki gibi sağ alta).
- **Karakter:** Düz dikdörtgen olmasın. Taşta su yarıcılar ve yaya cepleri, ahşapta taşan kazık başları silüeti bozar; aşınma, yosun ve onarım izleri eskilik katar.
- **Dosya:** `Tools/YerlesimResimleri/kaynak/bridge_stone.png` ve `bridge_wood.png`. Araç arka planı siler ve köprüyü kenarlarından kırpar (simgelerdeki gibi kenar yumuşatma yapmaz).

```
Satellite-style top-down view of a single old medieval bridge, camera pointing straight down at 90 degrees: you see only the top of the bridge, never its sides; no perspective. The bridge runs from left to right across the middle of the image. {KÖPRÜ} Its outline is not a plain rectangle, and it looks old, used and full of character. Soft overhead light with gentle shading in the gaps and joints, but no directional cast shadows. Realistic, like a detailed aerial photograph of a real old bridge; it must stay readable when shrunk to a small map icon: a clear silhouette and strong contrast between the deck and its edges. Only the bridge itself: no water, no riverbank, no ground beyond its ends. Everything around the bridge is a plain flat solid magenta (#FF00FF) background: one perfectly uniform color, no gradient, no texture, no drop shadow. No magenta or pink anywhere on the bridge itself. No people, no carts. No text, no labels, no UI, no frame, no border. Landscape 16:9; the bridge is about three times as long as it is wide and fills most of the image width.
```

| Köprü | İklim | Dosya | {KÖPRÜ} |
|---|---|---|---|
| Taş | Ova, Dağlık, Çöl | `bridge_stone` | `It is built of stone: the deck is worn cobblestones with cart ruts, patches of dirt and tufts of grass in the cracks, bordered by thick parapets of rough, irregular hand-cut stones covered in moss and lichen. Above two piers, pointed triangular cutwaters stick out from both long sides, forming small pedestrian refuges in the parapets. At each end the parapets flare outward into short sloping ramps. Warm grey and ochre weathered stone, darker and damp near the edges.` |
| Ahşap | Ormanlık, Ayaz | `bridge_wood` | `It is built of timber: the deck is rough, uneven planks laid across the bridge, with small gaps, iron nails and a muddy track worn along the middle. Railings of peeled logs on posts run along both long sides, held with rope lashings, and the round tops of the support piles stick out a little beyond the deck at regular intervals. At each end the deck rests on a heavy squared log sill. Dark timber darkened by age, damp and tar: most planks are deep walnut brown, some almost black, a few newer replaced planks in lighter honey brown. The railing logs are a little lighter than the deck so the outline stays visible. A few patches of green moss.` |

## {ÇEVRE} ve Mevcut Yerleşimler
`{ÇEVRE}` yalnız ziyaret resminde kullanılır. Yerleşimin haritadaki çevresini (deniz, nehir, dağ) resimdeki yönüyle tarif eder: resmin üstü kuzeydir. Dördü de üretildi ve oyunda.

| Yerleşim | Dosya adı | {ÇEVRE} |
|---|---|---|
| Sencer'in Köyü | `village_tundra` | `It stands in a clearing with thin patchy snow over brown earth and dull olive grass, with a small stream running past the village.` |
| Granax Başkenti | `city_plains` | `The shore of a calm sea bay runs along the upper right edge of the image.` |
| Mavi Bulut Krallığı | `city_tundra` | `The shore of a cold dark sea runs along the top edge of the image, and a partly frozen river runs from the shore down past the left side of the town.` |
| Koç Hanedanlığı | `city_mountain` | `It stands on a steep mountainside; rocky ridges rise toward the upper right of the image, and green grassy foothills appear near the lower left edge.` |
