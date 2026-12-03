using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Vader.Device;

// An open HID collection for overlapped reads (and writes when asked), shared so Steam can use it at the same time.
internal sealed class HidStream : IDisposable
{
    private HidStream(SafeFileHandle handle, FileStream stream, HidCaps caps)
    {
        Handle = handle;
        Stream = stream;
        Caps = caps;
    }

    public SafeFileHandle Handle { get; }
    public FileStream Stream { get; }
    public HidCaps Caps { get; }

    public static HidStream Open(HidDevice device, bool write)
    {
        uint access = write ? Native.GenericRead | Native.GenericWrite : Native.GenericRead;
        var handle = Native.CreateFile(device.Path, access, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, Native.FlagOverlapped, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new IOException($"Cannot open {device.Interface ?? device.Path}: {new Win32Exception(error).Message}");
        }
        var caps = HidDevice.ReadCaps(handle);
        if (caps is null || caps.Value.InputLength == 0)
        {
            handle.Dispose();
            throw new IOException($"{device.Interface ?? device.Path} has no input reports.");
        }
        // Buffer size 0: every read and write is one HID report.
        var stream = new FileStream(handle, write ? FileAccess.ReadWrite : FileAccess.Read, 0, isAsync: true);
        return new HidStream(handle, stream, caps.Value);
    }

    public void Dispose()
    {
        Stream.Dispose();
        Handle.Dispose();
    }
}
