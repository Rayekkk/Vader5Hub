namespace Vader.App.ViewModels;

// Words of the Sticks page's mouse section.
public sealed record StickMouseTexts(
    string Header,
    string Stick,
    string StickDetail,
    IReadOnlyList<string> Sticks,
    string Key,
    string KeyDetail,
    IReadOnlyList<string> Actions,
    string Speed,
    string SpeedDetail,
    string Precision,
    string PrecisionDetail,
    string Click,
    string ClickDetail)
{
    public static readonly StickMouseTexts Polish = new(
        Header: "Gałka jako mysz",
        Stick: "Gałka przesuwa kursor",
        StickDetail: "Przydaje się na pulpicie i w grach bez obsługi pada. Nie działa, gdy pada trzyma Steam.",
        Sticks: ["Wyłączona", "Lewa", "Prawa"],
        Key: "Przycisk włączający",
        KeyDetail: "W grze, która czyta pada, ruszy się i postać, i kursor: wtedy wybierz przycisk.",
        Actions: ["Klik", "Przytrzymanie"],
        Speed: "Szybkość",
        SpeedDetail: "Jak szybko kursor jedzie przy gałce wychylonej do końca.",
        Precision: "Precyzja",
        PrecisionDetail: "Więcej to wolniej przy małym wychyleniu, łatwiej trafić w mały przycisk.",
        Click: "Wciśnięcie gałki to lewy przycisk myszy",
        ClickDetail: "Klik bez sięgania po inne przyciski. Gra dalej widzi wciśnięcie gałki.");

    public static readonly StickMouseTexts English = new(
        Header: "Stick as a mouse",
        Stick: "Stick moves the pointer",
        StickDetail: "Handy on the desktop and in games without pad support. Off while Steam has the pad.",
        Sticks: ["Off", "Left", "Right"],
        Key: "Switch-on button",
        KeyDetail: "In a game that reads the pad, both the character and the pointer move: then pick a button.",
        Actions: ["Click", "Hold"],
        Speed: "Speed",
        SpeedDetail: "How fast the pointer goes with the stick tilted all the way.",
        Precision: "Precision",
        PrecisionDetail: "More is slower at small tilts, easier to hit a small button.",
        Click: "Pressing the stick is the left mouse button",
        ClickDetail: "A click without reaching for other buttons. The game still sees the stick press.");
}
