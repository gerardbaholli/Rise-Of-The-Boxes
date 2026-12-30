using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>What has to open when the scene is loaded again. Every new game is a fresh scene, so nothing is left over from the last one.</summary>
    internal static class ScreenSession
    {
        public static ScreenId Opening { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Opening = ScreenId.Menu;
    }
}
