using System.Runtime.InteropServices;

namespace Vader.Device;

// Starts the program's service for the tray: the service starts on demand, so the program runs exactly while its tray
// icon does. The installer grants interactive users the right to start it.
public static partial class ServiceStart
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceStartRight = 0x0010;
    private const int ErrorServiceAlreadyRunning = 1056;

    // What happened, for the tray's log.
    public static string Run(string serviceName)
    {
        nint manager = OpenSCManagerW(null, null, ScManagerConnect);
        if (manager == 0)
        {
            return $"service manager not opened ({Marshal.GetLastPInvokeError()})";
        }
        try
        {
            nint service = OpenServiceW(manager, serviceName, ServiceStartRight);
            if (service == 0)
            {
                return $"service not opened ({Marshal.GetLastPInvokeError()})";
            }
            try
            {
                if (StartServiceW(service, 0, 0))
                {
                    return "service started";
                }
                int error = Marshal.GetLastPInvokeError();
                return error == ErrorServiceAlreadyRunning ? "service already running" : $"service not started ({error})";
            }
            finally
            {
                _ = CloseServiceHandle(service);
            }
        }
        finally
        {
            _ = CloseServiceHandle(manager);
        }
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint OpenSCManagerW(string? machine, string? database, uint access);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint OpenServiceW(nint manager, string name, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool StartServiceW(nint service, uint argumentCount, nint arguments);

    [LibraryImport("advapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseServiceHandle(nint handle);
}
