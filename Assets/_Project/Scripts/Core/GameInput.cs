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
    private static int ignoredClickFrame = -1;

    /// <summary>From -1 (A, stick to the left) to 1 (D, stick to the right). 0 when nothing or both keys are pressed.</summary>
    public static float Rotation => CanPlay ? controls.Gameplay.Rotate.ReadValue<float>() : 0f;

    /// <summary>Launches the ball and, while it falls, makes it fall fast. True only in the frame in which the button goes down, or the finger has just swiped down.</summary>
    public static bool ShootPressed => CanPlay &&
        (swipeFrame == Time.frameCount || controls.Gameplay.Shoot.WasPressedThisFrame() && ignoredClickFrame != Time.frameCount);

    /// <summary>True only in the frame in which the button goes down.</summary>
    public static bool RestartPressed => controls != null && controls.Gameplay.Restart.WasPressedThisFrame();

    public static bool PausePressed => controls != null && controls.Screens.Pause.WasPressedThisFrame();

    public static bool BackPressed => controls != null && controls.Screens.Back.WasPressedThisFrame();

    public static bool NextPressed => controls != null && controls.Screens.Next.WasPressedThisFrame();

    /// <summary>On the pages the key that launches the ball gives the marked command, like Enter. Mouse and gamepad already do it by themselves.</summary>
    public static bool ConfirmPressed => controls != null && isPlayBlocked && controls.Gameplay.Shoot.WasPressedThisFrame() &&
        controls.Gameplay.Shoot.activeControl?.device is Keyboard;

    /// <summary>The last kind of control that was used.</summary>
    public static InputScheme Scheme { get; private set; }

    /// <summary>The finger asks for the ball. It counts for this frame only, like a key.</summary>
    public static void SwipeDown() => swipeFrame = Time.frameCount;

    /// <summary>The click of this frame is for a command of the page, not for the ball.</summary>
    public static void IgnoreClick() => ignoredClickFrame = Time.frameCount;

    /// <summary>A finger is on the screen.</summary>
    public static void NoteTouch() => Scheme = InputScheme.Touch;

    /// <summary>While a page is open, rotation and launch do nothing. They work again from the frame after the page is closed,
    /// so the button that closes it does not also launch the ball.</summary>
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
        ignoredClickFrame = -1;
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
