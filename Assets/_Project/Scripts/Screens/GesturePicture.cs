using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>A finger that shows a gesture over the tower, drawn with lines: sideways to turn, down to speed up the ball.</summary>
    [UxmlElement]
    public sealed partial class GesturePicture : VisualElement
    {
        public enum Gesture
        {
            None,
            Sideways,
            Down
        }

        private const float Loop = 2f;
        private const long Step = 16;
        private const float FingerRadius = 27f;
        private const float SideTravel = 34f;
        private const float DownTravel = 66f;
        private const float ArrowHead = 14f;

        private static readonly Color Ink = new Color32(34, 48, 47, 255);
        private static readonly Color Paper = Color.white;

        private readonly IVisualElementScheduledItem clock;
        private Gesture gesture;

        public GesturePicture()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            clock = schedule.Execute(MarkDirtyRepaint).Every(Step);
            clock.Pause();
            Show(Gesture.None);
        }

        public Gesture Current => gesture;

        public void Show(Gesture shown)
        {
            gesture = shown;
            style.display = shown == Gesture.None ? DisplayStyle.None : DisplayStyle.Flex;

            if (shown == Gesture.None)
                clock.Pause();
            else
                clock.Resume();

            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (gesture == Gesture.None)
                return;

            Painter2D painter = context.painter2D;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            Vector2 middle = contentRect.center;
            float t = Time.unscaledTime % Loop / Loop;

            if (gesture == Gesture.Sideways)
            {
                Arrow(painter, middle + Vector2.left * 74f, Vector2.left, 42f);
                Arrow(painter, middle + Vector2.right * 74f, Vector2.right, 42f);
                Finger(painter, middle + Vector2.right * (SideTravel * Mathf.Sin(t * 2f * Mathf.PI)), 1f);
                return;
            }

            // It goes down quickly, waits, fades and starts again from the top.
            float way = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.5f, t));
            float presence = Mathf.Min(Mathf.InverseLerp(0f, 0.1f, t), 1f - Mathf.InverseLerp(0.7f, 0.85f, t));
            Vector2 top = middle + Vector2.down * 60f;
            Arrow(painter, middle + Vector2.up * 52f, Vector2.up, 46f);
            Finger(painter, top + Vector2.up * (DownTravel * way), presence);
        }

        // In a panel y grows downwards, so Vector2.up points to the bottom of the screen.
        private static void Arrow(Painter2D painter, Vector2 from, Vector2 way, float length)
        {
            Vector2 tip = from + way * length;
            var side = new Vector2(-way.y, way.x);

            for (int pass = 0; pass < 2; pass++)
            {
                painter.strokeColor = pass == 0 ? Ink : Paper;
                painter.lineWidth = pass == 0 ? 7f : 3f;
                painter.BeginPath();
                painter.MoveTo(from);
                painter.LineTo(tip);
                painter.MoveTo(tip - (way - side) * ArrowHead);
                painter.LineTo(tip);
                painter.LineTo(tip - (way + side) * ArrowHead);
                painter.Stroke();
            }
        }

        private static void Finger(Painter2D painter, Vector2 centre, float presence)
        {
            Color ink = Ink;
            Color paper = Paper;
            ink.a = presence;
            paper.a = presence;

            painter.fillColor = new Color(1f, 1f, 1f, 0.55f * presence);
            painter.BeginPath();
            painter.Arc(centre, FingerRadius, 0f, 360f);
            painter.Fill();

            for (int pass = 0; pass < 2; pass++)
            {
                painter.strokeColor = pass == 0 ? ink : paper;
                painter.lineWidth = pass == 0 ? 6f : 3f;
                painter.BeginPath();
                painter.Arc(centre, FingerRadius, 0f, 360f);
                painter.ClosePath();
                painter.Stroke();
            }
        }
    }
}
