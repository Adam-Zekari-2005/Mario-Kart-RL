using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Human input only. PPO inputs are kept separate in KartDriveInput.
public static class KartGamepad
{
    public static bool Blocked { get; set; }
    public static Gamepad Device => Gamepad.current;
    public static bool Connected => Device != null;
    public static float Steering
    {
        get
        {
            if (Blocked || !Connected) return 0;
            float value = Device.leftStick.x.ReadValue();
            return Mathf.Abs(value) < .1f ? 0 : value;
        }
    }
    public static float Throttle => Blocked || !Connected ? 0 : Device.rightTrigger.ReadValue();
    public static float Brake => Blocked || !Connected ? 0 : Device.leftTrigger.ReadValue();
    static ButtonControl Button(KeyCode key)
    {
        if (!Connected) return null;
        switch (key)
        {
            case KeyCode.Space: return Device.rightTrigger;
            case KeyCode.S: case KeyCode.DownArrow: return Device.leftTrigger;
            case KeyCode.V: return Device.buttonSouth;
            case KeyCode.RightShift: return Device.rightShoulder;
            case KeyCode.LeftControl: return Device.leftShoulder;
            case KeyCode.R: return Device.buttonNorth;
            default: return null;
        }
    }
    public static bool Held(KeyCode key)
    {
        if (Blocked) return false;
        if (key == KeyCode.LeftArrow) return Steering < -.1f;
        if (key == KeyCode.RightArrow) return Steering > .1f;
        if (key == KeyCode.Space) return Throttle > .05f;
        if (key == KeyCode.S || key == KeyCode.DownArrow) return Brake > .05f;
        return Button(key)?.isPressed ?? false;
    }
    public static bool Down(KeyCode key) => !Blocked && (Button(key)?.wasPressedThisFrame ?? false);
    public static bool Up(KeyCode key) => !Blocked && (Button(key)?.wasReleasedThisFrame ?? false);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Blocked = false; }
}
