using Vader.Protocol.Dock;

namespace Vader.Service;

// Stores an animation in the dock: 0x61, then each 50-byte 0x62 pack once the previous one was acknowledged. Unlike
// Space Station, a pack that gets no reply ends the upload: the dock would otherwise hold a broken animation without
// anyone knowing.
internal sealed class DockUpload(IDockLink dock, Action<int> progress)
{
    // Space Station waits 500 ms for the start and 1000 ms for each pack, three times each.
    private const int StartTimeoutMs = 500;
    private const int PackTimeoutMs = 1000;
    private const int Attempts = 3;
    // Progress is reported in steps of this many percent, so a long upload does not flood the clients.
    private const int ProgressStep = 2;

    public string Failure { get; private set; } = "";

    public async Task<bool> SendAsync(byte[] blob, CancellationToken cancel)
    {
        var frames = DockAnimation.Upload(blob);
        int shown = -1;
        for (int i = 0; i < frames.Count; i++)
        {
            int timeout = i == 0 ? StartTimeoutMs : PackTimeoutMs;
            if (await dock.RequestAsync(frames[i], timeout, Attempts, cancel).ConfigureAwait(false) is null)
            {
                Failure = i == 0 ? "no reply to the start" : $"no reply to pack {i} of {frames.Count - 1}";
                return false;
            }
            int percent = (i + 1) * 100 / frames.Count;
            if (percent - shown >= ProgressStep || i == frames.Count - 1)
            {
                shown = percent;
                progress(percent);
            }
        }
        return true;
    }
}
