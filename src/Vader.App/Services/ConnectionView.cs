using Vader.Core.Ipc;

namespace Vader.App.Services;

// One set of pages' view of the connection. The view models subscribe here, not to the connection, so pages rebuilt in
// another language drop the old ones' subscriptions by detaching their view.
internal sealed class ConnectionView : IBridgeConnection
{
    private readonly IBridgeConnection inner;

    public ConnectionView(IBridgeConnection inner)
    {
        this.inner = inner;
        inner.StateChanged += OnStateChanged;
        inner.InputReceived += OnInputReceived;
    }

    public event Action<ServiceState>? StateChanged;

    public event Action<InputSnapshot>? InputReceived;

    public ServiceState State => inner.State;

    public Task<ServerMessage> SendAsync(Request request)
    {
        return inner.SendAsync(request);
    }

    public void Detach()
    {
        inner.StateChanged -= OnStateChanged;
        inner.InputReceived -= OnInputReceived;
    }

    private void OnStateChanged(ServiceState state)
    {
        StateChanged?.Invoke(state);
    }

    private void OnInputReceived(InputSnapshot snapshot)
    {
        InputReceived?.Invoke(snapshot);
    }
}
