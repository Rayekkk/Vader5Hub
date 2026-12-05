namespace Vader.App.ViewModels;

// Runs the service's events on the window's thread; without a context (tests, renders) it runs them at once.
public sealed class UiThread(SynchronizationContext? context)
{
    public void Post(Action action)
    {
        if (context is null)
        {
            action();
            return;
        }
        context.Post(_ => action(), null);
    }
}

public enum ShellPage
{
    Overview,
    Buttons,
    Sticks,
    Gyro,
    Vibration,
    Lights,
    Macros,
    Test,
    Profiles,
    Settings,
    Dock,
}
