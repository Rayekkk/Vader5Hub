using Vader.Core;

namespace Vader.Device;

// Read-only Plug and Play queries. Nothing here opens a device, restarts a node or changes hiding rules
// (restarting MI_00 hung the old service).
public static class DeviceTree
{
    private const int MaxDepth = 6;
    private const int MaxNodes = 32;

    // Present pad roots; null when Windows could not return the list (retry, do not treat it as empty).
    public static IReadOnlyList<string>? PadRoots()
    {
        uint flags = Native.CmGetDeviceIdListFilterEnumerator | Native.CmGetDeviceIdListFilterPresent;
        // A device arriving between both calls makes the list larger; the next scan retries.
        if (Native.CM_Get_Device_ID_List_SizeW(out uint length, "USB", flags) != Native.CrSuccess)
        {
            return null;
        }
        var buffer = new char[length];
        if (Native.CM_Get_Device_ID_ListW("USB", buffer, length, flags) != Native.CrSuccess)
        {
            return null;
        }
        return Native.SplitMultiString(buffer).Where(DevicePolicy.IsVaderRoot).ToArray();
    }

    // Instance IDs below a root with their depth (MI_00 and its IG_xx child, the HID interfaces and collections).
    public static IReadOnlyList<(int Depth, string InstanceId)> Descendants(string root)
    {
        if (Native.CM_Locate_DevNodeW(out uint node, root, 0) != Native.CrSuccess)
        {
            throw new IOException("The pad is no longer present.");
        }
        var found = new List<(int, string)>();
        Visit(node, 1, found);
        return found;
    }

    private static void Visit(uint parent, int depth, List<(int, string)> found)
    {
        if (depth > MaxDepth || found.Count > MaxNodes || Native.CM_Get_Child(out uint child, parent, 0) != Native.CrSuccess)
        {
            return;
        }
        do
        {
            var id = new char[Native.MaxDeviceIdLength + 1];
            if (Native.CM_Get_Device_IDW(child, id, id.Length, 0) == Native.CrSuccess)
            {
                found.Add((depth, new string(id).TrimEnd('\0')));
            }
            Visit(child, depth + 1, found);
        }
        while (found.Count <= MaxNodes && Native.CM_Get_Sibling(out child, child, 0) == Native.CrSuccess);
    }
}
