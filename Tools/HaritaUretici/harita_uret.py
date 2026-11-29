"""
Fargolar gerçekçi harita üretici.

İki kaynaktan çalışır:
  1. Şema (varsayılan): Docs/Harita.svg'deki bölge düzenini (kuzeyde ayaz, kuzey ve doğuda dağlar,
     batıda orman, güneyde çöl, ortada ova) rehber alır; kıyıları ve dağları kendisi üretir.
  2. Azgaar (--azgaar dosya.svg): Azgaar Fantasy Map Generator'dan yükseklik katmanı açıkken alınan
     SVG'yi okur. Kıyılar, göller ve dağlar oradan gelir; hücre kenarları doğallaştırılır. İklim
     enlem, yükseklik ve nemden hesaplanır (kuzey soğuk, güney sıcak, batı yağışlı).
Her iki durumda nehirler suyun akışına göre çizilir. Çıktılar:

  Assets/_Fargolar/Map/HaritaGorunumu.png  - oyunda görünen harita (genişlik 4096)
  Assets/_Fargolar/Map/IklimMaskesi.png    - oyunun okuduğu iklim maskesi (genişlik 2048)
  Assets/_Fargolar/Map/HaritaBilgisi.json  - dünya boyutu ve yerleşim konumları
  Docs/HaritaOnizleme.png                  - dokümanlar için küçük önizleme

Kullanım (proje kökünden):
  python Tools/HaritaUretici/harita_uret.py --tohum 7
  python Tools/HaritaUretici/harita_uret.py --azgaar Harita.svg --yerlesim granax=0.45,0.7
Ardından Unity'de: Fargolar > Her Şeyi Baştan Kur

Gereken: Python 3, numpy, scipy.
"""

import argparse
import heapq
import json
import os
import random
import re
import struct
import sys
import time
import zlib

import numpy as np
from scipy import ndimage, special

# ---------------------------------------------------------------- Ayarlar

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

SVG_W, SVG_H = 800.0, 600.0
TEMEL_W = 2048               # temel arazi (= maske) genişliği; görünüm bunun 2 katı, yükseklik orana göre
WORLD_W = 80.0               # dünya genişliği (birim); yüksekliği haritanın en-boy oranından çıkar
HYD = 2                      # hidroloji ızgarası = temel / HYD

# Bölge kanalları
OVA, AYAZ, DAG, ORMAN, COL = range(5)

# Oyundaki Biome kodları ve maske renkleri (Assets/_Fargolar/Scripts/Map/Biome.cs ile aynı)
BIOME_RENK = {
    0: (0xBC, 0xD7, 0xE3),  # Deniz
    1: (0xDF, 0xE6, 0xB0),  # Ova
    2: (0xEE, 0xF3, 0xF7),  # Ayaz
    3: (0xC2, 0xAD, 0x92),  # Dağlık
    4: (0x9C, 0xC2, 0x86),  # Ormanlık
    5: (0xED, 0xD5, 0x96),  # Çöl
    6: (0x5F, 0x9C, 0xC0),  # Nehir
    7: (0xA0, 0x52, 0x2D),  # Geçit (dağ yalnız buradan geçilir)
    8: (0xF4, 0xA2, 0x61),  # Köprü (nehir yalnız buradan geçilir)
}

# Görüntüde iklimler arası geçiş: kuşak genişliği (temel çözünürlük pikseli, 25.6 px = 1 birim) ve
# kuşaktaki lekelilik. Yalnız görüntüyü etkiler; oyun maskesi değişmez.
GECIS_PIKSEL = 9.0
GECIS_LEKE = 1.2

# Docs/Harita.svg şekilleri
KARA = "M70,60 Q200,28 400,45 Q600,30 800,48 L800,600 L58,600 Q30,540 52,480 Q70,420 45,360 Q28,300 55,240 Q75,180 48,130 Q45,85 70,60 Z"
SEKILLER = [
    (AYAZ, "M0,0 H800 V135 Q700,155 600,142 Q500,128 400,150 Q300,170 210,155 Q130,140 0,160 Z"),
    (ORMAN, "M0,145 Q120,125 215,138 Q235,185 262,215 Q300,265 288,325 Q275,385 305,435 Q255,485 180,475 Q100,468 0,490 Z"),
    (COL, "M180,600 Q215,525 300,502 Q380,475 460,484 Q545,474 605,445 Q650,420 700,428 Q750,436 800,425 V600 Z"),
    (DAG, "M150,150 Q240,145 330,138 Q420,120 520,132 Q600,140 660,122 L800,112 V430 Q740,450 670,415 Q625,360 640,285 Q625,235 580,222 Q500,205 420,220 Q330,235 250,220 Q180,208 150,150 Z"),
]

YERLESIMLER = [
    # id, ad, SVG hedefi, arama yarıçapı (temel px)
    ("koy", "Sencer'in Köyü", (150.0, 190.0), 140),
    ("granax", "Granax Başkenti", (410.0, 282.0), 220),
    ("koc", "Koç Hanedanlığı", (718.0, 290.0), 180),
    ("mavibulut", "Mavi Bulut Krallığı", (480.0, 78.0), 220),
]

# Azgaar haritasında yerleşimlerin aranacağı yer: (x, y) harita genişliği/yüksekliği oranı,
# sol üst = (0, 0); son sayı arama yarıçapı (genişlik oranı). Bateland haritasına göre seçildi,
# --yerlesim ile değiştirilebilir (oyunda F3 dev modu oranı gösterir). Yerleşim, hedefinin
# bulunduğu karaya konur. Köyün yerini kullanıcı seçti: kuzeydeki büyük ada.
AZGAAR_HEDEF = {
    "koy": (0.415, 0.083, 0.012),
    "granax": (0.44, 0.68, 0.12),
    "koc": (0.70, 0.55, 0.09),
    "mavibulut": (0.82, 0.14, 0.12),
}

# d3.schemeSpectral[11]. Azgaar'ın varsayılan ('bright') yükseklik renkleri bu rampanın tersidir.
SPECTRAL = "9e0142d53e4ff46d43fdae61fee08bffffbfe6f598abdda466c2a53288bd5e4fa2"

# ---------------------------------------------------------------- Gürültü


class Gurultu:
    def __init__(self, tohum):
        rng = np.random.default_rng(tohum)
        p = rng.permutation(256).astype(np.int32)
        self.perm = np.concatenate([p, p])
        aci = np.arange(8) * (np.pi / 4) + np.pi / 8
        self.gx = np.cos(aci).astype(np.float32)
        self.gy = np.sin(aci).astype(np.float32)
        self.ofset = rng.uniform(0, 200, size=(64, 2)).astype(np.float32)

    def perlin(self, x, y):
        x0 = np.floor(x)
        y0 = np.floor(y)
        fx = (x - x0).astype(np.float32)
        fy = (y - y0).astype(np.float32)
        ix = x0.astype(np.int32) & 255
        iy = y0.astype(np.int32) & 255
        perm = self.perm
        a = perm[ix]
        b = perm[ix + 1]
        aa = perm[a + iy] & 7
        ab = perm[a + iy + 1] & 7
        ba = perm[b + iy] & 7
        bb = perm[b + iy + 1] & 7
        gx, gy = self.gx, self.gy
        n00 = gx[aa] * fx + gy[aa] * fy
        n10 = gx[ba] * (fx - 1) + gy[ba] * fy
        n01 = gx[ab] * fx + gy[ab] * (fy - 1)
        n11 = gx[bb] * (fx - 1) + gy[bb] * (fy - 1)
        u = fx * fx * fx * (fx * (fx * 6 - 15) + 10)
        v = fy * fy * fy * (fy * (fy * 6 - 15) + 10)
        nx0 = n00 + u * (n10 - n00)
        nx1 = n01 + u * (n11 - n01)
        return (nx0 + v * (nx1 - nx0)) * 1.4

    def fbm(self, x, y, oktav, kanal=0, kazanc=0.5):
        """Yaklaşık [-1, 1]."""
        top = np.zeros_like(x, dtype=np.float32)
        amp, frek, norm = 1.0, 1.0, 0.0
        for k in range(oktav):
            o = self.ofset[(kanal * 8 + k) % 64]
            top += amp * self.perlin(x * frek + o[0], y * frek + o[1])
            norm += amp
            amp *= kazanc
            frek *= 2.0
        return top / (norm * 0.55)

    def sirt(self, x, y, oktav, kanal=0):
        """Sırt (ridged) gürültüsü, yaklaşık [0, 1]. Dağ sıraları ve aşınmış tepeler için."""
        top = np.zeros_like(x, dtype=np.float32)
        agirlik = np.ones_like(x, dtype=np.float32)
        amp, frek, norm = 0.5, 1.0, 0.0
        for k in range(oktav):
            o = self.ofset[(kanal * 8 + k + 3) % 64]
            n = 1.0 - np.abs(self.perlin(x * frek + o[0], y * frek + o[1]))
            n = n * n * agirlik
            agirlik = np.clip(n * 2.0, 0.0, 1.0)
            top += n * amp
            norm += amp
            amp *= 0.5
            frek *= 2.0
        return top / norm


# ---------------------------------------------------------------- Yardımcılar


def svg_yolu(d, olcek, ornek=16):
    jetonlar = re.findall(r"[MLHVQZ]|[-+]?(?:\d+\.?\d*|\.\d+)", d)
    noktalar, cur, bas, cmd, i = [], (0.0, 0.0), (0.0, 0.0), " ", 0

    def sayi():
        nonlocal i
        v = float(jetonlar[i])
        i += 1
        return v

    while i < len(jetonlar):
        t = jetonlar[i]
        if t.isalpha():
            cmd = t
            i += 1
            if cmd == "Z":
                if noktalar and cur != bas:
                    noktalar.append(bas)
                cur = bas
            continue
        if cmd == "M":
            cur = (sayi(), sayi())
            bas = cur
            noktalar.append(cur)
            cmd = "L"
        elif cmd == "L":
            cur = (sayi(), sayi())
            noktalar.append(cur)
        elif cmd == "H":
            cur = (sayi(), cur[1])
            noktalar.append(cur)
        elif cmd == "V":
            cur = (cur[0], sayi())
            noktalar.append(cur)
        elif cmd == "Q":
            c = (sayi(), sayi())
            e = (sayi(), sayi())
            for k in range(1, ornek + 1):
                s = k / ornek
                u = 1 - s
                noktalar.append((u * u * cur[0] + 2 * s * u * c[0] + s * s * e[0],
                                 u * u * cur[1] + 2 * s * u * c[1] + s * s * e[1]))
            cur = e
        else:
            i += 1
    return np.array(noktalar, dtype=np.float64) * olcek


def cokgen_doldur(h, w, nok):
    maske = np.zeros((h, w), dtype=bool)
    a = nok
    b = np.roll(nok, -1, axis=0)
    for y in range(h):
        sy = y + 0.5
        kosul = ((a[:, 1] <= sy) & (b[:, 1] > sy)) | ((b[:, 1] <= sy) & (a[:, 1] > sy))
        if not kosul.any():
            continue
        aa, bb = a[kosul], b[kosul]
        xs = np.sort(aa[:, 0] + (sy - aa[:, 1]) / (bb[:, 1] - aa[:, 1]) * (bb[:, 0] - aa[:, 0]))
        for k in range(0, len(xs) - 1, 2):
            x0 = max(0, int(np.ceil(xs[k] - 0.5)))
            x1 = min(w - 1, int(np.floor(xs[k + 1] - 0.5)))
            if x1 >= x0:
                maske[y, x0:x1 + 1] = True
    return maske


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def renk(r, g, b):
    return (np.array((r, g, b), dtype=np.float32) / 255.0)[:, None, None]


def png_yaz(yol, rgb):
    """rgb: (h, w, 3) uint8, satır 0 = üst (kuzey)."""
    h, w, _ = rgb.shape
    ham = np.zeros((h, w * 3 + 1), dtype=np.uint8)
    ham[:, 1:] = rgb.reshape(h, w * 3)
    veri = zlib.compress(ham.tobytes(), 5)

    def parca(tur, icerik):
        return struct.pack(">I", len(icerik)) + tur + icerik + struct.pack(">I", zlib.crc32(tur + icerik) & 0xFFFFFFFF)

    with open(yol, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(parca(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)))
        f.write(parca(b"IDAT", veri))
        f.write(parca(b"IEND", b""))


def png_oku(yol):
    """PNG okur (8 bit; gri, RGB, RGBA, paletli; tüm satır filtreleri). Dönüş: (h, w, 3) uint8."""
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
        raise SystemExit(f"Desteklenmeyen PNG ({derinlik} bit, aralıklı={aralik}): {yol}")
    kanal = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[renk_turu]
    ham = np.frombuffer(zlib.decompress(veri), dtype=np.uint8).reshape(h, w * kanal + 1)
    cikti = np.zeros((h, w * kanal), dtype=np.uint8)
    onceki = np.zeros(w * kanal, dtype=np.int32)
    for y in range(h):
        filtre, satir = ham[y, 0], ham[y, 1:].astype(np.int32)
        if filtre == 0:
            cur = satir
        elif filtre == 1:  # Sub: soldakine ekle
            cur = np.cumsum(satir.reshape(w, kanal), axis=0).reshape(-1) & 255
        elif filtre == 2:  # Up
            cur = (satir + onceki) & 255
        else:  # Average, Paeth: soldaki piksele bağlı, sırayla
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


# Elle düzeltme katmanı: kullanıcının iklim maskesinde boyadığı yerler. Boyanmamış piksel bu renkte.
DUZELTME_YOK = (255, 0, 255)
SON_MASKE = ".IklimMaskesi_uretilen.png"  # üreticinin en son yazdığı maske (Unity noktalı dosyaları almaz)


def maske_sinifla(rgb):
    """Maske renklerini en yakın iklim koduna çevirir (oyundaki BiomeTable.Classify gibi)."""
    palet = np.array([BIOME_RENK[k] for k in range(len(BIOME_RENK))], dtype=np.int32)
    en = np.zeros(rgb.shape[:2], dtype=np.int8)
    en_d = np.full(rgb.shape[:2], 1 << 30, dtype=np.int64)
    for k in range(len(BIOME_RENK)):
        d = ((rgb.astype(np.int32) - palet[k]) ** 2).sum(axis=2)
        b = d < en_d
        en[b], en_d[b] = k, d[b]
    return en


def duzeltme_oku(yol, boyut):
    if not os.path.exists(yol):
        return np.full(boyut, -1, dtype=np.int8)
    rgb = png_oku(yol)
    if rgb.shape[:2] != boyut:
        raise SystemExit(f"Düzeltme katmanının boyutu haritaya uymuyor: {yol}")
    yok = np.all(rgb == np.array(DUZELTME_YOK, dtype=np.uint8), axis=2)
    return np.where(yok, -1, maske_sinifla(rgb)).astype(np.int8)


def duzeltme_yaz(yol, duz):
    n = len(BIOME_RENK)
    palet = np.array([BIOME_RENK[k] for k in range(n)] + [DUZELTME_YOK], dtype=np.uint8)
    png_yaz(yol, palet[np.where(duz < 0, n, duz)])


def izgara(bw, bh):
    """Piksel koordinatları ve gürültü için ölçekli koordinatlar (1 = harita yüksekliği)."""
    yy, xx = np.mgrid[0:bh, 0:bw].astype(np.float32)
    return yy, xx, xx / bh, yy / bh


def bolge_agirliklari(etiket, g, px, py, bukulu, bulanik):
    """Bölge etiketlerinden yumuşak ağırlıklar (5, h, w). Sınırlar düz çizgi değil, parçalı olur."""
    agirlik = []
    for k in range(5):
        a = ndimage.gaussian_filter((etiket == k).astype(np.float32), bulanik, mode="nearest")
        agirlik.append(ndimage.map_coordinates(a, bukulu, order=1, mode="nearest"))
    agirlik = np.stack(agirlik)
    agirlik /= agirlik.sum(axis=0, keepdims=True) + 1e-6
    # Ovada dağınık korular, ormanda açıklıklar
    koru = np.clip(g.fbm(px * 6, py * 6, 5, kanal=26) - 0.12, 0, 1)
    agirlik[ORMAN] += agirlik[OVA] * 2.6 * koru
    agirlik[OVA] += agirlik[ORMAN] * 1.6 * np.clip(g.fbm(px * 8, py * 8, 4, kanal=27) - 0.3, 0, 1)
    # Her kanala ayrı gürültü ekle, sonra keskinleştir
    taban = agirlik.copy()
    for k in range(5):
        # Gürültü yalnız bölgenin yakınında etkili: uzak bölgeye leke sızmasın
        agirlik[k] += 0.8 * g.fbm(px * 7 + k * 3.1, py * 7 + k * 1.7, 6, kanal=30 + k) * smooth(0.02, 0.25, taban[k])
        agirlik[k] -= 2.0 * (1 - smooth(0.0, 0.05, taban[k]))
    del taban
    agirlik = np.exp((agirlik - agirlik.max(axis=0, keepdims=True)) / 0.06)
    agirlik /= agirlik.sum(axis=0, keepdims=True)
    return agirlik


def kiyi_temizle(c):
    """c > 0 kara. Çok küçük adaları siler, kapalı küçük su ceplerini doldurur."""
    kara = c > 0
    etiket_k, sayi = ndimage.label(kara)
    boyutlar = ndimage.sum(kara, etiket_k, range(1, sayi + 1))
    kucuk = np.isin(etiket_k, np.flatnonzero(boyutlar < 60) + 1)
    kara &= ~kucuk
    c = np.where(kucuk, -0.02, c)
    deniz_etiket, sayi = ndimage.label(~kara)
    boyutlar = ndimage.sum(~kara, deniz_etiket, range(1, sayi + 1))
    cep = np.isin(deniz_etiket, np.flatnonzero(boyutlar < 400) + 1)
    kara |= cep
    c = np.where(cep, 0.02, c)
    return c.astype(np.float32), kara


def isaretli_uzaklik(maske):
    """Maskenin içinde pozitif, dışında negatif piksel uzaklığı."""
    return (ndimage.distance_transform_edt(maske) - ndimage.distance_transform_edt(~maske)).astype(np.float32)


# ---------------------------------------------------------------- Azgaar


def _spectral(t):
    """d3.interpolateSpectral (B-spline renk rampası)."""
    renkler = np.array([[int(SPECTRAL[i + j:i + j + 2], 16) for j in (0, 2, 4)]
                        for i in range(0, len(SPECTRAL), 6)], dtype=np.float64)
    n = len(renkler) - 1
    t = min(max(t, 0.0), 1.0)
    i = min(int(np.floor(t * n)), n - 1)
    v1, v2 = renkler[i], renkler[i + 1]
    v0 = renkler[i - 1] if i > 0 else 2 * v1 - v2
    v3 = renkler[i + 2] if i < n - 1 else 2 * v2 - v1
    t1 = (t - i / n) * n
    t2, t3 = t1 * t1, t1 * t1 * t1
    return np.round(((1 - 3 * t1 + 3 * t2 - t3) * v0 + (4 - 6 * t2 + 3 * t3) * v1
                     + (1 + 3 * t1 + 3 * t2 - 3 * t3) * v2 + t3 * v3) / 6)


def _renk_coz(metin):
    m = re.match(r"\s*rgb\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\)", metin)
    if m:
        return np.array([float(m.group(k)) for k in (1, 2, 3)])
    m = re.match(r"\s*#([0-9a-fA-F]{6})", metin)
    if m:
        return np.array([float(int(m.group(1)[k:k + 2], 16)) for k in (0, 2, 4)])
    return None


def azgaar_oku(yol, bw):
    """
    Azgaar SVG'sindeki yükseklik katmanını (her kara hücresi bir çokgen, rengi yüksekliği gösterir)
    bw genişliğinde bir ızgaraya çizer. Kara 20 (kıyı) - 100 (en yüksek zirve); su hücreleri
    dosyada yoktur, 0 kalır.
    """
    with open(yol, encoding="utf-8") as f:
        s = f.read()
    m = re.search(r"<svg\b[^>]*>", s)
    if not m:
        raise SystemExit("Geçerli bir SVG değil: " + yol)
    aw = re.search(r'\swidth="([\d.]+)"', m.group(0))
    ah = re.search(r'\sheight="([\d.]+)"', m.group(0))
    if not aw or not ah:
        raise SystemExit("SVG'de harita boyutu (width/height) yok: " + yol)
    aw, ah = float(aw.group(1)), float(ah.group(1))
    bh = int(round(bw * ah / aw / 2)) * 2
    olcek = bw / aw

    tablo = np.array([_spectral(1 - h / 100.0) for h in range(20, 101)])
    haz = np.zeros((bh, bw), dtype=np.float32)
    sayi = uymayan = 0
    for p in re.findall(r'<polygon\b[^>]*\bid="cell\d+"[^>]*>', s):
        nok = re.search(r'\bpoints="([^"]*)"', p)
        dolgu = re.search(r'\bfill="([^"]*)"', p)
        rgb = _renk_coz(dolgu.group(1)) if dolgu else None
        if not nok or rgb is None:
            continue
        fark = ((tablo - rgb) ** 2).sum(axis=1)
        k = int(np.argmin(fark))
        if fark[k] > 12:
            uymayan += 1
        v = np.array([float(x) for x in re.split(r"[ ,]+", nok.group(1).strip())]).reshape(-1, 2) * olcek
        x0, x1 = max(int(v[:, 0].min()) - 1, 0), min(int(v[:, 0].max()) + 2, bw)
        y0, y1 = max(int(v[:, 1].min()) - 1, 0), min(int(v[:, 1].max()) + 2, bh)
        if x1 <= x0 or y1 <= y0:
            continue
        haz[y0:y1, x0:x1][cokgen_doldur(y1 - y0, x1 - x0, v - (x0, y0))] = 20 + k
        sayi += 1
    if sayi == 0:
        raise SystemExit("SVG'de yükseklik katmanı bulunamadı. Azgaar'da Layers > Heightmap açıkken SVG olarak dışa aktar.")
    if uymayan > sayi * 0.05:
        raise SystemExit("Yükseklik renkleri tanınmadı. Azgaar'da yükseklik renk şemasını 'bright' yapıp tekrar dışa aktar.")
    return haz, sayi


# ---------------------------------------------------------------- Hidroloji


def hidroloji(hg, karag, yagis, tohum, sira_ver=False):
    """
    Öncelikli taşırma (priority-flood): her kara hücresinin suyu nereye akıttığı (alıcı),
    yukarıdan gelen su miktarı (birikim) ve çukurların dolgu derinliği.
    Düzlüklerde akış yolu rastgele seçilir ki nehirler cetvel gibi düz olmasın.
    """
    hh, ww = hg.shape
    n = hh * ww
    hduz = hg.ravel().astype(np.float64).tolist()
    kara_duz = karag.ravel()
    dolu = list(hduz)
    ziyaret = bytearray((~kara_duz).astype(np.uint8).tobytes())
    alici = [-1] * n
    yigin = []
    sira = []
    rnd = random.Random(tohum).random

    komsu_deniz = ndimage.binary_dilation(karag, structure=np.ones((3, 3))) & ~karag
    for i in np.flatnonzero(komsu_deniz).tolist():
        heapq.heappush(yigin, (hduz[i], i))

    kenar = np.zeros_like(karag)
    kenar[[0, -1], :] = True
    kenar[:, [0, -1]] = True  # harita kenarına değen kara: su harita dışına akabilir
    for i in np.flatnonzero(kenar & karag).tolist():
        ziyaret[i] = 1
        alici[i] = -2
        heapq.heappush(yigin, (hduz[i], i))
        sira.append(i)

    komsular = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]
    eps = 1e-6
    while yigin:
        e, i = heapq.heappop(yigin)
        y, x = divmod(i, ww)
        for dy, dx in komsular:
            ny, nx = y + dy, x + dx
            if ny < 0 or nx < 0 or ny >= hh or nx >= ww:
                continue
            j = ny * ww + nx
            if ziyaret[j]:
                continue
            ziyaret[j] = 1
            hj = hduz[j]
            ne = hj if hj > e + eps else e + eps * (1.0 + 60.0 * rnd())
            dolu[j] = ne
            alici[j] = i
            heapq.heappush(yigin, (ne, j))
            sira.append(j)

    birikim = yagis.ravel().astype(np.float64).tolist()
    for i in reversed(sira):
        r = alici[i]
        if r >= 0 and kara_duz[r]:
            birikim[r] += birikim[i]

    dolu = np.array(dolu, dtype=np.float32).reshape(hh, ww)
    birikim = np.array(birikim, dtype=np.float32).reshape(hh, ww)
    if sira_ver:
        return np.array(alici, dtype=np.int64), birikim, dolu - hg, sira
    return np.array(alici, dtype=np.int64), birikim, dolu - hg


_KOMSU = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]


def dik_akis(dolu, karag, yagis):
    """
    Her kara hücresinin suyu en dik inen komşusuna akar. Dönüş: alıcılar (harita dışı -2,
    deniz -1 değil, deniz hücresinin kendisi), birikim ve alçaktan yükseğe kara sırası.
    """
    hh, ww = dolu.shape
    p = np.pad(dolu, 1, constant_values=-1e3)
    en = np.full(dolu.shape, -np.inf)
    yon = np.zeros(dolu.shape, dtype=np.int8)
    for k, (dy, dx) in enumerate(_KOMSU):
        e = (dolu - p[1 + dy:1 + dy + hh, 1 + dx:1 + dx + ww]) / (1.4142 if dy and dx else 1.0)
        b = e > en
        en[b] = e[b]
        yon[b] = k
    yy, xx = np.mgrid[0:hh, 0:ww]
    ny = yy + np.array([o[0] for o in _KOMSU])[yon]
    nx = xx + np.array([o[1] for o in _KOMSU])[yon]
    disari = (ny < 0) | (nx < 0) | (ny >= hh) | (nx >= ww)
    alici = np.where(disari, -2, ny * ww + nx).ravel()
    kara_i = np.flatnonzero(karag)
    sira = kara_i[np.argsort(dolu.ravel()[kara_i], kind="stable")].tolist()
    al = alici.tolist()
    kd = karag.ravel().tolist()
    birikim = yagis.ravel().astype(np.float64).tolist()
    for i in reversed(sira):
        r = al[i]
        if r >= 0 and kd[r]:
            birikim[r] += birikim[i]
    return al, np.array(birikim), sira


def yukselme_asinma(hedef, karag, yagis, tohum, adim=20, K=0.6, m=0.5, D=0.05, u0=0.02, us=0.02):
    """
    Arazi yükselme ve akarsu aşınmasının dengesiyle yeniden oluşturulur (Cordonnier ve ark. 2016).
    Hedef yüksekliğin büyük olduğu yer hızlı yükselir; akarsular (akış gücü yasası, Braun ve
    Willett 2013 örtük çözümü) vadileri oyar. Sonuç: dallanan vadiler ve keskin sırtlar.
    """
    hh, ww = hedef.shape
    U = np.where(karag, u0 + np.clip(ndimage.gaussian_filter(hedef, 2), 0, None) ** 2, 0)
    U /= U[karag].max()
    kd = karag.ravel().tolist()
    z = np.where(karag, hedef, 0).astype(np.float64)
    for k in range(adim):
        z = np.where(karag, z + U * us, z)
        _, _, derinlik = hidroloji(z.astype(np.float32), karag, yagis, tohum + k)
        dolu = z + derinlik  # çukurlar dolu: su her yerden denize ulaşsın
        al, birikim, sira = dik_akis(dolu, karag, yagis)
        guc = (K * np.power(birikim, m)).tolist()
        hd = dolu.ravel().tolist()
        for i in sira:  # alıcı vericiden önce çözülür
            r = al[i]
            hr = hd[r] if (r >= 0 and kd[r]) else 0.0
            f = guc[i] if (r < 0 or abs(r - i) == 1 or abs(r - i) == ww) else guc[i] * 0.7071
            hd[i] = (hd[i] + f * hr) / (1.0 + f)
        z = np.array(hd).reshape(hh, ww)
        z = np.where(karag, z + D * ndimage.laplace(z), 0)
    z *= np.percentile(hedef[karag], 99.5) / max(np.percentile(z[karag], 99.5), 1e-6)
    return ndimage.gaussian_filter(np.where(karag, z, 0), 0.6)


def agaclari_ciz(rgb, yogunluk, igne, cam, isik_arazi, tohum, s=4):
    """
    Ağaç tepelerini tek tek çizer: her s px'lik hücrede en çok bir ağaç, var olma olasılığı
    yoğunluk kadar. Tepeler kuzeybatıdan aydınlanır, güneydoğuya gölge düşürür; sık ormanda
    tepelerin arası gölgede kalır. igne: iğne yapraklı (koyu, soğuk renk) oranı. rgb (3, H, W).
    cam: ağacın uzun çam olma olasılığı. Uzun çamın tepesi sivri ve dişli (yukarıdan yıldız gibi),
    boyu uzun olduğu için gölgesi güneydoğuya uzun düşer.
    """
    _, H, W = rgb.shape
    ch, cw = H // s + 1, W // s + 1
    rng = np.random.default_rng(tohum + 1000)
    jx = rng.random((ch, cw), dtype=np.float32)
    jy = rng.random((ch, cw), dtype=np.float32)
    ton = rng.random((ch, cw), dtype=np.float32)
    ty = np.clip(((np.arange(ch)[:, None] + jy) * s).astype(np.int32), 0, H - 1)
    tx = np.clip(((np.arange(cw)[None, :] + jx) * s).astype(np.int32), 0, W - 1)
    var = rng.random((ch, cw), dtype=np.float32) < yogunluk[ty, tx]
    yaricap = np.where(var, rng.uniform(0.5, 0.8, (ch, cw)).astype(np.float32) * s, 0).astype(np.float32)
    # Uzun çam çekilişleri eskilerden sonra: öteki ağaçlar yerinde kalsın
    cam_mi = var & (rng.random((ch, cw), dtype=np.float32) < cam[ty, tx])
    cam_r = rng.uniform(0.72, 0.95, (ch, cw)).astype(np.float32) * s
    cam_boy = rng.uniform(3.0, 4.0, (ch, cw)).astype(np.float32)  # boy / yarıçap
    cam_faz = rng.uniform(0, 2 * np.pi, (ch, cw)).astype(np.float32)
    yaricap = np.where(cam_mi, cam_r, yaricap)
    del ty, tx, var, cam_r

    tepe = np.zeros((H, W), dtype=np.float32)
    tonu = np.zeros((H, W), dtype=np.float32)
    camda = np.zeros((H, W), dtype=bool)  # bu pikseli uzun çam mı örtüyor
    for y0 in range(0, H, 128):
        y1 = min(H, y0 + 128)
        yy, xx = np.mgrid[y0:y1, 0:W].astype(np.float32) + 0.5
        cy = (yy // s).astype(np.int32)
        cx = (xx // s).astype(np.int32)
        en = np.zeros_like(yy)
        et = np.zeros_like(yy)
        ec = np.zeros(yy.shape, dtype=bool)
        for dy in (-1, 0, 1):
            ny = np.clip(cy + dy, 0, ch - 1)
            for dx in (-1, 0, 1):
                nx = np.clip(cx + dx, 0, cw - 1)
                r = yaricap[ny, nx]
                ox = xx - (nx + jx[ny, nx]) * s
                oy = yy - (ny + jy[ny, nx]) * s
                d2 = ox * ox + oy * oy
                t = np.sqrt(np.maximum(r * r - d2, 0))
                c_mi = cam_mi[ny, nx]
                if c_mi.any():
                    # koni; kenarı dallarla dişli
                    r_dis = r * (0.82 + 0.18 * np.cos(6 * np.arctan2(oy, ox) + cam_faz[ny, nx]))
                    t_c = cam_boy[ny, nx] * r * np.maximum(1 - np.sqrt(d2) / np.maximum(r_dis, 1e-3), 0)
                    t = np.where(c_mi, t_c, t)
                b = t > en
                en = np.where(b, t, en)
                et = np.where(b, ton[ny, nx], et)
                ec = np.where(b, c_mi, ec)
        tepe[y0:y1] = en
        tonu[y0:y1] = et
        camda[y0:y1] = ec

    gy, gx = np.gradient(tepe)
    c = np.cos(np.radians(40)) / np.sqrt(2)
    lz = np.sin(np.radians(40))
    isik_t = np.clip((gx * c + gy * c + lz) / np.sqrt(gx * gx + gy * gy + 1), 0, 1) / lz
    isik_t = np.where(camda, 1 + (isik_t - 1) * 0.7, isik_t)  # dik koni çok sert ışık almasın
    del gx, gy
    golge = np.zeros_like(tepe)
    golge[2:, 2:] = tepe[:-2, :-2]  # kuzeybatıdaki tepe
    golge = np.clip((golge - tepe) * 0.5 - 0.2, 0, 1)
    # Uzun çamın düşürdüğü gölge: kuzeybatıdaki bir çam, güneş açısına göre bu pikselden yüksekse
    cam_tepe = np.where(camda, tepe, 0)
    ortul = np.zeros_like(tepe)
    adim = np.sqrt(2) * np.tan(np.radians(40))  # çapraz 1 px'te güneş ışınının alçalması
    for k in range(1, int(float(cam_tepe.max()) / adim) + 2):
        np.maximum(ortul[k:, k:], cam_tepe[:-k, :-k] - k * adim, out=ortul[k:, k:])
    uzun = ndimage.gaussian_filter(smooth(0.0, 1.5, ortul - tepe), 0.6)
    golge = np.maximum(golge, 0.85 * uzun)
    del cam_tepe, ortul, uzun
    ortu = smooth(0.3, 1.0, tepe)
    yaprak = lerp(renk(36, 54, 26), renk(66, 86, 40), tonu)
    igne_r = lerp(renk(24, 40, 28), renk(44, 62, 40), tonu)
    agac_r = lerp(yaprak, igne_r, igne)
    agac_r = np.where(camda, lerp(renk(22, 40, 32), renk(40, 62, 44), tonu), agac_r)
    del yaprak, igne_r, tonu, camda
    agac_r *= (0.5 + 0.62 * isik_t) * isik_arazi
    rgb *= 1 - 0.4 * yogunluk * (1 - ortu)  # sık ormanda tepelerin arası gölgede
    rgb[:] = lerp(rgb, agac_r, ortu)
    rgb *= 1 - 0.5 * golge
    return rgb


def nehirleri_bul(alici, birikim, karag, esik):
    hh, ww = karag.shape
    acc = birikim.ravel()
    kara_duz = karag.ravel()
    nehir = (acc > esik) & kara_duz
    ust = np.zeros(hh * ww, dtype=np.int32)
    for i in np.flatnonzero(nehir).tolist():
        r = alici[i]
        if r >= 0 and nehir[r]:
            ust[r] += 1
    kaynaklar = np.flatnonzero(nehir & (ust == 0))
    kaynaklar = kaynaklar[np.argsort(-acc[kaynaklar])]

    cizildi = np.zeros(hh * ww, dtype=bool)
    yollar = []
    for k in kaynaklar.tolist():
        yol = [k]
        cizildi[k] = True
        i = k
        while True:
            r = int(alici[i])
            if r < 0:
                break
            yol.append(r)
            if not kara_duz[r] or cizildi[r]:
                break
            cizildi[r] = True
            i = r
        if len(yol) >= 6:
            yollar.append(yol)
    return yollar


def nehir_ciz(nehir_a, yollar, birikim, esik, olcek, g):
    hgw = birikim.shape[1]
    acc = birikim.ravel()
    for yol in yollar:
        nok = np.array([((i % hgw + 0.5) * olcek, (i // hgw + 0.5) * olcek) for i in yol], dtype=np.float64)
        gen = np.array([acc[i] for i in yol], dtype=np.float64)
        bas, son = nok[0].copy(), nok[-1].copy()
        # Basamaklı ızgara yolunu yumuşat, uçları sabit tut
        nok = ndimage.gaussian_filter1d(nok, 2.2, axis=0, mode="nearest")
        nok[0], nok[-1] = bas, son
        # Sık örnekle
        fark = np.diff(nok, axis=0)
        uz = np.concatenate([[0], np.cumsum(np.hypot(fark[:, 0], fark[:, 1]))])
        if uz[-1] < 4:
            continue
        ornek = np.arange(0, uz[-1], 0.8)
        nok = np.stack([np.interp(ornek, uz, nok[:, 0]), np.interp(ornek, uz, nok[:, 1])], axis=1)
        gen = np.interp(ornek, uz, gen)
        yaricap = np.clip(0.9 + 0.85 * np.sqrt(gen / esik), 1.0, 5.5)
        # Kıvrım: yol boyunca dik yönde gürültü
        tan = np.gradient(nok, axis=0)
        tan /= np.hypot(tan[:, 0], tan[:, 1])[:, None] + 1e-9
        normal = np.stack([-tan[:, 1], tan[:, 0]], axis=1)
        k = g.perlin((ornek * 0.011).astype(np.float32), np.full(len(ornek), (yol[0] % 997) * 0.37, dtype=np.float32))
        sonum = np.minimum(1.0, np.minimum(ornek, uz[-1] - ornek) / 30.0)  # uçlarda kıvrım yok
        nok = nok + normal * ((2.0 + 1.6 * yaricap) * k * sonum)[:, None]

        hh, ww = nehir_a.shape
        for (cx, cy), rr in zip(nok, yaricap):
            x0, x1 = int(cx - rr - 1), int(cx + rr + 2)
            y0, y1 = int(cy - rr - 1), int(cy + rr + 2)
            if x1 <= 0 or y1 <= 0 or x0 >= ww or y0 >= hh:
                continue
            x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, ww), min(y1, hh)
            gy2, gx2 = np.mgrid[y0:y1, x0:x1]
            alfa = np.clip(rr + 0.5 - np.hypot(gx2 + 0.5 - cx, gy2 + 0.5 - cy), 0, 1)
            np.maximum(nehir_a[y0:y1, x0:x1], alfa, out=nehir_a[y0:y1, x0:x1])


# ---------------------------------------------------------------- Kaynaklar
# Her kaynak aynı alanları verir: bölge ağırlıkları, kıyı alanı (c > 0 kara), kara maskesi
# (göller dahil), yükseklik, dağ ağırlığı, göller (yoksa None: çukurlardan seçilir) ve
# yerleşim hedefleri (temel px).


def sema_kaynagi(g, log):
    BW, BH = TEMEL_W, int(TEMEL_W * SVG_H / SVG_W)
    yy, xx, px, py = izgara(BW, BH)
    s = BW / SVG_W  # SVG → temel px

    # --- Bükme alanı: bölge sınırları ve kıyılar düz çizgi olmasın
    wx = g.fbm(px * 1.8, py * 1.8, 6, kanal=1) * 85 + g.fbm(px * 6, py * 6, 4, kanal=22) * 22
    wy = g.fbm(px * 1.8 + 7.3, py * 1.8 + 3.1, 6, kanal=2) * 85 + g.fbm(px * 6 + 1.9, py * 6 + 8.8, 4, kanal=23) * 22
    bukulu = np.array([yy + wy, xx + wx])

    # --- Bölge ağırlıkları
    etiket = np.full((BH, BW), OVA, dtype=np.int8)
    for kanal, d in SEKILLER:
        etiket[cokgen_doldur(BH, BW, svg_yolu(d, s))] = kanal
    agirlik = bolge_agirliklari(etiket, g, px, py, bukulu, 30)
    log("Bölgeler hazır")

    # --- Kıta: şema kıyısından işaretli uzaklık + bükme + fraktal gürültü
    uzaklik = isaretli_uzaklik(cokgen_doldur(BH, BW, svg_yolu(KARA, s)))
    uzaklik = ndimage.map_coordinates(uzaklik, bukulu, order=1, mode="nearest")
    qx = g.fbm(px * 2.5, py * 2.5, 4, kanal=3) * 0.06
    qy = g.fbm(px * 2.5 + 4.1, py * 2.5 + 9.7, 4, kanal=4) * 0.06
    kiyi_g = g.fbm((px + qx) * 3.0, (py + qy) * 3.0, 9, kanal=5, kazanc=0.55)
    c = (uzaklik - 85.0) / 120.0 + kiyi_g * 2.6
    for _, _, (sx, sy), _ in YERLESIMLER:  # yerleşim hedefleri karada kalsın
        d2 = ((xx - sx * s) ** 2 + (yy - sy * s) ** 2) / (45.0 ** 2)
        c += 1.4 * np.exp(-d2)
    c, kara = kiyi_temizle(c)
    log("Kıyılar hazır")

    # --- Yükseklik
    kiyi_mesafe = ndimage.distance_transform_edt(kara).astype(np.float32)
    rampa = 0.13 * (1 - np.exp(-kiyi_mesafe / 220.0))
    tepe_alan = 0.6 + 0.4 * g.fbm(px * 2.2, py * 2.2, 3, kanal=6)
    tepe = g.sirt(px * 7 + 1.3, py * 7 + 4.4, 7, kanal=7)
    tepe_genlik = (agirlik[OVA] * 0.06 + agirlik[ORMAN] * 0.09 + agirlik[AYAZ] * 0.11
                   + agirlik[COL] * 0.07 + agirlik[DAG] * 0.10) * tepe_alan
    # Dağ alanı: geniş etekler, sınırda duvar olmasın
    dag_alan = ndimage.gaussian_filter((etiket == DAG).astype(np.float32), 40, mode="nearest")
    dag_alan = ndimage.map_coordinates(dag_alan, bukulu, order=1, mode="nearest")
    dag = smooth(0.12, 0.9, dag_alan + 0.28 * g.fbm(px * 3.5, py * 3.5, 4, kanal=8))
    mx = g.fbm(px * 2, py * 2, 3, kanal=9) * 0.025
    my = g.fbm(px * 2 + 2.2, py * 2 + 6.6, 3, kanal=10) * 0.025
    sirt = g.sirt((px + mx) * 5.5, (py + my) * 5.5, 8, kanal=11)
    h = 0.02 + rampa + tepe * tepe_genlik + dag * (0.12 * sirt + 0.88 * sirt ** 3) * 1.05
    h = np.where(kara, h, -0.05).astype(np.float32)
    log("Yükseklik hazır")

    hedefler = [(yid, ad, (sx * s, sy * s), r) for yid, ad, (sx, sy), r in YERLESIMLER]
    return dict(ad="şema (Docs/Harita.svg)", agirlik=agirlik, c=c, kara=kara, h=h, dag=dag,
                gol=None, hedefler=hedefler,
                duzeltme=os.path.join(KOK, "Tools", "HaritaUretici", "kaynak", "Sema_IklimDuzeltme.png"))


def azgaar_kaynagi(yol, g, log, yer_ayar):
    haz, sayi = azgaar_oku(yol, TEMEL_W)
    BH, BW = haz.shape
    yy, xx, px, py = izgara(BW, BH)
    log(f"Azgaar haritası okundu: {sayi} kara hücresi")

    kara0 = haz >= 20
    su_et, _ = ndimage.label(~kara0)
    kenar = np.unique(np.concatenate([su_et[0], su_et[-1], su_et[:, 0], su_et[:, -1]]))
    deniz0 = np.isin(su_et, kenar[kenar > 0])
    gol0 = ~kara0 & ~deniz0  # harita kenarına değmeyen su: göl

    # Hafif bükme: hücrelerin düz kenarları belli olmasın, şekil korunsun
    wx = g.fbm(px * 6, py * 6, 5, kanal=1) * 9
    wy = g.fbm(px * 6 + 7.3, py * 6 + 3.1, 5, kanal=2) * 9
    hafif = np.array([yy + wy, xx + wx])

    def bukulu_uzaklik(maske, bulanik):
        d = ndimage.gaussian_filter(isaretli_uzaklik(maske), bulanik)
        return ndimage.map_coordinates(d, hafif, order=1, mode="nearest")

    # --- Kıyı ve göller: hücre sınırından işaretli uzaklık + fraktal gürültü
    kiyi_g = g.fbm(px * 10, py * 10, 7, kanal=5, kazanc=0.58)
    c, kara = kiyi_temizle(bukulu_uzaklik(kara0 | gol0, 3.0) / 20.0 + kiyi_g * 1.4)
    gol_g = g.fbm(px * 14 + 3.3, py * 14 + 1.7, 6, kanal=29, kazanc=0.55)
    gol = (bukulu_uzaklik(gol0, 2.0) / 12.0 + gol_g * 0.8 > 0) & kara
    log("Kıyılar ve göller hazır")

    # --- Azgaar yüksekliği 0-1 (20 = kıyı, 100 = en yüksek)
    hz = np.where(kara0, np.clip((haz - 20) / 80.0, 0, 1), 0).astype(np.float32)
    hz = ndimage.map_coordinates(ndimage.gaussian_filter(hz, 7), hafif, order=1, mode="nearest")

    # --- İklim: kuzey soğuk, güney sıcak, yükseklik soğutur; nem denizden ve batıdan gelir
    enlem, boylam = yy / BH, xx / BW
    deniz_uzak = ndimage.distance_transform_edt(~deniz0).astype(np.float32) / BW
    sicak = enlem + 0.07 * g.fbm(px * 2.5, py * 2.5, 5, kanal=40) - 0.5 * np.maximum(hz - 0.12, 0)
    nem = (0.28 * np.exp(-deniz_uzak / 0.09) + 0.78 * (1 - boylam) ** 1.3
           + 0.14 * g.fbm(px * 2.2 + 5, py * 2.2 + 2, 5, kanal=41))
    puan = np.zeros((5, BH, BW), dtype=np.float32)
    puan[AYAZ] = (0.25 - sicak) / 0.05
    puan[COL] = np.minimum((sicak - 0.68) / 0.05, (0.50 - nem) / 0.06)
    puan[ORMAN] = np.minimum(np.minimum((nem - 0.52) / 0.06, (sicak - 0.18) / 0.06), (0.66 - sicak) / 0.06)
    puan[DAG] = (hz - 0.40) / 0.06
    etiket = np.argmax(puan, axis=0)
    del puan, sicak, nem, deniz_uzak
    bx = g.fbm(px * 2.5, py * 2.5, 5, kanal=42) * 40 + g.fbm(px * 8, py * 8, 4, kanal=22) * 12
    by = g.fbm(px * 2.5 + 7.3, py * 2.5 + 3.1, 5, kanal=43) * 40 + g.fbm(px * 8 + 1.9, py * 8 + 8.8, 4, kanal=23) * 12
    agirlik = bolge_agirliklari(etiket, g, px, py, np.array([yy + by, xx + bx]), 18)
    log("İklim bölgeleri hazır")

    # --- Yükseklik: Azgaar'ın şekli + tepeler + sivri dağ sırtları
    kiyi_mesafe = ndimage.distance_transform_edt(kara).astype(np.float32)
    tepe_alan = 0.6 + 0.4 * g.fbm(px * 2.2, py * 2.2, 3, kanal=6)
    tepe = g.sirt(px * 7 + 1.3, py * 7 + 4.4, 7, kanal=7)
    # Çölde tepe az: düz, hafif dalgalı kumluk (açık renkli kumda ışık-gölge kıvrımları çok belli eder)
    tepe_genlik = (agirlik[OVA] * 0.05 + agirlik[ORMAN] * 0.07 + agirlik[AYAZ] * 0.08
                   + agirlik[COL] * 0.015 + agirlik[DAG] * 0.08) * tepe_alan
    dag = smooth(0.30, 0.52, hz + 0.04 * g.fbm(px * 5, py * 5, 4, kanal=8))
    mx = g.fbm(px * 2, py * 2, 3, kanal=9) * 0.025
    my = g.fbm(px * 2 + 2.2, py * 2 + 6.6, 3, kanal=10) * 0.025
    sirt = g.sirt((px + mx) * 8.0, (py + my) * 8.0, 8, kanal=11)
    # Geniş şekil Azgaar'dan; dağın kendisi sırtlardan ve vadilerden oluşsun, yuvarlak tümsek olmasın
    sirtli = dag * (0.15 * sirt + 0.85 * sirt ** 2.5) * (0.35 + 0.65 * hz)
    h = (0.02 + 0.03 * (1 - np.exp(-kiyi_mesafe / 60.0)) + 0.6 * hz ** 1.2
         + tepe * tepe_genlik + sirtli * 0.9)
    h = np.where(kara, h, -0.05).astype(np.float32)
    log("Yükseklik hazır")

    hedef = dict(AZGAAR_HEDEF)
    hedef.update(yer_ayar or {})
    hedefler = []
    for yid, ad, _, _ in YERLESIMLER:
        fx, fy, fr = hedef[yid]
        hedefler.append((yid, ad, (fx * BW, fy * BH), fr * BW))
    return dict(ad="Azgaar (" + os.path.basename(yol) + ")", agirlik=agirlik, c=c, kara=kara, h=h,
                dag=dag, gol=gol, hedefler=hedefler,
                duzeltme=os.path.splitext(yol)[0] + "_IklimDuzeltme.png")


# ---------------------------------------------------------------- Ana akış


# ---------------------------------------------------------------- Geçitler ve köprüler
# Dağlık ve Nehir geçilmez: dağ yalnız Geçit'ten, nehir yalnız Köprü'den geçilir (Docs/Harita.md).
# Oyun haritayı yol bulma ızgarasının hücreleriyle okur (BiomeMap.CellBiomeFromMask); kural aynıdır.

GECIT, KOPRU = 7, 8
HUCRE = 4                    # yol bulma hücresi, maske pikseli; HaritaBilgisi.json ile oyuna geçer (2'nin kuvveti)
# Oyunun hücrede baktığı piksel (PNG satır, sütun). Oyun alttan sayar ve hücre/2'ye bakar, PNG üstten sayar.
HUCRE_ORTA = (HUCRE - 1 - HUCRE // 2, HUCRE // 2)
HUCRE_BIRIM = TEMEL_W / WORLD_W / HUCRE  # bir dünya birimi kaç hücre
HIZ = np.array([0, 1, 0.55, 0, 0.6, 0.5, 0, 0.35, 1.0])  # BiomeTable.speed ile aynı
KOPRU_ARALIK = 5.0           # aynı yöredeki köprüler arası en az (dünya birimi)
KOPRU_ORAN, KOPRU_EN_AZ, KOPRU_EN_COK = 4.5, 0.3, 0.5     # köprü resmi boyu = nehir genişliği x oran (birim)
DOLAMA_KAT = 3.0             # dağı dolaşmak geçitten bu kat uzun sürüyorsa geçit açılır
GECIT_EN_UZUN = 12.0         # bir geçidin en uzun hâli (ovada bu kadar birim yürümek kadar sürer)
GECIT_YUKSEKLIK_CEZA = 4.0   # yüksek yerden geçmek pahalı; geçitler alçak boyunlardan geçer
KUCUK_BOLGE = int(4.0 * HUCRE_BIRIM ** 2)  # dağ arasında kalan ~4 birim²'den küçük cepler bağlanmaz (hücre)
EN_COK_EK_GECIT = 30


def hucre_durumu(biome):
    """Her hücrenin hareket arazisi (BiomeMap ile aynı): köprü > nehir > geçilebilir orta > dağda geçit > orta."""
    ch, cw = biome.shape[0] // HUCRE, biome.shape[1] // HUCRE
    blok = biome[:ch * HUCRE, :cw * HUCRE].reshape(ch, HUCRE, cw, HUCRE)
    merkez = biome[HUCRE_ORTA[0]::HUCRE, HUCRE_ORTA[1]::HUCRE][:ch, :cw]

    def var(k):
        return (blok == k).any(axis=(1, 3))

    etkin = merkez.copy()
    etkin[(merkez == 3) & var(GECIT)] = GECIT
    etkin[var(6)] = 6
    etkin[var(KOPRU) & (merkez != 0)] = KOPRU
    return etkin


def izgara_grafi(maliyet):
    """Oyundaki A* gibi: 8 komşu, çaprazda iki yan da açık olmalı. maliyet: hücreden geçme süresi, inf = kapalı."""
    from scipy import sparse
    ch, cw = maliyet.shape
    acik = np.isfinite(maliyet)
    no = np.arange(ch * cw).reshape(ch, cw)
    kay, hed, agr = [], [], []
    T, S = slice(None), slice

    def kenar(a, b, adim, ek=True):
        m = acik[a] & acik[b] & ek
        kay.append(no[a][m])
        hed.append(no[b][m])
        agr.append((adim * 0.5 * (maliyet[a][m] + maliyet[b][m])))

    kenar((T, S(0, -1)), (T, S(1, None)), 1.0)
    kenar((S(0, -1), T), (S(1, None), T), 1.0)
    kenar((S(0, -1), S(0, -1)), (S(1, None), S(1, None)), np.sqrt(2), acik[:-1, 1:] & acik[1:, :-1])
    kenar((S(0, -1), S(1, None)), (S(1, None), S(0, -1)), np.sqrt(2), acik[:-1, :-1] & acik[1:, 1:])
    n = ch * cw
    return sparse.csr_matrix((np.concatenate(agr), (np.concatenate(kay), np.concatenate(hed))), shape=(n, n))


def _yol_izle(pred, son):
    yol = []
    while son >= 0:
        yol.append(int(son))
        son = pred[son]
    return yol


def _hucreleri_ac(biome, hucreler):
    """Hücreleri geçilebilir yapar: dağ pikselleri Geçit, nehir pikselleri Köprü olur."""
    for y, x in hucreler:
        blok = biome[y * HUCRE:(y + 1) * HUCRE, x * HUCRE:(x + 1) * HUCRE]
        blok[blok == 3] = GECIT
        blok[blok == 6] = KOPRU


def _yolu_ac(biome, yol, cw, maliyet):
    """Hücre yolunu açar. Çapraz adımlarda oyun iki yanın da açık olmasını ister; ucuz olan yan da açılır."""
    hucre = {divmod(k, cw) for k in yol}
    for a, b in zip(yol, yol[1:]):
        (ay, ax), (by, bx) = divmod(a, cw), divmod(b, cw)
        if ay != by and ax != bx:
            hucre.add((ay, bx) if maliyet[ay, bx] <= maliyet[by, ax] else (by, ax))
    _hucreleri_ac(biome, hucre)
    return hucre


def _maliyetler(etkin, hn):
    hiz = HIZ[etkin]
    yurume = np.where(hiz > 0, 1.0 / np.maximum(hiz, 1e-6), np.inf)
    asma = yurume.copy()
    dag = etkin == 3
    # Geçit ararken dağ mesafe ve yükseklikle ölçülür (geçitte yavaş yürüme oyunda zaten geçerli)
    asma[dag] = 1 + GECIT_YUKSEKLIK_CEZA * hn[dag] ** 2
    asma[etkin == 6] = 4.0  # yeni köprü pahalı: varsa eskisi kullanılır
    return yurume, asma


def _bolgeler(yurur, yer_hucre):
    et, n = ndimage.label(yurur)  # 4 komşu: çaprazda iki yan açık olmalı, bağlantı aynı çıkar
    boy = ndimage.sum(yurur, et, range(1, n + 1)) if n else []
    onemli = {i + 1 for i in range(n) if boy[i] >= KUCUK_BOLGE}
    onemli |= {int(et[y, x]) for y, x in yer_hucre if et[y, x] > 0}
    return et, onemli


def nehir_yonu(su, cy, cx, r=7):
    """(cy, cx) çevresindeki su piksellerinin ana ekseni: nehir boyunca birim vektör (x, y; y aşağı)."""
    ys, xs = np.nonzero(su[max(0, cy - r):cy + r + 1, max(0, cx - r):cx + r + 1])
    if len(xs) < 3:
        return np.array([1.0, 0.0])
    X = np.stack([xs - xs.mean(), ys - ys.mean()]).astype(float)
    _, vec = np.linalg.eigh(X @ X.T)
    return vec[:, -1]


def gecit_ve_kopru(biome, h, konumlar, dunya_w, dunya_h, log):
    """Yerleşim çevrelerini, nehirlere aralıklı köprüleri ve dağlara geçitleri açar. biome yerinde değişir."""
    from scipy.sparse import csgraph
    BH, BW = biome.shape
    ch, cw = BH // HUCRE, BW // HUCRE
    hb = BW / dunya_w / HUCRE  # bir dünya birimi kaç hücre
    yuk = h[:ch * HUCRE, :cw * HUCRE].reshape(ch, HUCRE, cw, HUCRE).mean(axis=(1, 3))

    # 1) Yerleşimler: kendi hücresi sıradan kara (av ve arazi oradan okunur), çevresindeki dağ geçit olur
    yer_hucre = [(min(ch - 1, int((dunya_h - k["y"]) * hb)), min(cw - 1, int(k["x"] * hb))) for k in konumlar]
    yr = max(1, 8 // HUCRE)  # çevre ~0.3 birim
    for y, x in yer_hucre:
        cevre = biome[max(0, y - yr) * HUCRE:(y + yr + 1) * HUCRE, max(0, x - yr) * HUCRE:(x + yr + 1) * HUCRE]
        say = np.bincount(cevre.ravel(), minlength=len(BIOME_RENK))
        baskin = max((1, 2, 4, 5), key=lambda k: say[k])
        blok = biome[y * HUCRE:(y + 1) * HUCRE, x * HUCRE:(x + 1) * HUCRE]
        blok[(blok == 6) | (blok == KOPRU)] = baskin
        blok[blok == 3] = GECIT
        for dy in range(-yr, yr + 1):
            for dx in range(-yr, yr + 1):
                if 0 <= y + dy < ch and 0 <= x + dx < cw:
                    b = biome[(y + dy) * HUCRE:(y + dy + 1) * HUCRE, (x + dx) * HUCRE:(x + dx + 1) * HUCRE]
                    b[b == 3] = GECIT

    # 2) Köprüler: nehir boyunca aralıklı, nehre dik; iki ucu yürünür kıyıda
    etkin = hucre_durumu(biome)
    su = (biome == 6) | (biome == KOPRU)
    su_gen = ndimage.distance_transform_edt(su)
    nehir_h = np.argwhere(etkin == 6)
    gen_h = np.array([su_gen[y * HUCRE:(y + 1) * HUCRE, x * HUCRE:(x + 1) * HUCRE].max() for y, x in nehir_h])
    koprular = [tuple(c) for c in np.argwhere(etkin == KOPRU)]
    en_az2 = (KOPRU_ARALIK * hb) ** 2
    kopru_say = 0
    for i in np.argsort(gen_h, kind="stable"):  # dar yerler önce
        y, x = nehir_h[i]
        if any((y - a) ** 2 + (x - b) ** 2 < en_az2 for a, b in koprular):
            continue
        blok = su[y * HUCRE:(y + 1) * HUCRE, x * HUCRE:(x + 1) * HUCRE]
        py, px = np.argwhere(blok).mean(axis=0) + (y * HUCRE, x * HUCRE)
        v = nehir_yonu(su, int(py), int(px))
        u = np.array([-v[1], v[0]])  # nehre dik (x, y)
        kollar = []
        for yon in (1, -1):  # nehrin iki yanına doğru kıyı ara (en çok ~6 hücre)
            kol, kiyi = [], False
            for t in np.arange(0, 48, 0.5):  # maske pikseli, ~1.9 birim
                qx, qy = px + yon * u[0] * t, py + yon * u[1] * t
                cy2, cx2 = int(np.floor(qy)) // HUCRE, int(np.floor(qx)) // HUCRE
                if not (0 <= cy2 < ch and 0 <= cx2 < cw):
                    break
                if not kol or kol[-1] != (cy2, cx2):
                    kol.append((cy2, cx2))
                e = etkin[cy2, cx2]
                if e in (0, 3):
                    break  # deniz ya da dağ: bu yönde kıyı yok
                if HIZ[e] > 0:
                    kiyi = True
                    break
            kollar.append((kol, kiyi))
        if not (kollar[0][1] and kollar[1][1]):
            continue
        yol = kollar[1][0][::-1] + kollar[0][0][1:]  # bir kıyıdan öbürüne, ortadaki hücre bir kez
        hucre = set(yol)
        for (ay, ax), (by, bx) in zip(yol, yol[1:]):  # çapraz adım: bir yanı da aç
            if ay != by and ax != bx:
                hucre.add((ay, bx) if etkin[ay, bx] != 3 else (by, ax))
        if any(etkin[c] in (0, 3) for c in hucre):
            continue
        _hucreleri_ac(biome, hucre)
        koprular.append((y, x))
        kopru_say += 1

    # 3) Dağ geçitleri
    etkin = hucre_durumu(biome)
    dag = etkin == 3
    lo, hi = np.percentile(yuk[dag], [10, 95]) if dag.any() else (0.0, 1.0)
    hn = np.clip((yuk - lo) / max(hi - lo, 1e-6), 0, 1)
    gecit_say = 0

    # 3a) Aynı karadaki büyük bölgeleri birbirine bağla (en ucuz geçitlerle, döngüsüz)
    yurume, asma = _maliyetler(etkin, hn)
    et, onemli = _bolgeler(np.isfinite(yurume), yer_hucre)
    if len(onemli) > 1:
        G = izgara_grafi(asma)
        kaynak = np.flatnonzero(np.isin(et.ravel(), list(onemli)))
        dist, pred, src = csgraph.dijkstra(G, directed=False, indices=kaynak, return_predecessors=True, min_only=True)
        etiket = np.where(src >= 0, et.ravel()[np.maximum(src, 0)], 0)
        Gc = G.tocoo()
        a, b, w = Gc.row, Gc.col, Gc.data
        ok = (etiket[a] > 0) & (etiket[b] > 0) & (etiket[a] != etiket[b])
        a, b, w = a[ok], b[ok], w[ok]
        ana = {k: k for k in onemli}

        def bul(k):
            while ana[k] != k:
                ana[k] = ana[ana[k]]
                k = ana[k]
            return k

        for i in np.argsort(dist[a] + w + dist[b], kind="stable"):
            A, B = bul(etiket[a[i]]), bul(etiket[b[i]])
            if A == B:
                continue
            ana[A] = B
            yol = _yol_izle(pred, a[i])[::-1] + _yol_izle(pred, b[i])
            _yolu_ac(biome, yol, cw, asma)
            gecit_say += 1

    # 3b) Dağı dolaşmak geçitten çok uzun sürüyorsa ek geçit
    sinir_L = GECIT_EN_UZUN * hb
    for _ in range(EN_COK_EK_GECIT):
        etkin = hucre_durumu(biome)
        yurume, asma = _maliyetler(etkin, hn)
        yurur = np.isfinite(yurume)
        et, onemli = _bolgeler(yurur, yer_hucre)
        sinir = yurur & np.isin(et, list(onemli)) & ndimage.binary_dilation(etkin == 3)
        ys, xs = np.nonzero(sinir)
        if len(xs) < 2:
            break
        adim = max(1, 48 // HUCRE)  # her ~1.9x1.9 birimde bir nokta
        _, ilk = np.unique((ys // adim) * 100000 + xs // adim, return_index=True)
        P = ys[ilk] * cw + xs[ilk]
        Gy, Ga = izgara_grafi(yurume), izgara_grafi(asma)
        Da = np.vstack([csgraph.dijkstra(Ga, directed=False, indices=P[s:s + 64], limit=sinir_L)[:, P]
                        for s in range(0, len(P), 64)])
        Dy = np.vstack([csgraph.dijkstra(Gy, directed=False, indices=P[s:s + 64], limit=sinir_L * DOLAMA_KAT)[:, P]
                        for s in range(0, len(P), 64)])
        aday = np.isfinite(Da) & (Da > 0) & (Dy > DOLAMA_KAT * Da)
        if not aday.any():
            break
        kazanc = np.where(aday, np.minimum(Dy, sinir_L * DOLAMA_KAT * 1.5) - Da, -np.inf)
        i, j = np.unravel_index(int(np.argmax(kazanc)), kazanc.shape)
        _, pred = csgraph.dijkstra(Ga, directed=False, indices=int(P[i]), return_predecessors=True, limit=sinir_L)
        _yolu_ac(biome, _yol_izle(pred, int(P[j])), cw, asma)
        gecit_say += 1

    log(f"Geçitler ve köprüler: {gecit_say} dağ geçidi, {kopru_say} köprü")


def kopru_listesi(biome, nehir_v, dunya_w, dunya_h):
    """Maskedeki her köprü öbeği için oyundaki köprü resmi: yer, açı (nehre dik), boy, tür (ahşap/taş)."""
    BH, BW = biome.shape
    kopru = biome == KOPRU
    su = (biome == 6) | kopru
    et, n = ndimage.label(kopru, structure=np.ones((3, 3)))
    gen_v = ndimage.distance_transform_edt(nehir_v)  # görünüm çözünürlüğünde nehir yarı genişliği
    vp = nehir_v.shape[1] / dunya_w
    sonuc = []
    for k, sl in enumerate(ndimage.find_objects(et), start=1):
        pts = np.argwhere(et[sl] == k) + (sl[0].start, sl[1].start)
        cy, cx = pts[np.argmin(((pts - pts.mean(axis=0)) ** 2).sum(axis=1))]
        v = nehir_yonu(su, cy, cx)
        u = np.array([-v[1], v[0]])  # köprü yönü (x, y aşağı)
        gy, gx = cy * 2, cx * 2
        yari = gen_v[max(0, gy - 4):gy + 5, max(0, gx - 4):gx + 5].max()
        boy = float(np.clip(KOPRU_ORAN * 2 * yari / vp, KOPRU_EN_AZ, KOPRU_EN_COK))
        cevre = biome[max(0, cy - 24):cy + 25, max(0, cx - 24):cx + 25]
        say = np.bincount(cevre.ravel(), minlength=len(BIOME_RENK))
        ahsap = say[2] + say[4] > say[1] + say[3] + say[5]  # ayaz ve ormanlıkta ahşap, başka yerde taş
        sonuc.append({"x": round(float((cx + 0.5) / BW * dunya_w), 3),
                      "y": round(float((1 - (cy + 0.5) / BH) * dunya_h), 3),
                      "angle": round(float(np.degrees(np.arctan2(-u[1], u[0]))), 1),
                      "length": round(boy, 3),
                      "type": "ahsap" if ahsap else "tas"})
    return sonuc


def yurunebilirlik_denetle(biome, konumlar, dunya_w, dunya_h, log):
    """Aynı karadaki yerleşimler birbirine yürüyerek ulaşabiliyor mu (elle düzeltmelerden sonra)."""
    BH, BW = biome.shape
    ch, cw = BH // HUCRE, BW // HUCRE
    hb = BW / dunya_w / HUCRE
    etkin = hucre_durumu(biome)
    yurur_et, _ = ndimage.label(HIZ[etkin] > 0)
    kara_et, _ = ndimage.label(etkin != 0)
    gruplar = {}
    for k in konumlar:
        y, x = min(ch - 1, int((dunya_h - k["y"]) * hb)), min(cw - 1, int(k["x"] * hb))
        gruplar.setdefault(int(kara_et[y, x]), []).append((k["id"], int(yurur_et[y, x])))
    for liste in gruplar.values():
        if len({b for _, b in liste}) > 1 or any(b == 0 for _, b in liste):
            log("UYARI: aynı karada yürüyerek birbirine ulaşamayan yerleşimler: "
                + ", ".join(f"{i}(bölge {b})" for i, b in liste))


# ---------------------------------------------------------------- Patikalar
# Her dağ geçidinin içinden vadi tabanını izleyen bir patika geçer. Geçit hücreleri bu patikaya göre
# yeniden işaretlenir (görünen yol ile yürünen yol aynı olsun). Arazi patika boyunca oyulur: dağların
# arasında bir boyun açılır; üstüne silik bir toprak yol çizilir. Noktalar HaritaBilgisi.json'a da yazılır,
# oyunda birlik geçitten bu patikanın üstünden yürür.

PATIKA_KIVRIM = 0.1        # patikaya eklenen hafif kıvrım (hücre)
PATIKA_YARI_EN = 0.9       # yol çizgisinin yarı kalınlığı (görünüm pikseli)
PATIKA_SEFFAF = 0.55       # yol çizgisinin en koyu yerdeki örtücülüğü
GECIT_YARI_EN = 14.0       # oyulan boynun tabanının ölçüsü (görünüm pikseli, ~0.27 birim)
GECIT_DERINLIK = 0.45      # boynun en yüksek yeri: iki uca göre dağ yüksekliğinin bu kadarı
GECIT_YAMAC = 0.25         # boyun yamaçlarının yükselişi (GECIT_YARI_EN uzaklıkta)


def _patika_yolu(h, band, a, b):
    """band (maske pikseli) içinde a'dan b'ye alçak yerleri izleyen yol; a, b: (y, x). Dönüş: (x, y) noktaları."""
    from scipy.sparse import csgraph
    ys, xs = np.nonzero(band)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    bnd = band[y0:y1, x0:x1]
    hh = h[y0:y1, x0:x1]
    lo, hi = float(hh[bnd].min()), float(hh[bnd].max())
    maliyet = np.where(bnd, 1.0 + 12.0 * ((hh - lo) / max(hi - lo, 1e-6)) ** 2, np.inf)
    gen = x1 - x0
    _, pred = csgraph.dijkstra(izgara_grafi(maliyet), directed=False,
                               indices=int((a[0] - y0) * gen + a[1] - x0), return_predecessors=True)
    yol = _yol_izle(pred, int((b[0] - y0) * gen + b[1] - x0))[::-1]
    if len(yol) < 2:
        return None
    return np.array([(k % gen + x0 + 0.5, k // gen + y0 + 0.5) for k in yol], float)


def _yumusat(pts, rng):
    """Piksel yolunu yumuşatır, eşit aralıklı örnekler, hafif kıvrım ekler (uçlar yerinde kalır)."""
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(pts, axis=0).T))]
    s = np.arange(0, d[-1] + 1e-6, 1.5)
    pts = np.stack([np.interp(s, d, pts[:, 0]), np.interp(s, d, pts[:, 1])], axis=1)
    if len(pts) > 6:
        ic = pts[1:-1].copy()
        for k in (0, 1):
            ic[:, k] = ndimage.gaussian_filter1d(pts[:, k], 3.0, mode="nearest")[1:-1]
        pts[1:-1] = ic
        t = np.gradient(pts, axis=0)
        t /= np.linalg.norm(t, axis=1, keepdims=True) + 1e-9
        faz = rng.uniform(0, 2 * np.pi, 2)
        dalga = (np.sin(2 * np.pi * 0.5 * s / 8.0 + faz[0]) + 0.5 * np.sin(2 * np.pi * 1.3 * s / 8.0 + faz[1])) / 1.5
        dalga *= PATIKA_KIVRIM * 8.0 * np.sin(np.pi * s / max(s[-1], 1e-6))  # 8 maske pikseli ~0.3 birim
        pts = pts + np.stack([-t[:, 1], t[:, 0]], axis=1) * dalga[:, None]
    return pts


def patika_listesi(biome, h, konumlar, dunya_w, dunya_h, tohum):
    """Her geçit öbeği için girişler arası patikalar (maske pikseli, x sağa, y aşağı). Yerleşim de giriş sayılır.
    Geçit hücreleri patikaya göre yeniden işaretlenir (biome yerinde değişir)."""
    BH, BW = biome.shape
    ch, cw = BH // HUCRE, BW // HUCRE
    hb = BW / dunya_w / HUCRE
    etkin = hucre_durumu(biome)
    gecit = etkin == GECIT
    diger = (HIZ[etkin] > 0) & ~gecit
    yer = np.zeros_like(gecit)
    for k in konumlar:
        y, x = min(ch - 1, int((dunya_h - k["y"]) * hb)), min(cw - 1, int(k["x"] * hb))
        yer[y, x] = gecit[y, x]
    et, n = ndimage.label(gecit)
    kenar = ndimage.binary_dilation(diger) | yer
    rng = np.random.default_rng(tohum + 11)
    sonuc, acilan, kapanan = [], set(), set()
    for k in range(1, n + 1):
        bolge = et == k
        ge, gn = ndimage.label(bolge & kenar, structure=np.ones((3, 3)))
        if gn < 2:
            continue
        temsil = []
        for g in range(1, gn + 1):
            pts = np.argwhere(ge == g)
            temsil.append(pts[np.argmin(((pts - pts.mean(axis=0)) ** 2).sum(axis=1))])
        # Patika geçidin ve bir hücre çevresinin içinde vadiyi izler (denize girmez)
        bant_h = ndimage.binary_dilation(bolge, iterations=max(1, 8 // HUCRE)) & (etkin != 0)
        bant = np.repeat(np.repeat(bant_h, HUCRE, axis=0), HUCRE, axis=1)
        bu_hucreler = set()
        merkez = lambda c: (int(c[0]) * HUCRE + HUCRE // 2, int(c[1]) * HUCRE + HUCRE // 2)
        for hedef in temsil[1:]:
            yol = _patika_yolu(h, bant, merkez(temsil[0]), merkez(hedef))
            if yol is None:
                continue
            # Uçlar geçidin dışındaki yürünür komşuya doğru biraz uzar: patika ovadan başlasın
            for uc, c in ((0, temsil[0]), (-1, hedef)):
                for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                    y, x = int(c[0]) + dy, int(c[1]) + dx
                    if 0 <= y < ch and 0 <= x < cw and diger[y, x]:
                        ek = yol[uc] + np.array([dx, dy]) * 4.8  # maske pikseli
                        yol = np.vstack([ek, yol]) if uc == 0 else np.vstack([yol, ek])
                        break
            yol = _yumusat(yol, rng)
            sonuc.append(yol)
            # patikanın geçtiği hücreler (çapraz adımda bir yanı da: oyunda iki yan açık olmalı)
            hc = [(min(ch - 1, int(y) // HUCRE), min(cw - 1, int(x) // HUCRE)) for x, y in yol]
            for (ay, ax), (by, bx) in zip(hc, hc[1:]):
                bu_hucreler.add((ay, ax))
                if ay != by and ax != bx:
                    bu_hucreler.add((ay, bx) if etkin[ay, bx] != 0 else (by, ax))
            bu_hucreler.add(hc[-1])
        acilan |= bu_hucreler
        kapanan |= {tuple(c) for c in np.argwhere(bolge)} - bu_hucreler
    # Geçit hücreleri patikaya göre: patika geçmeyen eski geçit hücresi yine dağ olur
    for y, x in kapanan - acilan:
        blok = biome[y * HUCRE:(y + 1) * HUCRE, x * HUCRE:(x + 1) * HUCRE]
        blok[blok == GECIT] = 3
    _hucreleri_ac(biome, acilan)
    return sonuc


def gecitleri_oy(h_t, patikalar, olcek):
    """Patika boyunca araziyi alçaltır: dağların arasında yol gibi bir boyun açılır. Yalnız alçaltır."""
    H, W = h_t.shape
    R = GECIT_YARI_EN
    for pts in patikalar:
        p = pts * olcek
        d = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
        s = np.arange(0, d[-1] + 1e-6, 0.5)
        q = np.stack([np.interp(s, d, p[:, 0]), np.interp(s, d, p[:, 1])], axis=1)
        xi = np.clip(q[:, 0].astype(int), 0, W - 1)
        yi = np.clip(q[:, 1].astype(int), 0, H - 1)
        hs = h_t[yi, xi].astype(np.float64)
        # Patikanın yüksekliği: uçlar arası düz eğimden dağın üstüne ancak GECIT_DERINLIK kadar çıkar
        taban = np.linspace(hs[0], hs[-1], len(hs))
        yum = ndimage.gaussian_filter1d(hs, sigma=max(8.0, len(hs) / 6), mode="nearest")
        profil = np.minimum(taban + np.maximum(yum - taban, 0) * GECIT_DERINLIK, yum)  # ince doku girmesin
        m = int(3 * R) + 4
        x0, x1 = max(int(q[:, 0].min()) - m, 0), min(int(q[:, 0].max()) + m, W)
        y0, y1 = max(int(q[:, 1].min()) - m, 0), min(int(q[:, 1].max()) + m, H)
        iz = np.zeros((y1 - y0, x1 - x0), np.float32)
        pimg = np.zeros(iz.shape, np.float32)
        iz[yi - y0, xi - x0] = 1
        pimg[yi - y0, xi - x0] = profil
        # Yola gerçek uzaklık: pikselleştirilmiş çizginin basamakları ışıkta yola dik çizgi yapmasın
        uz = np.full(iz.shape, np.inf, np.float32)
        kq = q[::6]
        if len(kq) < 2 or not np.array_equal(kq[-1], q[-1]):
            kq = np.vstack([kq, q[-1:]])
        for pa, pb in zip(kq[:-1], kq[1:]):
            sx0, sx1 = max(int(min(pa[0], pb[0])) - m, x0), min(int(max(pa[0], pb[0])) + m, x1)
            sy0, sy1 = max(int(min(pa[1], pb[1])) - m, y0), min(int(max(pa[1], pb[1])) + m, y1)
            if sx0 >= sx1 or sy0 >= sy1:
                continue
            gy, gx = np.mgrid[sy0:sy1, sx0:sx1].astype(np.float32) + 0.5
            ab = pb - pa
            tt = np.clip(((gx - pa[0]) * ab[0] + (gy - pa[1]) * ab[1]) / max(float(ab @ ab), 1e-9), 0, 1)
            dd = np.hypot(gx - (pa[0] + tt * ab[0]), gy - (pa[1] + tt * ab[1]))
            hedef = uz[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0]
            np.minimum(hedef, dd, out=hedef)
        uz = np.where(np.isfinite(uz), uz, 1e6).astype(np.float32)
        # Patika yüksekliğini çevresine yumuşakça yay (en yakın nokta kırıkları ışıkta çizgi yapmasın)
        sig = R * 0.6
        P = ndimage.gaussian_filter(pimg, sig) / np.maximum(ndimage.gaussian_filter(iz, sig), 1e-6)
        oluk = P + GECIT_YAMAC * (uz / R) ** 2
        bolge = h_t[y0:y1, x0:x1]
        kaba = ndimage.gaussian_filter(bolge, 3.0)  # arazi büyük ölçekte alçalır, kaya dokusu kalır
        k = 0.01  # yumuşak en küçük: oluğun kenarı keskin kırık olmasın
        alt = -k * np.logaddexp(-kaba / k, -oluk / k)
        fark = np.maximum(kaba - alt, 0) * smooth(3.0 * R, 2.4 * R, uz)
        doku = 1 - 0.4 * smooth(R, 0, uz)  # yolun dibinde doku biraz yumuşar
        h_t[y0:y1, x0:x1] = kaba - fark + (bolge - kaba) * doku
    return h_t


def patika_agac_temizle(agac, patikalar):
    """Patikanın üstünde ağaç olmasın (temel çözünürlük)."""
    iz = np.zeros(agac.shape, bool)
    for pts in patikalar:
        iz[np.clip(pts[:, 1].astype(int), 0, agac.shape[0] - 1), np.clip(pts[:, 0].astype(int), 0, agac.shape[1] - 1)] = True
    iz = ndimage.binary_dilation(iz, iterations=2)
    return np.where(iz, 0, agac).astype(np.float32)


def patikalari_ciz(rgb8, patikalar, olcek):
    """Silik toprak yol: karlı ve açık zeminde koyu, kayada ve otta açık."""
    H, W = rgb8.shape[:2]
    alfa = np.zeros((H, W), np.float32)
    yumus = 0.9
    for pts in patikalar:
        p = pts * olcek
        for a, b in zip(p[:-1], p[1:]):
            x0, x1 = max(int(min(a[0], b[0])) - 4, 0), min(int(max(a[0], b[0])) + 5, W)
            y0, y1 = max(int(min(a[1], b[1])) - 4, 0), min(int(max(a[1], b[1])) + 5, H)
            if x0 >= x1 or y0 >= y1:
                continue
            yy, xx = np.mgrid[y0:y1, x0:x1] + 0.5
            ab = b - a
            t = np.clip(((xx - a[0]) * ab[0] + (yy - a[1]) * ab[1]) / max(ab @ ab, 1e-9), 0, 1)
            dd = np.hypot(xx - (a[0] + t * ab[0]), yy - (a[1] + t * ab[1]))
            np.maximum(alfa[y0:y1, x0:x1], np.clip((PATIKA_YARI_EN + yumus - dd) / yumus, 0, 1),
                       out=alfa[y0:y1, x0:x1])
    m = alfa > 0
    if not m.any():
        return
    zemin = rgb8[m].astype(np.float32)
    acik = zemin.mean(axis=1) / 255 > 0.62
    renk = np.where(acik[:, None], np.array([124, 108, 86], np.float32), np.array([190, 172, 138], np.float32))
    a = (alfa[m] * PATIKA_SEFFAF)[:, None]
    rgb8[m] = np.clip(zemin * (1 - a) + renk * a, 0, 255).astype(np.uint8)


def patikalar_dunyada(patikalar, BW, BH, dunya_w, dunya_h):
    """JSON için: her patika düz liste [x0, y0, x1, y1, ...] (dünya birimi)."""
    return [{"points": [round(float(v), 3) for x, y in p for v in (x / BW * dunya_w, (1 - y / BH) * dunya_h)]}
            for p in patikalar]


def uret(tohum, cikti_kok, azgaar=None, yer_ayar=None):
    t0 = time.time()
    g = Gurultu(tohum)

    def log(m):
        print(f"[{time.time() - t0:5.1f} sn] {m}", flush=True)

    kaynak = azgaar_kaynagi(azgaar, g, log, yer_ayar) if azgaar else sema_kaynagi(g, log)
    agirlik, c, kara, h, dag = (kaynak[k] for k in ("agirlik", "c", "kara", "h", "dag"))
    BH, BW = kara.shape
    W, H = BW * 2, BH * 2               # görünüm çözünürlüğü
    WORLD_H = WORLD_W * BH / BW
    yy, xx, px, py = izgara(BW, BH)

    # --- Elle düzeltmeler. Kullanıcı oyundaki iklim maskesini boyadıysa (üreticinin son yazdığından
    # farklıysa) fark kalıcı düzeltme katmanına eklenir; katman her üretimde uygulanır, görünüm de uyar.
    map_dir = os.path.join(cikti_kok, "Assets", "_Fargolar", "Map")
    duz = duzeltme_oku(kaynak["duzeltme"], (BH, BW))
    proje_maske, son_maske = os.path.join(map_dir, "IklimMaskesi.png"), os.path.join(map_dir, SON_MASKE)
    if os.path.exists(proje_maske) and os.path.exists(son_maske):
        simdi, onceki = maske_sinifla(png_oku(proje_maske)), maske_sinifla(png_oku(son_maske))
        if simdi.shape == onceki.shape == (BH, BW):
            yeni = simdi != onceki
            if yeni.any():
                duz[yeni] = simdi[yeni]
                duzeltme_yaz(kaynak["duzeltme"], duz)
                log(f"İklim maskesinde elle değiştirilmiş {int(yeni.sum())} piksel bulundu, kaydedildi: "
                    + os.path.relpath(kaynak["duzeltme"], KOK))
    agirlik_ilk = agirlik  # yağış ve akış bundan: boyama dereleri başka yere kaydırmasın
    if (duz >= 0).any():
        log(f"Elle düzeltme uygulanıyor: {int((duz >= 0).sum())} piksel")
        agirlik = agirlik.copy()
        for kod, kanal in ((1, OVA), (2, AYAZ), (3, DAG), (4, ORMAN), (5, COL)):
            m = duz == kod
            if m.any():  # boyanan iklim zemine de geçsin, kenarlar yumuşak
                yum = np.clip(ndimage.gaussian_filter(m.astype(np.float32), 1.5) * 1.5, 0, 1)
                agirlik *= 1 - yum
                agirlik[kanal] += yum

    # --- Hidroloji ve aşınma (yarım çözünürlük)
    hg = h[::HYD, ::HYD].copy()
    karag = kara[::HYD, ::HYD].copy()
    agg = agirlik_ilk[:, ::HYD, ::HYD]
    yagis =(agg[OVA] * 1.0 + agg[ORMAN] * 1.4 + agg[AYAZ] * 0.6 + agg[DAG] * 1.6 + agg[COL] * 0.08).astype(np.float32)
    if kaynak["gol"] is None:
        _, _, derinlik = hidroloji(hg, karag, yagis, tohum)  # göller aşınmadan önceki çukurlardan
    # Kaynağın yüksekliği hedef olur; arazi aşınmayla yeniden oluşur. Geniş şekil hafif tutulur,
    # aşınma ayrıntısı yüksek yerde güçlü, ovada zayıf: dağlar oyulmuş sıralar, ovalar düz.
    hedef = np.where(karag, np.maximum(hg - 0.02, 0), 0).astype(np.float64)
    z = yukselme_asinma(hedef, karag, yagis, tohum)
    ayrinti = z - ndimage.gaussian_filter(z, 4)
    yuksek = smooth(0.08, 0.5, ndimage.gaussian_filter(hedef, 3))
    engebe = 0.2 + 0.8 * yuksek
    # Çölde yağış az, akarsu aşınması zayıf: düz çölde oyuk ve kıvrım çok az kalır (açık renkli kumda
    # ışık-gölge her oluğu belli eder). Çöldeki yüksek yerlerde (tek tük dağ) aşınma ayrıntısı sürer.
    col_g = ndimage.gaussian_filter(agg[COL], 2)
    engebe *= 1 - 0.85 * col_g * (1 - yuksek)
    yeni = np.maximum(0.25 * ndimage.gaussian_filter(hedef, 8) + ayrinti * engebe * 0.5, 0)
    yeni *= smooth(0.0, 5.0, ndimage.distance_transform_edt(karag))  # kıyıya yumuşak iniş, yar olmasın
    hg = np.where(karag, 0.02 + yeni, hg).astype(np.float32)
    yeni_b = ndimage.zoom(yeni.astype(np.float32), HYD, order=3)[:BH, :BW]
    h = np.where(kara, 0.02 + np.maximum(yeni_b, 0), h).astype(np.float32)
    del z, ayrinti, engebe, yeni, yeni_b, hedef, yuksek, col_g
    log("Aşınma hazır")
    alici, birikim, _ = hidroloji(hg, karag, yagis, tohum)
    if kaynak["gol"] is None:
        # göller: en derin çukurlar (çölde göl yok)
        gol_aday = karag & (derinlik > 0.012)
        etiket_g, sayi = ndimage.label(gol_aday)
        boyutlar = ndimage.sum(gol_aday, etiket_g, range(1, sayi + 1))
        col_orani = ndimage.mean(agg[COL], etiket_g, range(1, sayi + 1))
        sirali = [i for i in np.argsort(-boyutlar) if 150 <= boyutlar[i] <= 6000 and col_orani[i] < 0.4]
        secilen = [i + 1 for i in sirali[:7]]
        gol_g = np.isin(etiket_g, secilen)
        gol_sayi = len(secilen)
    else:
        gol_g = kaynak["gol"]
        gol_sayi = ndimage.label(gol_g)[1]
    if ((duz == 0) & kara).any():  # elle boyanan su: göl
        if gol_g.shape != (BH, BW):
            gol_g = ndimage.zoom(gol_g.astype(np.uint8), HYD, order=0)[:BH, :BW].astype(bool)
        gol_g = gol_g | ((duz == 0) & kara)
    nehir_esik = 1500.0
    yollar = nehirleri_bul(alici, birikim, karag, nehir_esik)
    log(f"Hidroloji hazır: {len(yollar)} nehir kolu, {gol_sayi} göl")

    nehir_a = np.zeros((H, W), dtype=np.float32)
    nehir_ciz(nehir_a, yollar, birikim, nehir_esik, W / hg.shape[1], g)
    if (duz == 6).any():  # elle boyanan dere
        dere = ndimage.zoom(ndimage.gaussian_filter((duz == 6).astype(np.float32), 0.8), 2, order=1)
        nehir_a = np.maximum(nehir_a, np.clip(dere * 1.6, 0, 1))
        del dere
    log("Nehirler çizildi")

    # --- Ağaçlar: nerede ne sıklıkta. Sık ağaçlık yer oyunda Ormanlık sayılır.
    # Her iklimin bir orman payı var (yağışlı yerde çok, ovada az, çölde yok); ağaç sınırı ve
    # dere boyu bunu değiştirir. Gürültü ormanı bu paya göre parçalara böler, arası açıklık kalır.
    kara_h = h[kara]
    kar0 = float(np.percentile(kara_h, 97.0))      # en yüksek %3 karlı (ayazda daha aşağıdan)
    agac_siniri = float(np.percentile(kara_h, 88.0))
    del kara_h
    nehir_b = nehir_a.reshape(BH, 2, BW, 2).max(axis=(1, 3)) > 0.35
    dere_yakin = np.exp(-ndimage.distance_transform_edt(~nehir_b).astype(np.float32) / 4.0)
    yukseklik_uygun = 1 - smooth(0.75 * agac_siniri, 1.1 * agac_siniri,
                                 h + 0.15 * agac_siniri * g.fbm(px * 12, py * 12, 3, kanal=52))
    # Korular küçük ve dağınık; güney ve güneybatıda daha çok (kullanıcı isteği)
    guney = smooth(0.45, 0.85, yy / BH)
    bati = smooth(0.65, 0.25, xx / BW)
    pay = (0.26 * agirlik[ORMAN] + 0.13 * agirlik[OVA] + 0.12 * agirlik[AYAZ] + 0.08 * agirlik[DAG]
           + (0.15 * guney + 0.09 * guney * bati + 0.15 * dere_yakin) * (1 - agirlik[COL])) * yukseklik_uygun
    n = g.fbm(px * 16, py * 16, 3, kanal=50) * 0.8 + g.fbm(px * 45, py * 45, 2, kanal=51) * 0.2
    sira_payi = 0.5 * (1 + special.erf(n / (float(np.std(n[kara])) * np.sqrt(2))))  # ~eşit dağılımlı
    seyrek = np.clip(0.08 * agirlik[ORMAN] + 0.05 * agirlik[OVA] + 0.06 * agirlik[AYAZ]
                     + 0.25 * dere_yakin, 0, 0.3) * yukseklik_uygun  # açıklıkta tek tük ağaç, çölde vaha
    agac = np.where(kara, np.maximum(smooth(-0.03, 0.03, pay - sira_payi), seyrek), 0).astype(np.float32)
    agac = np.where(duz == 4, np.maximum(agac, 1.0), agac)
    agac = np.where(np.isin(duz, (1, 2, 3)), np.minimum(agac, 0.04), agac)  # tek tük ağaç kalsın
    agac = np.where(np.isin(duz, (0, 5, 6)), 0, agac).astype(np.float32)
    del dere_yakin, yukseklik_uygun, pay, n, sira_payi, seyrek, nehir_b, guney, bati
    log(f"Ağaçlar: karanın %{100 * float((agac[kara] > 0.5).mean()):.0f}'i orman")

    # --- Tam çözünürlük alanları
    def buyut(a, order=1):
        return ndimage.zoom(a, 2, order=order)

    c_t = ndimage.gaussian_filter(buyut(c), 0.8)
    kara_a = np.clip(c_t * 70 + 0.5, 0, 1)
    gol_t = ndimage.zoom(ndimage.gaussian_filter(gol_g.astype(np.float32), 1.2), W / gol_g.shape[1], order=1)
    gol_a = np.clip((gol_t - 0.5) * 5 + 0.5, 0, 1) * kara_a
    nehir_a *= kara_a * (1 - gol_a)

    # --- Oyun maskesi, yerleşimler, geçitler: görüntüden önce, çünkü geçitler araziyi oyar
    nehir_m = nehir_a.reshape(BH, 2, BW, 2).max(axis=(1, 3)) > 0.35
    gol_m = gol_a.reshape(BH, 2, BW, 2).mean(axis=(1, 3)) > 0.5
    kara_m = kara & ~gol_m
    # Ağaçsız yağışlı yer Ova; ağaçların sık olduğu her yer Ormanlık
    biome = np.array([1, 2, 1, 5], dtype=np.uint8)[np.argmax(agirlik[[OVA, AYAZ, ORMAN, COL]], axis=0)]
    biome = np.where(agac > 0.5, 4, biome)
    biome = np.where(dag > 0.5, 3, biome)
    biome = np.where(nehir_m & kara_m, 6, biome)
    biome = np.where(kara_m, biome, 0)
    biome = np.where(duz >= 0, duz, biome).astype(np.uint8)  # elle boyanan iklim aynen geçerli
    palet = np.zeros((len(BIOME_RENK), 3), dtype=np.uint8)
    for k, v in BIOME_RENK.items():
        palet[k] = v
    maske_rgb = palet[biome]

    # --- Yerleşimler
    egim_b = np.hypot(*np.gradient(h)) * 450
    nehir_mesafe = ndimage.distance_transform_edt(~nehir_m).astype(np.float32)
    buyuk_g = (birikim > nehir_esik * 4) & karag
    buyuk_nehir = ndimage.zoom(buyuk_g.astype(np.float32), HYD, order=0)[:BH, :BW] > 0.5
    buyuk_mesafe = ndimage.distance_transform_edt(~buyuk_nehir).astype(np.float32)
    kiyi_m = ndimage.distance_transform_edt(kara_m).astype(np.float32)
    dag_yakin = ndimage.gaussian_filter(dag, 30)
    uygun = kara_m & (biome != 6) & (kiyi_m > 8) & (egim_b < 1.2) & (nehir_mesafe > 3)
    # Yerleşim, hedefinin bulunduğu karaya konur (hedef denizdeyse en büyük karaya). Oyunun yol
    # ızgarası 8 px'lik hücreler, çaprazda köşe kesilmez: hücre merkezlerinde 4 komşulu bağlantı.
    hucre = kara_m[4::8, 4::8]
    hucre_et, sayi = ndimage.label(hucre)
    ana_et = 1 + int(np.argmax(ndimage.sum(hucre, hucre_et, range(1, sayi + 1)))) if sayi else 0

    def kara_parcasi(et):
        m = np.repeat(np.repeat(hucre_et == et, 8, axis=0), 8, axis=1)
        sonuc = np.zeros_like(kara_m)
        sonuc[:min(BH, m.shape[0]), :min(BW, m.shape[1])] = m[:BH, :BW]
        return sonuc

    konumlar = []
    karalar = {}
    for yid, ad, (hx, hy), r in kaynak["hedefler"]:
        et = int(hucre_et[min(int(hy) // 8, hucre_et.shape[0] - 1), min(int(hx) // 8, hucre_et.shape[1] - 1)])
        et = et or ana_et
        karalar[yid] = et
        bu_kara = uygun & kara_parcasi(et)
        mesafe = np.hypot(xx - hx, yy - hy)
        for genis in (1.0, 1.6, 2.5, 5.0):
            rr = r * genis
            aday = bu_kara & (mesafe < rr)
            if aday.any():
                break
        puan = -mesafe / rr - egim_b * 0.4
        if yid == "koy":
            puan += 1.0 * ndimage.gaussian_filter(agac, 10) + 1.0 * np.exp(-nehir_mesafe / 10) + 0.8 * dag_yakin - 2.0 * (dag > 0.45)
        elif yid == "granax":
            puan += 1.5 * np.exp(-buyuk_mesafe / 10) + 0.5 * agirlik[OVA] - 2.0 * (dag > 0.3)
        elif yid == "koc":
            puan += 0.8 * (dag > 0.3) + 0.6 * np.exp(-nehir_mesafe / 15) - 0.6 * egim_b
        elif yid == "mavibulut":
            puan += 1.0 * agirlik[AYAZ] + 0.7 * np.exp(-kiyi_m / 25) - 1.0 * (dag > 0.45)
        puan = np.where(aday, puan, -1e9)
        by, bx = divmod(int(np.argmax(puan)), BW)
        konumlar.append({"id": yid, "ad": ad,
                         "x": round(float((bx + 0.5) / BW * WORLD_W), 3),
                         "y": round(float((1 - (by + 0.5) / BH) * WORLD_H), 3),
                         "iklim": int(biome[by, bx])})
    log("Yerleşimler: " + ", ".join(f"{k['id']}({k['x']:.1f},{k['y']:.1f}) iklim={k['iklim']}" for k in konumlar))
    ayri = [yid for yid, et in karalar.items() if et != karalar.get("koy", et)]
    if ayri:
        log("UYARI: köyden yürüyerek gidilemeyen yerleşimler (başka karada): " + ", ".join(ayri))

    # --- Geçitler ve köprüler. Elle boyananlar en son yeniden uygulanır: otomatik işaretlerin önüne geçer.
    gecit_ve_kopru(biome, h, konumlar, WORLD_W, WORLD_H, log)
    biome = np.where(duz >= 0, duz, biome).astype(np.uint8)
    patikalar = patika_listesi(biome, h, konumlar, WORLD_W, WORLD_H, tohum)  # geçit hücreleri patikaya göre
    biome = np.where(duz >= 0, duz, biome).astype(np.uint8)
    yurunebilirlik_denetle(biome, konumlar, WORLD_W, WORLD_H, log)
    kopruler = kopru_listesi(biome, nehir_a > 0.35, WORLD_W, WORLD_H)
    maske_rgb = palet[biome]


    yyf, xxf = np.mgrid[0:H, 0:W].astype(np.float32)
    pxf, pyf = xxf / H, yyf / H
    dag_t = buyut(dag)
    h_t = buyut(np.maximum(h, 0.02), order=3)  # deniz kıyı seviyesinde: büyütmede kıyıda taşma olmasın
    h_t += g.fbm(pxf * 70, pyf * 70, 3, kanal=13) * (0.0008 + 0.004 * dag_t)
    h_t += g.sirt(pxf * 120, pyf * 120, 3, kanal=28) * 0.0012  # ince kabartı
    h_t = gecitleri_oy(h_t, patikalar, W / BW)  # geçitler dağların arasında yol gibi görünsün
    agac = patika_agac_temizle(agac, patikalar)
    log("Tam çözünürlük yükseklik hazır")

    # --- Işık ve gölge (kuzeybatıdan); deniz kenarı yamaç sayılmasın
    gy3, gx3 = np.gradient(np.maximum(h_t, 0.02))
    z = 800.0
    nx, ny = -gx3 * z, -gy3 * z
    nn = np.sqrt(nx * nx + ny * ny + 1.0)
    yuks = np.radians(40)
    lx = ly = -np.cos(yuks) / np.sqrt(2)
    lz = np.sin(yuks)
    isik = np.clip((nx * lx + ny * ly + lz) / nn, 0, 1) / lz
    egim = np.sqrt(gx3 * gx3 + gy3 * gy3) * z
    del gx3, gy3, nx, ny, nn
    h_k = np.maximum(h_t, 0.02)
    ao = 1 - np.clip((ndimage.gaussian_filter(h_k, 12) - h_k) * 5, 0, 0.3)
    del h_k
    log("Gölgelendirme hazır")

    # --- Görsel iklim geçişleri. Oyun maskesi ve ağaçlar keskin ağırlıklardan gelir; görüntüde ise
    # iklimler ~1 birimlik bir kuşakta birbirine karışır. Gürültü kuşağı lekeli yapar (düz bulanıklık değil).
    gorsel = np.stack([ndimage.gaussian_filter(a, GECIS_PIKSEL, mode="nearest") for a in agirlik])
    for k in range(5):
        gorsel[k] *= np.exp(GECIS_LEKE * g.fbm(px * 14 + k * 2.3, py * 14 + k * 4.1, 4, kanal=60 + k))
    gorsel /= gorsel.sum(axis=0, keepdims=True) + 1e-6

    # --- Zemin renkleri (temel çözünürlükte, sonra büyüt)
    n1 = g.fbm(px * 9, py * 9, 4, kanal=15) * 0.5 + 0.5
    n2 = g.fbm(px * 24, py * 24, 3, kanal=16) * 0.5 + 0.5
    n3 = g.fbm(px * 5, py * 5, 3, kanal=24) * 0.5 + 0.5
    ova_r = lerp(lerp(renk(104, 114, 60), renk(140, 136, 84), n1), renk(86, 104, 50), smooth(0.4, 0.8, n3) * 0.7)
    orman_r = lerp(renk(82, 102, 48), renk(100, 116, 58), n2)  # yağışlı çayır; orman görüntüsünü ağaçlar verir
    col_r = lerp(lerp(renk(176, 142, 92), renk(214, 186, 132), n1), renk(158, 120, 84), smooth(0.5, 0.85, n3) * 0.6)
    tundra_r = lerp(renk(118, 120, 106), renk(150, 148, 132), n2)
    kar_yama = smooth(0.35, 0.75, n3 + 0.25 * (n2 - 0.5))
    ayaz_r = lerp(tundra_r, renk(206, 210, 214), kar_yama)
    kaya_r = lerp(renk(108, 100, 88), renk(142, 134, 120), n2)
    zemin = (gorsel[OVA] * ova_r + gorsel[ORMAN] * orman_r + gorsel[COL] * col_r
             + gorsel[AYAZ] * ayaz_r + gorsel[DAG] * kaya_r)
    # Ağaç sınırının üstü: çayır ve taşlık; yüksekliğe göre, leke halinde değil
    alp_r = lerp(renk(112, 108, 86), renk(138, 130, 108), n2)
    zemin = lerp(zemin, alp_r, smooth(agac_siniri, kar0, h + 0.15 * kar0 * (n1 - 0.5)) * 0.85)
    zemin = lerp(zemin, kaya_r, np.clip(dag * 0.2, 0, 1))
    zemin_t = np.stack([buyut(k) for k in zemin])
    # Vadiler ve dere boyları daha yeşil (çölde vaha şeridi)
    vadi = smooth(0.25, 0.85, np.log1p(ndimage.gaussian_filter(birikim, 1.2)) / np.log1p(nehir_esik))
    vadi = ndimage.zoom(vadi, W / vadi.shape[1], order=1)
    zemin_t = lerp(zemin_t, renk(62, 86, 40), vadi * 0.4)
    del vadi
    del zemin, ova_r, orman_r, col_r, ayaz_r, kaya_r, tundra_r
    log("Zemin renkleri hazır")

    ayaz_t = buyut(gorsel[AYAZ])
    col_t = buyut(gorsel[COL])
    del gorsel
    # çöl kumulları
    kum = np.sin((xxf * 0.8 + yyf * 0.3 + g.fbm(pxf * 6, pyf * 6, 3, kanal=18) * 70) * 0.22)
    zemin_t *= 1 + 0.035 * kum * col_t
    # ince doku
    zemin_t *= 1 + 0.045 * g.fbm(pxf * 320, pyf * 320, 2, kanal=19)
    # dik yamaçta kaya
    zemin_t = lerp(zemin_t, renk(116, 108, 96),
                   np.clip((egim - 1.0) * 0.35, 0, 0.7) * smooth(0.5 * agac_siniri, agac_siniri, h_t))
    # kar: yalnız yüksek zirveler (ayazda daha aşağıdan)
    kar_cizgisi = kar0 * (1 - 0.35 * ayaz_t - 0.08 * (1 - yyf / H) + 0.6 * col_t)  # çölde kar yok denecek kadar az
    kar = smooth(kar_cizgisi, kar_cizgisi + 0.18 * kar0, h_t + 0.06 * kar0 * g.fbm(pxf * 30, pyf * 30, 3, kanal=20))
    zemin_t = lerp(zemin_t, renk(226, 229, 233), np.clip(kar * (1.1 - 0.4 * np.clip(egim - 2.5, 0, 1)), 0, 1))
    del kum, kar
    # kumsal
    zemin_t = lerp(zemin_t, renk(170, 160, 124), np.clip(1 - c_t * 70, 0, 1) * kara_a * 0.45)

    isik_arazi = (0.54 + 0.52 * isik) * ao
    kara_rgb = zemin_t * isik_arazi
    del zemin_t, isik, ao
    log("Kara rengi hazır")
    igne_t = np.clip(ayaz_t * 1.2 + smooth(0.6 * agac_siniri, agac_siniri, h_t), 0, 1)
    # Uzun çam: ayazda ve ağaç sınırına yakın yamaçlarda sık, başka yerde arada bir, çölde yok
    cam_t = (0.1 + 0.35 * igne_t) * (1 - col_t)
    kara_rgb = agaclari_ciz(kara_rgb, buyut(agac), igne_t, cam_t, isik_arazi, tohum)
    del igne_t, cam_t, col_t, isik_arazi, ayaz_t
    log("Ağaçlar çizildi")

    # --- Su
    deniz_mesafe = ndimage.distance_transform_edt(~kara).astype(np.float32)
    dm_t = buyut(deniz_mesafe)
    derin = smooth(0, 70, dm_t + 8 * g.fbm(pxf * 6, pyf * 6, 4, kanal=21))
    sig, orta, der = renk(40, 66, 80), renk(26, 44, 62), renk(18, 30, 47)
    su_rgb = np.where(derin < 0.3, lerp(sig, orta, derin / 0.3), lerp(orta, der, (derin - 0.3) / 0.7))
    su_rgb *= 0.96 + 0.08 * (g.fbm(pxf * 30, pyf * 30, 2, kanal=25) * 0.5 + 0.5)
    del dm_t, derin

    rgb = lerp(su_rgb, kara_rgb, kara_a)
    del su_rgb, kara_rgb
    rgb = lerp(rgb, renk(30, 52, 70), gol_a)
    rgb = lerp(rgb, renk(32, 58, 80), nehir_a * 0.95)
    rgb8 = (np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8).transpose(1, 2, 0)
    del rgb
    log("Görünüm hazır")
    patikalari_ciz(rgb8, patikalar, W / BW)
    log(f"Patikalar çizildi: {len(patikalar)}")

    # --- Yaz
    map_dir = os.path.join(cikti_kok, "Assets", "_Fargolar", "Map")
    docs_dir = os.path.join(cikti_kok, "Docs")
    os.makedirs(map_dir, exist_ok=True)
    os.makedirs(docs_dir, exist_ok=True)
    png_yaz(os.path.join(map_dir, "HaritaGorunumu.png"), rgb8)
    png_yaz(os.path.join(map_dir, "IklimMaskesi.png"), maske_rgb)
    png_yaz(os.path.join(map_dir, SON_MASKE), maske_rgb)  # sonraki üretimde elle değişiklikleri bulmak için
    bilgi = {
        "kaynak": kaynak["ad"],
        "seed": tohum,
        "worldWidth": WORLD_W,
        "worldHeight": WORLD_H,
        "viewPixelsPerUnit": W / WORLD_W,
        "maskPixelsPerUnit": BW / WORLD_W,
        "pathCellPixels": HUCRE,
        "settlements": [{"id": k["id"], "x": k["x"], "y": k["y"]} for k in konumlar],
        "bridges": kopruler,
        "trails": patikalar_dunyada(patikalar, BW, BH, WORLD_W, WORLD_H),
    }
    with open(os.path.join(map_dir, "HaritaBilgisi.json"), "w", encoding="utf-8") as f:
        json.dump(bilgi, f, ensure_ascii=False, indent=2)

    onizleme = rgb8.reshape(H // 4, 4, W // 4, 4, 3).mean(axis=(1, 3)).astype(np.uint8)
    yy2, xx2 = np.ogrid[: onizleme.shape[0], : onizleme.shape[1]]
    for k in konumlar:
        cx = k["x"] / WORLD_W * onizleme.shape[1]
        cy = (1 - k["y"] / WORLD_H) * onizleme.shape[0]
        d = np.hypot(xx2 - cx, yy2 - cy)
        onizleme[d < 6] = (250, 240, 220)
        onizleme[d < 4] = (190, 40, 30) if k["id"] == "koy" else (40, 36, 32)
    png_yaz(os.path.join(docs_dir, "HaritaOnizleme.png"), onizleme)
    log("Dosyalar yazıldı")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    ap = argparse.ArgumentParser(description="Fargolar gerçekçi harita üretici")
    ap.add_argument("--tohum", type=int, default=7)
    ap.add_argument("--cikti", default=KOK, help="Çıktı kök klasörü (varsayılan: proje kökü)")
    ap.add_argument("--azgaar", help="Azgaar'dan yükseklik katmanı açıkken alınmış SVG")
    ap.add_argument("--yerlesim", action="append", default=[], metavar="ID=X,Y[,R]",
                    help="Azgaar haritasında yerleşimin aranacağı yer, harita oranı (sol üst 0,0). "
                         "Örnek: --yerlesim granax=0.45,0.7  Kimlikler: " + ", ".join(AZGAAR_HEDEF))
    a = ap.parse_args()
    yer_ayar = {}
    for y in a.yerlesim:
        m = re.fullmatch(r"(\w+)=([\d.]+),([\d.]+)(?:,([\d.]+))?", y.strip())
        if not m or m.group(1) not in AZGAAR_HEDEF:
            ap.error(f"--yerlesim anlaşılmadı: {y}")
        yid = m.group(1)
        yer_ayar[yid] = (float(m.group(2)), float(m.group(3)),
                         float(m.group(4)) if m.group(4) else AZGAAR_HEDEF[yid][2])
    if yer_ayar and not a.azgaar:
        ap.error("--yerlesim yalnız --azgaar ile kullanılır")
    uret(a.tohum, a.cikti, a.azgaar, yer_ayar)
