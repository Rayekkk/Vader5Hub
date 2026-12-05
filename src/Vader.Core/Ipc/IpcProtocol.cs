namespace Vader.Core.Ipc;

// The channel between the service and its clients (tray agent, settings window).
public static class IpcProtocol
{
    // Both sides must match exactly; a mismatch is answered with ResultKind.UnsupportedVersion, never a crash.
    public const int Version = 3;

    // Distinct from the pipe of earlier versions ("VaderInputBridge").
    public const string PipeName = "Vader5Hub.Channel";

    // Status and replies are a few hundred bytes; a dock animation of 255 frames is ~124 kB, ~166 kB as JSON.
    // Anything far larger is a broken or hostile peer.
    public const int MaxFrameBytes = 256 * 1024;
}
