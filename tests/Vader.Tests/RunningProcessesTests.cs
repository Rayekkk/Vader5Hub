using Vader.Device;

namespace Vader.Tests;

public sealed class RunningProcessesTests
{
    [Fact]
    public void Finds_this_process_by_image_name_and_ignores_case()
    {
        string self = Path.GetFileName(Environment.ProcessPath!).ToUpperInvariant();
        bool[] found = new bool[2];

        Assert.True(new RunningProcesses().Find([self, "no-such-program.exe"], found));

        Assert.Equal([true, false], found);
    }
}
