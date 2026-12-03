using Vader.Protocol;

namespace Vader.Core.PcSide;

// The pad key that switches a mouse on (GyroMouse, StickMouse): held, pressed once to toggle, or Always.
internal sealed class SwitchKey
{
    private bool toggled;

    public void Reset()
    {
        toggled = false;
    }

    public bool Active(int key, bool hold, PadButtons buttons, PadButtons pressed)
    {
        if (key == GyroMouse.Always)
        {
            return true;
        }
        var flag = (PadButtons)(1u << key);
        toggled ^= !hold && pressed.HasFlag(flag);
        return hold ? buttons.HasFlag(flag) : toggled;
    }
}

// A stick's tilt as pointer movement: a dead zone, the precision curve, then pixels per second, with the fractions kept.
internal sealed class StickPointer
{
    // shortcut: whether the raw stream is before or after the pad's own dead zone is not known; 12 % keeps a
    // resting stick from creeping. Raise it if the pointer drifts on the pad test, lower it if small tilts feel dead.
    private const double DeadZone = 0.12;
    private const double FullScale = 32767;
    // Speed 1..100 at full tilt: 30 pixels a second per step (50: 1500 px/s, across a 1920 px screen in ~1.3 s).
    private const double PixelsPerSecondPerSpeed = 30;
    // Precision 0 is linear, 100 is a cubic curve.
    private const double PrecisionPerPower = 50;

    private double restX;
    private double restY;

    public (int Dx, int Dy) Step(StickMouse mouse, short x, short y, double seconds)
    {
        double nx = x / FullScale;
        double ny = y / FullScale;
        double tilt = Math.Min(1, Math.Sqrt((nx * nx) + (ny * ny)));
        if (tilt <= DeadZone || seconds <= 0)
        {
            restX = 0;
            restY = 0;
            return (0, 0);
        }
        double t = (tilt - DeadZone) / (1 - DeadZone);
        double scale = Math.Pow(t, 1 + (mouse.Precision / PrecisionPerPower)) * mouse.Speed * PixelsPerSecondPerSpeed * seconds / tilt;
        // Positive Y is up, as in XInput, and the screen's y grows downwards. shortcut: the sign is the one
        // MacroRecorder.Direction assumes, not yet seen on the pad.
        restX += nx * scale;
        restY -= ny * scale;
        int dx = (int)restX;
        int dy = (int)restY;
        restX -= dx;
        restY -= dy;
        return (dx, dy);
    }
}
