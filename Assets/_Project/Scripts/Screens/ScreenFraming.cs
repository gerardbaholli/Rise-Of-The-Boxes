using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Moves the picture aside to make room for the text: the camera slides on its own plane, so the tower keeps its size and its angle.
    /// CameraController can turn around the tower at the same time: the two movements add up.
    /// </summary>
    internal sealed class ScreenFraming
    {
        // Parts of the height of the picture: how far the tower goes to the right.
        private const float AsideForPages = 0.53f;
        private const float AsideForLessons = 0.3f;
        private const float LiftForPages = 0.35f;

        // Half of the crown, with a little air: on narrow screens the tower does not go farther than this from the border.
        private const float CrownHalfWidth = 6.2f;

        private readonly Transform view;
        private readonly Camera screenCamera;

        private Vector2 current;
        private Vector2 start;
        private Vector2 end;
        private float age;
        private float duration;

        public ScreenFraming(Transform view, Camera screenCamera)
        {
            this.view = view;
            this.screenCamera = screenCamera;
        }

        public bool IsStill => age >= duration;

        public void MoveTo(ScreenId screen, float seconds)
        {
            start = current;
            end = PlaceFor(screen);
            age = 0f;
            duration = seconds;

            if (seconds <= 0f)
                Slide(end);
        }

        public void Advance(float deltaTime)
        {
            if (IsStill)
                return;

            age += deltaTime;
            Slide(Vector2.Lerp(start, end, MonolithMath.InOut(age / duration)));
        }

        private Vector2 PlaceFor(ScreenId screen)
        {
            if (screen == ScreenId.Play)
                return Vector2.zero;

            float height = screenCamera.orthographicSize;
            float room = Mathf.Max(0f, height * screenCamera.aspect - CrownHalfWidth);

            return screen == ScreenId.Tutorial
                ? new Vector2(-Mathf.Min(AsideForLessons * height, room), 0f)
                : new Vector2(-Mathf.Min(AsideForPages * height, room), LiftForPages);
        }

        // Only the difference is added: the place on the circle belongs to CameraController.
        private void Slide(Vector2 place)
        {
            Vector2 step = place - current;
            view.position += view.right * step.x + view.up * step.y;
            current = place;
        }
    }
}
