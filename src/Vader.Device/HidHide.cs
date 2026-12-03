using Nefarius.Drivers.HidHide;
using Nefarius.Drivers.HidHide.Exceptions;
using Nefarius.Utilities.DeviceManagement.Exceptions;

namespace Vader.Device;

// The HidHide settings the service reads and changes; a fake stands in for the driver in tests.
public interface IHidHide
{
    bool IsInstalled { get; }

    bool IsOperational { get; }

    bool IsActive { get; set; }

    bool IsAppListInverted { get; }

    IReadOnlyList<string> BlockedInstanceIds { get; }

    void AddBlockedInstanceId(string instanceId);

    void RemoveBlockedInstanceId(string instanceId);
}

// The installed HidHide driver, through Nefarius' MIT client (each call opens the control device). Its failures
// surface as IOException, so callers handle one kind of error.
public sealed class HidHideDriver : IHidHide
{
    private readonly HidHideControlService api = new();

    public bool IsInstalled => Call(() => api.IsInstalled);

    public bool IsOperational => Call(() => api.IsOperational);

    public bool IsActive
    {
        get => Call(() => api.IsActive);
        set => Call(() => api.IsActive = value);
    }

    public bool IsAppListInverted => Call(() => api.IsAppListInverted);

    public IReadOnlyList<string> BlockedInstanceIds => Call(() => api.BlockedInstanceIds.ToArray());

    public void AddBlockedInstanceId(string instanceId)
    {
        _ = Call(() =>
        {
            api.AddBlockedInstanceId(instanceId);
            return true;
        });
    }

    public void RemoveBlockedInstanceId(string instanceId)
    {
        _ = Call(() =>
        {
            api.RemoveBlockedInstanceId(instanceId);
            return true;
        });
    }

    private static T Call<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is HidHideException or ConfigManagerException)
        {
            throw new IOException($"HidHide: {ex.Message}", ex);
        }
    }
}
