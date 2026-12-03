using Vader.Core.Ipc;

namespace Vader.App.ViewModels;

// Words of the Profiles page and of the service's answers to a change.
public sealed record ProfileTexts(
    string Title,
    string Intro,
    string SlotsHeader,
    string BackupsHeader,
    string BackupsInfo,
    string NoBackups,
    string Active,
    string MakeActive,
    string Rename,
    string Save,
    string Cancel,
    string RenameOnlyActive,
    string Restore,
    string RestoreConfirm,
    string LastBackupFormat,
    string NoBackup,
    string TodayFormat,
    string YesterdayFormat,
    string DateFormat,
    string BlockProfile,
    string BlockLights,
    string BlockMacros,
    string And,
    string Renamed,
    string RestoredFormat,
    string OtherResultFormat,
    IReadOnlyDictionary<ResultKind, string> Results,
    string CultureName,
    GameTexts Games,
    ProfileFileTexts File)
{
    public static readonly ProfileTexts Polish = new(
        Title: "Profile i kopie",
        Intro: "Kontroler ma cztery profile. Aktywny działa od razu, pozostałe czekają na przełączenie.",
        SlotsHeader: "Profile na kontrolerze",
        BackupsHeader: "Kopie zapasowe",
        BackupsInfo: "Przed pierwszą zmianą profilu albo podświetlenia usługa zapisuje, jak było. Bez kopii nic nie jest zapisywane w kontrolerze. Trzymamy 200 najnowszych kopii.",
        NoBackups: "Nie ma jeszcze kopii: usługa robi je przed pierwszą zmianą.",
        Active: "Aktywny",
        MakeActive: "Ustaw jako aktywny",
        Rename: "Zmień nazwę",
        Save: "Zapisz",
        Cancel: "Anuluj",
        RenameOnlyActive: "Kontroler zapisuje tylko aktywny profil.",
        Restore: "Przywróć",
        RestoreConfirm: "Przywróć teraz",
        LastBackupFormat: "Ostatnia kopia: {0}",
        NoBackup: "Brak kopii",
        TodayFormat: "'Dziś, 'HH:mm",
        YesterdayFormat: "'Wczoraj, 'HH:mm",
        DateFormat: "d MMMM yyyy, HH:mm",
        BlockProfile: "ustawienia",
        BlockLights: "podświetlenie",
        BlockMacros: "makra",
        And: " i ",
        Renamed: "Nazwa zapisana w kontrolerze.",
        RestoredFormat: "Przywrócono kopię: {0}.",
        OtherResultFormat: "Usługa odrzuciła zmianę ({0}).",
        Results: new Dictionary<ResultKind, string>
        {
            [ResultKind.NotActive] = "Ustaw ten profil jako aktywny, żeby go zmienić.",
            [ResultKind.UnsupportedFirmware] = "Tego firmware pada program jeszcze nie obsługuje (obsługiwany 7.1.4.1–7.1.x).",
            [ResultKind.BackupFailed] = "Nie udało się zrobić kopii, więc nic nie zostało zapisane.",
            [ResultKind.Failed] = "Windows nie pozwolił na tę zmianę; szczegóły są w logu usługi.",
            [ResultKind.NoReply] = "Pad nie odpowiedział. Spróbuj jeszcze raz.",
            [ResultKind.NoPad] = "Pad niepodłączony.",
            [ResultKind.Stale] = "Profil zmienił się na padzie. Spróbuj jeszcze raz.",
            [ResultKind.Mismatch] = "Pad nie potwierdził zmiany.",
        },
        CultureName: "pl-PL",
        Games: GameTexts.Polish,
        File: ProfileFileTexts.Polish);

    public static readonly ProfileTexts English = new(
        Title: "Profiles and backups",
        Intro: "The pad holds four profiles. The active one works at once; the others wait to be switched to.",
        SlotsHeader: "Profiles on the pad",
        BackupsHeader: "Backups",
        BackupsInfo: "Before the first change of a profile or its lighting the service saves how it was. Without a backup nothing is written to the pad. The 200 newest backups are kept.",
        NoBackups: "No backups yet: the service makes one before the first change.",
        Active: "Active",
        MakeActive: "Make active",
        Rename: "Rename",
        Save: "Save",
        Cancel: "Cancel",
        RenameOnlyActive: "The pad saves only the active profile.",
        Restore: "Restore",
        RestoreConfirm: "Restore now",
        LastBackupFormat: "Last backup: {0}",
        NoBackup: "No backup",
        TodayFormat: "'Today, 'HH:mm",
        YesterdayFormat: "'Yesterday, 'HH:mm",
        DateFormat: "d MMMM yyyy, HH:mm",
        BlockProfile: "settings",
        BlockLights: "lighting",
        BlockMacros: "macros",
        And: " and ",
        Renamed: "Name saved on the pad.",
        RestoredFormat: "Backup restored: {0}.",
        OtherResultFormat: "The service refused the change ({0}).",
        Results: new Dictionary<ResultKind, string>
        {
            [ResultKind.NotActive] = "Make this profile active to change it.",
            [ResultKind.UnsupportedFirmware] = "This pad firmware is not supported yet (7.1.4.1–7.1.x is).",
            [ResultKind.BackupFailed] = "The backup failed, so nothing was written.",
            [ResultKind.Failed] = "Windows refused the change; the service log has the details.",
            [ResultKind.NoReply] = "The pad did not answer. Try again.",
            [ResultKind.NoPad] = "Pad not connected.",
            [ResultKind.Stale] = "The profile changed on the pad. Try again.",
            [ResultKind.Mismatch] = "The pad did not confirm the change.",
        },
        CultureName: "en-GB",
        Games: GameTexts.English,
        File: ProfileFileTexts.English);

    // Month names in backup dates follow the window's language, not the system's format settings.
    [System.Text.Json.Serialization.JsonIgnore]
    public System.Globalization.CultureInfo Culture => System.Globalization.CultureInfo.GetCultureInfo(CultureName);

    // The answer to a change that did not go through.
    public string Refusal(ResultKind result)
    {
        return Results.TryGetValue(result, out string? text) ? text : string.Format(System.Globalization.CultureInfo.InvariantCulture, OtherResultFormat, result);
    }
}
