using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Haritadaki köprü (Kurulum, harita üreticisinin yerleştirdiği köprülerden kurar). Resim nehre dik durur;
    /// yol bir köprü hücresinden geçerse birlik köprünün bir ucundan öbürüne, tam üstünden yürür.
    /// </summary>
    public class Bridge : MonoBehaviour
    {
        static readonly List<Bridge> all = new List<Bridge>();
        public static IReadOnlyList<Bridge> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        /// <summary>Köprünün uzunluğu (dünya birimi); resim 1 birim uzunlukta içe aktarılır, ölçek boyu verir.</summary>
        public float Length => transform.lossyScale.x;

        public Vector2 Center => transform.position;
        public Vector2 EndA => Center - (Vector2)transform.right * (Length * 0.5f);
        public Vector2 EndB => Center + (Vector2)transform.right * (Length * 0.5f);

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
    }
}
