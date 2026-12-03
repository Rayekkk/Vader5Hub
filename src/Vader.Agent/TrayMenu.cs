using Vader.Core;
using static Vader.Device.Win32Ui;

namespace Vader.Agent;

// What the menu shows: the pad's state line (and what needs attention), the active profile and Steam mode. Null
// profile or mode: no pad or no service, so those items are greyed out.
internal sealed record MenuState(string Status, string? Attention, IReadOnlyList<string> Profiles, int? ActiveProfile, SteamMode? Mode);

// The icon's right-click menu: the pad's state, profiles and Steam mode as radio items, settings (bold, as a click on
// the icon), exit.
internal static class TrayMenu
{
    public const nuint OpenSettings = 1;
    public const nuint Exit = 2;
    // The state lines only show; they are never chosen.
    private const nuint StatusLine = 3;
    // Auto, Always and Never follow in SteamMode order.
    private const nuint FirstMode = 10;
    private const nuint LastMode = FirstMode + (nuint)SteamMode.Never;
    private const nuint FirstProfile = 20;

    // The chosen command, or 0 when the menu was dismissed.
    public static int Show(nint window, int x, int y, Texts texts, MenuState state)
    {
        nint menu = CreatePopupMenu();
        _ = AppendMenu(menu, MF_STRING | MF_GRAYED, StatusLine, state.Status);
        if (state.Attention is { } attention)
        {
            _ = AppendMenu(menu, MF_STRING | MF_GRAYED, StatusLine, attention);
        }
        _ = AppendMenu(menu, MF_SEPARATOR, 0, null);
        _ = AppendMenu(menu, MF_POPUP, (nuint)Profiles(state), texts.Profile);
        _ = AppendMenu(menu, MF_POPUP, (nuint)Modes(texts, state.Mode), texts.SteamMode);
        _ = AppendMenu(menu, MF_SEPARATOR, 0, null);
        _ = AppendMenu(menu, MF_STRING, OpenSettings, texts.OpenSettings);
        _ = SetMenuDefaultItem(menu, (uint)OpenSettings, 0);
        _ = AppendMenu(menu, MF_SEPARATOR, 0, null);
        _ = AppendMenu(menu, MF_STRING, Exit, texts.Exit);
        int chosen = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY, x, y, window, 0);
        // Destroying the menu also destroys the submenus attached to it.
        _ = DestroyMenu(menu);
        return chosen;
    }

    public static SteamMode? ModeFor(nuint command)
    {
        if (command < FirstMode || command > LastMode)
        {
            return null;
        }
        return (SteamMode)(command - FirstMode);
    }

    public static int? ProfileFor(nuint command)
    {
        if (command < FirstProfile || command >= FirstProfile + (nuint)ProfileNames.Count)
        {
            return null;
        }
        return (int)(command - FirstProfile);
    }

    private static nint Profiles(MenuState state)
    {
        nint profiles = CreatePopupMenu();
        uint enabled = state.ActiveProfile is null ? MF_GRAYED : 0;
        for (int slot = 0; slot < state.Profiles.Count; slot++)
        {
            _ = AppendMenu(profiles, MF_STRING | enabled, FirstProfile + (nuint)slot, state.Profiles[slot]);
        }
        if (state.ActiveProfile is { } active)
        {
            uint last = (uint)FirstProfile + (uint)state.Profiles.Count - 1;
            _ = CheckMenuRadioItem(profiles, (uint)FirstProfile, last, (uint)FirstProfile + (uint)active, MF_BYCOMMAND);
        }
        return profiles;
    }

    private static nint Modes(Texts texts, SteamMode? current)
    {
        nint modes = CreatePopupMenu();
        uint enabled = current is null ? MF_GRAYED : 0;
        _ = AppendMenu(modes, MF_STRING | enabled, FirstMode + (nuint)SteamMode.Auto, texts.Auto);
        _ = AppendMenu(modes, MF_STRING | enabled, FirstMode + (nuint)SteamMode.Always, texts.Always);
        _ = AppendMenu(modes, MF_STRING | enabled, FirstMode + (nuint)SteamMode.Never, texts.Never);
        if (current is { } mode)
        {
            _ = CheckMenuRadioItem(modes, (uint)FirstMode, (uint)LastMode, (uint)(FirstMode + (nuint)mode), MF_BYCOMMAND);
        }
        return modes;
    }
}
