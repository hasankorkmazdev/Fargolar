"""
Kaynak sahalarının ilk taslağını iklim maskesinden çıkarır (Assets/_Fargolar/Map/ResourceFields/*.png).

Rastgele değildir: aynı maske hep aynı sahaları verir. Var olan (elle boyanmış) sahalar korunur;
taslak yalnız üstlerine eklenir (piksel başına büyük olan kalır). Sonra Unity'de
Fargolar > Kaynak Sahalarını Boya penceresinde "Diskten yükle" ile görülüp elle düzeltilir.

Kurallar (Docs/Kaynaklar.md > Taslak kuralları):
  Ağaç   Ormanlık
  Hayvan Ormanlık ve çevresindeki ~0.25 birimlik geçilebilir kara (çöl hariç)
  Tarım  Nehre ~2 birimden yakın Ova
  Meyve  Ormana ~0.3 birimden yakın Ova (Ayaz'a ~2 birimden yakın soğuk yerler hariç)
  Taş    Dağların eteği (dağa ~0.6 birim yakın geçilebilir kara)
  Maden  Büyük sıradağların eteği (4 birimlik çevresinin %40'ından çoğu dağ olan etek)

Kullanım:  python Tools/KaynakSahalari/kaynak_sahalari.py [--sifirdan]
  --sifirdan  var olan sahaları korumaz, yalnız taslağı yazar.
Gerekenler: numpy, scipy.
"""
import argparse
import json
import os
import struct
import sys
import zlib

import numpy as np
from scipy import ndimage

KOK = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
MAP = os.path.join(KOK, "Assets", "_Fargolar", "Map")
MASKE = os.path.join(MAP, "ClimateMask.png")
BILGI = os.path.join(MAP, "MapInfo.json")
KATMAN_DIZINI = os.path.join(MAP, "ResourceFields")

# Biome.cs ile aynı sıra ve renkler
DENIZ, OVA, AYAZ, DAG, ORMAN, COL, NEHIR, GECIT, KOPRU = range(9)
BIOME_RENK = [
    (0xBC, 0xD7, 0xE3), (0xDF, 0xE6, 0xB0), (0xEE, 0xF3, 0xF7), (0xC2, 0xAD, 0x92), (0x9C, 0xC2, 0x86),
    (0xED, 0xD5, 0x96), (0x5F, 0x9C, 0xC0), (0xA0, 0x52, 0x2D), (0xF4, 0xA2, 0x61),
]
KATMANLAR = ["Wood", "Wildlife", "Farmland", "Fruit", "Ore", "Stone"]  # ResourceType sırası


# ---------------------------------------------------------------- PNG (Pillow gerekmesin diye)

def png_oku(yol):
    """8 bit PNG okur (gri, RGB, RGBA, paletli). Dönüş: (h, w, 3) uint8, satır 0 = üst."""
    with open(yol, "rb") as f:
        b = f.read()
    i, veri, palet = 8, b"", None
    while i < len(b):
        n = struct.unpack(">I", b[i:i + 4])[0]
        tur, icerik = b[i + 4:i + 8], b[i + 8:i + 8 + n]
        if tur == b"IHDR":
            w, h, derinlik, renk_turu, _, _, aralik = struct.unpack(">IIBBBBB", icerik)
        elif tur == b"IDAT":
            veri += icerik
        elif tur == b"PLTE":
            palet = np.frombuffer(icerik, dtype=np.uint8).reshape(-1, 3)
        i += 12 + n
    if derinlik != 8 or aralik != 0:
        sys.exit(f"Desteklenmeyen PNG ({derinlik} bit, aralıklı={aralik}): {yol}")
    kanal = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[renk_turu]
    ham = np.frombuffer(zlib.decompress(veri), dtype=np.uint8).reshape(h, w * kanal + 1)
    cikti = np.zeros((h, w * kanal), dtype=np.uint8)
    onceki = np.zeros(w * kanal, dtype=np.int32)
    for y in range(h):
        filtre, satir = ham[y, 0], ham[y, 1:].astype(np.int32)
        if filtre == 0:
            cur = satir
        elif filtre == 1:
            cur = np.cumsum(satir.reshape(w, kanal), axis=0).reshape(-1) & 255
        elif filtre == 2:
            cur = (satir + onceki) & 255
        else:
            cur = np.zeros_like(satir)
            sifir = np.zeros(kanal, dtype=np.int32)
            for x in range(0, w * kanal, kanal):
                a = cur[x - kanal:x] if x else sifir
                u = onceki[x:x + kanal]
                if filtre == 3:
                    cur[x:x + kanal] = (satir[x:x + kanal] + ((a + u) >> 1)) & 255
                else:
                    c = onceki[x - kanal:x] if x else sifir
                    pp = a + u - c
                    pa, pb, pc = np.abs(pp - a), np.abs(pp - u), np.abs(pp - c)
                    cur[x:x + kanal] = (satir[x:x + kanal]
                                        + np.where((pa <= pb) & (pa <= pc), a, np.where(pb <= pc, u, c))) & 255
        cikti[y] = cur
        onceki = cur
    img = cikti.reshape(h, w, kanal)
    if renk_turu == 3:
        return palet[img[:, :, 0]]
    if kanal < 3:
        return np.repeat(img[:, :, :1], 3, axis=2)
    return img[:, :, :3].copy()


def png_yaz_gri(yol, gri):
    """gri: (h, w) uint8, satır 0 = üst. Unity'nin yazdığıyla aynı biçim değil ama aynı içerik (RGB)."""
    h, w = gri.shape
    ham = np.zeros((h, w * 3 + 1), dtype=np.uint8)
    ham[:, 1:] = np.repeat(gri[:, :, None], 3, axis=2).reshape(h, w * 3)

    def parca(tur, icerik):
        return struct.pack(">I", len(icerik)) + tur + icerik + struct.pack(">I", zlib.crc32(tur + icerik) & 0xFFFFFFFF)

    with open(yol, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(parca(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)))
        f.write(parca(b"IDAT", zlib.compress(ham.tobytes(), 9)))
        f.write(parca(b"IEND", b""))


# ---------------------------------------------------------------- Taslak

def biyom_haritasi(rgb):
    """Her piksele en yakın maske rengini verir (elle boyamada kenarlar tam renk olmayabilir)."""
    renkler = np.array(BIOME_RENK, dtype=np.int32)
    fark = ((rgb[:, :, None, :].astype(np.int32) - renkler[None, None]) ** 2).sum(-1)
    return fark.argmin(-1).astype(np.uint8)


def yarim(biyom):
    """Katmanlar maskenin yarı boyunda: her 2x2 bloğun en çok görülen biyomu."""
    h, w = biyom.shape
    blok = biyom[:h // 2 * 2, :w // 2 * 2].reshape(h // 2, 2, w // 2, 2).transpose(0, 2, 1, 3).reshape(h // 2, w // 2, 4)
    sayim = np.stack([(blok == k).sum(-1) for k in range(len(BIOME_RENK))], -1)
    return sayim.argmax(-1).astype(np.uint8)


def uzaklik(maske):
    """Her pikselin maskeye uzaklığı (piksel)."""
    return ndimage.distance_transform_edt(~maske)


def temizle(maske, piksel):
    """Kırıntıları atar, delikleri kapatır: fırçayla boyanmış gibi derli toplu alanlar kalsın."""
    yapi = ndimage.generate_binary_structure(2, 1)
    maske = ndimage.binary_opening(maske, yapi, iterations=piksel)
    maske = ndimage.binary_closing(maske, yapi, iterations=piksel)
    etiket, n = ndimage.label(maske)
    if n:
        boy = ndimage.sum(maske, etiket, range(1, n + 1))
        kucuk = np.zeros(n + 1, bool)
        kucuk[1:] = boy < 40  # ~0.25 birim² altı
        maske &= ~kucuk[etiket]
    return maske


def taslak(b, ppu):
    birim = lambda d: d * ppu  # dünya birimi -> katman pikseli
    kara = b != DENIZ
    gecilir = kara & ~np.isin(b, [DAG, NEHIR])  # Geçit ve Köprü geçilir
    orman, ova, dag, ayaz, nehir = b == ORMAN, b == OVA, b == DAG, b == AYAZ, b == NEHIR

    agac = orman
    hayvan = (orman | (uzaklik(orman) <= birim(0.25))) & gecilir & (b != COL)
    tarim = ova & (uzaklik(nehir) <= birim(2.0))
    meyve = ova & (uzaklik(orman) <= birim(0.3)) & (uzaklik(ayaz) > birim(2.0))
    etek = gecilir & (uzaklik(dag) <= birim(0.6))
    tas = etek
    pencere = int(round(birim(4.0))) | 1
    dag_payi = ndimage.uniform_filter(dag.astype(np.float32), size=pencere)
    maden = etek & (dag_payi > 0.4)

    sonuc = {"Wood": agac, "Wildlife": hayvan, "Farmland": tarim, "Fruit": meyve, "Ore": maden, "Stone": tas}
    return {k: temizle(v, 1) & kara for k, v in sonuc.items()}


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[1])
    ap.add_argument("--sifirdan", action="store_true", help="var olan sahaları korumadan yaz")
    args = ap.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")  # Windows konsolunda Türkçe harfler

    with open(BILGI, encoding="utf-8") as f:
        bilgi = json.load(f)
    maske = png_oku(MASKE)
    b = yarim(biyom_haritasi(maske))
    h, w = b.shape
    ppu = w / bilgi["worldWidth"]  # katman pikseli / dünya birimi
    print(f"Maske {maske.shape[1]}x{maske.shape[0]} -> katman {w}x{h} ({ppu:.1f} px/birim)")

    for ad, alan in taslak(b, ppu).items():
        yol = os.path.join(KATMAN_DIZINI, ad + ".png")
        yeni = np.where(alan, 255, 0).astype(np.uint8)
        eski_pay = 0.0
        if os.path.exists(yol) and not args.sifirdan:
            eski = png_oku(yol)[:, :, 0]
            if eski.shape != yeni.shape:
                sys.exit(f"{ad}.png boyutu {eski.shape[::-1]}, beklenen {yeni.shape[::-1]}")
            eski_pay = (eski > 0).mean()
            yeni = np.maximum(eski, yeni)
        png_yaz_gri(yol, yeni)
        kara = (b != DENIZ).mean()
        print(f"{ad:7s} karanın %{100 * (yeni > 0).mean() / kara:4.1f}'i (önceden elle: %{100 * eski_pay / kara:.1f})")


if __name__ == "__main__":
    main()
