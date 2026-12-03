namespace Vader.Core.Ipc;

// The channel between the service and its clients (tray agent, settings window).
public static class IpcProtocol
{
    // Both sides must match exactly; a mismatch is answered with ResultKind.UnsupportedVersion, never a crash.
    public const int Version = 2;

    // Distinct from the pipe of earlier versions ("VaderInputBridge").
    public const string PipeName = "Vader5Hub.Channel";

    // Status and replies are a few hundred bytes; anything far larger is a broken or hostile peer.
    public const int MaxFrameBytes = 64 * 1024;
}
