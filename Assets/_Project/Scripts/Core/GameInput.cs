using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>What the player is holding: the texts name the right keys, buttons or gestures.</summary>
public enum InputScheme
{
    Keys,
    Gamepad,
    Touch
}

/// <summary>The player's controls. Keys and buttons are set in Settings/GameControls.inputactions, never here. Fingers are read by
/// TouchControls.</summary>
public static class GameInput
{
    private static GameControls controls;
    private static bool isPlayBlocked;
    private static int lastBlockedFrame = -1;
    private static int swipeFrame = -1;

    /// <summary>From -1 (A, stick to the left) to 1 (D, stick to the right). 0 when nothing or both keys are pressed.</summary>
    public static float Rotation => CanPlay ? controls.Gameplay.Rotate.ReadValue<float>() : 0f;

    /// <summary>True only in the frame in which the button goes down, or the finger has just swiped down.</summary>
    public static bool FastFallPressed => CanPlay && (controls.Gameplay.FastFall.WasPressedThisFrame() || swipeFrame == Time.frameCount);

    /// <summary>True only in the frame in which the button goes down.</summary>
    public static bool RestartPressed => controls != null && controls.Gameplay.Restart.WasPressedThisFrame();

    public static bool PausePressed => controls != null && controls.Screens.Pause.WasPressedThisFrame();

    public static bool BackPressed => controls != null && controls.Screens.Back.WasPressedThisFrame();

    public static bool NextPressed => controls != null && controls.Screens.Next.WasPressedThisFrame();

    /// <summary>On the pages the key of the fast fall gives the marked command, like Enter. The button of the gamepad already does it by itself.</summary>
    public static bool ConfirmPressed => controls != null && isPlayBlocked && controls.Gameplay.FastFall.WasPressedThisFrame() &&
        controls.Gameplay.FastFall.activeControl?.device is Keyboard;

    /// <summary>The last kind of control that was used.</summary>
    public static InputScheme Scheme { get; private set; }

    /// <summary>The finger asks for the fast fall. It counts for this frame only, like a key.</summary>
    public static void SwipeDown() => swipeFrame = Time.frameCount;

    /// <summary>A finger is on the screen.</summary>
    public static void NoteTouch() => Scheme = InputScheme.Touch;

    /// <summary>While a page is open, rotation and fast fall do nothing. They work again from the frame after the page is closed,
    /// so the button that closes it does not also drop the ball.</summary>
    public static bool IsPlayBlocked
    {
        get => isPlayBlocked;
        set
        {
            if (isPlayBlocked && !value)
                lastBlockedFrame = Time.frameCount;

            isPlayBlocked = value;
        }
    }

    /// <summary>False while a page is open and in the frame in which it closes.</summary>
    public static bool CanPlay => controls != null && !isPlayBlocked && Time.frameCount != lastBlockedFrame;

    // One set of controls for the whole session: a restart reloads the scene, not the controls.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Enable()
    {
        Disable();
        controls = new GameControls();
        controls.Enable();
        isPlayBlocked = false;
        lastBlockedFrame = -1;
        swipeFrame = -1;
        Scheme = UnityEngine.Device.SystemInfo.deviceType == DeviceType.Handheld ? InputScheme.Touch : InputScheme.Keys;
        InputSystem.onActionChange += InputSystem_OnActionChange;
        Application.quitting += Disable;
    }

    private static void Disable()
    {
        Application.quitting -= Disable;
        InputSystem.onActionChange -= InputSystem_OnActionChange;
        if (controls == null)
            return;

        controls.Disable();
        controls.Dispose();
        controls = null;
    }

    private static void InputSystem_OnActionChange(object action, InputActionChange change)
    {
        if (change == InputActionChange.ActionPerformed && action is InputAction { activeControl: not null } performed)
        {
            // The pages have actions of their own, and a finger performs them too, even when it leaves the screen.
            Scheme = performed.activeControl.device switch
            {
                Gamepad => InputScheme.Gamepad,
                Touchscreen => InputScheme.Touch,
                _ => InputScheme.Keys
            };
        }
    }
}
