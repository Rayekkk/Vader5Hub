using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Vader.Device;

public readonly record struct HidCaps(ushort UsagePage, ushort Usage, int InputLength, int OutputLength, int FeatureLength, ushort OutputValueCaps = 0, ushort OutputButtonCaps = 0);

// One HID top-level collection of the pad. Interface is "MI_01" style, Collection "COL02" when the interface has
// several; Caps is null (with Error) when Windows would not describe it.
public sealed record HidDevice(string Path, string? Interface, string? Collection, HidCaps? Caps, string? Error)
{
    public const ushort VendorId = 0x37D7;
    public const ushort ProductId = 0x2401;
    // The command channel is the vendor collection on usage page 0xFFA0, whichever MI_xx it sits on.
    public const ushort VendorUsagePage = 0xFFA0;
    private const string HardwareId = "vid_37d7&pid_2401";

    public bool IsVendorChannel => Caps?.UsagePage == VendorUsagePage;

    // Every HID collection of every present pad. Opens each with no access rights, which reads the descriptor
    // through the HID class driver and sends nothing to the pad.
    public static IReadOnlyList<HidDevice> Enumerate()
    {
        return Enumerate(HardwareId);
    }

    // Every collection whose path contains the given "vid_xxxx&pid_xxxx" text (a prefix of it matches a family).
    public static IReadOnlyList<HidDevice> Enumerate(string hardwareId)
    {
        Native.HidD_GetHidGuid(out Guid hid);
        if (Native.CM_Get_Device_Interface_List_SizeW(out uint length, ref hid, null, Native.CmGetDeviceInterfaceListPresent) != Native.CrSuccess || length <= 1)
        {
            return [];
        }
        var buffer = new char[length];
        if (Native.CM_Get_Device_Interface_ListW(ref hid, null, buffer, length, Native.CmGetDeviceInterfaceListPresent) != Native.CrSuccess)
        {
            return [];
        }
        return Native.SplitMultiString(buffer)
            .Where(p => p.Contains(hardwareId, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(Describe)
            .ToArray();
    }

    private static HidDevice Describe(string path)
    {
        using var handle = Native.CreateFile(path, 0, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return new HidDevice(path, Part(path, "&mi_"), Part(path, "&col"), null, new Win32Exception(Marshal.GetLastPInvokeError()).Message);
        }
        var caps = ReadCaps(handle);
        return new HidDevice(path, Part(path, "&mi_"), Part(path, "&col"), caps, caps is null ? "no HID capabilities" : null);
    }

    internal static HidCaps? ReadCaps(SafeFileHandle handle)
    {
        if (!Native.HidD_GetPreparsedData(handle, out IntPtr data))
        {
            return null;
        }
        try
        {
            if (Native.HidP_GetCaps(data, out var caps) != Native.HidpStatusSuccess)
            {
                return null;
            }
            return new HidCaps(caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength, caps.FeatureReportByteLength,
                caps.NumberOutputValueCaps, caps.NumberOutputButtonCaps);
        }
        finally
        {
            Native.HidD_FreePreparsedData(data);
        }
    }

    // The ID of the collection's output report: 0 when it has none, else the first one its descriptor declares.
    internal static byte OutputReportId(SafeFileHandle handle, HidCaps caps)
    {
        if (!Native.HidD_GetPreparsedData(handle, out IntPtr data))
        {
            return 0;
        }
        try
        {
            return FirstId(data, caps, values: true) ?? FirstId(data, caps, values: false) ?? 0;
        }
        finally
        {
            Native.HidD_FreePreparsedData(data);
        }
    }

    private static byte? FirstId(IntPtr data, HidCaps caps, bool values)
    {
        ushort count = values ? caps.OutputValueCaps : caps.OutputButtonCaps;
        if (count == 0)
        {
            return null;
        }
        var buffer = new byte[count * Native.HidpCapsEntryBytes];
        int status = values
            ? Native.HidP_GetValueCaps(Native.HidpOutput, buffer, ref count, data)
            : Native.HidP_GetButtonCaps(Native.HidpOutput, buffer, ref count, data);
        return status == Native.HidpStatusSuccess && count > 0 ? buffer[Native.HidpReportIdOffset] : null;
    }

    // "&mi_01" in "...vid_37d7&pid_2401&mi_01&col02#..." gives "MI_01"; null when absent.
    private static string? Part(string path, string marker)
    {
        int at = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return null;
        }
        var rest = path.AsSpan(at + 1);
        int end = rest.IndexOfAny('&', '#', '\\');
        var part = end < 0 ? rest : rest[..end];
        return part.ToString().ToUpperInvariant();
    }
}
