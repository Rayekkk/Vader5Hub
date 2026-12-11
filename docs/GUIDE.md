# Vader5 Hub guide

Everything that does not fit in the [README](../README.md). New here? Start with [Installation](../README.md#installation) and [Quick start](../README.md#quick-start).

**Use it:** [Every page](#using-vader5-hub) · [Troubleshooting](#troubleshooting) · [Updates](#updates)<br>
**Go deeper:** [What was tested](#what-was-tested) · [How it works](#how-it-works) · [Development](#development) · [Credits](#credits)

## Using Vader5 Hub

The Vader 5 Pro keeps four profiles in its own memory, and Steam can drive it as a full Vader 5 Pro with gyro and
paddles. Flydigi's Space Station sets the profiles up, but holds the pad all the time and leaves Steam to you.
Vader5 Hub edits the same profiles live, hands the pad to Steam and back on its own, and adds what the pad cannot do
alone: keys and mouse on the extra buttons, and a profile per game.

| Feature | What you get |
|---|---|
| **Steam mode** | **Auto** gives the pad to Steam Input while Steam runs, with gyro, paddles M1–M4 and the extra buttons, and hides the Xbox pad so Steam never sees two. **Always** and **Never** fix it either way |
| **Live editing** | Buttons, turbo, stick curves, dead zones, trigger range, gyro, vibration and lights reach the pad at once and stay in it, also on other PCs and consoles |
| **Four profiles** | Switch, rename and back up the pad's profiles, save one to a `.vaderprofile` file and load it again, or reset one to factory settings |
| **Lighting** | Flydigi's effects, a pattern made from your colours, or ten frames of ten LEDs painted by hand; save your own effects on the PC |
| **Macros** | Record a macro on the pad or build it step by step, with timing to the millisecond; it plays from the pad itself |
| **Keys and mouse** | The back paddles and extra buttons can press keyboard keys and mouse buttons, and the gyro or a stick can move the pointer |
| **Profile per game** | A listed game brings its profile to the front when its window does, and the previous one comes back after it |
| **Controller test** | Every button, both sticks with their roundness, triggers, gyro and accelerometer, live at the pad's full report rate |
| **Status that explains** | Battery, connection, firmware and what Steam is doing, with a plain-language note and a one-click fix when something needs you |
| **Charging Dock 2 Pro** | Effects, your own picture or GIF and the options of Flydigi's dock over USB, or the dock left to another program such as SignalRGB |
| **Firmware check** | Asks Flydigi's server whether the pad and the receiver have newer firmware, and opens Space Station to install it |
| **Eight languages** | English, Polski, Deutsch, Français, Español, Português, Italiano, Русский; the system's language by default, switchable live |
| **Updates** | Checks GitHub for a new release and installs it, checked against the release's SHA-256 |

### Requirements in detail

| Requirement | Details |
|---|---|
| System | Windows 10 22H2 or Windows 11, x64 |
| Controller | Flydigi Vader 5 Pro on its 2.4 GHz receiver or a USB cable. Bluetooth is not supported |
| Pad firmware | 7.1.4.1 or newer on the 7.1 line for editing and Steam mode. The 5.0 line (7.2.x) is shown with its status and firmware only; editing it comes in a later version |
| Steam (optional) | For Steam mode: Steam with Steam Input enabled for the controller |
| Dock (optional) | Flydigi Charging Dock 2 Pro connected to the PC by USB, for its lights and options |
| Installed by Setup | The [HidHide](https://github.com/nefarius/HidHide) driver and the .NET 10 Desktop Runtime, each only when missing |

### Overview and Steam mode

<a href="../.github/assets/overview-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/overview-dark.png"><img src="../.github/assets/overview-light.png" alt="Overview: the pad in Steam mode, battery, active profile and firmware" width="760"></picture></a>

**Overview** shows the pad, its battery, the active profile and the firmware, and who has the pad now: Steam or
other games.

| Steam mode | Meaning |
|---|---|
| Auto | Steam Input gets the pad while Steam runs; other games get the Xbox pad |
| Always | Steam mode stays on, also without Steam |
| Never | The pad is always an Xbox pad; Steam sees it as one too |

While Steam has the pad, Steam Input decides what the buttons and sticks do, so the profile pages only change the
lights and vibration; **Play outside Steam** on **Overview** hands the pad back.

### Buttons

<a href="../.github/assets/buttons-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/buttons-dark.png"><img src="../.github/assets/buttons-light.png" alt="Buttons: paddles and extra buttons, with keys and mouse on the PC" width="760"></picture></a>

Each paddle and extra button can stay as it is, act as another pad button, with or without turbo, or press a
keyboard key or a mouse button. Keys and mouse are sent by the program on the PC, so they work while Vader5 Hub runs
and outside Steam mode.

### Sticks and triggers

<a href="../.github/assets/sticks-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/sticks-dark.png"><img src="../.github/assets/sticks-light.png" alt="Sticks and triggers: curves, dead zones and trigger range" width="760"></picture></a>

Each stick has its own curve, range shape and dead zone, and each trigger its own start and end of travel.

### Gyro

<a href="../.github/assets/gyro-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/gyro-dark.png"><img src="../.github/assets/gyro-light.png" alt="Gyro: what it drives, how it switches on and its sensitivity" width="760"></picture></a>

The gyro can drive the left stick, the right stick or the mouse. Choose the button that switches it on, whether you
click or hold it, and the sensitivity.

### Lighting

<a href="../.github/assets/lights-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/lights-dark.png"><img src="../.github/assets/lights-light.png" alt="Lighting: Flydigi's effects and your own" width="760"></picture></a>

Pick one of Flydigi's effects or **Custom**: a ready pattern, or ten frames of ten LEDs that you paint by hand.
**Save as new…** keeps your effect on the PC.

### Macros

<a href="../.github/assets/macros-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/macros-dark.png"><img src="../.github/assets/macros-light.png" alt="Macros: steps with their timing" width="760"></picture></a>

Record a macro from the pad or add its steps by hand. It can play once, while you hold the button, or until you press
it again. Unlike other changes, macros are stored in the pad only after **Apply**. The pad cannot play the paddles or
the C, Z, LM and RM buttons; they can only start macros.

### Controller test

<a href="../.github/assets/test-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/test-dark.png"><img src="../.github/assets/test-light.png" alt="Controller test: buttons, sticks, triggers and motion live" width="760"></picture></a>

Shows every button, both sticks with their roundness, the triggers and the motion sensors live. It also works while
Steam has the pad.

### Profiles and backups

<a href="../.github/assets/profiles-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/profiles-dark.png"><img src="../.github/assets/profiles-light.png" alt="Profiles and backups: the pad's four profiles and profiles per game" width="760"></picture></a>

Switch, rename and back up the pad's four profiles, save one to a `.vaderprofile` file, or reset one to factory
settings. **Profiles for games** switches to a profile while a listed game is in front. It is off while Steam has
the pad.

### Dock

<a href="../.github/assets/dock-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/dock-dark.png"><img src="../.github/assets/dock-light.png" alt="Dock: the Charging Dock 2 Pro's effect, colours and options" width="760"></picture></a>

The page is shown while the Charging Dock 2 Pro is connected by USB. Choose an effect, its colours, brightness, speed
and direction, or your own picture or GIF, and press **Apply to dock**. **Leave the dock to another program** closes
the connection, for example for SignalRGB.

### Settings

<a href="../.github/assets/settings-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset="../.github/assets/settings-dark.png"><img src="../.github/assets/settings-light.png" alt="Settings: the pad's stick precision, sleep and buttons, then firmware" width="760"></picture></a>

Stick precision, sensitivity and smoothing, sleep, Fast Swap and the Turbo button are kept by the pad outside its
profiles. Below them are the firmware check, the language, program updates and the diagnostics file.

## Troubleshooting

| What you see | What to do |
|---|---|
| "Space Station is running and holds the pad…" | Press **Switch Space Station off**. Its service starts with Windows and holds the pad even with its window closed |
| "Steam did not take the pad" | Switch the pad off and on; if that does not help, restart Steam |
| "Steam no longer sees the pad" | Switch the pad off and on |
| "The pad's firmware is too old for Steam mode" | Update the pad to 7.1.4.1 or newer: **Settings → Firmware → Check for updates** opens Space Station for the update |
| "The Xbox pad could not be hidden" or "The HidHide driver is missing" | Run Setup again; it repairs HidHide |
| "More than one Vader 5 Pro is connected" | Keep one pad connected |
| Keys and mouse from the pad do nothing in one game | Windows does not pass input to programs running as administrator; run the game normally |
| SignalRGB or another lighting program fights over the dock | Switch on **Dock → Leave the dock to another program**. Vader5 Hub then keeps its connection to the dock closed until you switch it off |
| The pad glows but neither Vader5 Hub nor Steam sees it, with the receiver in the dock's USB port | Windows could not start the receiver behind the dock's built-in USB hub (Device Manager shows code 10). Plug the receiver into a USB port on the PC |
| The pad still acts as an Xbox pad in a game outside Steam | That is expected: games outside Steam only know the Xbox pad. Steam mode matters for Steam only |

**Reporting a problem:** **Settings → Diagnostics file → Save file…** writes one .zip with the logs, the pad's status
and the settings, with your Windows user name removed. Attach it to an [issue](https://github.com/Rayekkk/Vader5Hub/issues) with the app version, the
pad's firmware and what you did. [CHANGELOG.md](../CHANGELOG.md) lists the changes in each version.

## Updates

**Settings → Program update** shows when a new version is out; **Install** downloads it, checks its size and SHA-256 against
GitHub, and runs Setup quietly. Your settings, effects and profile backups stay.

### Uninstalling

Uninstall **Vader5 Hub** in **Settings → Apps**. The uninstaller stops the service, lifts the Xbox pad's hiding and
leaves HidHide installed for other programs. Profile backups in `%ProgramData%\Vader5 Hub` stay; delete that folder
too for a full cleanup.

## What was tested

I tested Vader5 Hub on my own Vader 5 Pro (firmware 7.1.5.4, receiver 0.4.6.7) and Charging Dock 2 Pro (firmware
0.0.3.9) on Windows 11:

- Steam mode in Auto, Always and Never, with Steam starting and closing;
- the receiver unplugged and back, a switch to the cable, and the pad switched off for a while;
- live edits in every profile, macros and a factory reset per profile;
- keys and mouse from the pad, profiles per game and the low-battery notification;
- the dock's effects, own GIFs and options;
- program updates and an upgrade from the previous version.

Not tested yet: Windows 10 and pads on the 5.0 firmware line (7.2.x). Bluetooth does not work. I checked the English
and Polish texts; the other translations have not been reviewed by native speakers.

The 364 automated tests replay pad traffic from recorded frames. Vader5 Hub never sends the pad a firmware or
factory command.

Vader5 Hub writes to your controller's memory and installs a driver. It is provided as is, without warranty (see
[LICENSE](../LICENSE)); use it at your own risk.

## How it works

### The service, the tray icon and the window

Vader5 Hub is three programs that act as one:

- **Vader5HubService** runs as LocalSystem and is the only process that talks to the pad and the dock. It opens the
  pad's command channel, switches Steam mode, keeps the Xbox pad hidden from Steam through HidHide, and writes profile
  changes as small transactions: a backup of the block before the first change, then only the bytes that changed.
- **Vader5HubAgent** is the tray icon. It starts the service when you sign in, sends keys and mouse input for the
  extra buttons and switches profiles per game. **Exit** in its menu ends all three.
- **Vader5Hub** is the settings window. It never opens the pad itself and closes completely when you close it.

They talk over a local named pipe that only signed-in users and the service can open. The service is started on
demand, so nothing runs while the tray icon is closed.

### Steam mode and HidHide

The Vader 5 Pro shows up twice: as an Xbox pad (XInput) and as its own device. In Steam mode the pad tells Steam it
is a Vader 5 Pro, so Steam Input gets the gyro, paddles and extra buttons. Steam would then see the Xbox pad as a
second controller, so while Steam mode is on the service asks HidHide to hide the Xbox pad. In **Auto**
the service watches for Steam and switches the pad over when Steam starts and back when it closes.

### The Charging Dock 2 Pro

The dock has its own USB connection and keeps one lighting effect and its options in its own memory, apart from the
pad's profiles. Every effect is drawn on the PC frame by frame, as Space Station does, and sent to the dock in small
acknowledged packs; the preview on the **Dock** page plays the same frames. Flydigi's own animation comes from Space
Station's files when it is installed. While Space Station runs, or while the dock is left to another program, the
service does not open the dock at all, so the two never talk to it at the same time.

### Where your data lives

| Folder | Contents |
|---|---|
| The pad | Its four profiles, lights and macros; Vader5 Hub reads and writes them in place |
| The dock | Its lighting effect and options |
| `%ProgramData%\Vader5 Hub` | The service's settings and log, and a backup of each profile block before it is first changed |
| `%LOCALAPPDATA%\Vader5 Hub` | Your PC-side settings (keys, mouse, games), saved light effects, the language and the window's log |

## Development

Requires the .NET 10 SDK and, for the installer, the Visual Studio C++ build tools (NativeAOT) and
[Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet build Vader.slnx                               # build everything
dotnet test tests/Vader.Tests                         # unit tests, pad traffic replayed from recorded frames
dotnet format Vader.slnx --verify-no-changes          # code style
.\Build.Vader.ps1                                     # artifacts\vader\installer\Vader5Hub-<version>-Setup-x64.exe
```

`Build.Vader.ps1` bundles the .NET 10 Windows Desktop Runtime x64 installer: download it from
[dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0) into `vendor\dotnet` or pass
`-DesktopRuntime <path>`. The script checks its Microsoft signature. `Vader5Hub.exe --render-live <folder> [language]`
renders every page off-screen in light and dark with a sample pad, for reviewing the UI without a controller.

| Project | Purpose |
|---|---|
| `src/Vader.Protocol` | Frames, commands and the layouts of the pad's stored blocks; no I/O |
| `src/Vader.Core` | Decisions (Steam mode, device policy, PC side) and the messages between processes; no I/O |
| `src/Vader.Device` | HID, the device tree, HidHide and every Windows call |
| `src/Vader.Service` | The LocalSystem service, the only writer to the pad |
| `src/Vader.Agent` | The tray icon and PC-side input |
| `src/Vader.App` | The WPF settings window (MVVM) |
| `tests/Vader.Tests` | xUnit tests |

## Credits

- **Flydigi** - the Vader 5 Pro and Space Station, whose behaviour Vader5 Hub follows
- [HidHide](https://github.com/nefarius/HidHide) by Nefarius Software Solutions - hides the Xbox pad from Steam
- [WPF UI](https://github.com/lepoco/wpfui) by lepo.co - the settings window's Fluent theme and controls
- [tux-invader](https://github.com/TJLawInOrbit/tux-invader), [Vader5-Control](https://github.com/AltMugen/Vader5-Control)
  and [padctl](https://github.com/BANANASJIM/padctl) - public research into the pad's protocol; no code from them is used

Component licenses are listed in [NOTICE](../NOTICE).

Flydigi, Vader and Space Station are trademarks of their owners.
