using System.Globalization;
using System.Runtime.InteropServices;
using Vader.Core;
using Vader.Core.Ipc;
using static Vader.Device.Win32Ui;

namespace Vader.Agent;

// The notification-area icon and its menu on a hidden window. A hidden top-level popup, not a message-only window:
// only top-level windows get the TaskbarCreated broadcast, and the menu needs a window that can take the foreground.
internal sealed unsafe class TrayAgent : IDisposable
{
    internal const string WindowClass = "Vader5Hub.Agent";
    private const string SettingsExe = "Vader5Hub.exe";
    private const string SettingsProcess = "Vader5Hub";
    private const uint CallbackMessage = WM_APP + 1;
    // Posted by the service link from a pool thread; the tooltip is only touched on the window's thread.
    private const uint LinkChangedMessage = WM_APP + 2;
    private const uint IconId = 1;
    // NOTIFYICONDATAW.szTip holds 128 characters with the terminating null.
    private const int MaxTipLength = 127;
    // NOTIFYICONDATAW: szInfo[256], szInfoTitle[64], each ending in a zero.
    private const int MaxInfoLength = 255;
    private const int MaxInfoTitleLength = 63;
    // The C# compiler stores the ApplicationIcon as icon group 32512, and NativeAOT keeps the Win32 resources.
    private const nint AppIconResource = 32512;

    private readonly Action<string> log;
    private readonly TrayLanguage language;
    private readonly ServiceLink link;
    private readonly BatteryWarning battery = new();
    private readonly ProfileNames names;
    private readonly nint window;
    private readonly nint icon;
    // Shown while no pad is connected; the coloured icon when Windows could not make it.
    private readonly nint greyIcon;
    private bool padShown;
    private readonly uint taskbarCreated;
    private readonly GCHandle<TrayAgent> self;

    public TrayAgent(Action<string> log, TrayLanguage language, ServiceLink link)
    {
        this.log = log;
        this.language = language;
        this.link = link;
        nint instance = GetModuleHandle(0);
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        RegisterWindowClass(instance);
        window = CreateWindowEx(0, WindowClass, Texts.AppName, WS_POPUP, 0, 0, 0, 0, 0, 0, instance, 0);
        self = new GCHandle<TrayAgent>(this);
        _ = SetWindowLongPtr(window, GWLP_USERDATA, GCHandle<TrayAgent>.ToIntPtr(self));
        icon = LoadImage(instance, AppIconResource, IMAGE_ICON, GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), 0);
        greyIcon = Device.GreyIcon.From(icon);
        names = new ProfileNames(link, language, OnLinkChanged);
        AddIcon();
        link.Changed += OnLinkChanged;
    }

    private Texts Words => language.Current;

    public static void RunMessageLoop()
    {
        while (GetMessage(out Msg message, 0, 0, 0) > 0)
        {
            _ = TranslateMessage(in message);
            _ = DispatchMessage(in message);
        }
    }

    public void Dispose()
    {
        link.Changed -= OnLinkChanged;
        _ = DestroyWindow(window);
        _ = DestroyIcon(icon);
        if (greyIcon != 0)
        {
            _ = DestroyIcon(greyIcon);
        }
        self.Dispose();
    }

    private static void RegisterWindowClass(nint instance)
    {
        fixed (char* name = WindowClass)
        {
            var windowClass = new WndClassEx
            {
                Size = (uint)sizeof(WndClassEx),
                WndProc = &WindowProc,
                Instance = instance,
                ClassName = name,
            };
            _ = RegisterClassEx(in windowClass);
        }
    }

    [UnmanagedCallersOnly]
    private static nint WindowProc(nint window, uint message, nint wParam, nint lParam)
    {
        nint state = GetWindowLongPtr(window, GWLP_USERDATA);
        if (state == 0)
        {
            return DefWindowProc(window, message, wParam, lParam);
        }
        return GCHandle<TrayAgent>.FromIntPtr(state).Target.OnMessage(message, wParam, lParam);
    }

    private void OnLinkChanged()
    {
        _ = PostMessage(window, LinkChangedMessage, 0, 0);
    }

    private nint OnMessage(uint message, nint wParam, nint lParam)
    {
        if (message == taskbarCreated)
        {
            // Explorer restarted and lost every icon.
            AddIcon();
            return 0;
        }
        switch (message)
        {
            case CallbackMessage:
                OnIconEvent(wParam, lParam);
                return 0;
            case LinkChangedMessage:
                FollowPad();
                UpdateTip();
                TellBattery();
                return 0;
            case WM_CLOSE:
                _ = DestroyWindow(window);
                return 0;
            case WM_DESTROY:
                RemoveIcon();
                PostQuitMessage(0);
                return 0;
            default:
                return DefWindowProc(window, message, wParam, lParam);
        }
    }

    // NOTIFYICON_VERSION_4: the event is in LOWORD(lParam), the anchor point in wParam. A click or Enter opens the
    // window, as with other tray icons; the menu comes with the context click (Windows already maps swapped buttons).
    private void OnIconEvent(nint wParam, nint lParam)
    {
        uint iconEvent = (uint)(lParam & 0xFFFF);
        if (iconEvent is NIN_SELECT or NIN_KEYSELECT)
        {
            OpenSettings();
            return;
        }
        if (iconEvent != WM_CONTEXTMENU)
        {
            return;
        }
        int x = (short)(wParam & 0xFFFF);
        int y = (short)((wParam >> 16) & 0xFFFF);
        // Names changed in the window meanwhile show the next time the menu opens.
        names.Refresh();
        // Without the foreground the menu would not close on a click elsewhere.
        _ = SetForegroundWindow(window);
        int chosen = TrayMenu.Show(window, x, y, Words, Menu());
        _ = PostMessage(window, WM_NULL, 0, 0);
        OnCommand((nuint)chosen);
    }

    private void OnCommand(nuint command)
    {
        if (TrayMenu.ModeFor(command) is { } mode)
        {
            link.RequestSteamMode(mode);
        }
        else if (TrayMenu.ProfileFor(command) is { } slot)
        {
            link.Send(new Request(IpcProtocol.Version, 0, RequestKind.SwitchSlot, Slot: slot));
        }
        else if (command == TrayMenu.OpenSettings)
        {
            OpenSettings();
        }
        else if (command == TrayMenu.Exit)
        {
            ExitProgram();
        }
    }

    // The whole program ends: the window, the service, then this icon. The icon goes
    // once the service has answered, or at once when it is not there. WM_CLOSE alone (Vader5HubAgent --exit, the installer)
    // ends only the icon.
    private void ExitProgram()
    {
        log("exit: the window, the service and the tray");
        Device.WindowFront.CloseAll(SettingsProcess);
        link.Send(new Request(IpcProtocol.Version, 0, RequestKind.Shutdown), result =>
        {
            log($"service shutdown: {result}");
            _ = PostMessage(window, WM_CLOSE, 0, 0);
        });
    }

    private MenuState Menu()
    {
        LinkState state = link.State;
        BridgeStatus? status = state.Status;
        bool pad = status is { Connected: true };
        string[] profiles = [.. Enumerable.Range(0, ProfileNames.Count).Select(names.Label)];
        int? active = pad && status!.ActiveSlot is { } slot && slot >= 0 && slot < ProfileNames.Count ? slot : null;
        return new MenuState(Words.StatusLine(state, names), Words.AttentionLine(state), profiles, active, status?.SteamMode);
    }

    // Names are read once the pad is there and forgotten when it leaves: another pad may come next.
    private void FollowPad()
    {
        bool pad = link.State.Status is { Connected: true };
        if (pad && !padShown)
        {
            names.Refresh();
        }
        else if (!pad && padShown)
        {
            names.Forget();
        }
        padShown = pad;
    }

    private static void OpenSettings()
    {
        string path = Path.Combine(AppContext.BaseDirectory, SettingsExe);
        if (File.Exists(path))
        {
            _ = ShellExecute(0, "open", path, null, AppContext.BaseDirectory, SW_SHOWNORMAL);
        }
    }

    private void AddIcon()
    {
        NotifyIconData data = IconData(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        bool added = Shell_NotifyIcon(NIM_ADD, in data);
        data.TimeoutOrVersion = NOTIFYICON_VERSION_4;
        _ = Shell_NotifyIcon(NIM_SETVERSION, in data);
        log(added ? $"icon added (icon handle {(icon != 0 ? "loaded" : "missing")})" : "icon add failed");
    }

    private void UpdateTip()
    {
        NotifyIconData data = IconData(NIF_TIP | NIF_SHOWTIP | NIF_ICON);
        _ = Shell_NotifyIcon(NIM_MODIFY, in data);
    }

    // One Windows notification per drop to 20 % (BatteryWarning), shown with the app's icon.
    private void TellBattery()
    {
        BridgeStatus? status = link.State.Status;
        if (!battery.ShouldTell(status))
        {
            return;
        }
        NotifyIconData data = IconData(NIF_INFO);
        data.InfoFlags = NIIF_USER | NIIF_LARGE_ICON;
        int percent = (status?.BatteryLevel ?? 0) * 20;
        string title = string.Format(CultureInfo.CurrentCulture, Words.BatteryLowTitle, percent);
        title.AsSpan(0, Math.Min(title.Length, MaxInfoTitleLength)).CopyTo(new Span<char>(data.InfoTitle, MaxInfoTitleLength));
        Words.BatteryLowText.AsSpan(0, Math.Min(Words.BatteryLowText.Length, MaxInfoLength)).CopyTo(new Span<char>(data.Info, MaxInfoLength));
        bool shown = Shell_NotifyIcon(NIM_MODIFY, in data);
        log($"battery {percent} %: notification {(shown ? "shown" : "failed")}");
    }

    private void RemoveIcon()
    {
        NotifyIconData data = IconData(0);
        _ = Shell_NotifyIcon(NIM_DELETE, in data);
    }

    private NotifyIconData IconData(uint flags)
    {
        var data = new NotifyIconData
        {
            Size = (uint)sizeof(NotifyIconData),
            Window = window,
            Id = IconId,
            Flags = flags,
            CallbackMessage = CallbackMessage,
            Icon = link.State.Status is { Connected: true } || greyIcon == 0 ? icon : greyIcon,
        };
        string tip = Words.Tooltip(link.State, names);
        tip.AsSpan(0, Math.Min(tip.Length, MaxTipLength)).CopyTo(new Span<char>(data.Tip, MaxTipLength));
        return data;
    }
}
