using UnityEngine;

/// <summary>The player's controls. Keys and buttons are set in Settings/GameControls.inputactions, never here.</summary>
public static class GameInput
{
    private static GameControls controls;

    /// <summary>From -1 (A, stick to the left) to 1 (D, stick to the right). 0 when nothing or both keys are pressed.</summary>
    public static float Rotation => controls != null ? controls.Gameplay.Rotate.ReadValue<float>() : 0f;

    /// <summary>True only in the frame in which the button goes down.</summary>
    public static bool FastFallPressed => controls != null && controls.Gameplay.FastFall.WasPressedThisFrame();

    /// <summary>True only in the frame in which the button goes down.</summary>
    public static bool RestartPressed => controls != null && controls.Gameplay.Restart.WasPressedThisFrame();

    // One set of controls for the whole session: a restart reloads the scene, not the controls.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Enable()
    {
        Disable();
        controls = new GameControls();
        controls.Enable();
        Application.quitting += Disable;
    }

    private static void Disable()
    {
        Application.quitting -= Disable;
        if (controls == null)
            return;

        controls.Disable();
        controls.Dispose();
        controls = null;
    }
}
