using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Vader.Device;

// The settings window seen from outside: a second start brings the first window to the front instead of opening
// another one, and the tray's Exit closes it.
public static partial class WindowFront
{
    private const int SwRestore = 9;
    private const uint WmClose = 0x0010;

    // False when no other copy has a window yet.
    public static bool BringOther()
    {
        using Process self = Process.GetCurrentProcess();
        foreach (Process other in Process.GetProcessesByName(self.ProcessName))
        {
            using (other)
            {
                nint window = other.Id == self.Id ? 0 : other.MainWindowHandle;
                if (window != 0)
                {
                    _ = ShowWindow(window, SwRestore);
                    _ = SetForegroundWindow(window);
                    return true;
                }
            }
        }
        return false;
    }

    // Asks every window of the named program to close, as its close button would (the tray's Exit).
    public static void CloseAll(string processName)
    {
        foreach (Process other in Process.GetProcessesByName(processName))
        {
            using (other)
            {
                if (other.MainWindowHandle != 0)
                {
                    _ = PostMessageW(other.MainWindowHandle, WmClose, 0, 0);
                }
            }
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);
}
