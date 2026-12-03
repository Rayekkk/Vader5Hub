namespace Vader.Protocol;

// The 0xA1 reply, the active slot in [5] and a little-endian version per slot from [6].
// Values 4..7 in [5] may be a second bank, so ActiveRaw is kept as the pad sent it, never folded.
public sealed record SlotVersions(byte ActiveRaw, IReadOnlyList<ushort> Versions)
{
    public const int SlotCount = 4;
    public const int ActiveIndex = 5;
    public const int VersionsIndex = 6;

    // The active slot when ActiveRaw is one of the four known slots; null otherwise.
    public int? ActiveSlot => ActiveRaw < SlotCount ? ActiveRaw : null;

    public static SlotVersions Parse(ReadOnlySpan<byte> reply)
    {
        reply = Frame.Normalize(reply);
        if (reply.Length < VersionsIndex + 2 * SlotCount || reply[Frame.CommandIndex] != Commands.ReadVersions)
        {
            throw new ArgumentException("Not a 0xA1 versions reply.", nameof(reply));
        }
        var versions = new ushort[SlotCount];
        for (int slot = 0; slot < SlotCount; slot++)
        {
            int at = VersionsIndex + 2 * slot;
            versions[slot] = (ushort)(reply[at] | reply[at + 1] << 8);
        }
        return new SlotVersions(reply[ActiveIndex], versions);
    }
}
