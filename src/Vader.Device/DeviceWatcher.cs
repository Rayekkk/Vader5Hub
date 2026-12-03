using System.Runtime.InteropServices;
using Vader.Core;

namespace Vader.Device;

// Pad arrival and removal from Configuration Manager callbacks: no polling and no window, so it works in a service.
// Changed runs on a Configuration Manager thread and must return quickly.
public sealed unsafe partial class DeviceWatcher : IDisposable
{
    // The pad is USB 37D7:2401 on the cable and on the dongle.
    private const string PadHardwareId = "VID_37D7&PID_2401";
    private const int FilterTypeDeviceInterface = 0;
    private const int ActionInterfaceArrival = 0;
    private const int ActionInterfaceRemoval = 1;
    // CM_NOTIFY_EVENT_DATA: FilterType, Reserved, ClassGuid, then the symbolic link.
    private const int SymbolicLinkOffset = 24;
    private static readonly Guid HidInterfaceClass = new("4D1E55B2-F16F-11CF-88CB-001111000030");

    private readonly ILog log;
    private readonly Action changed;
    private readonly GCHandle<DeviceWatcher> self;
    private readonly nint registration;

    public DeviceWatcher(ILog log, Action changed)
    {
        this.log = log;
        this.changed = changed;
        self = new GCHandle<DeviceWatcher>(this);
        var filter = new NotifyFilter
        {
            Size = (uint)sizeof(NotifyFilter),
            FilterType = FilterTypeDeviceInterface,
            ClassGuid = HidInterfaceClass,
        };
        nint context = GCHandle<DeviceWatcher>.ToIntPtr(self);
        uint result = CM_Register_Notification(&filter, context, &OnEvent, out registration);
        log.Write(result == 0 ? "watching HID arrivals" : $"CM_Register_Notification failed: CONFIGRET {result}");
    }

    public void Dispose()
    {
        // Unregistering waits for callbacks in flight, so the handle is unused once it returns.
        if (registration != 0)
        {
            _ = CM_Unregister_Notification(registration);
        }
        self.Dispose();
    }

    [UnmanagedCallersOnly]
    private static uint OnEvent(nint notification, nint context, int action, nint eventData, uint eventDataSize)
    {
        if (action is not (ActionInterfaceArrival or ActionInterfaceRemoval))
        {
            return 0;
        }
        var link = new string((char*)(eventData + SymbolicLinkOffset));
        if (!link.Contains(PadHardwareId, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
        string what = action == ActionInterfaceArrival ? "pad interface arrived" : "pad interface removed";
        DeviceWatcher watcher = GCHandle<DeviceWatcher>.FromIntPtr(context).Target;
        watcher.log.Write($"{what}: {link}");
        watcher.changed();
        return 0;
    }

    // CM_NOTIFY_FILTER: the union is sized by DeviceInstance.InstanceId (200 WCHARs), 416 bytes in all.
    [StructLayout(LayoutKind.Sequential, Size = 416)]
    private struct NotifyFilter
    {
        public uint Size;
        public uint Flags;
        public int FilterType;
        public uint Reserved;
        public Guid ClassGuid;
    }

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Register_Notification(NotifyFilter* filter, nint context, delegate* unmanaged<nint, nint, int, nint, uint, uint> callback, out nint notification);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Unregister_Notification(nint notification);
}
