namespace Vader.Protocol;

// How a reply's checksum compares with the expected one.
public enum ReplyChecksum
{
    Valid,
    // Over the dongle the receiver writes its firmware into [17..18] of a 0x01 reply after the pad summed it.
    ValidWithoutReceiverBytes,
    Invalid,
    TooShort,
}

// The "5A A5" command frame without the HID report ID, which the device layer prepends:
// [0..1] 5A A5, [2] command, [3] payload length + 2, payload, then the byte sum of [2 .. 2 + length).
// Replies use the same offsets once a leading report ID is dropped.
public static class Frame
{
    public const int Length = 32;
    public const byte Magic0 = 0x5A;
    public const byte Magic1 = 0xA5;
    public const int CommandIndex = 2;
    public const int LengthIndex = 3;
    public const int PayloadIndex = 4;
    public const int MaxPayload = Length - PayloadIndex - 1;
    // Shorter input reports cannot be a reply: the old service saw none below this.
    public const int MinimumReply = 12;
    // The reply checksum covers [2..30] and sits in [31].
    public const int ReplyChecksumIndex = 31;

    // 0x1F enters firmware upgrade mode; 0xF0 is ADC calibration; 0xFA, 0xFD, 0xFE are factory commands.
    private static ReadOnlySpan<byte> Forbidden => [0x1F, 0xF0, 0xFA, 0xFD, 0xFE];

    public static bool IsForbidden(byte command)
    {
        return Forbidden.Contains(command);
    }

    public static byte[] Build(byte command, params ReadOnlySpan<byte> payload)
    {
        if (IsForbidden(command))
        {
            throw new ArgumentException($"Command 0x{command:X2} is never sent.", nameof(command));
        }
        if (payload.Length > MaxPayload)
        {
            throw new ArgumentException($"A payload of {payload.Length} bytes does not fit a {Length}-byte frame.", nameof(payload));
        }
        var frame = new byte[Length];
        frame[0] = Magic0;
        frame[1] = Magic1;
        frame[CommandIndex] = command;
        frame[LengthIndex] = (byte)(payload.Length + 2);
        payload.CopyTo(frame.AsSpan(PayloadIndex));
        int end = CommandIndex + frame[LengthIndex];
        frame[end] = Sum(frame.AsSpan(CommandIndex, frame[LengthIndex]));
        return frame;
    }

    // Bytes of the frame that carry data: magic, command, length, payload and checksum.
    public static int UsedLength(ReadOnlySpan<byte> frame)
    {
        return CommandIndex + frame[LengthIndex] + 1;
    }

    public static byte Sum(ReadOnlySpan<byte> bytes)
    {
        byte sum = 0;
        foreach (byte b in bytes)
        {
            sum += b;
        }
        return sum;
    }

    // An input report as Windows delivers it, with or without a leading report ID, starting at 5A A5.
    public static ReadOnlySpan<byte> Normalize(ReadOnlySpan<byte> report)
    {
        if (report.Length > 0 && report[0] != Magic0)
        {
            return report[1..];
        }
        return report;
    }

    // The reply to a command, matched by its command byte; empty when the report is something else.
    // With requireChecksum an Invalid or TooShort reply is dropped, except 0x01 (its checksum rule is not settled).
    public static ReadOnlySpan<byte> MatchReply(ReadOnlySpan<byte> report, byte command, bool requireChecksum = false)
    {
        var reply = Normalize(report);
        bool matches = reply.Length >= MinimumReply && reply[0] == Magic0 && reply[1] == Magic1 && reply[CommandIndex] == command;
        if (!matches)
        {
            return default;
        }
        if (requireChecksum && command != Commands.GetInfo && CheckReply(reply) is ReplyChecksum.Invalid or ReplyChecksum.TooShort)
        {
            return default;
        }
        return reply;
    }

    public static ReplyChecksum CheckReply(ReadOnlySpan<byte> reply)
    {
        if (reply.Length < Length)
        {
            return ReplyChecksum.TooShort;
        }
        byte sum = Sum(reply[CommandIndex..ReplyChecksumIndex]);
        if (sum == reply[ReplyChecksumIndex])
        {
            return ReplyChecksum.Valid;
        }
        byte withoutReceiver = (byte)(sum - reply[PadInfo.ReceiverFirmwareIndex] - reply[PadInfo.ReceiverFirmwareIndex + 1]);
        if (reply[CommandIndex] == Commands.GetInfo && withoutReceiver == reply[ReplyChecksumIndex])
        {
            return ReplyChecksum.ValidWithoutReceiverBytes;
        }
        return ReplyChecksum.Invalid;
    }
}
