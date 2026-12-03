using System.Runtime.InteropServices;

namespace Vader.Device;

// Windows' own colour dialog (ChooseColor), opened over the given window. Null when the user cancels.
public static unsafe partial class ColorDialog
{
    private const uint FullOpen = 0x2;
    private const uint UseStartColor = 0x1;
    private const int CustomColors = 16;

    public static (byte R, byte G, byte B)? Pick(nint owner, byte r, byte g, byte b)
    {
        uint* custom = stackalloc uint[CustomColors];
        var choose = new ChooseColorData
        {
            Size = (uint)sizeof(ChooseColorData),
            Owner = owner,
            Result = Colorref(r, g, b),
            Custom = custom,
            Flags = UseStartColor | FullOpen,
        };
        if (ChooseColorW(&choose) == 0)
        {
            return null;
        }
        uint c = choose.Result;
        return ((byte)c, (byte)(c >> 8), (byte)(c >> 16));
    }

    private static uint Colorref(byte r, byte g, byte b)
    {
        return r | ((uint)g << 8) | ((uint)b << 16);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ChooseColorData
    {
        public uint Size;
        public nint Owner;
        public nint Instance;
        public uint Result;
        public uint* Custom;
        public uint Flags;
        public nint Data;
        public nint Hook;
        public nint Template;
    }

    [LibraryImport("comdlg32.dll")]
    private static partial int ChooseColorW(ChooseColorData* choose);
}
