using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Dağ geçidindeki patika. Harita üreticisi geçidi araziye oyup yolu çizer, noktalarını HaritaBilgisi.json'a
    /// yazar; Kurulum buradan kurar. Yol bir geçit hücresinden geçerse birlik bu patikanın üstünden yürür.
    /// </summary>
    public class Trail : MonoBehaviour
    {
        static readonly List<Trail> all = new List<Trail>();
        public static IReadOnlyList<Trail> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        [SerializeField] Vector2[] points = new Vector2[0];

        /// <summary>Patikanın noktaları (dünya birimi), bir uçtan öbürüne.</summary>
        public Vector2[] Points => points;

        public void SetPoints(Vector2[] value) => points = value;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);
    }
}
