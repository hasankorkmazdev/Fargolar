using System;
using UnityEngine;

namespace Fargolar
{
    /// <summary>Oyuncuya gösterilen olay mesajları (av sonucu, varış, uyarılar).</summary>
    public static class MessageLog
    {
        public static event Action<string> Posted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Posted = null;

        public static void Post(string message)
        {
            Debug.Log("[Fargolar] " + message);
            Posted?.Invoke(message);
        }
    }
}
