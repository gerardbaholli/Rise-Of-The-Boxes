using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>Curves, angles and colours shared by the presentation code.</summary>
    public static class MonolithMath
    {
        /// <summary>Distance of the blocks from the axis of the tower, the same as GridSystem.</summary>
        public const float WallRadius = 4f;

        /// <summary>Height at which the current ball waits in front of the crown.</summary>
        public const float CrownRest = 13.92f;

        /// <summary>Height of the dial, where the pointer turns.</summary>
        public const float CrownTop = 13.36f;

        /// <summary>Longest step of the visual simulation: after a hitch the picture slows down instead of jumping.</summary>
        private const float LongestStep = 0.05f;

        public static float DeltaTime => Mathf.Min(LongestStep, Time.deltaTime);

        /// <summary>The same, also while the game is paused: for wind, water and pages.</summary>
        public static float UnscaledDeltaTime => Mathf.Min(LongestStep, Time.unscaledDeltaTime);

        /// <summary>Exponential approach, independent of the frame rate. tau = seconds to cover about two thirds of the way.</summary>
        public static float Damp(float value, float target, float tau, float deltaTime)
        {
            return target + (value - target) * Mathf.Exp(-deltaTime / tau);
        }

        /// <summary>Exponential approach along the shortest way round, in degrees.</summary>
        public static float DampAngle(float value, float target, float tau, float deltaTime)
        {
            return Damp(value, value + Mathf.DeltaAngle(value, target), tau, deltaTime);
        }

        public static float OutCubic(float t)
        {
            float rest = 1f - Mathf.Clamp01(t);
            return 1f - rest * rest * rest;
        }

        public static float InOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Unit vector on the ground plane, from the axis of the tower outwards.</summary>
        public static Vector3 Outwards(float azimuthDegrees)
        {
            float azimuth = azimuthDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(azimuth), 0f, Mathf.Sin(azimuth));
        }

        public static float AzimuthOf(Vector3 position)
        {
            return Mathf.Atan2(position.z, position.x) * Mathf.Rad2Deg;
        }

        /// <summary>sRGB bytes to a linear colour, ready for a shader.</summary>
        public static Color Linear(byte red, byte green, byte blue)
        {
            return ((Color)new Color32(red, green, blue, 255)).linear;
        }

        /// <summary>Multiplies the light of a linear colour and leaves its opacity alone.</summary>
        public static Color Scale(Color colour, float gain)
        {
            return new Color(colour.r * gain, colour.g * gain, colour.b * gain, colour.a);
        }

        /// <summary>
        /// Places a block or a ball on its visual child: squash is anchored to the bottom of the cell and keeps the volume.
        /// </summary>
        public static Vector3 SquashScale(float size, float squash)
        {
            float height = 1f + squash;
            float side = size / Mathf.Sqrt(Mathf.Max(height, 0.05f));
            return new Vector3(side, size * height, side);
        }
    }
}
