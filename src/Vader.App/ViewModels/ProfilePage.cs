using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// A page that edits the active slot's profile block: it shows the block whenever it is (re)loaded and sends each
// change at once. Values set while showing the block are not sent back.
public abstract partial class ProfilePage : ObservableObject
{
    private readonly BlockEditor editor;
    private bool showing;

    protected ProfilePage(BlockEditor editor)
    {
        this.editor = editor;
        editor.Loaded += Refresh;
    }

    [ObservableProperty]
    public partial bool Loaded { get; set; }

    protected void Change(Action<ProfileBlock> change)
    {
        if (showing || !Loaded)
        {
            return;
        }
        // The change is applied before the first await, so the page can show what follows from it at once.
        _ = editor.EditAsync(bytes => change(new ProfileBlock(bytes)));
        Refresh();
    }

    protected abstract void Show(ProfileBlock block);

    private void Refresh()
    {
        ProfileBlock? block = Read(editor.Bytes);
        Loaded = block is not null;
        if (block is null)
        {
            return;
        }
        showing = true;
        try
        {
            Show(block);
        }
        finally
        {
            showing = false;
        }
    }

    private static ProfileBlock? Read(byte[]? bytes)
    {
        if (bytes is null)
        {
            return null;
        }
        try
        {
            return new ProfileBlock(bytes);
        }
        catch (ArgumentException)
        {
            // A profile format this window does not know is shown as nothing to edit.
            return null;
        }
    }
}
