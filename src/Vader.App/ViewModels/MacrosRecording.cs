using CommunityToolkit.Mvvm.Input;
using Vader.Core.Ipc;

namespace Vader.App.ViewModels;

// Recording a macro from the pad's input at its full rate (InputFeed.Full).
public sealed partial class MacrosViewModel
{
    [RelayCommand]
    private Task ToggleRecordAsync()
    {
        if (Recording)
        {
            return StopRecordingAsync();
        }
        if (Selected is null)
        {
            return Task.CompletedTask;
        }
        recorder = new MacroRecorder();
        recordTarget = Selected;
        Recording = true;
        Note = Texts.Recording;
        return Watch(InputFeed.Full);
    }

    // Leaving the page ends a recording as if Stop was pressed.
    internal Task StopRecordingAsync()
    {
        if (!Recording || recorder is null)
        {
            return Task.CompletedTask;
        }
        Recording = false;
        Note = "";
        // The macro recorded into, even when another one was selected meanwhile; none if it was deleted.
        if (recordTarget is { } target && Macros.Contains(target))
        {
            target.SetSteps(MacroSteps.FromActions(recorder.Finish()));
        }
        recorder = null;
        recordTarget = null;
        return Watch(InputFeed.Off);
    }

    internal void OnInput(InputSnapshot snapshot)
    {
        if (recorder is null)
        {
            return;
        }
        recorder.Add(snapshot);
        if (recorder.Full)
        {
            _ = StopRecordingAsync();
        }
    }
}
