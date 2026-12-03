namespace Vader.Core.PcSide;

// Decides the slot switches for games: when a listed game's window has been in front
// for two looks in a row, its slot; when no listed game is in front any more, the slot AfterGame names. Only a change
// of the game in front switches, so a slot the user picks on the pad meanwhile stays until the game leaves.
public sealed class GameSwitch
{
    private string? seen;
    private bool stable;
    private string? game;
    private int? before;

    // The slot to switch to now, or null. Called about once a second with the program in front (null if unknown).
    public int? Decide(string? foreground, int? active, PcSettings settings)
    {
        stable = string.Equals(foreground, seen, StringComparison.OrdinalIgnoreCase);
        seen = foreground;
        if (!settings.SwitchForGames || active is not { } slot || !stable)
        {
            return null;
        }
        GameRule? rule = settings.Games.FirstOrDefault(g => string.Equals(g.Path, foreground, StringComparison.OrdinalIgnoreCase));
        if (rule is not null)
        {
            if (string.Equals(game, rule.Path, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            before ??= slot;
            game = rule.Path;
            return rule.Slot == slot ? null : rule.Slot;
        }
        if (game is null)
        {
            return null;
        }
        game = null;
        int? back = settings.AfterGame switch
        {
            AfterGame.Previous => before,
            AfterGame.First => 0,
            _ => null,
        };
        before = null;
        return back is { } b && b != slot ? b : null;
    }

    // The service did not switch to the game's slot: the next look asks again.
    public void Failed()
    {
        game = null;
    }
}
