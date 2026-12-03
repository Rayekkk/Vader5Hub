using Vader.Core.Blocks;
using Vader.Protocol;

namespace Vader.Core.Ipc;

// What a pad request returns; only the parts the request asks for are set. Bytes and Version: a block as the pad holds
// it and the slot version it was read under (also sent with Stale, so the client can rebase its draft).
public sealed record PadData(
    byte[]? Bytes = null,
    ushort? Version = null,
    SlotVersions? Slots = null,
    HardwareSettings? Hardware = null,
    IReadOnlyList<Backup>? Backups = null);

// The latest 0xEF report and how many arrived in the last second. AtUs is the service's clock when it
// arrived, in microseconds. Paced snapshots come at most ~30 times a second (enough to show); the others only go to
// clients that watch with InputFeed.Full (recording, mouse from the gyro).
public sealed record InputSnapshot(InputReport Report, int Rate, long AtUs = 0, bool Paced = true);

public sealed record PadReply(ResultKind Result, PadData? Data = null)
{
    public static readonly PadReply NoReply = new(ResultKind.NoReply);
}
