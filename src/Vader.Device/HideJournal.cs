using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vader.Device;

// What the service changed in HidHide, written before the change so a crash can be undone on the next start.
internal sealed class HideJournal
{
    public string AppPath { get; set; } = "";

    public string Root { get; set; } = "";

    // Every instance the rule covers, including ones that were blocked before it.
    public string[] Instances { get; set; } = [];

    // Only these are removed again: the rest belonged to HidHide's previous state.
    public string[] AddedInstances { get; set; } = [];

    public bool Activated { get; set; }

    public string[] InitialBlocked { get; set; } = [];

    // Null when the file cannot be parsed (power loss mid-write or a hand edit).
    public static HideJournal? Read(string path)
    {
        try
        {
            var journal = JsonSerializer.Deserialize(File.ReadAllText(path), HideJournalJson.Default.HideJournal);
            bool complete = journal is { AppPath: not null, Root: not null, Instances: not null, AddedInstances: not null, InitialBlocked: not null };
            return complete ? journal : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The old file is replaced only after the new one is on disk, so a reader sees one or the other whole.
    public void Write(string path)
    {
        string temporary = path + ".new";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, this, HideJournalJson.Default.HideJournal);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
    }
}

[JsonSerializable(typeof(HideJournal))]
[JsonSerializable(typeof(KnownXInput))]
internal sealed partial class HideJournalJson : JsonSerializerContext;
