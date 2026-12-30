using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Random numbers for effects only. UnityEngine.Random is shared with the rules: drawing from it here would change
    /// the colours that a given seed produces, and a game could not be repeated with the effects on and off.
    /// </summary>
    internal static class EffectRandom
    {
        private static uint state = 2463534242;

        /// <summary>Uniform between 0 and 1.</summary>
        public static float Value
        {
            get
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state >> 8) / 16777216f;
            }
        }

        public static Vector3 OnUnitSphere
        {
            get
            {
                float height = Value * 2f - 1f;
                float angle = Value * 2f * Mathf.PI;
                float radius = Mathf.Sqrt(Mathf.Max(0f, 1f - height * height));
                return new Vector3(radius * Mathf.Cos(angle), height, radius * Mathf.Sin(angle));
            }
        }
    }
}
