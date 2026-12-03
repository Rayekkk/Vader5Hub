using System.Text;

namespace Vader.Protocol;

// The 0x10 status reply. Owner is "SDL" while Steam holds the pad.
public sealed record PadStatus(bool XInput, bool RawData, bool Keyboard, bool Mouse, bool ThirdParty, string Owner)
{
    public const int FlagsIndex = 5;
    public const int OwnerIndex = 10;
    public const int OwnerEnd = 30;

    public static PadStatus Parse(ReadOnlySpan<byte> reply)
    {
        reply = Frame.Normalize(reply);
        if (reply.Length < Frame.MinimumReply || reply[Frame.CommandIndex] != Commands.GetStatus)
        {
            throw new ArgumentException("Not a 0x10 status reply.", nameof(reply));
        }
        var owner = reply[OwnerIndex..Math.Min(reply.Length, OwnerEnd)];
        int zero = owner.IndexOf((byte)0);
        if (zero >= 0)
        {
            owner = owner[..zero];
        }
        return new PadStatus(
            reply[FlagsIndex] == 1,
            reply[FlagsIndex + 1] == 1,
            reply[FlagsIndex + 2] == 1,
            reply[FlagsIndex + 3] == 1,
            reply[FlagsIndex + 4] == 1,
            Encoding.ASCII.GetString(owner));
    }
}
