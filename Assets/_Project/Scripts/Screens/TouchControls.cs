using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Device = UnityEngine.Device;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>
    /// Plays with one finger. Sideways the tower follows the finger and stops with a column in front; a swipe down launches the ball, a second one
    /// makes it fall fast. The rules do not know about fingers: the camera turns and the ball is asked for, as with the keys.
    /// It also keeps from the ball the clicks of the mouse that are for a command of the page.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    public sealed class TouchControls : MonoBehaviour
    {
        private const float ColumnAngle = 18f;

        // Distance from the axis to the front of the blocks: there the tower moves exactly as the finger.
        private const float FrontRadius = 3.3f;

        // In the units of the style sheets: on a phone about one point.
        private const float TurnStart = 8f;
        private const float SwipeLength = 34f;
        private const float SwipeSlope = 1.6f;

        /// <summary>A swipe that starts in the middle of a turn has to be this quick, in seconds.</summary>
        private const float SwipeTime = 0.15f;

        /// <summary>Some computers with a touch screen send a click after a finger, within this time in seconds.</summary>
        private const float ClickAfterTouch = 0.5f;

        // How the last degrees are covered when the finger leaves: quickly from far away, softly at the end.
        private const float SettleRate = 12f;
        private const float SettleSpeed = 20f;

        [SerializeField] private CameraController cameraController;
        [SerializeField] private UIDocument pages;

        [Tooltip("Quanto gira la torre rispetto al dito: con 1 lo segue esattamente.")]
        [Range(0.5f, 2f)]
        [SerializeField] private float sensitivity = 1f;

        [Tooltip("Gradi al secondo: la torre non gira più in fretta di così, anche se il dito corre.")]
        [SerializeField] private float topSpeed = 360f;

        private bool isTracking;
        private bool isTurning;
        private bool isSettling;
        private bool hasSwiped;
        private Vector2 start;
        private Vector2 last;
        private Vector2 swipeStart;
        private float swipeAge;
        private float degreesLeft;
        private float touchTime = float.NegativeInfinity;

        private void Update()
        {
            SortClick();

            if (!GameInput.CanPlay)
            {
                isTracking = false;
                isTurning = false;
                isSettling = false;
                degreesLeft = 0f;
                NoteTouch();
                return;
            }

            ReadFinger();

            // Keys and stick win over what is left of a gesture.
            if (GameInput.Rotation != 0f)
            {
                degreesLeft = 0f;
                isSettling = false;
            }

            if (degreesLeft != 0f)
                TurnTower();
        }

        private void SortClick()
        {
            Mouse mouse = Mouse.current;

            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;

            if (Time.unscaledTime - touchTime < ClickAfterTouch || IsOnCommand(ToPanel(mouse.position.ReadValue())))
                GameInput.IgnoreClick();
        }

        private bool NoteTouch()
        {
            bool isTouched = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed;

            if (isTouched)
            {
                touchTime = Time.unscaledTime;
                GameInput.NoteTouch();
            }

            return isTouched;
        }

        private void ReadFinger()
        {
            if (!NoteTouch())
            {
                if (isTracking && isTurning)
                    Settle();

                isTracking = false;
                isTurning = false;
                return;
            }

            Vector2 place = ToPanel(Touchscreen.current.primaryTouch.position.ReadValue());

            if (Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                isTracking = !IsOnCommand(place);
                isTurning = false;
                hasSwiped = false;
                start = last = swipeStart = place;
                swipeAge = 0f;
            }

            if (!isTracking)
                return;

            ReadTurn(place);
            ReadSwipe(place);
            last = place;
        }

        private void ReadTurn(Vector2 place)
        {
            Vector2 way = place - start;

            if (!isTurning && Mathf.Abs(way.x) >= TurnStart && Mathf.Abs(way.x) > Mathf.Abs(way.y))
            {
                // It starts from here: the tower does not jump by the distance that was needed to be sure.
                isTurning = true;
                isSettling = false;
                degreesLeft = 0f;
                last = place;
            }

            if (!isTurning)
                return;

            float units = (place.x - last.x) * 2f * ScreenLayout.Active.Framing.Size / ScreenLayout.Active.PanelSize.y;
            degreesLeft += units / FrontRadius * Mathf.Rad2Deg * sensitivity;
        }

        private void ReadSwipe(Vector2 place)
        {
            swipeAge += Time.unscaledDeltaTime;

            // Before the finger turns the tower, a slow swipe is good too.
            if (isTurning && swipeAge > SwipeTime)
            {
                swipeStart = last;
                swipeAge = Time.unscaledDeltaTime;
            }

            Vector2 way = place - swipeStart;

            if (hasSwiped || way.y < SwipeLength || way.y < SwipeSlope * Mathf.Abs(way.x))
                return;

            hasSwiped = true;
            GameInput.SwipeDown();
        }

        /// <summary>The finger has left: the nearest column comes in front.</summary>
        private void Settle()
        {
            Vector3 toCamera = -cameraController.transform.forward;
            float azimuth = Mathf.Atan2(toCamera.z, toCamera.x) * Mathf.Rad2Deg;
            float column = Mathf.Round((azimuth - degreesLeft) / ColumnAngle) * ColumnAngle;
            degreesLeft = azimuth - column;
            isSettling = true;
        }

        private void TurnTower()
        {
            float speed = isSettling ? Mathf.Min(topSpeed, Mathf.Abs(degreesLeft) * SettleRate + SettleSpeed) : topSpeed;
            float degrees = Mathf.Clamp(degreesLeft, -speed * Time.deltaTime, speed * Time.deltaTime);
            degreesLeft -= degrees;
            cameraController.Turn(degrees);
        }

        /// <summary>From pixels of the screen, counted from the bottom, to units of the style sheets, counted from the top.</summary>
        private static Vector2 ToPanel(Vector2 pixels)
        {
            Vector2 size = ScreenLayout.Active.PanelSize;
            return new Vector2(pixels.x / Device.Screen.width * size.x, (1f - pixels.y / Device.Screen.height) * size.y);
        }

        private bool IsOnCommand(Vector2 place)
        {
            VisualElement touched = pages != null && pages.isActiveAndEnabled ? pages.rootVisualElement.panel.Pick(place) : null;
            return touched != null && (touched is Button || touched.GetFirstAncestorOfType<Button>() != null);
        }
    }
}
