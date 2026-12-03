using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using Vader.Core;

namespace Vader.App.Services;

// This program's releases on GitHub (AppRelease), behind an interface so the page can be tested. The network calls
// throw HttpRequestException or TaskCanceledException when GitHub cannot be reached in time.
public interface IAppUpdates
{
    Version Current { get; }

    Task<AppRelease?> LatestAsync(CancellationToken cancel);

    // The installer in the temp folder, its SHA-256 checked against the release's digest; InvalidDataException if it differs.
    Task<string> DownloadAsync(AppRelease release, CancellationToken cancel);

    // Starts the installer and closes this window, whose files it replaces; false when the user declined the
    // administrator prompt.
    bool InstallAndExit(string installer);
}

public sealed class NoAppUpdates : IAppUpdates
{
    public Version Current { get; } = new(1, 0, 0);

    public Task<AppRelease?> LatestAsync(CancellationToken cancel) => throw new HttpRequestException("No updates in this window.");

    public Task<string> DownloadAsync(AppRelease release, CancellationToken cancel) => throw new HttpRequestException("No updates in this window.");

    public bool InstallAndExit(string installer) => false;
}

internal sealed class AppUpdates : IAppUpdates, IDisposable
{
    // installer/Vader.iss: a silent run that closes what uses its files and opens the window again when it is done.
    private const string InstallerArguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RELAUNCH=1";
    private const int Cancelled = 1223;
    private static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(10);
    private readonly HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan };

    public AppUpdates()
    {
        // GitHub's API refuses requests without a User-Agent.
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Vader5Hub", Current.ToString(3)));
    }

    public Version Current { get; } = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0);

    public async Task<AppRelease?> LatestAsync(CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(AskTimeout);
        using var message = new HttpRequestMessage(HttpMethod.Get, AppRelease.LatestUrl);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using HttpResponseMessage reply = await http.SendAsync(message, timeout.Token).ConfigureAwait(false);
        _ = reply.EnsureSuccessStatusCode();
        if (reply.Content.Headers.ContentLength > AppRelease.MaxAnswerBytes)
        {
            throw new HttpRequestException("The answer is too large.");
        }
        return AppRelease.Parse(await reply.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false));
    }

    public async Task<string> DownloadAsync(AppRelease release, CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(DownloadTimeout);
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Vader5Hub-update")).FullName;
        string path = Path.Combine(folder, Path.GetFileName(release.InstallerName));
        using (HttpResponseMessage reply = await http.GetAsync(release.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
        {
            _ = reply.EnsureSuccessStatusCode();
            await using Stream body = await reply.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            await CopyLimitedAsync(body, file, release.Size, timeout.Token).ConfigureAwait(false);
        }
        byte[] sha;
        await using (var check = File.OpenRead(path))
        {
            sha = await SHA256.HashDataAsync(check, timeout.Token).ConfigureAwait(false);
        }
        if (!CryptographicOperations.FixedTimeEquals(sha, release.Sha256))
        {
            File.Delete(path);
            throw new InvalidDataException("The downloaded installer does not match the release's SHA-256.");
        }
        return path;
    }

    public bool InstallAndExit(string installer)
    {
        try
        {
            using Process? started = Process.Start(new ProcessStartInfo(installer, InstallerArguments) { UseShellExecute = true });
            if (started is null)
            {
                return false;
            }
            System.Windows.Application.Current?.Shutdown();
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == Cancelled)
        {
            return false;
        }
    }

    public void Dispose()
    {
        http.Dispose();
    }

    // The release says how large the installer is; more than that is not what GitHub listed.
    private static async Task CopyLimitedAsync(Stream from, Stream to, long size, CancellationToken cancel)
    {
        byte[] buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await from.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > size)
            {
                throw new InvalidDataException("The download is larger than the release says.");
            }
            await to.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
        }
    }
}
