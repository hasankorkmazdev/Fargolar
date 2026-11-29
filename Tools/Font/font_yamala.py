"""Almendra SC'ye eksik Türkçe harfleri ekler (Ğ ğ Ş ş İ, noktalı küçük i) ve kelime boşluğunu genişletir.

Almendra SC yalnız temel Latin harflerini içeriyor. Harfler fontun kendi harflerinden ve işaretlerinden
bileşik glif olarak kurulur; kırma işareti (˘) aynı tasarımcının Almendra fontundan alınır. İşaretlerin
yeri, tasarımcının Ç'de ve Almendra'daki Ğ, Ş, İ'de kullandığı konumlardan hesaplandı.

OFL lisansı değiştirilmiş fontun "Almendra" adını taşımasını yasaklar; bu yüzden ad "Fargolar SC" olur.

Kaynak: Tools/Font/kaynak/ (Google Fonts, OFL)   Çıktı: Assets/_Fargolar/Fonts/FargolarSC-Regular.ttf
Kullanım: python Tools/Font/font_yamala.py   (fonttools gerekir: pip install fonttools)
"""
import copy
import os
import shutil

from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

KOK = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
KAYNAK = os.path.join(KOK, "Tools", "Font", "kaynak")
CIKTI_KLASOR = os.path.join(KOK, "Assets", "_Fargolar", "Fonts")
CIKTI = os.path.join(CIKTI_KLASOR, "FargolarSC-Regular.ttf")

# ad, unicode, [(bileşen, dx, dy), ...]  (font birimi, 1000 = 1 em)
YENI = [
    ("gbreve", 0x011F, [("g", 0, 0), ("breve", 4, 48)]),          # küçük büyük g + kırma
    ("Gbreve", 0x011E, [("G", 0, 0), ("breve", 53, 171)]),        # Almendra Ğ'deki yer
    ("scedilla", 0x015F, [("s", 0, 0), ("cedilla", 103, 0)]),     # SC ç'deki çengel yeri
    ("Scedilla", 0x015E, [("S", 0, 0), ("cedilla", 121, 0)]),     # Almendra Ş'deki yer
    ("Idotaccent", 0x0130, [("I", 0, 0), ("dotaccentcmb.cap", 119, 0)]),  # Almendra İ'deki yer
]
# Small caps'te i noktasız çiziliyor; Türkçede i'nin büyüğü İ olduğu için noktalı olmalı.
NOKTALI_I = [("dotlessi", 0, 0), ("dotaccentcmb", 108, 0)]
# Boşluk 180 birimdi; K, H, B gibi sola kuyruk salan büyük harflerden önce kelimeler birleşiyordu.
BOSLUK = 300


def bilesik(font, parcalar):
    pen = TTGlyphPen(font.getGlyphSet())
    for ad, dx, dy in parcalar:
        pen.addComponent(ad, (1, 0, 0, 1, dx, dy))
    return pen.glyph()


def main():
    sc = TTFont(os.path.join(KAYNAK, "AlmendraSC-Regular.ttf"))
    rg = TTFont(os.path.join(KAYNAK, "Almendra-Regular.ttf"))
    glyf, hmtx = sc["glyf"], sc["hmtx"]
    for ad in sc.getGlyphOrder():
        glyf[ad]  # hepsini aç

    sira = sc.getGlyphOrder() + ["breve"] + [ad for ad, _, _ in YENI]
    sc.setGlyphOrder(sira)
    glyf.setGlyphOrder(sira)

    glyf["breve"] = copy.deepcopy(rg["glyf"]["breve"])
    hmtx["breve"] = rg["hmtx"]["breve"]

    def koy(ad, parcalar, genislik):
        g = bilesik(sc, parcalar)
        glyf[ad] = g
        g.recalcBounds(glyf)
        hmtx[ad] = (genislik, g.xMin)

    for ad, kod, parcalar in YENI:
        koy(ad, parcalar, hmtx[parcalar[0][0]][0])
    koy("i", NOKTALI_I, hmtx["i"][0])
    cmap = sc.getBestCmap()
    for kod in (0x20, 0xA0):
        if kod in cmap:
            hmtx[cmap[kod]] = (BOSLUK, 0)

    for tablo in sc["cmap"].tables:
        if tablo.isUnicode():
            for ad, kod, _ in YENI:
                tablo.cmap[kod] = ad
            tablo.cmap[0x02D8] = "breve"

    # Ad: OFL gereği "Almendra" geçmez
    for kayit in sc["name"].names:
        if kayit.nameID in (1, 3, 4, 6, 16, 17):
            metin = kayit.toUnicode().replace("Almendra SC", "Fargolar SC").replace("AlmendraSC", "FargolarSC")
            kayit.string = metin
        elif kayit.nameID == 5:
            kayit.string = kayit.toUnicode() + "; Turkish letters added for Fargolar"
    os2 = sc["OS/2"]
    os2.recalcUnicodeRanges(sc)
    kodlar = [k for t in sc["cmap"].tables if t.isUnicode() for k in t.cmap]
    os2.usFirstCharIndex, os2.usLastCharIndex = min(kodlar), min(max(kodlar), 0xFFFF)
    if "DSIG" in sc:
        del sc["DSIG"]  # imza değişiklikten sonra geçersiz

    os.makedirs(CIKTI_KLASOR, exist_ok=True)
    sc.save(CIKTI)
    shutil.copyfile(os.path.join(KAYNAK, "OFL.txt"), os.path.join(CIKTI_KLASOR, "OFL.txt"))
    print("Yazıldı:", os.path.relpath(CIKTI, KOK))


if __name__ == "__main__":
    main()
