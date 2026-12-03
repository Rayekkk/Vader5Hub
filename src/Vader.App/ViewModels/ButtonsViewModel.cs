using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Buttons page: what each key sends and its turbo.
public sealed class ButtonsViewModel : ProfilePage
{
    // The pad's key numbers: M1..M4, then C, Z, LM, RM.
    private static readonly int[] PaddleKeys = [18, 19, 20, 21];
    private static readonly int[] ExtraKeys = [16, 17, 22, 23];

    private readonly KeyRowHost host;

    public ButtonsViewModel(BlockEditor editor, EditorTexts texts, KeyRowHost host) : base(editor)
    {
        this.host = host;
        Texts = texts.Buttons;
        TargetNames = [Texts.Unchanged, .. ProfileBlock.MappingTargets.Select(ButtonTexts.Name)];
        Paddles = Rows(PaddleKeys, texts);
        Extra = Rows(ExtraKeys, texts);
        Standard = Rows(ProfileBlock.MappingTargets, texts);
    }

    public ButtonTexts Texts { get; }

    public IReadOnlyList<string> TargetNames { get; }

    public static IReadOnlyList<int> Rates { get; } = [5, 10, 15, 20, 25, 30];

    public IReadOnlyList<KeyRow> Paddles { get; }

    public IReadOnlyList<KeyRow> Extra { get; }

    public IReadOnlyList<KeyRow> Standard { get; }

    protected override void Show(ProfileBlock block)
    {
        foreach (KeyRow row in Paddles.Concat(Extra).Concat(Standard))
        {
            row.Show(block);
        }
    }

    private KeyRow[] Rows(IEnumerable<int> keys, EditorTexts texts)
    {
        return [.. keys.Select(k => new KeyRow(k, texts.Buttons, TargetNames, Change, host))];
    }
}
