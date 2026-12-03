using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using Microsoft.Win32;
using Vader.Core;

namespace Vader.App.Services;

// Flydigi's update server, behind an interface so the page can be tested. Throws HttpRequestException or
// TaskCanceledException when the server cannot be reached in time.
public interface IFirmwareServer
{
    Task<byte[]> AskAsync(byte[] request, CancellationToken cancel);
}

// The installed Space Station: its version (sent with the check, since it would do the update) and its window.
public interface ISpaceStationApp
{
    string? Version { get; }

    // False when it is not installed or did not start.
    bool Launch();
}

public sealed class NoFirmwareServer : IFirmwareServer
{
    public Task<byte[]> AskAsync(byte[] request, CancellationToken cancel) => throw new HttpRequestException("No server in this window.");
}

public sealed class NoSpaceStationApp : ISpaceStationApp
{
    public string? Version => null;

    public bool Launch() => false;
}

internal sealed class FirmwareServer : IFirmwareServer, IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly HttpClient http = new() { Timeout = Timeout };

    public async Task<byte[]> AskAsync(byte[] request, CancellationToken cancel)
    {
        using var content = new ByteArrayContent(request);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var message = new HttpRequestMessage(HttpMethod.Post, FirmwareCheck.Url) { Content = content };
        // Space Station sends its UI language; the release notes would otherwise come in Chinese (assumed, not seen).
        message.Headers.Add("language", "en");
        using HttpResponseMessage reply = await http.SendAsync(message, cancel).ConfigureAwait(false);
        _ = reply.EnsureSuccessStatusCode();
        if (reply.Content.Headers.ContentLength > FirmwareCheck.MaxAnswerBytes)
        {
            throw new HttpRequestException("The answer is too large.");
        }
        return await reply.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
    }

    public void Dispose()
    {
        http.Dispose();
    }
}

internal sealed class SpaceStationApp : ISpaceStationApp
{
    private const string ServiceKey = @"SYSTEM\CurrentControlSet\Services\Flydigi Space Station Service";
    private const string WindowExe = "Flydigi Space Station.exe";

    public string? Version => Window() is { } path ? FileVersionInfo.GetVersionInfo(path).ProductVersion : null;

    public bool Launch()
    {
        if (Window() is not { } path)
        {
            return false;
        }
        using Process? started = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path) });
        return started is not null;
    }

    // The window lives beside the service the installer registered.
    private static string? Window()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(ServiceKey);
        string? image = key?.GetValue("ImagePath") as string;
        string? folder = image is null ? null : Path.GetDirectoryName(image.Trim().Trim('"'));
        string? path = folder is null ? null : Path.Combine(folder, WindowExe);
        return path is not null && File.Exists(path) ? path : null;
    }
}
