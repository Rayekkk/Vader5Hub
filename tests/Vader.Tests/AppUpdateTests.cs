using System.Text;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;

namespace Vader.Tests;

public sealed class AppUpdateTests
{
    private const string Digest = "sha256:2c26b46b68ffc68ff99b453c1d30413413422d706483bfa0f98a5e886266e7ae";

    [Fact]
    public void A_release_gives_its_version_and_the_installer_with_its_digest()
    {
        AppRelease release = AppRelease.Parse(Json("v1.2.0"))!;

        Assert.Equal(new Version(1, 2, 0), release.Version);
        Assert.Equal("Vader5Hub-1.2.0-Setup-x64.exe", release.InstallerName);
        Assert.Equal(32, release.Sha256.Length);
        Assert.True(release.IsNewerThan(new Version(1, 0, 0, 0)));
        Assert.False(release.IsNewerThan(new Version(1, 2, 0)));
    }

    [Theory]
    [InlineData("https://example.com/Vader5Hub-1.2.0-Setup-x64.exe", Digest, "v1.2.0")]
    [InlineData("https://github.com/Rayekkk/Vader5Hub/releases/download/v1.2.0/Vader5Hub-1.2.0-Setup-x64.exe", "", "v1.2.0")]
    [InlineData("https://github.com/Rayekkk/Vader5Hub/releases/download/v1.2.0/Vader5Hub-1.2.0-Setup-x64.exe", "sha256:zz", "v1.2.0")]
    [InlineData("https://github.com/Rayekkk/Vader5Hub/releases/download/v1.2.0/Vader5Hub-1.2.0-Setup-x64.exe", Digest, "latest")]
    public void A_release_without_a_checkable_installer_from_this_repository_is_none(string url, string digest, string tag)
    {
        Assert.Null(AppRelease.Parse(Json(tag, url, digest)));
        Assert.Null(AppRelease.Parse(Encoding.UTF8.GetBytes("{ not json")));
    }

    [Fact]
    public async Task A_newer_release_is_offered_and_installed_only_when_its_file_checks_out()
    {
        var updates = new FakeUpdates { Latest = AppRelease.Parse(Json("v1.1.0")) };
        var model = new AppUpdateViewModel(updates, UpdateTexts.Polish, new System.Globalization.CultureInfo("pl-PL"));

        await model.CheckCommand.ExecuteAsync(null);

        Assert.True(model.Available);
        Assert.Equal("Zainstaluj 1.1.0", model.InstallText);

        updates.BadFile = true;
        await model.InstallCommand.ExecuteAsync(null);
        Assert.Equal(UpdateTexts.Polish.BadFile, model.Status);
        Assert.Null(updates.Installed);

        updates.BadFile = false;
        await model.InstallCommand.ExecuteAsync(null);
        Assert.Equal(@"C:\Temp\Vader5Hub-1.1.0-Setup-x64.exe", updates.Installed);
    }

    [Fact]
    public async Task The_same_version_or_no_answer_offers_nothing()
    {
        var updates = new FakeUpdates { Latest = AppRelease.Parse(Json("v1.0.0")) };
        var model = new AppUpdateViewModel(updates, UpdateTexts.Polish, new System.Globalization.CultureInfo("pl-PL"));

        await model.CheckCommand.ExecuteAsync(null);
        Assert.False(model.Available);
        Assert.Equal("Masz najnowszą wersję (1.0.0).", model.Status);

        updates.Offline = true;
        await model.CheckCommand.ExecuteAsync(null);
        Assert.Equal(UpdateTexts.Polish.Offline, model.Status);
    }

    private static byte[] Json(string tag, string? url = null, string digest = Digest)
    {
        string version = tag.TrimStart('v');
        url ??= $"https://github.com/Rayekkk/Vader5Hub/releases/download/{tag}/Vader5Hub-{version}-Setup-x64.exe";
        return Encoding.UTF8.GetBytes($$"""
            {
              "tag_name": "{{tag}}",
              "html_url": "https://github.com/Rayekkk/Vader5Hub/releases/tag/{{tag}}",
              "assets": [
                { "name": "notes.txt", "browser_download_url": "https://github.com/Rayekkk/Vader5Hub/releases/download/{{tag}}/notes.txt", "size": 10, "digest": "{{Digest}}" },
                { "name": "Vader5Hub-{{version}}-Setup-x64.exe", "browser_download_url": "{{url}}", "size": 70000000, "digest": "{{digest}}" }
              ]
            }
            """);
    }

    private sealed class FakeUpdates : IAppUpdates
    {
        public AppRelease? Latest { get; set; }

        public bool Offline { get; set; }

        public bool BadFile { get; set; }

        public string? Installed { get; private set; }

        public Version Current { get; } = new(1, 0, 0, 0);

        public Task<AppRelease?> LatestAsync(CancellationToken cancel)
        {
            return Offline ? throw new HttpRequestException("offline") : Task.FromResult(Latest);
        }

        public Task<string> DownloadAsync(AppRelease release, CancellationToken cancel)
        {
            return BadFile ? throw new InvalidDataException("digest") : Task.FromResult(@"C:\Temp\" + release.InstallerName);
        }

        public bool InstallAndExit(string installer)
        {
            Installed = installer;
            return true;
        }
    }
}
