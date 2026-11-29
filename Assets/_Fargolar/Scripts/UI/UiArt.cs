using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Arayüz resimleri: Resources/Arayuz (Tools/ArayuzResimleri/arayuz_resmi.py yazar, içe aktarma ayarlarını
    /// Editor/ArayuzResmiAyari.cs koyar). Arayüz koddan kurulduğu için resimler sahneye bağlanmaz, buradan yüklenir.
    /// Resim yoksa null döner; pencere o zaman düz renkli yer tutucuyla çizilir.
    /// </summary>
    public static class UiArt
    {
        public static Sprite Paper => Get("parsomen_kagit");
        public static Sprite Roll => Get("parsomen_rulo");
        public static Sprite Seal => Get("muhur");
        public static Sprite Button => Get("buton_ahsap");

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Sprite Get(string name)
        {
            if (!cache.TryGetValue(name, out var sprite))
            {
                sprite = Resources.Load<Sprite>("Arayuz/" + name);
                cache[name] = sprite;
            }
            return sprite;
        }
    }
}
