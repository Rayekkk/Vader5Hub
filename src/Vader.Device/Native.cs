using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Vader.Device;

// Every Win32 call of the new build. Nothing here keeps state.
internal static partial class Native
{
    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint ShareReadWrite = 3;
    public const uint OpenExisting = 3;
    public const uint FlagOverlapped = 0x40000000;
    public const int HidpStatusSuccess = 0x110000;
    public const int CrSuccess = 0;
    public const uint CmGetDeviceInterfaceListPresent = 0;
    public const uint CmGetDeviceIdListFilterEnumerator = 0x1;
    public const uint CmGetDeviceIdListFilterPresent = 0x100;
    public const int MaxDeviceIdLength = 200;

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct HidpCaps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        public fixed ushort Reserved[17];
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    // UNICODE_STRING.
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public char* Buffer;
    }

    [LibraryImport("hid.dll")]
    public static partial void HidD_GetHidGuid(out Guid guid);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HidD_FreePreparsedData(IntPtr data);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HidD_FlushQueue(SafeFileHandle handle);

    [LibraryImport("hid.dll")]
    public static partial int HidP_GetCaps(IntPtr data, out HidpCaps caps);

    // HIDP_VALUE_CAPS and HIDP_BUTTON_CAPS are both 72 bytes; the report ID is the byte at offset 2.
    public const int HidpCapsEntryBytes = 72;
    public const int HidpReportIdOffset = 2;
    public const int HidpOutput = 1;

    [LibraryImport("hid.dll")]
    public static partial int HidP_GetValueCaps(int reportType, [Out] byte[] caps, ref ushort length, IntPtr data);

    [LibraryImport("hid.dll")]
    public static partial int HidP_GetButtonCaps(int reportType, [Out] byte[] caps, ref ushort length, IntPtr data);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    public static partial SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid guid, string? device, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CM_Get_Device_Interface_ListW(ref Guid guid, string? device, [Out] char[] buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CM_Locate_DevNodeW(out uint node, string instance, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial int CM_Get_Child(out uint child, uint parent, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial int CM_Get_Sibling(out uint sibling, uint node, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CM_Get_Device_IDW(uint node, [Out] char[] buffer, int length, uint flags);

    [LibraryImport("ntdll.dll")]
    public static unsafe partial int NtQuerySystemInformation(int informationClass, byte* information, int length, out int returnLength);

    // A null-separated, double-null-terminated list as cfgmgr32 returns it.
    public static string[] SplitMultiString(char[] buffer)
    {
        return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }
}
