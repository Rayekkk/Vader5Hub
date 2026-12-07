using Vader.Protocol.Dock;

namespace Vader.Core.Ipc;

// The charging dock as the service sees it; absent from the status while no dock is connected. Info and Led are
// null until the dock answered them. UploadPercent is set while an animation goes to the dock. SpaceStation: Space
// Station runs and talks to the dock, so the service leaves it alone. Released: the user left the dock to another
// program, so the service has it closed.
public sealed record DockState(
    DockInfo? Info,
    DockLedConfig? Led,
    bool PadSeated,
    int? PadBattery,
    int? UploadPercent = null,
    bool SpaceStation = false,
    bool Released = false);

// What UploadDock carries: a whole animation as the dock stores it, checked before any of it is sent.
public static class DockBlob
{
    public static bool IsValid(byte[]? blob)
    {
        if (blob is null || blob.Length < 6 || blob[0] == 0)
        {
            return false;
        }
        return blob.Length == 6 + blob[5] * 3 + blob[0] * DockLayout.Count * 3;
    }
}
