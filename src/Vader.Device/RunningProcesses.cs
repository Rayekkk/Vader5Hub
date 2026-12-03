namespace Vader.Device;

// Which of a few programs run, from one NtQuerySystemInformation call into a buffer kept between calls: no Process
// objects and no strings per process. About 1.5 ms of kernel time with 400 processes, where a Toolhelp snapshot and
// walk measured ~8 ms, which matters at two scans a second. Not thread-safe: one caller, the session loop.
public sealed unsafe class RunningProcesses
{
    private const int SystemProcessInformation = 5;
    private const int StatusSuccess = 0;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    // SYSTEM_PROCESS_INFORMATION (winternl.h): NextEntryOffset, NumberOfThreads, 48 reserved bytes, ImageName.
    private const int ImageNameOffset = 56;
    private const int InitialBytes = 512 * 1024;
    // Room for processes started between the size query and the next call.
    private const int SlackBytes = 64 * 1024;
    private const int Attempts = 3;

    private byte[] buffer = new byte[InitialBytes];

    // Sets found[i] when a process with the image name names[i] (e.g. "steam.exe") runs. False when Windows gave
    // no list; found is then left unchanged.
    public bool Find(ReadOnlySpan<string> names, Span<bool> found)
    {
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            int needed;
            fixed (byte* start = buffer)
            {
                int status = Native.NtQuerySystemInformation(SystemProcessInformation, start, buffer.Length, out needed);
                if (status == StatusSuccess)
                {
                    Walk(start, names, found);
                    return true;
                }
                if (status != StatusInfoLengthMismatch)
                {
                    return false;
                }
            }
            buffer = new byte[needed + SlackBytes];
        }
        return false;
    }

    private static void Walk(byte* entry, ReadOnlySpan<string> names, Span<bool> found)
    {
        found.Clear();
        while (true)
        {
            var image = (Native.UnicodeString*)(entry + ImageNameOffset);
            var exe = new ReadOnlySpan<char>(image->Buffer, image->Length / sizeof(char));
            for (int i = 0; i < names.Length; i++)
            {
                found[i] |= exe.Equals(names[i], StringComparison.OrdinalIgnoreCase);
            }
            uint next = *(uint*)entry;
            if (next == 0)
            {
                return;
            }
            entry += next;
        }
    }
}
