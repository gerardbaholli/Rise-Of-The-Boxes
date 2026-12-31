using Unity.Cinemachine;
using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Decides how large the tower is and where it stands on the screen, for every page and every shape of the screen. The camera slides on
    /// its own plane, so the angle never changes. CameraController can turn around the tower at the same time: the two movements add up.
    /// </summary>
    internal sealed class ScreenFraming
    {
        // The tower seen by the camera, from the middle of the picture, in units of the scene.
        private const float CrownTop = 10.5f;
        private const float LowestRow = -5.9f;
        private const float HalfWidth = 5.5f;

        // Half of the crown, with a little air: in the wide layout the tower does not go farther than this from the border.
        private const float CrownHalfWidth = 6.2f;

        private const float WideSize = 11f;

        // Parts of half the height of the picture: how far the tower goes to the right.
        private const float AsideForPages = 0.53f;
        private const float AsideForLessons = 0.3f;
        private const float AsideWhenLow = 0.8f;
        private const float LiftForPages = 0.35f;

        /// <summary>What the camera shows: how far it is from its place on the circle, on its own plane, and half of the height it sees.</summary>
        private readonly struct Sight
        {
            public readonly Vector2 Place;
            public readonly float Size;

            public Sight(float x, float y, float size)
            {
                Place = new Vector2(x, y);
                Size = size;
            }

            public static Sight Between(Sight a, Sight b, float t)
            {
                Vector2 place = Vector2.Lerp(a.Place, b.Place, t);
                return new Sight(place.x, place.y, Mathf.Lerp(a.Size, b.Size, t));
            }
        }

        private readonly ScreenLayout layout;
        private readonly CinemachineVirtualCamera virtualCamera;
        private readonly Camera screenCamera;

        private ScreenId screen = ScreenId.Play;
        private Sight current = new Sight(0f, 0f, WideSize);
        private Sight start;
        private Sight end;
        private float age;
        private float duration;

        public ScreenFraming(ScreenLayout layout, CinemachineVirtualCamera virtualCamera, Camera screenCamera)
        {
            this.layout = layout;
            this.virtualCamera = virtualCamera;
            this.screenCamera = screenCamera;
        }

        public bool IsStill => age >= duration;

        /// <summary>Half of the height that the camera sees, in units of the scene.</summary>
        public float Size => current.Size;

        public void MoveTo(ScreenId page, float seconds)
        {
            screen = page;
            start = current;
            end = SightFor(page);
            age = 0f;
            duration = seconds;

            if (seconds <= 0f)
                Show(end);
        }

        /// <summary>The screen has another shape: same page, new place. A movement that has just started keeps its time.</summary>
        public void Refit(float seconds) => MoveTo(screen, IsStill ? seconds : Mathf.Max(seconds, duration - age));

        public void Advance(float deltaTime)
        {
            if (IsStill)
                return;

            age += deltaTime;
            Show(Sight.Between(start, end, MonolithMath.InOut(age / duration)));
        }

        private Sight SightFor(ScreenId page)
        {
            float top = layout.Margins.y;
            float bottom = layout.Margins.w;

            if (layout.Shape == ScreenShape.Tall)
            {
                // The text takes the top and the bottom of the screen: the tower fills what is left.
                return page switch
                {
                    ScreenId.Play => Fit(top + 62f, bottom + 118f),
                    ScreenId.Menu => Fit(top + 153f, bottom + 176f),
                    ScreenId.Tutorial => Fit(top - 10f, bottom + 313f),
                    _ => Fit(top, bottom + 332f)
                };
            }

            if (layout.Shape == ScreenShape.Low)
            {
                Sight whole = Fit(4f, 53f);
                return page == ScreenId.Play ? whole : new Sight(-Mathf.Min(AsideWhenLow * whole.Size, RoomAt(whole.Size)), whole.Place.y, whole.Size);
            }

            return page switch
            {
                ScreenId.Play => new Sight(0f, 0f, WideSize),
                ScreenId.Tutorial => new Sight(-Mathf.Min(AsideForLessons * WideSize, RoomAt(WideSize)), 0f, WideSize),
                _ => new Sight(-Mathf.Min(AsideForPages * WideSize, RoomAt(WideSize)), LiftForPages, WideSize)
            };
        }

        /// <summary>The largest tower that leaves these parts of the screen free, above the crown and below the lowest row.</summary>
        private Sight Fit(float above, float below)
        {
            float height = layout.PanelSize.y;
            float forHeight = 0.5f * (CrownTop - LowestRow) * height / Mathf.Max(1f, height - above - below);
            float forWidth = HalfWidth * height / layout.PanelSize.x;
            float size = Mathf.Max(forHeight, forWidth);
            return new Sight(0f, 0.5f * (CrownTop + LowestRow) + size * (above - below) / height, size);
        }

        private float RoomAt(float size) => Mathf.Max(0f, size * screenCamera.aspect - CrownHalfWidth);

        // Only the difference is added: the place on the circle belongs to CameraController.
        private void Show(Sight sight)
        {
            Transform view = virtualCamera.transform;
            Vector2 step = sight.Place - current.Place;
            view.position += view.right * step.x + view.up * step.y;
            virtualCamera.m_Lens.OrthographicSize = sight.Size;
            current = sight;
        }
    }
}
