using System;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// Draws the small pictures of the HUD: disc of a ball, the six symbols, the frame of a key and the mist of the corners.
    /// Pure functions, no assets. Every picture is white with the shape in the alpha channel, so the HUD decides the colour.
    /// The rows go from the bottom up, as in Texture2D.
    /// </summary>
    internal static class MonolithDrawing
    {
        public const int GlyphCount = 6;

        // Ball and symbol share the same square of 104 units: a disc of radius 50, the symbol enlarged 1.12 times. The y axis points down.
        private const float Canvas = 104f;
        private const float DiscRadius = 50f;
        private const float GlyphScale = 1.12f;

        // Key frame, in texels: 4 texels for each pixel of the 1920x1080 layout. Line 1.5 px, outer corner radius 3 px.
        public const int KeySize = 64;
        public const int KeyBorder = 16;
        public const float KeyTexelsPerPixel = 4f;
        private const float KeyLine = 1.5f * KeyTexelsPerPixel;
        private const float KeyRadius = 3f * KeyTexelsPerPixel;

        private static readonly Vector2[] Triangle = { new Vector2(0f, -26f), new Vector2(25.5f, 18f), new Vector2(-25.5f, 18f) };
        private static readonly Vector2[] Rhombus = { new Vector2(0f, -24.5f), new Vector2(16.2f, 0f), new Vector2(0f, 24.5f), new Vector2(-16.2f, 0f) };
        private static readonly Vector2[] Star = Ring(10, 30f, 13.2f, 1.2f);
        private static readonly Vector2[] Hexagon = Ring(6, 23.6f, 23.6f, 0f);

        private static readonly Vector2[] Cross =
        {
            new Vector2(-7f, -27f), new Vector2(7f, -27f), new Vector2(7f, -7f), new Vector2(27f, -7f), new Vector2(27f, 7f), new Vector2(7f, 7f),
            new Vector2(7f, 27f), new Vector2(-7f, 27f), new Vector2(-7f, 7f), new Vector2(-27f, 7f), new Vector2(-27f, -7f), new Vector2(-7f, -7f)
        };

        public static Color32[] Disc(int size) => Draw(size, 1f, point => point.magnitude - DiscRadius);

        /// <summary>1 circle, 2 triangle, 3 rhombus, 4 cross, 5 star, 6 hexagon: the numbers of the "_Glyph" property of the blocks.</summary>
        public static Color32[] Glyph(int number, int size)
        {
            if (number < 1 || number > GlyphCount)
                throw new ArgumentOutOfRangeException(nameof(number), number, "The symbols go from 1 to " + GlyphCount + ".");

            return Draw(size, GlyphScale, point => GlyphDistance(number, point));
        }

        /// <summary>Frame of a key, to be sliced in nine: only the line is drawn, the middle is empty.</summary>
        public static Color32[] KeyFrame()
        {
            var pixels = new Color32[KeySize * KeySize];
            float radius = KeyRadius - KeyLine * 0.5f;
            float side = KeySize * 0.5f - KeyRadius;

            for (int y = 0; y < KeySize; y++)
            {
                for (int x = 0; x < KeySize; x++)
                {
                    float awayX = Mathf.Abs(x + 0.5f - KeySize * 0.5f) - side;
                    float awayY = Mathf.Abs(y + 0.5f - KeySize * 0.5f) - side;
                    float outside = new Vector2(Mathf.Max(awayX, 0f), Mathf.Max(awayY, 0f)).magnitude;
                    float distance = outside + Mathf.Min(Mathf.Max(awayX, awayY), 0f) - radius;
                    pixels[y * KeySize + x] = White(0.5f - (Mathf.Abs(distance) - KeyLine * 0.5f));
                }
            }

            return pixels;
        }

        /// <summary>
        /// Mist of the bottom left corner (or of the right one, mirrored): an ellipse as large as the picture, thick at the corner.
        /// Opacity: 0.94 at the corner, "middleOpacity" at "middle", nothing from "end" on.
        /// </summary>
        public static Color32[] Mist(int size, float middle, float middleOpacity, float end, bool mirrored)
        {
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float across = (mirrored ? size - 1 - x + 0.5f : x + 0.5f) / size;
                    float up = (y + 0.5f) / size;
                    float t = Mathf.Sqrt(across * across + up * up);
                    float opacity = t < middle
                        ? Mathf.Lerp(0.94f, middleOpacity, t / middle)
                        : Mathf.Lerp(middleOpacity, 0f, (t - middle) / (end - middle));

                    pixels[y * size + x] = White(ForLinearBlending(opacity));
                }
            }

            return pixels;
        }

        /// <summary>Mist under the pages: thick on the left for a fifth of the width, then it goes away softly up to the right edge.</summary>
        public static Color32[] Veil(int size)
        {
            const float Thick = 0.96f;
            const float ThickUntil = 0.2f;
            var pixels = new Color32[size * size];

            for (int i = 0; i < pixels.Length; i++)
            {
                float across = (i % size + 0.5f) / size;
                float leaving = Mathf.SmoothStep(0f, 1f, (across - ThickUntil) / (1f - ThickUntil));
                pixels[i] = White(ForLinearBlending(Thick * (1f - leaving)));
            }

            return pixels;
        }

        /// <summary>
        /// The opacities of the mist were chosen in a browser, which blends the encoded (sRGB) values. This project blends in linear space:
        /// the same number would give a slightly thicker mist. This is the opacity that gives the same picture on the green of the hills.
        /// </summary>
        private static float ForLinearBlending(float opacity)
        {
            const float Mist = 0.941f;
            const float Hills = 0.765f;

            float wanted = Mathf.GammaToLinearSpace(Mathf.Lerp(Hills, Mist, opacity));
            float hills = Mathf.GammaToLinearSpace(Hills);
            return (wanted - hills) / (Mathf.GammaToLinearSpace(Mist) - hills);
        }

        /// <summary>Signed distances in drawing units, negative inside: outlines of the prototype's drawings, line widths included.</summary>
        private static float GlyphDistance(int number, Vector2 point)
        {
            switch (number)
            {
                case 1: return Mathf.Abs(point.magnitude - 20f) - 5.8f;
                case 2: return ToPolygon(point, Triangle) - 1.5f;
                case 3: return Mathf.Abs(ToConvex(point, Rhombus)) - 5.5f;
                case 4: return ToPolygon(point, Cross);
                case 5: return ToPolygon(point, Star);
                default:
                    float frame = Mathf.Abs(ToConvex(point, Hexagon)) - 3.5f;
                    float edges = Mathf.Min(ToBar(point, new Vector2(0f, 21f)), Mathf.Min(ToBar(point, new Vector2(18f, -10.5f)), ToBar(point, new Vector2(-18f, -10.5f))));
                    return Mathf.Min(frame, edges);
            }
        }

        private static Color32[] Draw(int size, float scale, Func<Vector2, float> distance)
        {
            var pixels = new Color32[size * size];
            float unit = Canvas / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var point = new Vector2((x + 0.5f) * unit - Canvas * 0.5f, Canvas * 0.5f - (y + 0.5f) * unit);
                    pixels[y * size + x] = White(0.5f - distance(point / scale) * scale / unit);
                }
            }

            return pixels;
        }

        private static Color32 White(float coverage) => new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(coverage) * 255f));

        /// <summary>Corners on a circle, starting from the top. Two radii make a star.</summary>
        private static Vector2[] Ring(int count, float outer, float inner, float drop)
        {
            var corners = new Vector2[count];

            for (int i = 0; i < count; i++)
            {
                float angle = -Mathf.PI * 0.5f + i * 2f * Mathf.PI / count;
                float radius = i % 2 == 0 ? outer : inner;
                corners[i] = new Vector2(radius * Mathf.Cos(angle), drop + radius * Mathf.Sin(angle));
            }

            return corners;
        }

        private static float ToPolygon(Vector2 point, Vector2[] corners)
        {
            float squared = float.MaxValue;
            bool isInside = false;

            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            {
                Vector2 edge = corners[j] - corners[i];
                Vector2 offset = point - corners[i];
                Vector2 nearest = offset - edge * Mathf.Clamp01(Vector2.Dot(offset, edge) / edge.sqrMagnitude);
                squared = Mathf.Min(squared, nearest.sqrMagnitude);

                bool isCrossing = corners[i].y > point.y != corners[j].y > point.y;

                if (isCrossing && offset.x < edge.x * offset.y / edge.y)
                    isInside = !isInside;
            }

            return isInside ? -Mathf.Sqrt(squared) : Mathf.Sqrt(squared);
        }

        /// <summary>Distance from the farthest side of a convex shape around the origin: its outlines keep sharp (mitred) corners.</summary>
        private static float ToConvex(Vector2 point, Vector2[] corners)
        {
            float distance = float.MinValue;

            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            {
                Vector2 edge = corners[i] - corners[j];
                Vector2 normal = new Vector2(edge.y, -edge.x).normalized;
                float height = Vector2.Dot(normal, corners[i]);

                if (height < 0f)
                {
                    normal = -normal;
                    height = -height;
                }

                distance = Mathf.Max(distance, Vector2.Dot(normal, point) - height);
            }

            return distance;
        }

        /// <summary>A line 6 units thick from the origin to "end", cut square at both ends.</summary>
        private static float ToBar(Vector2 point, Vector2 end)
        {
            float length = end.magnitude;
            Vector2 direction = end / length;
            float along = Vector2.Dot(point, direction);
            float aside = Mathf.Abs(point.x * direction.y - point.y * direction.x);
            return Mathf.Max(Mathf.Max(-along, along - length), aside - 3f);
        }
    }
}
