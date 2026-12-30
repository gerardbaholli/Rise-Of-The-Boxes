using UnityEngine;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// The numbers of the setting "valle", as they are in the approved prototype: colours, camera, sun and post-processing.
    /// COLOUR SPACES. Every colour here is sRGB, the value that a colour picker shows, and it is stored as it is:
    ///   - the palette keeps sRGB colours, because they are edited in the Inspector. MonolithDirector converts them to linear, and only
    ///     then multiplies them by their strength, before it sends them to the shaders: that is where the light is computed;
    ///   - material properties of type Color without [HDR] are sRGB too: Unity converts them when it uploads them to the GPU
    ///     (the project works in linear space), so the shader reads linear values without any conversion of its own;
    ///   - the colour of a Light and those of uGUI follow the same rule.
    /// Strengths, exposure and all the other numbers are linear multipliers and are never converted.
    /// </summary>
    internal static class MonolithLook
    {
        public readonly struct Enamel
        {
            public readonly string Name;
            public readonly int Glyph;
            public readonly Color Colour;

            public Enamel(string name, int glyph, int rgb)
            {
                Name = name;
                Glyph = glyph;
                Colour = Srgb(rgb);
            }
        }

        /// <summary>Colour and symbol always go together: 1 circle, 2 triangle, 3 rhombus, 4 cross, 5 star, 6 hexagon.</summary>
        public static readonly Enamel[] Enamels =
        {
            new Enamel("Giallo", 1, 0xF9D45B),
            new Enamel("Arancione", 2, 0xDA7F20),
            new Enamel("Verde", 3, 0x177239),
            new Enamel("Azzurro", 4, 0x5DB0FA),
            new Enamel("Viola", 5, 0x7E6CB7),
            new Enamel("Magenta", 6, 0xAF4B74)
        };

        /// <summary>The game starts with three colours, as today.</summary>
        public const int ColoursInPlay = 3;

        /// <summary>Stone under the enamel: dormant blocks, and every block when the tower turns to stone.</summary>
        public static readonly Color BlockStone = Srgb(0xCFC9B8);

        /// <summary>Text and signs of the HUD: a very dark green, softer than black on the mist.</summary>
        public static readonly Color Ink = Srgb(0x22302F);

        // Camera: orthographic, 25 degrees down. The azimuth is the direction from the tower to the camera. The prototype says +36:
        // Unity's z axis is mirrored, so here it is -36 and the picture on screen is the same.
        public const float ViewAzimuth = -36f;
        public const float ViewPitch = 25f;
        public const float ViewDistance = 30f;
        public const float ViewSize = 11f;
        public const float NearPlane = 0.3f;

        // The farthest vertex of the mountains is 69.2 units away from the camera, whatever the azimuth. A short range also gives sharper
        // shadows: URP spreads its shadow map over the smaller one between this and the shadow distance of the quality level.
        public const float FarPlane = 75f;

        // The middle of the picture is this high on the tower, along the camera's own up vector.
        public const float ViewCentre = 4.17f;

        // Post-processing. Bloom: the prototype has one gaussian of 19 pixels at 1080p. Three steps with a full spread are the closest URP
        // can do; more steps give a sharp core and a wide veil. The threshold is 1.02 in linear light, and URP wants it encoded.
        public const float BloomThreshold = 1.009f;
        public const float BloomScatter = 1f;
        public const int BloomIterations = 3;

        // Vignette: URP darkens with another formula. These intensities, with "rounded" and a smoothness of 0.2, are the closest to the
        // darkening of the prototype at rest (0.08) and in a critical situation (0.33). MonolithDirector goes from one to the other.
        public const float VignetteAtRest = 0.095f;
        public const float VignetteAtCritical = 0.195f;
        public const float VignetteSmoothness = 0.2f;

        // Fall of the chips of enamel, in units per second squared.
        public const float ChipGravity = 15f;
        public const int MaximumChips = 420;

        public static Color Srgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>Where the camera starts. CameraController turns it around the tower from here.</summary>
        public static void PlaceView(out Vector3 position, out Quaternion rotation)
        {
            float pitch = ViewPitch * Mathf.Deg2Rad;
            Vector3 towardsCamera = MonolithMath.Outwards(ViewAzimuth) * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            rotation = Quaternion.LookRotation(-towardsCamera, Vector3.up);
            position = towardsCamera * ViewDistance + rotation * Vector3.up * ViewCentre;
        }

        /// <summary>The same formula as MonolithDirector, which keeps the sun on the left of the picture while the camera turns.</summary>
        public static Quaternion SunRotation(MonolithPalette palette)
        {
            float elevation = palette.sunElevation * Mathf.Deg2Rad;
            Vector3 towardsSun = MonolithMath.Outwards(ViewAzimuth - palette.sunAzimuth) * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
            return Quaternion.LookRotation(-towardsSun);
        }

        /// <summary>Writes every number of the setting: nothing is left from an older version of the asset.</summary>
        public static void FillPalette(MonolithPalette palette)
        {
            // Gradient of the background, from the bottom of the picture (0) to just above its top.
            palette.background = new[] { Srgb(0xDCE7E2), Srgb(0xCBDDDD), Srgb(0xB1CCD4), Srgb(0x98B8C8) };
            palette.backgroundStops = new Vector4(0f, 0.4f, 0.78f, 1.08f);

            // No disc of the sun or of the moon in this setting.
            palette.disc = Vector4.zero;
            palette.discColour = Color.white;

            // Start, end, power and maximum of the mist around the tower; start, end, maximum and first radius of the mist in the valley.
            palette.mistByDistance = new Vector4(18f, 40f, 1.15f, 0.94f);
            palette.mistByHeight = new Vector4(-3.4f, -8.5f, 0.95f, 12f);
            palette.mistColour = Srgb(0xEAF0EC);

            // Light from the sky, one colour for each side as the camera sees it.
            palette.ambientRight = Light(0xA3B4E4, 0.5f);
            palette.ambientLeft = Light(0xF6DDCB, 0.5f);
            palette.ambientUp = Light(0xCFE3F2, 0.6f);
            palette.ambientDown = Light(0xCDBFB2, 0.3f);
            palette.ambientFront = Light(0xCBD8EC, 0.5f);
            palette.ambientBack = Light(0x9DB6D6, 0.42f);

            palette.sun = Light(0xFFEBCB, 0.96f);
            palette.sunAzimuth = 42f;
            palette.sunElevation = 44f;

            // Channels: 0 none, 1 warm line, 2 active flute, 3 warning notches, 4 dial of the crown, 5 danger ring, 6 lamps, 7 pointer.
            // 3 and 4 take their colour from the warnings below.
            palette.glow = new[]
            {
                Light(0x000000, 0f), Light(0xFFD698, 2.1f), Light(0xFFF3DC, 1.6f), Light(0x000000, 0f),
                Light(0x000000, 0f), Light(0xF2805E, 1.3f), Light(0xFFD698, 1.5f), Light(0xFFF3DC, 1.1f)
            };

            // Stable, attention, critical.
            palette.warnings = new[] { Light(0xFFF1D0, 1.05f), Light(0xF7A83C, 1.5f), Light(0xF0604A, 1.8f) };

            palette.neutral = 0.75f;
            palette.blockGain = 1.02f;
            palette.enamelLift = 0.9f;
            palette.exposure = 1.36f;
            palette.bloom = 0.2f;
            palette.vignette = 0.08f;
            palette.saturation = 1.06f;
        }

        private static MonolithPalette.Tint Light(int rgb, float strength) => new MonolithPalette.Tint(Srgb(rgb), strength);
    }
}
