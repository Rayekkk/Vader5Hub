using System.Runtime.InteropServices;

namespace Vader.Device;

// The vibration test: Windows' own XInput rumble on the pad's Xbox endpoint, never a vendor command. It reaches the pad
// only while that endpoint is visible to this process (not hidden for Steam).
public static partial class XInputRumble
{
    private const int MaxPads = 4;
    private const uint Success = 0;

    // Runs both grip motors for the given time on every connected XInput pad; false when no pad is visible.
    public static async Task<bool> PulseAsync(double left, double right, TimeSpan length, CancellationToken cancel)
    {
        List<uint> pads = Connected();
        if (pads.Count == 0)
        {
            return false;
        }
        var on = new Vibration(Speed(left), Speed(right));
        try
        {
            Set(pads, on);
            await Task.Delay(length, cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Stopped early; the motors are switched off below either way.
        }
        finally
        {
            Set(pads, default);
        }
        return true;
    }

    private static List<uint> Connected()
    {
        var pads = new List<uint>();
        for (uint index = 0; index < MaxPads; index++)
        {
            if (XInputGetState(index, out _) == Success)
            {
                pads.Add(index);
            }
        }
        return pads;
    }

    private static void Set(List<uint> pads, Vibration vibration)
    {
        foreach (uint index in pads)
        {
            var copy = vibration;
            _ = XInputSetState(index, ref copy);
        }
    }

    private static ushort Speed(double fraction)
    {
        return (ushort)(Math.Clamp(fraction, 0, 1) * ushort.MaxValue);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Vibration(ushort left, ushort right)
    {
        public ushort LeftMotorSpeed = left;
        public ushort RightMotorSpeed = right;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint PacketNumber;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;
    }

    [LibraryImport("xinput1_4.dll")]
    private static partial uint XInputGetState(uint userIndex, out State state);

    [LibraryImport("xinput1_4.dll")]
    private static partial uint XInputSetState(uint userIndex, ref Vibration vibration);
}
