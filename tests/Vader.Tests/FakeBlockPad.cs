using Vader.Protocol;
using Vader.Service;
using static Vader.Tests.TestData;

namespace Vader.Tests;

// A pad's stored slots, as the editor talks to them: A1 versions, block reads (an A7 read makes its slot active),
// chunked writes into RAM, A6 storing a new version, A2, and the hardware settings.
internal sealed class FakeBlockPad : IPadLink
{
    private readonly Dictionary<(int Slot, BlockKind Kind), byte[]> blocks = [];
    private readonly ushort[] versions = [0x1000, 0x1001, 0x1002, 0x1003];
    private byte[] hardware = Hex("5A-A5-03-01-00-FB-72-01-00-0F-00-02-11");
    private (int Slot, BlockKind Kind, int First)? writing;

    public FakeBlockPad()
    {
        byte[] profile = Blocks.Assemble(Blocks.Profile, Fixture("config-read-profile0.txt"), 0);
        byte[] lights = Blocks.Assemble(Blocks.Lights, Fixture("rgb-read-profile0.txt"), 0);
        for (int slot = 0; slot < SlotVersions.SlotCount; slot++)
        {
            blocks[(slot, BlockKind.Profile)] = (byte[])profile.Clone();
            blocks[(slot, BlockKind.Lights)] = (byte[])lights.Clone();
        }
    }

    public int Active { get; set; } = 1;
    // Packets after which acknowledgements stop, for a torn write.
    public int? AcksLeft { get; set; }
    public bool SaveAnswers { get; set; } = true;
    public List<byte> Sent { get; } = [];

    public string Name => "fake";

    public byte[] Block(int slot, BlockKind kind)
    {
        return blocks[(slot, kind)];
    }

    public ushort Version(int slot)
    {
        return versions[slot];
    }

    // Another program saved the slot.
    public void SaveElsewhere(int slot, byte[] profile)
    {
        blocks[(slot, BlockKind.Profile)] = profile;
        versions[slot]++;
    }

    public Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        byte command = frame[Frame.CommandIndex];
        Sent.Add(command);
        return Task.FromResult(Answer(command, frame.AsSpan(Frame.PayloadIndex)));
    }

    public Task<byte[][]?> RequestPacketsAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        byte command = frame[Frame.CommandIndex];
        Sent.Add(command);
        BlockLayout layout = command switch
        {
            Commands.ReadProfile => Blocks.Profile,
            Commands.ReadLights => Blocks.Lights,
            _ => Blocks.Macros,
        };
        int slot = frame[Frame.PayloadIndex];
        // A lights or profile read makes its slot active; a macros read of another slot is untested.
        Active = layout == Blocks.Macros ? Active : slot;
        return Task.FromResult<byte[][]?>(Packets(layout, slot));
    }

    public Task<PadInfo?> InfoAsync(CancellationToken stop)
    {
        throw new NotSupportedException();
    }

    public Task<bool> SetThirdPartyAsync(bool on, CancellationToken stop)
    {
        throw new NotSupportedException();
    }

    public Task<PadStatus?> StatusAsync(CancellationToken stop)
    {
        throw new NotSupportedException();
    }

    public IInputSource? OpenInput()
    {
        return null;
    }

    public void Dispose()
    {
    }

    private byte[]? Answer(byte command, ReadOnlySpan<byte> payload)
    {
        switch (command)
        {
            case Commands.ReadVersions:
                return Versions();
            case Commands.SwitchSlot:
                Active = payload[0];
                return Ack(command);
            case Commands.WriteProfileStart or Commands.WriteLightsStart:
                writing = (payload[0], command == Commands.WriteProfileStart ? BlockKind.Profile : BlockKind.Lights, payload[1]);
                return Acked(command);
            case Commands.WriteProfilePack or Commands.WriteLightsPack:
                payload.Slice(1, Blocks.PacketData).CopyTo(blocks[(writing!.Value.Slot, writing.Value.Kind)].AsSpan((writing.Value.First + payload[0]) * Blocks.PacketData));
                return Acked(command);
            case Commands.SaveNewVersion:
                versions[Active] = (ushort)(payload[0] | payload[1] << 8);
                return SaveAnswers ? Ack(command) : null;
            case HardwareSettings.ReadCommand:
                return hardware;
            default:
                return Setter(command, payload);
        }
    }

    private byte[]? Setter(byte command, ReadOnlySpan<byte> payload)
    {
        hardware = (byte[])hardware.Clone();
        switch (command)
        {
            case HardwareSettings.SleepCommand:
                hardware[9] = payload[0];
                return Ack(command);
            case HardwareSettings.ToggleCommand:
                int bit = payload[0] - 1;
                hardware[6] = (byte)(payload[1] == 1 ? hardware[6] | 1 << bit : hardware[6] & ~(1 << bit));
                return Ack(command);
            default:
                // Acknowledged but not applied.
                return Ack(command);
        }
    }

    private byte[]? Acked(byte command)
    {
        if (AcksLeft is { } left)
        {
            if (left == 0)
            {
                return null;
            }
            AcksLeft = left - 1;
        }
        return Ack(command);
    }

    private static byte[] Ack(byte command)
    {
        return Hex($"5A-A5-{command:X2}-01-00");
    }

    private byte[] Versions()
    {
        var reply = Hex("5A-A5-A1-01-00");
        reply[SlotVersions.ActiveIndex] = (byte)Active;
        for (int slot = 0; slot < versions.Length; slot++)
        {
            reply[SlotVersions.VersionsIndex + 2 * slot] = (byte)versions[slot];
            reply[SlotVersions.VersionsIndex + 2 * slot + 1] = (byte)(versions[slot] >> 8);
        }
        return reply;
    }

    private byte[][] Packets(BlockLayout layout, int slot)
    {
        byte[] data = blocks.TryGetValue((slot, layout.Kind), out var b) ? b : new byte[layout.PacketCount * Blocks.PacketData];
        var padded = new byte[layout.PacketCount * Blocks.PacketData];
        data.CopyTo(padded, 0);
        var packets = new byte[layout.PacketCount][];
        for (int i = 0; i < layout.PacketCount; i++)
        {
            var p = Hex($"5A-A5-{layout.ReadCommand:X2}");
            p[Blocks.CountIndex] = (byte)layout.PacketCount;
            p[Blocks.IndexIndex] = (byte)i;
            p[Blocks.SlotIndex] = (byte)slot;
            padded.AsSpan(i * Blocks.PacketData, Blocks.PacketData).CopyTo(p.AsSpan(Blocks.DataIndex));
            packets[i] = p;
        }
        return packets;
    }
}
