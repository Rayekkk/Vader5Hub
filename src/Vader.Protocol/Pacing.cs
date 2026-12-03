namespace Vader.Protocol;

// Timing rules for commands on the 2.4 GHz link, kept pure so the device layer only has to follow them.
public static class Pacing
{
    // The receiver drops writes sent closer than ~22 ms apart.
    public const int MinimumGapMs = 22;
    // A repeat within ~1 s got no reply while a 1.5 s gap did; 2 s keeps a margin.
    public const int RepeatWindowMs = 2000;
    // The status query sent in between must not use up the repeated command's own timeout.
    public const int SeparatorTimeoutMs = 300;

    public static int WaitBeforeSendMs(long msSinceLastSend)
    {
        if (msSinceLastSend >= MinimumGapMs)
        {
            return 0;
        }
        return (int)(MinimumGapMs - Math.Max(0, msSinceLastSend));
    }

    // The 2.4 GHz link ignores a command identical to the one just sent; a 0x10 status query in between
    // makes it go through. A status query itself is never separated: that would only repeat it.
    public static bool NeedsSeparator(ReadOnlySpan<byte> last, ReadOnlySpan<byte> next, long msSinceLastSend)
    {
        if (next.Length <= Frame.CommandIndex || next[Frame.CommandIndex] == Commands.GetStatus)
        {
            return false;
        }
        return msSinceLastSend < RepeatWindowMs && next.SequenceEqual(last);
    }
}
