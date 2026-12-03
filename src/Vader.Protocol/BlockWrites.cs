namespace Vader.Protocol;

// Writing a slot's block the way Space Station does: only the 20-byte chunks that differ, each run of
// consecutive chunks as one start command [slot, first chunk, count, 20] followed by one pack command
// [index within the run, 20 data bytes] per chunk. A save then stores the active slot in flash.
public static class BlockWrites
{
    // The profile's data version, little-endian; a save sets it.
    public const int DataVersionIndex = 225;
    // The first two bytes are the block's format (minor, major); a write never changes them.
    public const int FormatBytes = 2;

    public static IReadOnlyList<byte[]> Changes(BlockLayout layout, int slot, ReadOnlySpan<byte> current, ReadOnlySpan<byte> desired)
    {
        Blocks.CheckSlot(slot);
        CheckWritable(layout, current, desired);
        var commands = new List<byte[]>();
        int chunks = layout.Length / Blocks.PacketData;
        int first = 0;
        while (first < chunks)
        {
            if (SameChunk(current, desired, first))
            {
                first++;
                continue;
            }
            int count = 1;
            while (first + count < chunks && !SameChunk(current, desired, first + count))
            {
                count++;
            }
            AddRun(commands, layout, slot, desired, first, count);
            first += count;
        }
        return commands;
    }

    // A2 makes a slot the active one.
    public static byte[] Switch(int slot)
    {
        Blocks.CheckSlot(slot);
        return Frame.Build(Commands.SwitchSlot, (byte)slot);
    }

    // A6 stores the active slot under a version different from its current one, as Space Station
    // picks it; the pad may take up to 10 s to answer.
    public static byte[] SaveNewVersion(ushort current, Random random)
    {
        int version;
        do
        {
            version = random.Next(0xFFFF);
        }
        while (version == current);
        return Frame.Build(Commands.SaveNewVersion, (byte)version, (byte)(version >> 8));
    }

    // Vader5-Control stores with AA and the version unchanged.
    public static byte[] SaveSameVersion(ushort version)
    {
        return Frame.Build(Commands.SaveSameVersion, (byte)version, (byte)(version >> 8));
    }

    public static ushort DataVersion(ReadOnlySpan<byte> profile)
    {
        return (ushort)(profile[DataVersionIndex] | profile[DataVersionIndex + 1] << 8);
    }

    // Whether a read-back shows what was written; a profile's data version is the save's to set.
    public static bool Matches(BlockLayout layout, ReadOnlySpan<byte> desired, ReadOnlySpan<byte> readBack)
    {
        if (desired.Length != layout.Length || readBack.Length != layout.Length)
        {
            return false;
        }
        if (layout.Kind != BlockKind.Profile)
        {
            return desired.SequenceEqual(readBack);
        }
        int end = DataVersionIndex + 2;
        return desired[..DataVersionIndex].SequenceEqual(readBack[..DataVersionIndex]) && desired[end..].SequenceEqual(readBack[end..]);
    }

    private static void CheckWritable(BlockLayout layout, ReadOnlySpan<byte> current, ReadOnlySpan<byte> desired)
    {
        // A macro blob goes out only as MacroBlob builds it, within Space Station's limits.
        if (layout.Kind == BlockKind.Macros && !MacroBlob.IsCanonical(desired))
        {
            throw new ArgumentException("The macro blob is not one MacroBlob builds.");
        }
        if (current.Length != layout.Length || desired.Length != layout.Length)
        {
            throw new ArgumentException($"A {layout.Kind} block is {layout.Length} bytes.");
        }
        if (!current[..FormatBytes].SequenceEqual(desired[..FormatBytes]))
        {
            throw new ArgumentException("The block's format differs from the pad's.");
        }
    }

    private static bool SameChunk(ReadOnlySpan<byte> current, ReadOnlySpan<byte> desired, int chunk)
    {
        int at = chunk * Blocks.PacketData;
        return current.Slice(at, Blocks.PacketData).SequenceEqual(desired.Slice(at, Blocks.PacketData));
    }

    private static void AddRun(List<byte[]> commands, BlockLayout layout, int slot, ReadOnlySpan<byte> desired, int first, int count)
    {
        commands.Add(Frame.Build(layout.WriteStartCommand, (byte)slot, (byte)first, (byte)count, Blocks.PacketData));
        var pack = new byte[1 + Blocks.PacketData];
        for (int k = 0; k < count; k++)
        {
            pack[0] = (byte)k;
            desired.Slice((first + k) * Blocks.PacketData, Blocks.PacketData).CopyTo(pack.AsSpan(1));
            commands.Add(Frame.Build(layout.WritePackCommand, pack));
        }
    }
}
