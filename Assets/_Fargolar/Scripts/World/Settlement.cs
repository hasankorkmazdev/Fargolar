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
        [Tooltip("Tıklamayı yakalayan yarıçap (dünya birimi). 0 = simgenin görünen boyutundan hesaplanır.")]
        [SerializeField] float clickRadiusOverride;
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

        /// <summary>Tıklama yarıçapı (dünya birimi): elle verilmediyse simgenin görünen yarı boyu.</summary>
        public float ClickRadius { get; private set; }

        void Awake() => ClickRadius = clickRadiusOverride > 0f ? clickRadiusOverride : VisibleRadius();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>
        /// Simgenin saydam olmayan kısmının yarı boyu. Sprite ağı (Tight mesh) yalnız görünen pikselleri
        /// sarar; resim karesindeki boşluklar sayılmaz. Genişlik ve yüksekliğin ortalaması alınır.
        /// </summary>
        float VisibleRadius()
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (!sr || !sr.sprite) return 0.5f;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var v in sr.sprite.vertices)
            {
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }
            Vector2 scale = sr.transform.lossyScale;
            return ((max.x - min.x) * scale.x + (max.y - min.y) * scale.y) * 0.25f;
        }

        /// <summary>Verilen noktaya en yakın yerleşimi döndürür; yakında yoksa null.</summary>
        public static Settlement FindAt(Vector2 world, float extraRadius = 0f)
        {
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var s in all)
            {
                float d = Vector2.Distance(world, s.Position);
                if (d <= s.ClickRadius + extraRadius && d < bestDist)
                {
                    best = s;
                    bestDist = d;
                }
            }
            return best;
        }
    }
}
