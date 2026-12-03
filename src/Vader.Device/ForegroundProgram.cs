using System.Runtime.InteropServices;

namespace Vader.Device;

// The full path of the program whose window is in front, for the games' profiles; null when Windows does not say
// (no window, or a process this user may not query).
public static unsafe partial class ForegroundProgram
{
    private const uint QueryLimitedInformation = 0x1000;
    private const int MaxPath = 1024;

    public static string? Path()
    {
        nint window = GetForegroundWindow();
        if (window == 0 || GetWindowThreadProcessId(window, out uint id) == 0 || id == 0)
        {
            return null;
        }
        nint process = OpenProcess(QueryLimitedInformation, 0, id);
        if (process == 0)
        {
            return null;
        }
        try
        {
            char* text = stackalloc char[MaxPath];
            uint length = MaxPath;
            return QueryFullProcessImageNameW(process, 0, text, ref length) != 0 ? new string(text, 0, (int)length) : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("kernel32.dll")]
    private static partial nint OpenProcess(uint access, int inherit, uint processId);

    [LibraryImport("kernel32.dll")]
    private static partial int QueryFullProcessImageNameW(nint process, uint flags, char* name, ref uint size);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(nint handle);
}
