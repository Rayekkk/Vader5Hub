using System.Runtime.InteropServices;

namespace Vader.Device;

// A grey, half-transparent copy of an icon, for the tray while no pad is connected. Zero when Windows cannot give the
// icon's pixels; the caller then keeps the coloured one.
public static unsafe partial class GreyIcon
{
    private const uint DibRgbColors = 0;
    // Half as opaque as the original.
    private const uint AlphaKept = 50;

    public static nint From(nint icon)
    {
        if (icon == 0 || !GetIconInfo(icon, out IconInfo info))
        {
            return 0;
        }
        try
        {
            BitmapData bitmap;
            if (info.Color == 0 || GetObject(info.Color, sizeof(BitmapData), &bitmap) == 0)
            {
                return 0;
            }
            uint[] pixels = Pixels(info.Color, bitmap.Width, bitmap.Height);
            if (pixels.Length == 0)
            {
                return 0;
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Grey(pixels[i]);
            }
            return Build(pixels, bitmap.Width, bitmap.Height, info.Mask);
        }
        finally
        {
            _ = DeleteObject(info.Mask);
            _ = DeleteObject(info.Color);
        }
    }

    // A pixel with no alpha (an icon without an alpha channel) stays at 0: Windows then draws it through the mask.
    private static uint Grey(uint argb)
    {
        uint a = argb >> 24;
        uint r = (argb >> 16) & 0xFF;
        uint g = (argb >> 8) & 0xFF;
        uint b = argb & 0xFF;
        uint y = ((r * 30) + (g * 59) + (b * 11)) / 100;
        return ((a * AlphaKept / 100) << 24) | (y << 16) | (y << 8) | y;
    }

    private static uint[] Pixels(nint color, int width, int height)
    {
        var pixels = new uint[width * height];
        var header = new BitmapInfoHeader { Size = (uint)sizeof(BitmapInfoHeader), Width = width, Height = -height, Planes = 1, BitCount = 32 };
        nint screen = GetDC(0);
        try
        {
            fixed (uint* bits = pixels)
            {
                return GetDIBits(screen, color, 0, (uint)height, bits, &header, DibRgbColors) == height ? pixels : [];
            }
        }
        finally
        {
            _ = ReleaseDC(0, screen);
        }
    }

    private static nint Build(uint[] pixels, int width, int height, nint mask)
    {
        nint grey;
        fixed (uint* bits = pixels)
        {
            grey = CreateBitmap(width, height, 1, 32, bits);
        }
        if (grey == 0)
        {
            return 0;
        }
        try
        {
            var next = new IconInfo { IsIcon = 1, Mask = mask, Color = grey };
            return CreateIconIndirect(&next);
        }
        finally
        {
            _ = DeleteObject(grey);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon;
        public uint HotspotX;
        public uint HotspotY;
        public nint Mask;
        public nint Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapData
    {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public ushort Planes;
        public ushort BitsPixel;
        public nint Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(nint icon, out IconInfo info);

    [LibraryImport("user32.dll")]
    private static partial nint CreateIconIndirect(IconInfo* info);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint window, nint dc);

    [LibraryImport("gdi32.dll", EntryPoint = "GetObjectW")]
    private static partial int GetObject(nint gdiObject, int size, void* buffer);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(nint dc, nint bitmap, uint start, uint lines, void* bits, BitmapInfoHeader* info, uint usage);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, void* bits);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint gdiObject);
}
