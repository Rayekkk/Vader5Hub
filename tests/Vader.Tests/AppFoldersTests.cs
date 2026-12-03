using Vader.Device;

namespace Vader.Tests;

public sealed class AppFoldersTests
{
    [Fact]
    public void The_old_folder_moves_over_without_replacing_new_files_or_taking_the_hiding_record()
    {
        string root = Path.Combine(Path.GetTempPath(), "vader-folders-" + Guid.NewGuid());
        string from = Path.Combine(root, "old");
        string to = Path.Combine(root, "new");
        try
        {
            Directory.CreateDirectory(Path.Combine(from, "backups"));
            Directory.CreateDirectory(to);
            File.WriteAllText(Path.Combine(from, "settings.json"), "old");
            File.WriteAllText(Path.Combine(from, "backups", "a.bin"), "backup");
            File.WriteAllText(Path.Combine(from, "hiding.json"), "lease");
            File.WriteAllText(Path.Combine(to, "settings.json"), "new");

            string? line = AppFolders.MoveOld(from, to);

            Assert.Equal($"moved 1 files from {from}", line);
            Assert.Equal("new", File.ReadAllText(Path.Combine(to, "settings.json")));
            Assert.Equal("backup", File.ReadAllText(Path.Combine(to, "backups", "a.bin")));
            Assert.False(File.Exists(Path.Combine(to, "hiding.json")));
            Assert.False(Directory.Exists(from));
            Assert.Null(AppFolders.MoveOld(from, to));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
