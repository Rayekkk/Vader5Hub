namespace Vader.App.ViewModels;

// Words of the Test page's stick roundness section.
public sealed record RoundnessTexts(
    string Header,
    string Intro,
    string Reset,
    string MeanError,
    string CoverageFormat,
    string WorstFormat,
    string Even,
    IReadOnlyList<string> Directions,
    string Note)
{
    public static readonly RoundnessTexts Polish = new(
        Header: "Okrągłość gałek",
        Intro: "Zakręć każdą gałką kilka razy, trzymając ją przy samej krawędzi. Linia pokazuje, jak daleko sięga w każdą stronę; przerywany okrąg to ideał.",
        Reset: "Zacznij od nowa",
        MeanError: "Średni błąd",
        CoverageFormat: "Zakręć gałką przy krawędzi: {0} z {1} kierunków.",
        WorstFormat: "Najdalej od okręgu: {0} ({1:+0;−0} %).",
        Even: "Równo we wszystkich kierunkach.",
        Directions: ["w prawo", "w prawo i w górę", "w górę", "w lewo i w górę", "w lewo", "w lewo i w dół", "w dół", "w prawo i w dół"],
        Note: "Błąd poniżej 5 % jest dobry. Zakres „Koło” na stronie Gałki i spusty ścina skosy do okręgu.");

    public static readonly RoundnessTexts English = new(
        Header: "Stick roundness",
        Intro: "Circle each stick a few times, holding it at the very edge. The line shows how far it reaches in each direction; the dashed circle is the ideal.",
        Reset: "Start over",
        MeanError: "Mean error",
        CoverageFormat: "Circle the stick at the edge: {0} of {1} directions.",
        WorstFormat: "Farthest from the circle: {0} ({1:+0;−0} %).",
        Even: "Even in every direction.",
        Directions: ["right", "up and right", "up", "up and left", "left", "down and left", "down", "down and right"],
        Note: "An error below 5 % is good. The “Circle” range on the Sticks and triggers page cuts the diagonals to the circle.");
}
