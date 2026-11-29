"""Yerleşim ve köprü resimlerini oyuna hazırlar.

Kaynak: Tools/YerlesimResimleri/kaynak/<ad>_simge.*, <ad>_ziyaret.* ve kopru*.* (yapay zekâ çıktısı, olduğu gibi).
Çıktı:  Assets/_Fargolar/Sprites/Yerlesim/ altında aynı adla .png

- Simge: düz magenta arka plan silinir (kenardaki karışık pikseller ayrıştırılır, pembe taşma temizlenir),
  dış kenar yumuşatılır ki haritaya otursun, kareye kırpılıp 512x512 yazılır.
- Köprü: arka plan aynı yolla silinir; kenar yumuşatılmaz, köprünün sınırlarından kırpılır (uzun kenar 512).
- Ziyaret: olduğu gibi PNG'ye çevrilir.

Kullanım: python Tools/YerlesimResimleri/yerlesim_resmi.py   (Pillow, numpy, scipy gerekir: pip install pillow)
"""
import os
import re
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

KOK = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
KAYNAK = os.path.join(KOK, "Tools", "YerlesimResimleri", "kaynak")
CIKTI = os.path.join(KOK, "Assets", "_Fargolar", "Sprites", "Yerlesim")
SIMGE_BOYUT = 512
YUMUSAT = 0.06  # simgenin dış kenarının silinerek biteceği bant, resim boyunun oranı


def anahtarla(yol):
    """Magenta arka planı siler: C = a*F + (1-a)*M'den saydamlık (a) ve asıl renk (F) çözülür."""
    c = np.asarray(Image.open(yol).convert("RGB")).astype(np.float32)
    r, g, b = c[..., 0], c[..., 1], c[..., 2]
    kenar = np.concatenate([c[:8].reshape(-1, 3), c[-8:].reshape(-1, 3), c[:, :8].reshape(-1, 3), c[:, -8:].reshape(-1, 3)])
    M = np.median(kenar, axis=0)  # arka plan rengi (magenta)
    if not (M[0] > 180 and M[2] > 180 and M[1] < 70):
        raise ValueError(f"{os.path.basename(yol)}: kenarlar magenta değil ({M.astype(int)}).")

    k = np.minimum(r, b) - g
    k_bg = float(np.minimum(M[0], M[2]) - M[1])
    a = np.clip(1 - (k - 20) / (k_bg - 50), 0, 1)
    a[a < 0.03] = 0
    F = np.clip((c - (1 - a)[..., None] * M) / np.maximum(a, 1e-3)[..., None], 0, 255)
    fazla = np.maximum(np.minimum(F[..., 0], F[..., 2]) - F[..., 1], 0)  # pembe taşma
    F[..., 0] -= fazla
    F[..., 2] -= fazla
    return F, a


def kirp(F, a, ad, kare):
    ys, xs = np.where(a > 0.01)
    if len(xs) == 0:
        raise ValueError(f"{ad}: resimde arka plandan başka bir şey bulunamadı.")
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    w, h = x1 - x0, y1 - y0
    W, H = (max(w, h) + 8,) * 2 if kare else (w + 8, h + 8)
    out = np.zeros((H, W, 4), np.uint8)
    ox, oy = (W - w) // 2, (H - h) // 2
    out[oy:oy + h, ox:ox + w] = np.dstack([F, a * 255])[y0:y1, x0:x1].astype(np.uint8)
    return out


def kucult(rgba, uzun_kenar):
    h, w = rgba.shape[:2]
    s = uzun_kenar / max(w, h)
    boyut = (max(1, round(w * s)), max(1, round(h * s)))
    # Küçültürken saydam kenar kararmasın: önceden çarpılmış alfa ile küçült
    return Image.fromarray(rgba, "RGBA").convert("RGBa").resize(boyut, Image.LANCZOS).convert("RGBA")


def simge_hazirla(yol):
    F, a = anahtarla(yol)
    bant = YUMUSAT * max(a.shape)  # dış kenar yumuşak bitsin
    t = np.clip(ndimage.distance_transform_edt(a > 0.5) / bant, 0, 1)
    a = a * (t * t * (3 - 2 * t))
    return kucult(kirp(F, a, os.path.basename(yol), kare=True), SIMGE_BOYUT)


def nesne_hazirla(yol):
    F, a = anahtarla(yol)
    return kucult(kirp(F, a, os.path.basename(yol), kare=False), SIMGE_BOYUT)


def main():
    if not os.path.isdir(KAYNAK):
        sys.exit(f"Kaynak klasörü yok: {KAYNAK}")
    os.makedirs(CIKTI, exist_ok=True)
    sayi = 0
    for ad in sorted(os.listdir(KAYNAK)):
        m = re.fullmatch(r"(.+_(simge|ziyaret)|kopru(?:_\w+)?)\.(png|webp|jpe?g)", ad, re.I)
        if not m:
            continue
        kaynak = os.path.join(KAYNAK, ad)
        hedef = os.path.join(CIKTI, m.group(1) + ".png")
        if m.group(2) == "simge":
            simge_hazirla(kaynak).save(hedef)
        elif m.group(2) == "ziyaret":
            Image.open(kaynak).convert("RGB").save(hedef)
        else:
            nesne_hazirla(kaynak).save(hedef)
        print(f"{ad} -> {os.path.relpath(hedef, KOK)}")
        sayi += 1
    print(f"{sayi} resim hazırlandı. Unity'de: Fargolar > Her Şeyi Baştan Kur")


if __name__ == "__main__":
    main()
