# TrayHub

One Windows 11 tray icon for Bluetooth, Wi-Fi, sound, brightness and battery, in a flyout that looks like it belongs there.

![TrayHub's Bluetooth, Wi-Fi and sound panels, and its right-click menu](docs/images/panels.png)

## Install
Paste this into PowerShell or Terminal:
```powershell
irm https://raw.githubusercontent.com/granterogers/TrayHub/main/install.ps1 | iex
```
Or download `TrayHub-Setup-x64.exe` from the [latest release](https://github.com/granterogers/TrayHub/releases/latest) and run it.

TrayHub then starts by itself and each time you sign in. Untick "Start with Windows" in its right-click menu to stop that. Run the same command again to upgrade. Remove it under Settings > Apps.

It needs Windows 11 on an Intel or AMD PC, and never asks for administrator rights. The installer isn't signed, so Windows may warn that it doesn't recognise it. GitHub builds and tests it from the code here.

## Hide Windows' own icons
TrayHub's icon sits beside Windows' own network, volume and battery icons. Windows has no setting to hide those three, but [Windhawk](https://windhawk.net), a separate free program, can:

1. Install it: `winget install RamenSoftware.Windhawk`
2. In Windhawk, find and install [Taskbar tray system icon tweaks](https://windhawk.net/mods/taskbar-tray-system-icon-tweaks) by m417z.
3. In that mod's settings, turn on "Hide volume icon", "Hide network icon" and "Hide battery icon", then save.

To undo it, turn the mod off. Windhawk works by changing Windows Explorer while it runs, so some antivirus programs object to it, and a Windows update can stop a mod working until it is updated. On a work PC, ask your IT team first.

## Use it
- **Click the icon** to open or close the flyout. Esc or a click elsewhere also closes it.
- **Hide or rename devices:** on a sound page click the pencil beside a device, or on the Bluetooth page "Edit devices". Untick a device to hide it, or type a new name. Clear the name to get the original back. For a Wi-Fi network, click it and then the pencil. Names apply only inside TrayHub.
- **Light and dark mode:** click the sun or moon to switch Windows and your apps to the other one.
- **Send sound to a headset when it connects:** on the Bluetooth page click "Edit devices" and tick "Play sound here when it connects" under it. Your microphone stays as it was. Programs that listen all the time can make a Bluetooth headset sound poor, because using its microphone drops it to call quality. If that happens, choose another microphone in that program.
- **Tray icon:** right-click it and open "Tray icon" to choose what it shows. Each choice has a picture of its icon. The version number is beside "Exit".
  - Unplug the PC and the icon changes to the battery by itself, then back when you plug it in. Pick another while unplugged and it stays.
  - **Battery:** the percentage, over a bar that is green, amber at 50% or less, and red at 20% or less, with a bolt while charging. The number turns red too at 10% or less.
  - **Headphone battery:** the same colours for your Bluetooth headphones. Grey when none are connected, or they don't report it.
  - **Wi-Fi signal:** from red when weak to green when strong.
  - **Internet quality:** how quickly the internet answers, from green when quick to red when slow. TrayHub checks every 15 seconds with the Microsoft server that Windows itself uses, only while this icon is chosen. It takes next to no data.
  - **Download speed:** how fast this PC is downloading at the moment, not the fastest it could. Grey when it isn't.
  - **Volume:** how loud the sound is set, and whether it is muted.
- **Hover summary:** hover over the icon for the battery and time left, headphones and other Bluetooth batteries, Wi-Fi, internet quality, volume, and the sound output and input in use. Right-click and open "Hover summary" to choose the lines, including download speed. Nothing is measured until you hover.
- **Headphone battery warning:** Windows notifies you once when connected headphones fall below 20%, whichever tray icon you chose. TrayHub checks once a minute. You won't see it while Do not disturb is on. To stop it, turn TrayHub off under Settings > System > Notifications.
- **Volume:** scroll the mouse wheel over either level.
- **Power saving:** the leaf switches [Travel Mode](https://github.com/granterogers/EnergySaverSwitch) on and off, and is lit while it saves. It needs that separate program. By default Travel Mode turns Wi-Fi and Bluetooth off, including a Bluetooth mouse or keyboard. To choose what it does, right-click the tray icon and open "Power saving settings". While it is on, TrayHub rests its switching between Wi-Fi networks.
- **Brightness:** drag or scroll the bottom slider. It controls the built-in screen only.
- **Strongest Wi-Fi:** tick "Auto-switch to strongest network" on the Wi-Fi page. It moves only between saved networks, when another is clearly stronger for two checks a minute apart. To leave one out, such as a phone's hotspot, click it and untick "Use for auto-switch".
- **Right-click** for Windows settings, "Start with Windows" and Exit.
- If the icon is hidden, open the `^` menu by the clock and drag it onto the taskbar.

Only audio devices can be connected from the Bluetooth page. Mice, keyboards and others show "Settings", because Windows gives apps no safe way to connect them.

Settings and logs are in `%LOCALAPPDATA%\TrayHub`. Wi-Fi passwords are never written there. Uninstalling leaves that folder, so delete it too if you want nothing left.

## Good to know
This is a personal project, tested on one PC. Switching the default sound device uses an undocumented part of Windows (`IPolicyConfig`), as Windows offers no official way, so an update could break it.

## Build it
Needs the .NET 10 SDK.
```powershell
dotnet publish src/TrayHub.App -c Release -r win-x64 --self-contained true -o dist/TrayHub
```

Then run `dist\TrayHub\TrayHub.exe`. Every version tag builds, tests and publishes a release: see [release.yml](.github/workflows/release.yml).

## Licence
MIT: see [LICENSE](LICENSE). It covers the code written for TrayHub.

The files ending in `.g.cs` were generated by [CsWin32](https://github.com/microsoft/CsWin32), which is also MIT.
