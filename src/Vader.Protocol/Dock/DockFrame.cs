namespace Vader.Protocol.Dock;

// The Charging Dock 2 Pro frames as the pad's: 5A A5, command, length (command through payload), payload, and the
// byte sum of command, length and payload. Built without the report ID and padding, which the device layer adds.
// Replies keep the same offsets; 0xEF reports come unasked.
public static class DockFrame
{
    public const byte Status = 0xEF;
    public const int MinimumReply = 5;

    // Only commands Space Station itself sends to the dock. Among the others 0xE0 enters the dock's firmware upgrade
    // mode, 0xFE rewrites its device type and 0xAF resets its stored config.
    private static ReadOnlySpan<byte> Allowed =>
    [
        DockCommands.Heartbeat, DockCommands.Name, DockCommands.Uid, DockCommands.ReadLed,
        DockCommands.SleepWhileCharging, DockCommands.LightingSync, DockCommands.LightsOffWithPc, DockCommands.BatteryAnimation,
        DockCommands.UploadStart, DockCommands.UploadPack,
    ];

    public static bool IsAllowed(byte command)
    {
        return Allowed.Contains(command);
    }

    public static byte[] Build(byte command, params ReadOnlySpan<byte> payload)
    {
        if (!IsAllowed(command))
        {
            throw new ArgumentException($"Command 0x{command:X2} is never sent to the dock.", nameof(command));
        }
        var frame = new byte[payload.Length + 5];
        frame[0] = Frame.Magic0;
        frame[1] = Frame.Magic1;
        frame[2] = command;
        frame[3] = (byte)(payload.Length + 2);
        payload.CopyTo(frame.AsSpan(4));
        frame[^1] = Frame.Sum(frame.AsSpan(2, payload.Length + 2));
        return frame;
    }

    // The command a reply answers; null when it is not a 5A A5 frame.
    public static byte? CommandOf(ReadOnlySpan<byte> reply)
    {
        if (reply.Length < MinimumReply || reply[0] != Frame.Magic0 || reply[1] != Frame.Magic1)
        {
            return null;
        }
        return reply[2];
    }
}
