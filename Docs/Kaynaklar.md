# Kaynaklar

## Yapı Malzemeleri
Başlangıçta yalnızca iki malzeme var.

| Malzeme | Nereden çıkar | Ne için kullanılır |
|---|---|---|
| Odun | Ormanlık, Ayaz | Ev, çit, ahşap sur, köprü |
| Taş | Dağlık | Taş ev, sur, kule, kale |

Sencer'in köyü orman ile dağın birleştiği yerde olduğu için ikisi de yakında bulunur.

## Kaynak Sahaları
Kaynaklar her yerde çıkmaz; yalnız haritada **elle boyanmış sahalarda** bulunur (rastgele değil).

| Kaynak | Ne verir (şimdilik) |
|---|---|
| Ağaç | Odun (henüz toplanmıyor) |
| Hayvan | Av: yalnız bu sahada ava çıkılır |
| Tarım | Ekilebilir toprak (henüz kullanılmıyor) |
| Meyve | Avda meyve yalnız bu sahada toplanır |
| Maden | Demir vb. (henüz kullanılmıyor) |
| Taş | Taş (henüz toplanmıyor) |

- Sahalar üst üste binebilir (bir koru hem Ağaç hem Hayvan olabilir).
- Tükenme yok. Sahalar şimdilik var/yok; ileride yoğunluk eklenecek.
- Her kaynak bir gri tonlu PNG katmanıdır: `Assets/_Fargolar/Map/ResourceFields/{Wood,Wildlife,Farmland,Fruit,Ore,Stone}.png`. Siyah = yok, beyaz = var; gri tonlar ileride yoğunluk olur. Boyut iklim maskesinin yarısı (1024x576).
- Boyama: Unity'de *Fargolar > Paint Resource Fields*. Scene görünümünde sol tık seçili kaynağı boyar, Shift + sol tık (ya da Silgi) görünen bütün kaynakları siler, `[` `]` fırça boyu, 1-6 kaynak seçer, Ctrl+Z geri alır; *Kaydet* PNG'leri yazar.
- Oyunda F3 sonra R: sahalar sırayla görünür; imleç kutusu ve birlik paneli oradaki kaynakları yazar.
- İlk taslak iklim maskesinden çıkarıldı (`python Tools/KaynakSahalari/kaynak_sahalari.py`, numpy + scipy). Betik var olan sahaları korur, yalnız ekler; üstünde elle çalışılır. Taslak kuralları:
  - Ağaç: Ormanlık
  - Hayvan: Ormanlık ve çevresindeki ~0.25 birimlik kara (çöl hariç)
  - Tarım: nehre ~2 birimden yakın Ova
  - Meyve: ormana ~0.3 birimden yakın Ova (Ayaz'a yakın soğuk yerler hariç)
  - Taş: dağ eteği (dağa ~0.6 birim yakın geçilebilir kara)
  - Maden: büyük sıradağların eteği

## Açık Sorular
- Demir ve kil gibi malzemeler ne zaman eklenecek?
- Yapılar malzemeden başka işçi (nüfus) ve para da isteyecek mi?
- Saha yoğunluğu ne zaman ve neyi etkileyecek (av şansı, toplama hızı)?
- Ağaç, Taş, Maden, Tarım sahalarından nasıl toplanacak (görev mi, köy yapısı mı)?
