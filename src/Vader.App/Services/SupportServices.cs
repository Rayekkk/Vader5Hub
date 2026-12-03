namespace Vader.App.Services;

// What the Settings page's firmware, update and diagnostics rows reach outside the window; the defaults do nothing.
public sealed record SupportServices(IFirmwareServer Server, ISpaceStationApp SpaceStation, IDiagnostics Diagnostics, IAppUpdates? Updates = null, ILanguageChoice? Language = null)
{
    public static SupportServices None { get; } = new(new NoFirmwareServer(), new NoSpaceStationApp(), new NoDiagnostics());
}
