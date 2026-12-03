using System.Runtime.InteropServices;
using Vader.Core.PcSide;

namespace Vader.Device;

// The PC side's keys and mouse through SendInput. Keys go as scan codes too, because many games read raw input or
// DirectInput, which see the scan code rather than the virtual key. Windows does not deliver them to windows of a
// program running as administrator.
public sealed partial class PcOutput : IPcOutput
{
    private const uint InputMouse = 0;
    private const uint InputKeyboard = 1;
    private const uint KeyUp = 0x0002;
    private const uint KeyExtended = 0x0001;
    private const uint KeyScanCode = 0x0008;
    private const uint MapVirtualKeyToScanCodeEx = 4;
    private const uint ExtendedPrefix = 0xE000;
    private const uint PrefixMask = 0xFF00;
    private const uint MouseMove = 0x0001;
    private const uint MouseWheel = 0x0800;
    private const uint XButtonBack = 1;
    private const uint XButtonForward = 2;
    private const int WheelStep = 120;
    private const int SwapButtonMetric = 23;
    private const uint GetKeyboardSpeed = 0x000A;
    private const uint GetKeyboardDelay = 0x0016;

    public void Key(int virtualKey, bool down)
    {
        uint scan = MapVirtualKeyW((uint)virtualKey, MapVirtualKeyToScanCodeEx);
        // An E1 sequence (Pause) has no single scan code; its low byte with the E0 flag would be Right Ctrl, so such a
        // key goes by its virtual key alone.
        if ((scan & PrefixMask) is not (0 or ExtendedPrefix))
        {
            scan = 0;
        }
        uint flags = (down ? 0 : KeyUp) | (scan == 0 ? 0 : KeyScanCode) | ((scan & PrefixMask) == ExtendedPrefix ? KeyExtended : 0);
        var input = new Input { Type = InputKeyboard, VirtualKey = (ushort)virtualKey, Scan = (ushort)(scan & 0xFF), KeyFlags = flags };
        Send(input);
    }

    public void Mouse(MouseButton button, bool down)
    {
        if (button is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if (down)
            {
                Send(new Input { Type = InputMouse, MouseData = button == MouseButton.WheelUp ? WheelStep : -WheelStep, MouseFlags = MouseWheel });
            }
            return;
        }
        // SendInput's left button is the physical one; with the buttons swapped for the left hand, Windows makes it the
        // secondary click. Left in our settings means the main click, as the user has it.
        if (button is MouseButton.Left or MouseButton.Right && Win32Ui.GetSystemMetrics(SwapButtonMetric) != 0)
        {
            button = button == MouseButton.Left ? MouseButton.Right : MouseButton.Left;
        }
        var (flags, data) = button switch
        {
            MouseButton.Left => (down ? 0x0002u : 0x0004u, 0u),
            MouseButton.Right => (down ? 0x0008u : 0x0010u, 0u),
            MouseButton.Middle => (down ? 0x0020u : 0x0040u, 0u),
            MouseButton.Back => (down ? 0x0080u : 0x0100u, XButtonBack),
            _ => (down ? 0x0080u : 0x0100u, XButtonForward),
        };
        Send(new Input { Type = InputMouse, MouseData = (int)data, MouseFlags = flags });
    }

    // Windows' repeat delay (0..3) and speed (0..31) as the user set them; read when a key starts repeating, so a change
    // applies to the next key.
    public static unsafe (int Delay, int Speed) KeyboardRepeat()
    {
        uint delay = 1;
        uint speed = 31;
        _ = SystemParametersInfoW(GetKeyboardDelay, 0, &delay, 0);
        _ = SystemParametersInfoW(GetKeyboardSpeed, 0, &speed, 0);
        return ((int)delay, (int)speed);
    }

    public void Move(int dx, int dy)
    {
        Send(new Input { Type = InputMouse, Dx = dx, Dy = dy, MouseFlags = MouseMove });
    }

    private static unsafe void Send(Input input)
    {
        _ = SendInput(1, &input, sizeof(Input));
    }

    // INPUT on x64: the type, then the MOUSEINPUT or KEYBDINPUT union at 8.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public int Dx;
        [FieldOffset(12)] public int Dy;
        [FieldOffset(16)] public int MouseData;
        [FieldOffset(20)] public uint MouseFlags;
        [FieldOffset(8)] public ushort VirtualKey;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint KeyFlags;
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial uint SendInput(uint count, Input* inputs, int size);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyW(uint code, uint mapType);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SystemParametersInfoW(uint action, uint param, uint* value, uint winIni);
}
