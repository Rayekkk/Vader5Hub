using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Agent;

// The four profiles' names for the tray menu, read from their profile blocks as the window reads them (// the service switches the pad back after reading another slot). Read when the pad arrives and whenever the menu opens, so a name
// changed in the window shows the next time. A slot not read yet, or with no name of the user's, shows "Profile N".
internal sealed class ProfileNames(ServiceLink link, TrayLanguage language, Action changed)
{
    private const int Slots = 4;
    private readonly string?[] names = new string?[Slots];
    private int reading;

    public static int Count => Slots;

    // "2 · FPS" as the window's profile switcher shows it, or "Profile 2".
    public string Label(int slot)
    {
        string? name = Volatile.Read(ref names[slot]);
        return name is null ? language.Current.ProfileName(slot) : $"{slot + 1} · {name}";
    }

    public void Refresh()
    {
        if (Interlocked.Exchange(ref reading, 1) == 0)
        {
            _ = ReadAsync();
        }
    }

    public void Forget()
    {
        for (int slot = 0; slot < Slots; slot++)
        {
            Volatile.Write(ref names[slot], null);
        }
    }

    private async Task ReadAsync()
    {
        try
        {
            for (int slot = 0; slot < Slots; slot++)
            {
                var request = new Request(IpcProtocol.Version, 0, RequestKind.ReadBlock, Slot: slot, Block: BlockKind.Profile);
                ServerMessage? reply = await link.AskAsync(request).ConfigureAwait(false);
                if (reply is { Result: ResultKind.Ok, Data.Bytes: { Length: >= ProfileTitle.Index + 2 * ProfileTitle.MaxChars } bytes })
                {
                    string stored = ProfileTitle.Read(bytes);
                    Volatile.Write(ref names[slot], ProfileTitle.IsDefault(stored, slot) ? null : stored);
                }
            }
        }
        finally
        {
            Volatile.Write(ref reading, 0);
        }
        changed();
    }
}
