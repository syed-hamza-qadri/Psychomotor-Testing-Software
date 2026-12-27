namespace PsychomotorTesting.Core;

// Direction shown for one joystick axis. A released joystick inside the deadzone is Center.
// A higher reading means right or down, the same as in the Two Hand module.
public static class JoystickState
{
    public const int Centre = 2048;
    public const double Deadzone = 0.065;

    public static int Direction(int adc, int centre = Centre)
    {
        double a = Math.Clamp((adc - centre) / 2048.0, -1, 1);
        return Math.Abs(a) < Deadzone ? 0 : Math.Sign(a);
    }

    public static string Horizontal(int adc) => Direction(adc) switch { < 0 => "Moving Left", > 0 => "Moving Right", _ => "Center" };

    public static string Vertical(int adc) => Direction(adc) switch { < 0 => "Moving Up", > 0 => "Moving Down", _ => "Center" };
}
