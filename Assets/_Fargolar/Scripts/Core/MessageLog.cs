using System;
using UnityEngine;

namespace Fargolar
{
    /// <summary>Event messages shown to the player (hunt results, arrivals, warnings).</summary>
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
