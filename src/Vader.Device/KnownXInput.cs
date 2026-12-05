using System.Text.Json;

namespace Vader.Device;

// The pad's XInput instance IDs as last hidden. Windows gives them back unchanged on each reconnect to the same
// port (the IG_ child alternates between IG_00 and IG_01), so a rule over them can be in place before the pad
// appears: Steam opens a visible XInput pad within about a second of it appearing and keeps it until it reconnects.
internal sealed class KnownXInput
{
    // DevicePolicy refuses larger rules; a set that grows past it starts again from the pad as it is now.
    private const int MaxInstances = 16;

    public string Root { get; set; } = "";

    public string[] Instances { get; set; } = [];

    // Null when nothing was stored or the file cannot be parsed; the caller then waits for the pad.
    public static KnownXInput? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            var known = JsonSerializer.Deserialize(File.ReadAllText(path), HideJournalJson.Default.KnownXInput);
            return known is { Root: not null, Instances.Length: > 0 } ? known : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Adds the instances to those stored for the same root, so both IG_ children are covered.
    public static void Remember(string path, string root, IReadOnlyCollection<string> instances)
    {
        var previous = Read(path);
        string[] merged = previous is not null && string.Equals(previous.Root, root, StringComparison.OrdinalIgnoreCase)
            ? [.. previous.Instances.Union(instances, StringComparer.OrdinalIgnoreCase)]
            : [.. instances];
        var known = new KnownXInput { Root = root, Instances = merged.Length <= MaxInstances ? merged : [.. instances] };
        File.WriteAllText(path, JsonSerializer.Serialize(known, HideJournalJson.Default.KnownXInput));
    }
}
