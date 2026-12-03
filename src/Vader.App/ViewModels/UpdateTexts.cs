namespace Vader.App.ViewModels;

// Words of the Settings page's program update row.
public sealed record UpdateTexts(
    string Title,
    string Check,
    string InstallFormat,
    string NotChecked,
    string Checking,
    string UpToDateFormat,
    string AvailableFormat,
    string NoRelease,
    string Offline,
    string DownloadingFormat,
    string DownloadFailed,
    string BadFile,
    string Starting,
    string Declined)
{
    public static readonly UpdateTexts Polish = new(
        Title: "Aktualizacja programu",
        Check: "Sprawdź",
        InstallFormat: "Zainstaluj {0}",
        NotChecked: "Okno sprawdza nowe wersje na GitHubie przy każdym otwarciu.",
        Checking: "Sprawdzanie…",
        UpToDateFormat: "Masz najnowszą wersję ({0}).",
        AvailableFormat: "Jest nowa wersja {0}. Instalacja zamknie okno i otworzy je po aktualizacji; ustawienia i profile zostają.",
        NoRelease: "Na GitHubie nie ma jeszcze wydania z instalatorem.",
        Offline: "Nie udało się połączyć z GitHubem. Spróbuj później.",
        DownloadingFormat: "Pobieranie wersji {0}…",
        DownloadFailed: "Nie udało się pobrać instalatora. Spróbuj później.",
        BadFile: "Pobrany instalator nie zgadza się z wydaniem na GitHubie, więc nie został uruchomiony.",
        Starting: "Uruchamianie instalatora…",
        Declined: "Instalacja nie ruszyła: Windows nie dostał zgody administratora.");

    public static readonly UpdateTexts English = new(
        Title: "Program update",
        Check: "Check",
        InstallFormat: "Install {0}",
        NotChecked: "The window checks GitHub for a new version each time it opens.",
        Checking: "Checking…",
        UpToDateFormat: "You have the newest version ({0}).",
        AvailableFormat: "Version {0} is out. Installing closes the window and opens it again afterwards; settings and profiles stay.",
        NoRelease: "GitHub has no release with an installer yet.",
        Offline: "GitHub could not be reached. Try again later.",
        DownloadingFormat: "Downloading version {0}…",
        DownloadFailed: "The installer could not be downloaded. Try again later.",
        BadFile: "The downloaded installer does not match the release on GitHub, so it was not started.",
        Starting: "Starting the installer…",
        Declined: "The installation did not start: Windows got no administrator consent.");
}
