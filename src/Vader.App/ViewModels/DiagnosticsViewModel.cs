using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;

namespace Vader.App.ViewModels;

// The Settings page's diagnostics file: the logs and settings in one .zip, with the pad's status as the service sees it.
public sealed partial class DiagnosticsViewModel(IBridgeConnection connection, IDiagnostics files, SupportTexts texts, string version, Func<DateTime> now) : ObservableObject
{
    public SupportTexts Texts => texts;

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [RelayCommand]
    private void Save()
    {
        DateTime at = now();
        try
        {
            string name = $"vader-diagnostics-{at.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)}.zip";
            string? path = files.Save(name, Status(at), texts.DiagnosticsFilter, texts.Hidden);
            Message = path is null ? "" : string.Format(CultureInfo.CurrentCulture, texts.SavedFormat, Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = string.Format(CultureInfo.CurrentCulture, texts.SaveFailedFormat, ex.Message);
        }
    }

    internal string Status(DateTime at)
    {
        return string.Join(Environment.NewLine,
            version,
            RuntimeInformation.OSDescription,
            at.ToString("O", CultureInfo.InvariantCulture),
            connection.State.ToString());
    }
}
