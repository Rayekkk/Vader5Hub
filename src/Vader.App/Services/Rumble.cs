using Vader.Device;

namespace Vader.App.Services;

// The vibration test: a pulse through Windows' own XInput rumble, the way a game asks for it, never a command to the
// pad. False when Windows shows no Xbox pad (hidden for Steam).
public interface IRumble
{
    Task<bool> PulseAsync(double strength, TimeSpan length, CancellationToken cancel);
}

public sealed class XInputTest : IRumble
{
    public Task<bool> PulseAsync(double strength, TimeSpan length, CancellationToken cancel)
    {
        return XInputRumble.PulseAsync(strength, strength, length, cancel);
    }
}
