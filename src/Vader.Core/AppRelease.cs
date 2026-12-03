using System.Text.Json;

namespace Vader.Core;

// The newest release of this program on GitHub (REST "Get the latest release", which skips drafts and pre-releases):
// its version from the tag and the installer asset with GitHub's SHA-256 digest of it.
public sealed record AppRelease(Version Version, string Page, string InstallerName, string InstallerUrl, byte[] Sha256, long Size)
{
    public const string Repository = "Rayekkk/Vader5Hub";
    public const string LatestUrl = "https://api.github.com/repos/" + Repository + "/releases/latest";
    public const int MaxAnswerBytes = 512 * 1024;
    public const long MaxInstallerBytes = 256L * 1024 * 1024;
    private const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";
    private const string InstallerStart = "Vader5Hub-";
    private const string InstallerEnd = "-Setup-x64.exe";
    private const string DigestPrefix = "sha256:";
    private const int Sha256Length = 32;

    // Null when the answer is not such a release, or its installer lacks a digest or comes from elsewhere: nothing is
    // downloaded that cannot be checked.
    public static AppRelease? Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json);
            using JsonDocument document = JsonDocument.ParseValue(ref reader);
            JsonElement root = document.RootElement;
            if (Text(root, "tag_name") is not { } tag || !Version.TryParse(tag.TrimStart('v', 'V'), out Version? version)
                || Text(root, "html_url") is not { } page || !root.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            return assets.EnumerateArray().Select(a => Installer(a, Normal(version), page)).FirstOrDefault(r => r is not null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string Shown => Version.ToString(3);

    public bool IsNewerThan(Version current)
    {
        return Version > Normal(current);
    }

    private static AppRelease? Installer(JsonElement asset, Version version, string page)
    {
        if (Text(asset, "name") is not { } name || !name.StartsWith(InstallerStart, StringComparison.Ordinal) || !name.EndsWith(InstallerEnd, StringComparison.Ordinal)
            || Text(asset, "browser_download_url") is not { } url || !url.StartsWith(DownloadPrefix, StringComparison.Ordinal)
            || Text(asset, "digest") is not { } digest || !digest.StartsWith(DigestPrefix, StringComparison.Ordinal)
            || !asset.TryGetProperty("size", out JsonElement size) || !size.TryGetInt64(out long bytes) || bytes <= 0 || bytes > MaxInstallerBytes)
        {
            return null;
        }
        byte[] sha;
        try
        {
            sha = Convert.FromHexString(digest[DigestPrefix.Length..]);
        }
        catch (FormatException)
        {
            return null;
        }
        return sha.Length == Sha256Length ? new AppRelease(version, page, name, url, sha, bytes) : null;
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    // 1.0 and 1.0.0.0 are the same release as 1.0.0.
    private static Version Normal(Version v)
    {
        return new Version(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));
    }
}
