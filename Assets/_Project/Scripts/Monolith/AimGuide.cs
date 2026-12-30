using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// What the player sees before letting go: a ring where the ball will land, a closed frame when it will break the block,
    /// four open corners when it will become one. The shape carries the meaning, the colour only repeats it.
    /// </summary>
    [DefaultExecutionOrder(56)]
    [DisallowMultipleComponent]
    public sealed class AimGuide : MonoBehaviour
    {
        private const float FrameRadius = 4.53f;
        private const float TwinThickness = 0.1f;
        private const float TwinOpacity = 1f;
        private const float TwinDepth = 0.004f;

        private static readonly Color Ivory = MonolithMath.Linear(0xFF, 0xF4, 0xDC);
        private static readonly Color Ink = MonolithMath.Linear(0x2B, 0x2A, 0x28);
        private static readonly Color Coral = MonolithMath.Linear(0xF0, 0x60, 0x4A);
        private static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");

        private void LateUpdate()
        {
            MonolithDirector director = MonolithDirector.Active;
            MarkBatch batch = MarkBatch.Active;

            if (director == null || batch == null || !director.IsPlaying || director.AimStrength <= 0f)
                return;

            float azimuth = director.AimColumn * 360f / director.Board.Width;
            float height = director.Board.HeightOf(director.AimColumn) - director.Lift;

            // Without the colour of the ball the outcome is unknown: only the landing place is shown.
            if (director.AimOutcome == DropOutcome.Floor || director.AimColour == null)
            {
                DrawRing(batch, azimuth, Mathf.Max(0f, height) + 0.02f, MonolithMath.Scale(Ivory, 1.1f), 0.9f);
                return;
            }

            if (director.AimOutcome == DropOutcome.Match)
            {
                DrawFrame(batch, azimuth, height - 0.5f, 0.64f + 0.02f * director.AimPulse, MarkShape.ClosedFrame, 0.045f, MonolithMath.Scale(Ivory, 1.35f));
                DrawRing(batch, azimuth, height + 0.02f, MonolithMath.Scale(Ivory, 1.2f), 0.8f);
                return;
            }

            Color colour = director.AimOutcome == DropOutcome.Over ? Coral : Color.Lerp(EnamelOf(director.AimColour), Ivory, 0.25f);
            colour = MonolithMath.Scale(colour, 1.12f);
            DrawFrame(batch, azimuth, height + 0.5f, 0.6f, MarkShape.OpenCorners, 0.06f, colour);
            DrawRing(batch, azimuth, height + 0.02f, colour, 0.9f);
        }

        /// <summary>Linear colour of the enamel of a block or of a ball.</summary>
        public static Color EnamelOf(Material material)
        {
            return material != null && material.HasProperty(BaseColourId) ? material.GetColor(BaseColourId).linear : Ivory;
        }

        private static void DrawFrame(MarkBatch batch, float azimuth, float height, float size, MarkShape shape, float thickness, Color colour)
        {
            DrawWithTwin(batch, azimuth, FrameRadius, height, true, size, shape, thickness, colour, 1f);
        }

        private static void DrawRing(MarkBatch batch, float azimuth, float height, Color colour, float opacity)
        {
            DrawWithTwin(batch, azimuth, MonolithMath.WallRadius, height, false, 0.5f, MarkShape.Ring, 0.05f, colour, opacity);
        }

        /// <summary>A dark twin lies under every mark, so it reads on ivory stone and on any enamel.</summary>
        private static void DrawWithTwin(MarkBatch batch, float azimuth, float radius, float height, bool isUpright, float size,
            MarkShape shape, float thickness, Color colour, float opacity)
        {
            Vector3 outwards = MonolithMath.Outwards(azimuth);

            Mark mark = new Mark
            {
                Centre = outwards * (radius - TwinDepth) + Vector3.up * height,
                Azimuth = azimuth,
                IsUpright = isUpright,
                Size = size,
                Shape = shape,
                Parameter = thickness + TwinThickness,
                Colour = Ink,
                Opacity = TwinOpacity * opacity
            };
            batch.Add(mark);

            mark.Centre = outwards * radius + Vector3.up * (isUpright ? height : height + TwinDepth);
            mark.Parameter = thickness;
            mark.Colour = colour;
            mark.Opacity = opacity;
            batch.Add(mark);
        }
    }
}
