using Vader.Protocol;

namespace Vader.Device;

public static class CommandChannel
{
    // Space Station waits 500 ms per try.
    public const int InfoTimeoutMs = 500;

    // The command channel is chosen by usage page 0xFFA0 and confirmed by an answer to 0x01,
    // never by its MI_xx number. Null when no vendor collection answers.
    public static async Task<PadChannel?> FindAsync(IEnumerable<HidDevice> devices, CancellationToken stop)
    {
        foreach (var device in devices.Where(c => c.IsVendorChannel && c.Caps!.Value.OutputLength > 0))
        {
            var channel = TryOpen(device);
            if (channel is null)
            {
                continue;
            }
            if (await AnswersInfoAsync(channel, stop).ConfigureAwait(false))
            {
                return channel;
            }
            channel.Dispose();
        }
        return null;
    }

    private static PadChannel? TryOpen(HidDevice device)
    {
        try
        {
            return PadChannel.Open(device);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static async Task<bool> AnswersInfoAsync(PadChannel channel, CancellationToken stop)
    {
        try
        {
            return await channel.RequestAsync(Commands.Info(), InfoTimeoutMs, stop).ConfigureAwait(false) is not null;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
