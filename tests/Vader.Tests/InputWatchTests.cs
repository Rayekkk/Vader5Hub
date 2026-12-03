using Vader.Protocol;
using Vader.Service;

namespace Vader.Tests;

public class InputWatchTests
{
    [Fact]
    public async Task An_unanswered_raw_switch_on_is_sent_again_on_the_next_steps_while_the_stream_is_read()
    {
        var pad = new FakePad { Answers = false, Input = new FakeInput() };
        var log = new ListLog();
        using var watch = new InputWatch(log);
        watch.Want(true);

        await watch.UpdateAsync(pad, ready: true, steamOwns: false, CancellationToken.None);
        Assert.Contains("open input", pad.Sent);
        Assert.Contains("input stream watched", log.Lines);
        await watch.UpdateAsync(pad, ready: true, steamOwns: false, CancellationToken.None);
        pad.Answers = true;
        await watch.UpdateAsync(pad, ready: true, steamOwns: false, CancellationToken.None);
        await watch.UpdateAsync(pad, ready: true, steamOwns: false, CancellationToken.None);

        string setStatus = $"0x{Commands.SetStatus:X2}";
        Assert.Equal(3, pad.Sent.Count(c => c == setStatus));
        Assert.Contains("raw data switched on, try 3", log.Lines);
    }

    [Fact]
    public async Task A_pad_that_never_answers_gets_five_tries_and_a_log_line()
    {
        var pad = new FakePad { Answers = false, Input = new FakeInput() };
        var log = new ListLog();
        using var watch = new InputWatch(log);
        watch.Want(true);

        for (int step = 0; step < 8; step++)
        {
            await watch.UpdateAsync(pad, ready: true, steamOwns: false, CancellationToken.None);
        }

        Assert.Equal(5, pad.Sent.Count(c => c == $"0x{Commands.SetStatus:X2}"));
        Assert.Contains("raw data switch-on got no reply in 5 tries", log.Lines);
    }
}
