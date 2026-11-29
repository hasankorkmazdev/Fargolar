"""Arayüz resimlerini (parşömen, rulo, mühür, buton) oyuna hazırlar.

Kaynak: Tools/ArayuzResimleri/kaynak/<ad>.* (yapay zekâ çıktısı, olduğu gibi; adlar Docs/ArayuzResimleri.md'de).
Çıktı:  Assets/_Fargolar/Resources/Arayuz/<ad>.png

Düz magenta arka plan silinir (yerlesim_resmi.py ile aynı yöntem), resim nesnenin sınırlarından kırpılır ve
gerekirse küçültülür. 9-slice kenar payları Unity'de içe aktarılırken konur (Editor/ArayuzResmiAyari.cs).

Kullanım: python Tools/ArayuzResimleri/arayuz_resmi.py   (Pillow, numpy, scipy gerekir: pip install pillow)
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

KOK = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(KOK, "Tools", "YerlesimResimleri"))
from yerlesim_resmi import anahtarla, kirp, kucult  # noqa: E402

KAYNAK = os.path.join(KOK, "Tools", "ArayuzResimleri", "kaynak")
CIKTI = os.path.join(KOK, "Assets", "_Fargolar", "Resources", "Arayuz")

# Uzun kenar en çok bu kadar piksel: ekranda en büyük görüneceği boydan biraz fazlası.
BOYUT = {
    "parsomen_kagit": 1024,
    "parsomen_rulo": 1024,
    "buton_ahsap": 512,
    "muhur": 256,
}
UZANTILAR = (".png", ".webp", ".jpg", ".jpeg")


def hazirla(yol, uzun_kenar):
    F, a = anahtarla(yol)
    # Yalnız nesnenin kendisi ve kenarındaki birkaç piksel kalsın: arka plandaki hafif gölge ya da
    # renk dalgalanması kırpma kutusunu büyütmesin (9-slice payları nesneye göre hesaplanıyor).
    govde = ndimage.binary_dilation(a > 0.5, iterations=3)
    a = np.where(govde, a, 0)
    rgba = kirp(F, a, os.path.basename(yol), kare=False)
    if max(rgba.shape[:2]) <= uzun_kenar:
        return Image.fromarray(rgba, "RGBA")
    return kucult(rgba, uzun_kenar)


def main():
    if not os.path.isdir(KAYNAK):
        sys.exit(f"Kaynak klasörü yok: {KAYNAK}")
    os.makedirs(CIKTI, exist_ok=True)
    sayi = 0
    for dosya in sorted(os.listdir(KAYNAK)):
        ad, uzanti = os.path.splitext(dosya)
        if uzanti.lower() not in UZANTILAR:
            continue
        if ad not in BOYUT:
            print(f"Atlandı (bilinmeyen ad): {dosya}. Bilinen adlar: {', '.join(BOYUT)}")
            continue
        hedef = os.path.join(CIKTI, ad + ".png")
        resim = hazirla(os.path.join(KAYNAK, dosya), BOYUT[ad])
        resim.save(hedef)
        print(f"{dosya} -> {os.path.relpath(hedef, KOK)} ({resim.width}x{resim.height})")
        sayi += 1
    print(f"{sayi} resim hazırlandı. Unity'ye geçince kendiliğinden içe aktarılır.")


if __name__ == "__main__":
    main()
