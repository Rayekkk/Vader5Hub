using Vader.Core.PcSide;

namespace Vader.App.Services;

// PC settings kept in memory: renders and tests, which must not touch the user's pc.json.
public sealed class MemoryPcStore(PcSettings? start = null) : IPcStore
{
    public PcSettings Stored { get; private set; } = start ?? PcSettings.Default;

    public PcSettings Read()
    {
        return Stored;
    }

    public bool Write(PcSettings settings)
    {
        Stored = settings;
        return true;
    }
}
