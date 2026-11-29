using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// Boyama aracında bir katmanın düzenlenen kopyası. ScriptableObject olması Unity'nin Undo sistemini
    /// (Ctrl+Z / Ctrl+Y) kullanabilmek için: her fırça darbesinden önce bu nesnenin durumu kaydedilir.
    /// Diske yazılmaz; kaydedince PNG'ye dönüşür.
    /// </summary>
    public class KaynakKatmanVerisi : ScriptableObject
    {
        public ResourceType type;
        public int width;
        public int height;
        public byte[] values;
        public bool dirty;
    }
}
