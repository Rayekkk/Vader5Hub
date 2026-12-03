using System.Collections.Frozen;

namespace Vader.App.ViewModels;

// Words of the Buttons page. Keys are the pad's key numbers.
public sealed record ButtonTexts(
    string Paddles,
    string Extra,
    string Standard,
    string Unchanged,
    IReadOnlyList<string> Turbos,
    string RateFormat,
    string TitleFormat,
    IReadOnlyDictionary<int, string> Titles,
    string Self,
    string MappedFormat,
    string HoldFormat,
    string ToggleFormat,
    string Kept,
    IReadOnlyList<string> Kinds,
    IReadOnlyList<string> MouseButtons,
    string PressKey,
    string Waiting,
    string KeyFormat,
    string MouseFormat,
    string MacroDetail,
    string EditMacro,
    string ByPc,
    string PcNote)
{
    // Xbox names where Space Station's differ (6 Select, 9 Start).
    private static readonly FrozenDictionary<int, string> ShownNames = new Dictionary<int, string>
    {
        [0] = "↑",
        [1] = "→",
        [2] = "↓",
        [3] = "←",
        [6] = "View",
        [9] = "Menu",
    }.ToFrozenDictionary();

    public static readonly ButtonTexts Polish = new(
        Paddles: "Tylne łopatki",
        Extra: "Przyciski dodatkowe",
        Standard: "Przyciski standardowe",
        Unchanged: "Bez zmian",
        Turbos: ["Bez turbo", "Turbo: przytrzymanie", "Turbo: przełączanie"],
        RateFormat: "{0}/s",
        TitleFormat: "Przycisk {0}",
        Titles: new Dictionary<int, string>
        {
            [0] = "Krzyżak w górę",
            [1] = "Krzyżak w prawo",
            [2] = "Krzyżak w dół",
            [3] = "Krzyżak w lewo",
            [18] = "Łopatka prawa górna",
            [19] = "Łopatka lewa górna",
            [20] = "Łopatka prawa dolna",
            [21] = "Łopatka lewa dolna",
        },
        Self: "Działa jak zwykle.",
        MappedFormat: "Działa jak {0}.",
        HoldFormat: "Turbo: {0} naciśnięć na sekundę, gdy trzymasz.",
        ToggleFormat: "Turbo: {0} naciśnięć na sekundę, włączane naciśnięciem.",
        Kept: "Ma klawisz z Space Station; zostaje bez zmian.",
        Kinds: ["Przycisk pada", "Makro", "Klawisz klawiatury", "Przycisk myszy"],
        MouseButtons: ["Lewy", "Prawy", "Środkowy", "Wstecz", "Dalej", "Kółko w górę", "Kółko w dół"],
        PressKey: "Naciśnij klawisz…",
        Waiting: "Czeka na klawisz: naciśnij go na klawiaturze, Esc anuluje.",
        KeyFormat: "Trzyma {0}, póki trzymasz przycisk. Kliknij klawisz, aby wybrać inny.",
        MouseFormat: "Przycisk myszy: {0}.",
        MacroDetail: "Gra makro z tego profilu.",
        EditMacro: "Edytuj makro",
        ByPc: "przez komputer",
        PcNote: "Klawisze i mysz wysyła program na komputerze: działają, gdy działa Vader5 Hub, poza trybem Steam. Nie trafiają do okien uruchomionych jako administrator.");

    public static readonly ButtonTexts English = new(
        Paddles: "Back paddles",
        Extra: "Extra buttons",
        Standard: "Standard buttons",
        Unchanged: "Unchanged",
        Turbos: ["No turbo", "Turbo: hold", "Turbo: toggle"],
        RateFormat: "{0}/s",
        TitleFormat: "Button {0}",
        Titles: new Dictionary<int, string>
        {
            [0] = "D-pad up",
            [1] = "D-pad right",
            [2] = "D-pad down",
            [3] = "D-pad left",
            [18] = "Upper right paddle",
            [19] = "Upper left paddle",
            [20] = "Lower right paddle",
            [21] = "Lower left paddle",
        },
        Self: "Works as usual.",
        MappedFormat: "Works as {0}.",
        HoldFormat: "Turbo: {0} presses a second while held.",
        ToggleFormat: "Turbo: {0} presses a second, switched by a press.",
        Kept: "Holds a keyboard key from Space Station; kept as it is.",
        Kinds: ["Pad button", "Macro", "Keyboard key", "Mouse button"],
        MouseButtons: ["Left", "Right", "Middle", "Back", "Forward", "Wheel up", "Wheel down"],
        PressKey: "Press a key…",
        Waiting: "Waiting for a key: press it on the keyboard, Esc cancels.",
        KeyFormat: "Holds {0} while you hold the button. Click the key to choose another.",
        MouseFormat: "Mouse button: {0}.",
        MacroDetail: "Plays a macro of this profile.",
        EditMacro: "Edit macro",
        ByPc: "through the PC",
        PcNote: "Keys and the mouse are sent by the program on the PC: they work while Vader5 Hub runs, outside Steam mode. They do not reach windows run as administrator.");

    public static string Name(int key)
    {
        return ShownNames.TryGetValue(key, out string? name) ? name : Vader.Protocol.ProfileBlock.KeyName(key);
    }

    public string Title(int key)
    {
        return Titles.TryGetValue(key, out string? title) ? title : string.Format(System.Globalization.CultureInfo.InvariantCulture, TitleFormat, Name(key));
    }
}
