using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    public enum SettlementType
    {
        Village,
        City,
        Castle,
    }

    /// <summary>A city, castle or village on the map. Visits happen through a menu.</summary>
    public class Settlement : MonoBehaviour
    {
        static readonly List<Settlement> all = new List<Settlement>();
        public static IReadOnlyList<Settlement> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        [SerializeField] string displayName = "Yerleşim";
        [SerializeField] SettlementType type = SettlementType.Village;
        [SerializeField] string faction = "Belirlenmedi";
        [SerializeField, TextArea(2, 4)] string description = "";
        [Tooltip("Radius that catches clicks (world units). 0 = computed from the icon's visible size.")]
        [SerializeField] float clickRadiusOverride;
        [Tooltip("Image at the top of the visit window. If missing, the window opens without an image.")]
        [SerializeField] Texture2D visitImage;
        [Tooltip("Which part of the image to show if it does not fit the window: 0 bottom, 0.5 middle, 1 top.")]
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
            SettlementType.Village => "Köy",
            SettlementType.City => "Şehir",
            _ => "Kale",
        };

        /// <summary>Click radius (world units): half the icon's visible size unless set by hand.</summary>
        public float ClickRadius { get; private set; }

        void Awake() => ClickRadius = clickRadiusOverride > 0f ? clickRadiusOverride : VisibleRadius();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>
        /// Half the size of the icon's opaque part. The sprite mesh (Tight mesh) wraps only the visible pixels,
        /// so empty space in the image rectangle is not counted. Width and height are averaged.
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

        /// <summary>Returns the settlement nearest to the given point; null if none is close enough.</summary>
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
