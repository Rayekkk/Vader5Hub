using System.IO.Compression;
using Vader.App.Services;

namespace Vader.Tests;

public sealed class DiagnosticsTests
{
    [Theory]
    [InlineData(@"log C:\Users\Jordan\AppData\Local\x", @"log C:\Users\<u>\AppData\Local\x")]
    [InlineData(@"""path"": ""C:\\Users\\jordan\\Games\\a.exe""", @"""path"": ""C:\\Users\\<u>\\Games\\a.exe""")]
    [InlineData("user Jordan signed in", "user <u> signed in")]
    [InlineData("Jordanowo", "Jordanowo")]
    public void The_user_name_is_hidden_in_paths_and_as_a_word(string text, string expected)
    {
        Assert.Equal(expected, Diagnostics.Hide(text, "Jordan", "<u>"));
    }

    [Fact]
    public void A_short_name_is_hidden_only_in_paths()
    {
        Assert.Equal(@"C:\Users\<u>\x and Al", Diagnostics.Hide(@"C:\Users\Al\x and Al", "Al", "<u>"));
    }

    [Fact]
    public void The_zip_holds_each_readable_file_with_the_name_hidden()
    {
        using var stream = new MemoryStream();

        Diagnostics.Write(stream, [("status.txt", "ok"), ("agent.log", @"C:\Users\Jordan\a"), ("missing.log", null)], "Jordan", "<u>");

        stream.Position = 0;
        using var zip = new ZipArchive(stream);
        Assert.Equal(["status.txt", "agent.log"], zip.Entries.Select(e => e.FullName));
        using var reader = new StreamReader(zip.GetEntry("agent.log")!.Open());
        Assert.Equal(@"C:\Users\<u>\a", reader.ReadToEnd());
    }
}
