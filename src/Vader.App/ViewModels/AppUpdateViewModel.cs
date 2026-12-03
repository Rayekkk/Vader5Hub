using System.Globalization;
using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core;

namespace Vader.App.ViewModels;

// The Settings page's program update row: the newest GitHub release, and on the user's click its installer, downloaded,
// checked against the release's SHA-256 and run (it replaces this window's files, so the window closes).
public sealed partial class AppUpdateViewModel : ObservableObject
{
    private readonly IAppUpdates updates;
    private readonly CultureInfo culture;
    private AppRelease? release;

    public AppUpdateViewModel(IAppUpdates updates, UpdateTexts texts, CultureInfo culture)
    {
        this.updates = updates;
        this.culture = culture;
        Texts = texts;
        Status = texts.NotChecked;
    }

    public UpdateTexts Texts { get; }

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand), nameof(InstallCommand))]
    public partial bool Busy { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    public partial bool Available { get; set; }

    [ObservableProperty]
    public partial string InstallText { get; set; } = "";

    private bool CanCheck() => !Busy;

    private bool CanInstall() => !Busy && Available;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        Busy = true;
        Status = Texts.Checking;
        try
        {
            release = await updates.LatestAsync(CancellationToken.None).ConfigureAwait(true);
            Available = release?.IsNewerThan(updates.Current) == true;
            InstallText = release is null ? "" : Format(Texts.InstallFormat, release.Shown);
            Status = release is null ? Texts.NoRelease
                : Available ? Format(Texts.AvailableFormat, release.Shown)
                : Format(Texts.UpToDateFormat, updates.Current.ToString(3));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Status = Texts.Offline;
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        if (release is not { } chosen)
        {
            return;
        }
        Busy = true;
        Status = Format(Texts.DownloadingFormat, chosen.Shown);
        try
        {
            string installer = await updates.DownloadAsync(chosen, CancellationToken.None).ConfigureAwait(true);
            Status = Texts.Starting;
            if (!updates.InstallAndExit(installer))
            {
                Status = Texts.Declined;
            }
        }
        catch (InvalidDataException)
        {
            Status = Texts.BadFile;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            Status = Texts.DownloadFailed;
        }
        finally
        {
            Busy = false;
        }
    }

    private string Format(string format, string value)
    {
        return string.Format(culture, format, value);
    }
}
