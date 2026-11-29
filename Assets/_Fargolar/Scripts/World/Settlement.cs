using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    public enum SettlementType
    {
        Koy,
        Sehir,
        Kale,
    }

    /// <summary>Haritadaki şehir, kale veya köy. Ziyaret menü üzerinden yapılır.</summary>
    public class Settlement : MonoBehaviour
    {
        static readonly List<Settlement> all = new List<Settlement>();
        public static IReadOnlyList<Settlement> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        [SerializeField] string displayName = "Yerleşim";
        [SerializeField] SettlementType type = SettlementType.Koy;
        [SerializeField] string faction = "Belirlenmedi";
        [SerializeField, TextArea(2, 4)] string description = "";
        [Tooltip("Tıklamayı yakalayan yarıçap (dünya birimi).")]
        [SerializeField] float clickRadius = 1.2f;
        [Tooltip("Ziyaret penceresinin üstündeki resim. Yoksa pencere resimsiz açılır.")]
        [SerializeField] Texture2D visitImage;
        [Tooltip("Resim pencereye sığmazsa hangi kısmı görünsün: 0 alt, 0.5 orta, 1 üst.")]
        [SerializeField, Range(0f, 1f)] float visitImageFocus = 0.5f;

        public string DisplayName => displayName;
        public SettlementType Type => type;
        public string Faction => faction;
        public string Description => description;
        public Texture2D VisitImage => visitImage;
        public float VisitImageFocus => visitImageFocus;
        public Vector2 Position => transform.position;

        public string TypeName => type switch
        {
            SettlementType.Koy => "Köy",
            SettlementType.Sehir => "Şehir",
            _ => "Kale",
        };

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>Verilen noktaya en yakın yerleşimi döndürür; yakında yoksa null.</summary>
        public static Settlement FindAt(Vector2 world, float extraRadius = 0f)
        {
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var s in all)
            {
                float d = Vector2.Distance(world, s.Position);
                if (d <= s.clickRadius + extraRadius && d < bestDist)
                {
                    best = s;
                    bestDist = d;
                }
            }
            return best;
        }
    }
}
