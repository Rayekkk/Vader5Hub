using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Device;

namespace Vader.Agent;

// The PC side: keys and mouse on the extra keys, the gyro or a stick as a mouse and the slot per game, from the
// active slot's PcProfile in the user's pc.json. The pad's input is watched at full rate only while that profile needs
// it. All of it stops while Steam has the pad.
internal sealed class PcAgent : IDisposable
{
    private static readonly TimeSpan ForegroundLook = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ReadRetry = TimeSpan.FromMilliseconds(50);
    private const int ReadTries = 5;

    private readonly ServiceLink link;
    private readonly Action<string> log;
    private readonly PcSettingsFile file = new();
    private readonly PcInput input = new(new PcOutput());
    private readonly GameSwitch games = new();
    private readonly RestDetector rest = new(RestDetector.AutoWindowUs);
    private readonly Lock gate = new();
    private readonly FileSystemWatcher watcher;
    private readonly Timer foreground;
    // Runs only while a keyboard key is held: Windows' repeat for keys sent with SendInput.
    private readonly Timer repeat;
    private PcBinding? repeating;
    private PcSettings settings;
    private GyroBias bias;
    private PcProfile profile = PcProfile.Empty;
    private InputFeed sent = InputFeed.Off;
    private bool disposed;

    public PcAgent(ServiceLink link, Action<string> log)
    {
        this.link = link;
        this.log = log;
        settings = file.Read();
        bias = settings.Bias;
        watcher = file.Watch(Reload);
        link.Changed += Apply;
        link.InputReceived += Feed;
        foreground = new Timer(_ => LookAtForeground(), null, ForegroundLook, ForegroundLook);
        repeat = new Timer(_ => RepeatKey(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Dispose()
    {
        link.Changed -= Apply;
        link.InputReceived -= Feed;
        foreground.Dispose();
        repeat.Dispose();
        watcher.Dispose();
        // A feed, timer or file callback already waiting for the gate must not press anything again.
        lock (gate)
        {
            disposed = true;
            input.ReleaseAll();
        }
    }

    private void Reload()
    {
        // The window replaces the file as it is read; a file that stays unreadable keeps the settings in use.
        PcSettings? read = file.TryRead();
        for (int i = 1; i < ReadTries && read is null; i++)
        {
            Thread.Sleep(ReadRetry);
            read = file.TryRead();
        }
        if (read is null)
        {
            log("PC settings not read; the previous ones stay");
            return;
        }
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            settings = read;
            bias = read.Bias;
        }
        log("PC settings read");
        Apply();
    }

    private void Apply()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            // Read under the gate: Changed comes from several threads, and the last Apply must see the newest state.
            LinkState state = link.State;
            BridgeStatus? status = state.Status;
            int? slot = status is { Connected: true, SteamOwnsPad: false } ? status.ActiveSlot : null;
            profile = slot is { } s ? settings.Profile(s) : PcProfile.Empty;
            input.Use(profile, bias);
            FollowRepeat();
            bool needed = profile.Used;
            InputFeed want = needed ? InputFeed.Full : InputFeed.Off;
            // A new connection starts unwatched on the service's side.
            if (!state.Online)
            {
                sent = InputFeed.Off;
                return;
            }
            if (want == sent)
            {
                return;
            }
            sent = want;
            // Under the gate: Apply runs on several threads, and a Full and an Off sent out of order would leave the
            // service streaming (or silent) for good. Send only queues the request.
            link.Send(new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: (int)want));
        }
    }

    private void Feed(InputSnapshot snapshot)
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            input.Feed(snapshot);
            FollowRepeat();
            if (profile.Gyro is { On: true, AutoCalibrate: true } && rest.Add(snapshot.Report.Gyro, snapshot.AtUs) is { } still)
            {
                bias = still;
                input.Use(profile, bias);
            }
        }
    }

    // Under the gate. A newly pressed key starts Windows' delay again, as on a keyboard.
    private void FollowRepeat()
    {
        PcBinding? next = input.Repeating;
        if (next == repeating)
        {
            return;
        }
        repeating = next;
        if (next is null)
        {
            _ = repeat.Change(Timeout.Infinite, Timeout.Infinite);
            return;
        }
        (int delay, int speed) = PcOutput.KeyboardRepeat();
        (TimeSpan first, TimeSpan every) = KeyRepeatTiming.From(delay, speed);
        _ = repeat.Change(first, every);
    }

    private void RepeatKey()
    {
        lock (gate)
        {
            if (!disposed)
            {
                input.Repeat();
            }
        }
    }

    private void LookAtForeground()
    {
        string? path = ForegroundProgram.Path();
        int? target;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            BridgeStatus? status = link.State.Status;
            // While Steam has the pad the slot stays as it is, like every setting but the lights and vibration.
            if (status is { SteamOwnsPad: true })
            {
                return;
            }
            target = games.Decide(path, status is { Connected: true } ? status.ActiveSlot : null, settings);
        }
        if (target is { } slot)
        {
            log($"game profile: {Path.GetFileName(path)} -> slot {slot + 1}");
            link.Send(new Request(IpcProtocol.Version, 0, RequestKind.SwitchSlot, Slot: slot), SwitchDone);
        }
    }

    private void SwitchDone(ResultKind result)
    {
        if (result == ResultKind.Ok)
        {
            return;
        }
        lock (gate)
        {
            games.Failed();
        }
    }
}
