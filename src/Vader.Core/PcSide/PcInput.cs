using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Core.PcSide;

// Where the PC side's keys and mouse go; Vader.Device sends them with SendInput.
public interface IPcOutput
{
    void Key(int virtualKey, bool down);

    void Mouse(MouseButton button, bool down);

    void Move(int dx, int dy);
}

// Turns the pad's full-rate input into keys, mouse buttons and gyro or stick mouse movement for one slot's
// PcProfile. Anything held is released when the profile changes (also to Empty while Steam has the pad).
public sealed class PcInput(IPcOutput output)
{
    // ±32768 = ±2000 °/s.
    private const double DegreesPerSecondPerUnit = 2000.0 / 32768;
    // A gap longer than this (the stream paused) is not turned into one big jump.
    private const double MaxStepSeconds = 0.02;
    // A held stick may send no new report until something else changes; the paced stream comes every 33 ms.
    // shortcut: a longer gap moves the pointer less, never more; a ticker would be needed if that shows on the pad.
    private const double MaxStickStepSeconds = 0.05;
    // Speed 1..100 is mouse counts per 2 degrees of turn.
    private const double CountsPerDegreePerSpeed = 0.5;
    private const double MicrosPerSecond = 1_000_000;

    private readonly HashSet<PcBinding> held = [];
    private readonly SwitchKey gyroKey = new();
    private readonly SwitchKey stickKey = new();
    private readonly StickPointer pointer = new();
    private bool clickDown;
    private PcBinding? repeating;
    private PcProfile profile = PcProfile.Empty;
    private GyroBias bias = GyroBias.None;
    private PadButtons last;
    private long lastUs = -1;
    private double smoothX;
    private double smoothY;
    private double restX;
    private double restY;

    public void Use(PcProfile next, GyroBias calibrated)
    {
        if (next != profile)
        {
            ReleaseAll();
            gyroKey.Reset();
            stickKey.Reset();
        }
        profile = next;
        bias = calibrated;
    }

    public void Feed(InputSnapshot snapshot)
    {
        InputReport report = snapshot.Report;
        PadButtons pressed = report.Buttons & ~last;
        Keys(report.Buttons);
        if (profile.Gyro is { On: true } gyro)
        {
            Gyro(gyro, report, pressed, snapshot.AtUs);
        }
        Stick(profile.StickSettings, report, pressed, snapshot.AtUs);
        last = report.Buttons;
        lastUs = snapshot.AtUs;
    }

    // The keyboard key Windows would repeat now: the last one pressed, while it is held. Keys sent with SendInput get no
    // repeat of their own, so the agent calls Repeat on Windows' delay and rate.
    public PcBinding? Repeating => repeating;

    public void Repeat()
    {
        if (repeating is { } binding)
        {
            output.Key(binding.Code, true);
        }
    }

    public void ReleaseAll()
    {
        foreach (PcBinding binding in held)
        {
            Send(binding, down: false);
        }
        held.Clear();
        repeating = null;
        Click(false);
    }

    private void Keys(PadButtons buttons)
    {
        foreach (PcBinding binding in profile.Bindings)
        {
            bool down = buttons.HasFlag((PadButtons)(1u << binding.PadKey));
            if (down ? held.Add(binding) : held.Remove(binding))
            {
                Send(binding, down);
                Follow(binding, down);
            }
        }
    }

    private void Follow(PcBinding binding, bool down)
    {
        if (binding.Target != PcTarget.Key)
        {
            return;
        }
        if (down)
        {
            repeating = binding;
        }
        else if (binding == repeating)
        {
            repeating = null;
        }
    }

    private void Send(PcBinding binding, bool down)
    {
        if (binding.Target == PcTarget.Key)
        {
            output.Key(binding.Code, down);
            return;
        }
        output.Mouse((MouseButton)binding.Code, down);
    }

    private void Gyro(GyroMouse gyro, InputReport report, PadButtons pressed, long atUs)
    {
        bool active = gyroKey.Active(gyro.Key, gyro.Hold, report.Buttons, pressed);
        double seconds = lastUs < 0 ? 0 : Math.Clamp((atUs - lastUs) / MicrosPerSecond, 0, MaxStepSeconds);
        if (!active || seconds == 0)
        {
            smoothX = 0;
            smoothY = 0;
            return;
        }
        // Yaw is gyro Z (turning right is negative), pitch gyro X (front up is positive); Y is roll.
        double yaw = -(report.Gyro.Z - bias.Z) * DegreesPerSecondPerUnit;
        double pitch = -(report.Gyro.X - bias.X) * DegreesPerSecondPerUnit;
        double keep = gyro.Smoothing / 100.0 * 0.9;
        smoothX = smoothX * keep + yaw * (1 - keep);
        smoothY = smoothY * keep + pitch * (1 - keep);
        restX += smoothX * seconds * gyro.SpeedX * CountsPerDegreePerSpeed;
        restY += smoothY * seconds * gyro.SpeedY * CountsPerDegreePerSpeed * (gyro.InvertY ? -1 : 1);
        int dx = (int)restX;
        int dy = (int)restY;
        restX -= dx;
        restY -= dy;
        if (dx != 0 || dy != 0)
        {
            output.Move(dx, dy);
        }
    }

    private void Stick(StickMouse stick, InputReport report, PadButtons pressed, long atUs)
    {
        bool left = stick.Stick == MouseStick.Left;
        bool active = stick.Stick != MouseStick.Off && stickKey.Active(stick.Key, stick.Hold, report.Buttons, pressed);
        // The stick's own press; the game still sees it (the page says so).
        Click(active && stick.Click && report.Buttons.HasFlag(left ? PadButtons.L3 : PadButtons.R3));
        double seconds = lastUs < 0 || !active ? 0 : Math.Clamp((atUs - lastUs) / MicrosPerSecond, 0, MaxStickStepSeconds);
        (int dx, int dy) = left ? pointer.Step(stick, report.LeftX, report.LeftY, seconds) : pointer.Step(stick, report.RightX, report.RightY, seconds);
        if (dx != 0 || dy != 0)
        {
            output.Move(dx, dy);
        }
    }

    private void Click(bool down)
    {
        if (down != clickDown)
        {
            clickDown = down;
            output.Mouse(MouseButton.Left, down);
        }
    }
}
