<p><img src="docs/banner.png" alt="Vader5 Hub: Windows app for the Flydigi Vader 5 Pro" width="100%"></p>

<div align="center">

[![Release](https://img.shields.io/github/v/release/Rayekkk/Vader5Hub?label=release&style=flat-square&logoColor=white&logo=github&color=C2410C)](https://github.com/Rayekkk/Vader5Hub/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Rayekkk/Vader5Hub/total?label=downloads&style=flat-square&logoColor=white&color=15803D&logo=data%3Aimage%2Fsvg%2Bxml%3Bbase64%2CPHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0iI2ZmZiI%2BPHBhdGggZD0iTTkgMmg2djhoNWwtOCA4LTgtOGg1ek0zIDIwaDE4djJIM3oiLz48L3N2Zz4%3D)](https://github.com/Rayekkk/Vader5Hub/releases)
[![Last commit](https://img.shields.io/github/last-commit/Rayekkk/Vader5Hub?label=last%20commit&style=flat-square&logoColor=white&logo=git&color=0969DA)](https://github.com/Rayekkk/Vader5Hub/commits/main)
[![License](https://img.shields.io/badge/license-MIT-9A6700?style=flat-square&logoColor=white&logo=opensourceinitiative)](LICENSE)<br>
[![Tested on](https://img.shields.io/badge/tested_on-Vader_5_Pro-6E40C9?style=flat-square)](#requirements)
[![Windows 10 22H2 or 11](https://img.shields.io/badge/Windows-10_%7C_11-0E7490?style=flat-square&logoColor=white&logo=data%3Aimage%2Fsvg%2Bxml%3Bbase64%2CPHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0iI2ZmZiI%2BPHBhdGggZD0iTTIgMmg5djlIMnpNMTMgMmg5djloLTl6TTIgMTNoOXY5SDJ6TTEzIDEzaDl2OWgtOXoiLz48L3N2Zz4%3D)](#requirements)

**Windows app for the Flydigi Vader 5 Pro controller.** Set up its buttons, sticks, gyro, lights and macros, stored in the pad itself. Steam Input gets the pad while Steam runs, and every other game sees an Xbox pad, without switching anything by hand.

[Features](#features) · [Requirements](#requirements) · [Installation](#installation) · [Quick start](#quick-start) · [Common problems](#common-problems) · [Documentation](#documentation)

</div>

<p><a href=".github/assets/overview-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/overview-dark.png"><img src=".github/assets/overview-light.png" alt="Overview: the pad in Steam mode, battery, active profile and firmware" width="100%"></picture></a></p>

<table>
<tr>
<td align="center" width="50%"><a href=".github/assets/buttons-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/buttons-dark.png"><img src=".github/assets/buttons-light.png" alt="Buttons: paddles and extra buttons, with keys and mouse on the PC"></picture></a><br><a href="docs/GUIDE.md#buttons">Buttons</a></td>
<td align="center" width="50%"><a href=".github/assets/sticks-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/sticks-dark.png"><img src=".github/assets/sticks-light.png" alt="Sticks and triggers: curves, dead zones and trigger range"></picture></a><br><a href="docs/GUIDE.md#sticks-and-triggers">Sticks and triggers</a></td>
</tr>
<tr>
<td align="center" width="50%"><a href=".github/assets/lights-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/lights-dark.png"><img src=".github/assets/lights-light.png" alt="Lighting: Flydigi's effects and your own"></picture></a><br><a href="docs/GUIDE.md#lighting">Lighting</a></td>
<td align="center" width="50%"><a href=".github/assets/macros-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/macros-dark.png"><img src=".github/assets/macros-light.png" alt="Macros: steps with their timing"></picture></a><br><a href="docs/GUIDE.md#macros">Macros</a></td>
</tr>
<tr>
<td align="center" width="50%"><a href=".github/assets/test-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/test-dark.png"><img src=".github/assets/test-light.png" alt="Controller test: buttons, sticks, triggers and motion live"></picture></a><br><a href="docs/GUIDE.md#controller-test">Controller test</a></td>
<td align="center" width="50%"><a href=".github/assets/dock-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/dock-dark.png"><img src=".github/assets/dock-light.png" alt="Dock: the Charging Dock 2 Pro's effect, colours and options"></picture></a><br><a href="docs/GUIDE.md#dock">Charging Dock 2 Pro</a></td>
</tr>
<tr>
<td align="center" width="50%"><a href=".github/assets/profiles-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/profiles-dark.png"><img src=".github/assets/profiles-light.png" alt="Profiles and backups: the pad's four profiles and profiles per game"></picture></a><br><a href="docs/GUIDE.md#profiles-and-backups">Profiles and backups</a></td>
<td align="center" width="50%"><a href=".github/assets/gyro-dark.png"><picture><source media="(prefers-color-scheme: dark)" srcset=".github/assets/gyro-dark.png"><img src=".github/assets/gyro-light.png" alt="Gyro: what it drives, how it switches on and its sensitivity"></picture></a><br><a href="docs/GUIDE.md#gyro">Gyro</a></td>
</tr>
</table>

## Features

| Feature | What you can do |
|---|---|
| **[Steam mode](docs/GUIDE.md#overview-and-steam-mode)** | Steam Input gets the gyro, paddles and extra buttons while Steam runs, and never sees two pads. **Auto**, **Always** or **Never** |
| **[Buttons](docs/GUIDE.md#buttons)** | Give each paddle and extra button another pad button, turbo, or a keyboard key or mouse button |
| **[Sticks and triggers](docs/GUIDE.md#sticks-and-triggers)** | Set each stick's curve, range shape and dead zone, and each trigger's travel. Changes reach the pad at once and stay in it, also on other PCs and consoles |
| **[Gyro](docs/GUIDE.md#gyro)** | Let the gyro drive a stick or the mouse, choose the button that switches it on, and its sensitivity |
| **[Lighting](docs/GUIDE.md#lighting)** | Pick one of Flydigi's effects, or paint your own and save it on the PC |
| **[Macros](docs/GUIDE.md#macros)** | Record a macro on the pad or build it step by step, with timing to the millisecond. It plays from the pad itself |
| **[Profiles and backups](docs/GUIDE.md#profiles-and-backups)** | Switch, rename, back up and reset the pad's four profiles, and give a listed game its own profile |
| **[Controller test](docs/GUIDE.md#controller-test)** | See every button, both sticks with their roundness, the triggers and the motion sensors live |
| **[Charging Dock 2 Pro](docs/GUIDE.md#dock)** | Set the dock's effect, your own picture or GIF and its options, or leave the dock to another program |
| **[Settings](docs/GUIDE.md#settings)** | Set what the pad keeps outside its profiles, check the firmware, update the app and pick one of eight languages |

Profiles, lights and macros are stored in the pad, so they keep working without the app. Keys, mouse and profiles
per game come from the app on the PC and work while it runs.

**Safety:** before the first change to a profile, the app backs up that block of the pad's memory. It never sends the
pad a firmware or factory command. Uninstalling stops the service and lifts the Xbox pad's hiding; HidHide stays for
other programs.

## Requirements

| Requirement | Details |
|---|---|
| **System** | Windows 10 22H2 or Windows 11, x64. Tested on Windows 11 |
| **Controller** | **Flydigi Vader 5 Pro** on its 2.4 GHz receiver or a USB cable. Bluetooth is not supported |
| **Pad firmware** | 7.1.4.1 or newer on the 7.1 line, tested on 7.1.5.4. On the 5.0 line (7.2.x) you only see the status |
| **Dock** | Optional: Charging Dock 2 Pro connected by USB, tested on firmware 0.0.3.9 |
| **Installed by Setup** | The [HidHide](https://github.com/nefarius/HidHide) driver and the .NET 10 Desktop Runtime, each only when missing |

Not checked yet: Windows 10, pads on the 5.0 firmware line, and the translations other than Polish.

## Installation

1. Download `Vader5Hub-<version>-Setup-x64.exe` from [Releases](https://github.com/Rayekkk/Vader5Hub/releases/latest).
2. Run it and follow Setup. It needs administrator rights once, to install the background service and HidHide.
3. Vader5 Hub starts with its tray icon. If Flydigi Space Station runs, let the app switch it off: both cannot hold the pad at the same time. You can switch it back on in **Settings**.

Setup is not code-signed, so Windows SmartScreen may warn on the first run: choose **More info → Run anyway**.

### Updating and uninstalling

- **Update:** open **Settings → Program update** and choose **Install**. Your settings, effects and profile backups stay.
- **Uninstall:** remove **Vader5 Hub** in Windows **Settings → Apps**. HidHide and the [profile backups](docs/GUIDE.md#uninstalling) stay.

## Quick start

1. Connect the pad and open **Vader5 Hub** from the tray icon. **Overview** shows the pad, its battery and the active profile.
2. Pick a profile at the top and change what you like on **Buttons**, **Sticks and triggers**, **Gyro**, **Vibration** and **Lighting**. There is nothing to save.
3. Leave **Steam mode** on **Auto**. While Steam runs, set buttons and sticks in Steam Input; in every other game the pad is an Xbox pad with your profile.

## Common problems

| What you see | What to do |
|---|---|
| "Space Station is running and holds the pad…" | Press **Switch Space Station off** |
| "Steam did not take the pad" | Switch the pad off and on. If that does not help, restart Steam |
| "The Xbox pad could not be hidden" | Run Setup again; it repairs HidHide |
| Keys and mouse from the pad do nothing in one game | The game runs as administrator. Run it normally |
| SignalRGB or another program fights over the dock | Turn on **Dock → Leave the dock to another program** |

More answers are in the [full guide](docs/GUIDE.md#troubleshooting). Still stuck? Save **Settings → Diagnostics file** and attach it to a [new issue](https://github.com/Rayekkk/Vader5Hub/issues), with the app version and the pad's firmware.

## Documentation

- [Guide](docs/GUIDE.md): every page and option, from [Overview and Steam mode](docs/GUIDE.md#overview-and-steam-mode) to [Settings](docs/GUIDE.md#settings)
- [Requirements in detail](docs/GUIDE.md#requirements-in-detail) and [what was tested](docs/GUIDE.md#what-was-tested): firmware lines, Steam, the dock
- [Troubleshooting](docs/GUIDE.md#troubleshooting): every message and what to do, and how to report a problem
- [How it works](docs/GUIDE.md#how-it-works): the service, tray icon and window, Steam mode with HidHide, and [where your data lives](docs/GUIDE.md#where-your-data-lives)
- [Building from source](docs/GUIDE.md#development), [changelog](CHANGELOG.md)

## AI disclosure

Most of this code was written by AI. What I tested, and what I haven't, is listed under [Requirements](#requirements), and every release is in the [changelog](CHANGELOG.md). I'm an IT engineer, I know what this code does, and I run it on my own hardware. Bugs are on me, not the AI.

## About this project

Released under the [MIT](LICENSE) license; other licenses are listed in [NOTICE](NOTICE). Thanks to the [people and projects](docs/GUIDE.md#credits) it builds on. Not affiliated with or endorsed by Flydigi or Valve.
