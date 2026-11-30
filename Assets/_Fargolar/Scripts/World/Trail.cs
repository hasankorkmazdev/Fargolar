using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// The trail through a mountain pass. The map generator carves the pass into the terrain, draws the trail and
    /// writes its points to MapInfo.json; ProjectSetup builds it from there. If the path goes through a pass cell,
    /// the party walks along this trail.
    /// </summary>
    public class Trail : MonoBehaviour
    {
        static readonly List<Trail> all = new List<Trail>();
        public static IReadOnlyList<Trail> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        [SerializeField] Vector2[] points = new Vector2[0];

        /// <summary>Points of the trail (world units), from one end to the other.</summary>
        public Vector2[] Points => points;

        public void SetPoints(Vector2[] value) => points = value;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
    }
}
