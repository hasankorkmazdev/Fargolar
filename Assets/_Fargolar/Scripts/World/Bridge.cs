using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// A bridge on the map; ProjectSetup builds one for each bridge the map generator placed. The image lies across
    /// the river; if the path goes through a bridge cell, the party walks right over the bridge from one end to the other.
    /// </summary>
    public class Bridge : MonoBehaviour
    {
        static readonly List<Bridge> all = new List<Bridge>();
        public static IReadOnlyList<Bridge> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        /// <summary>Length of the bridge (world units); the image is imported 1 unit long and the scale sets the length.</summary>
        public float Length => transform.lossyScale.x;

        public Vector2 Center => transform.position;
        public Vector2 EndA => Center - (Vector2)transform.right * (Length * 0.5f);
        public Vector2 EndB => Center + (Vector2)transform.right * (Length * 0.5f);

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
    }
}
