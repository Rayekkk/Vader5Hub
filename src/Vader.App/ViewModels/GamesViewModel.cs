using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.PcSide;

namespace Vader.App.ViewModels;

// Words of the games section on the Profiles page.
public sealed record GameTexts(
    string Header,
    string Switch,
    string SwitchDetail,
    string Add,
    string Browse,
    string Running,
    string NoneRunning,
    string AfterHeader,
    string After,
    string AfterDetail,
    IReadOnlyList<string> AfterChoices,
    string Remove)
{
    public static readonly GameTexts Polish = new(
        Header: "Profile dla gier",
        Switch: "Przełączaj profile samoczynnie",
        SwitchDetail: "Gdy gra z listy jest na pierwszym planie, pad sam przełącza się na jej profil. Nie działa, gdy pada trzyma Steam.",
        Add: "Dodaj grę",
        Browse: "Wskaż plik .exe…",
        Running: "Uruchomione teraz",
        NoneRunning: "Brak programów z oknem.",
        AfterHeader: "Poza grami",
        After: "Po wyjściu z gry",
        AfterDetail: "Profil, gdy na pierwszym planie nie ma gry z listy. Ręczna zmiana profilu na padzie wygrywa do końca gry.",
        AfterChoices: ["Wróć do poprzedniego", "Profil 1", "Zostaw profil gry"],
        Remove: "Usuń z listy");

    public static readonly GameTexts English = new(
        Header: "Profiles for games",
        Switch: "Switch profiles by themselves",
        SwitchDetail: "While a listed game is in front, the pad switches to its profile. Off while Steam has the pad.",
        Add: "Add game",
        Browse: "Choose an .exe file…",
        Running: "Running now",
        NoneRunning: "No programs with a window.",
        AfterHeader: "Outside games",
        After: "After leaving a game",
        AfterDetail: "The profile while no listed game is in front. A profile chosen on the pad wins until the game ends.",
        AfterChoices: ["Back to the previous one", "Profile 1", "Keep the game's profile"],
        Remove: "Remove from the list");
}

// One listed game; SlotIndex follows the slot list.
public sealed partial class GameItem(GameRule rule, Action<GameItem> changed) : ObservableObject
{
    public string Name { get; } = rule.Name;

    public string Path { get; } = rule.Path;

    public string File => System.IO.Path.GetFileName(Path);

    [ObservableProperty]
    public partial int SlotIndex { get; set; } = rule.Slot;

    public GameRule Rule => new(Path, Name, SlotIndex);

    partial void OnSlotIndexChanged(int value) => changed(this);
}

// The games section. The tray (PcAgent) does the switching from pc.json.
public sealed partial class GamesViewModel : ObservableObject
{
    private readonly PcEditor pc;
    private readonly IGameSource source;
    private bool showing;

    public GamesViewModel(PcEditor pc, IGameSource source, ObservableCollection<SlotItem> slots, GameTexts texts)
    {
        this.pc = pc;
        this.source = source;
        Slots = slots;
        Texts = texts;
        Show();
    }

    public GameTexts Texts { get; }

    public ObservableCollection<SlotItem> Slots { get; }

    public ObservableCollection<GameItem> Games { get; } = [];

    public ObservableCollection<GameCandidate> Candidates { get; } = [];

    [ObservableProperty]
    public partial bool SwitchForGames { get; set; }

    [ObservableProperty]
    public partial int AfterIndex { get; set; }

    [ObservableProperty]
    public partial bool Picking { get; set; }

    public void Show()
    {
        showing = true;
        try
        {
            PcSettings s = pc.Settings;
            SwitchForGames = s.SwitchForGames;
            AfterIndex = (int)s.AfterGame;
            Games.Clear();
            foreach (GameRule rule in s.Games)
            {
                Games.Add(new GameItem(rule, _ => Save()));
            }
        }
        finally
        {
            showing = false;
        }
    }

    [RelayCommand]
    private void OpenPicker()
    {
        Candidates.Clear();
        foreach (GameCandidate candidate in source.Running().Where(c => Games.All(g => !Same(g.Path, c.Path))))
        {
            Candidates.Add(candidate);
        }
        Picking = true;
    }

    [RelayCommand]
    private void Pick(GameCandidate candidate)
    {
        Picking = false;
        Add(candidate);
    }

    [RelayCommand]
    private void Browse()
    {
        Picking = false;
        if (source.PickExe() is { } candidate)
        {
            Add(candidate);
        }
    }

    [RelayCommand]
    private void Remove(GameItem game)
    {
        if (Games.Remove(game))
        {
            Save();
        }
    }

    partial void OnSwitchForGamesChanged(bool value) => Save();

    partial void OnAfterIndexChanged(int value) => Save();

    private void Add(GameCandidate candidate)
    {
        if (Games.Any(g => Same(g.Path, candidate.Path)))
        {
            return;
        }
        int slot = Slots.FirstOrDefault(s => s.IsActive)?.Index ?? 0;
        Games.Add(new GameItem(new GameRule(candidate.Path, candidate.Name, slot), _ => Save()));
        Save();
    }

    private void Save()
    {
        if (showing)
        {
            return;
        }
        AfterGame after = Enum.IsDefined((AfterGame)AfterIndex) ? (AfterGame)AfterIndex : AfterGame.Previous;
        pc.Change(s => s with { SwitchForGames = SwitchForGames, AfterGame = after, Games = [.. Games.Select(g => g.Rule)] });
    }

    private static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
