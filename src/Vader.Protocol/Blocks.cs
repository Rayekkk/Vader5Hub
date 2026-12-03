namespace Vader.Protocol;

public enum BlockKind
{
    Profile,
    Lights,
    Macros,
}

// A slot's block is read with one request and answered by PacketCount replies, each
// [3] packet count, [4] packet index, [5] slot, [6..26) data. Length can be shorter than the packets carry
// (the macro blob's device-only tail is dropped; only the first 1620 bytes are ever written).
// A write is a start command per run of changed 20-byte chunks followed by one pack command per chunk (BlockWrites).
public sealed record BlockLayout(BlockKind Kind, byte ReadCommand, byte WriteStartCommand, byte WritePackCommand, int Length, int PacketCount);

public static class Blocks
{
    public const int PacketData = 20;
    public const int CountIndex = 3;
    public const int IndexIndex = 4;
    public const int SlotIndex = 5;
    public const int DataIndex = 6;

    public static readonly BlockLayout Profile = new(BlockKind.Profile, Commands.ReadProfile, Commands.WriteProfileStart, Commands.WriteProfilePack, 840, 42);
    public static readonly BlockLayout Lights = new(BlockKind.Lights, Commands.ReadLights, Commands.WriteLightsStart, Commands.WriteLightsPack, 320, 16);
    public static readonly BlockLayout Macros = new(BlockKind.Macros, Commands.ReadMacros, Commands.WriteMacrosStart, Commands.WriteMacrosPack, 1620, 83);

    public static BlockLayout Layout(BlockKind kind)
    {
        return kind switch
        {
            BlockKind.Profile => Profile,
            BlockKind.Lights => Lights,
            BlockKind.Macros => Macros,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    // The read request: [4] slot, [5] bytes per packet.
    public static byte[] ReadRequest(BlockLayout layout, int slot)
    {
        CheckSlot(slot);
        return Frame.Build(layout.ReadCommand, (byte)slot, PacketData);
    }

    // True when a reply looks like one packet of a multi-packet answer; the device layer collects these.
    public static bool IsPacket(ReadOnlySpan<byte> reply)
    {
        return reply.Length >= DataIndex + PacketData && reply[CountIndex] > 0 && reply[IndexIndex] < reply[CountIndex];
    }

    public static byte[] Assemble(BlockLayout layout, IReadOnlyList<byte[]> packets, int slot)
    {
        CheckSlot(slot);
        if (packets.Count != layout.PacketCount)
        {
            throw new InvalidDataException($"Expected {layout.PacketCount} packets, got {packets.Count}.");
        }
        var data = new byte[layout.PacketCount * PacketData];
        for (int i = 0; i < packets.Count; i++)
        {
            var packet = Frame.Normalize(packets[i]);
            if (!BelongsTo(packet, layout, i, slot))
            {
                throw new InvalidDataException($"Packet {i} is not packet {i} of slot {slot}'s {layout.Kind} block.");
            }
            packet.Slice(DataIndex, PacketData).CopyTo(data.AsSpan(i * PacketData));
        }
        return data[..layout.Length];
    }

    private static bool BelongsTo(ReadOnlySpan<byte> packet, BlockLayout layout, int index, int slot)
    {
        return packet.Length >= DataIndex + PacketData
            && packet[Frame.CommandIndex] == layout.ReadCommand
            && packet[CountIndex] == layout.PacketCount
            && packet[IndexIndex] == index
            && packet[SlotIndex] == slot;
    }

    internal static void CheckSlot(int slot)
    {
        if (slot is < 0 or >= SlotVersions.SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), $"Slots are 0..{SlotVersions.SlotCount - 1}.");
        }
    }
}
