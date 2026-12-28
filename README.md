# TrayHub

One Windows 11 tray flyout for Bluetooth, Wi-Fi, sound output and sound input.

## Use it
Windows 11 only. There is no download yet, so build it first (see below), then run `dist\TrayHub\TrayHub.exe`. Keep the whole folder together.

This is a personal project, tested on one PC. Switching the default sound device uses an undocumented part of Windows (`IPolicyConfig`), as Windows offers no official way, so an update could break it.

- **Click the icon** to open or close the flyout. Esc or a click elsewhere also closes it.
- **Hide or rename devices:** on a sound page click the pencil beside a device, or on the Bluetooth page "Edit devices". Untick a device to hide it, or type a new name. Clear the name to get the original back. For a Wi-Fi network, click it and then the pencil. Names apply only inside TrayHub.
- **Send sound to a headset when it connects:** on the Bluetooth page click "Edit devices" and tick "Play sound here when it connects" under it. The microphone is never changed.
- **Tray icon:** shows the battery level, from green when full to red when empty, with a bolt when plugged in. Hover over it for the percentage.
- **Volume:** scroll the mouse wheel over either level.
- **Brightness:** drag or scroll the bottom slider. It controls the built-in screen only.
- **Strongest Wi-Fi:** tick "Auto-switch to strongest network" on the Wi-Fi page. It moves only between networks Windows connects to automatically, when another is clearly stronger for two checks a minute apart.
- **Right-click** for Windows settings, "Start with Windows" and Exit.
- If the icon is hidden, open the `^` menu by the clock and drag it onto the taskbar.

Only audio devices can be connected from the Bluetooth page. Mice, keyboards and others show "Settings", because Windows gives apps no safe way to connect them.

Settings and logs are in `%LOCALAPPDATA%\TrayHub`. Wi-Fi passwords are never written there.

## Build it
Needs the .NET 10 SDK.
```powershell
dotnet publish src/TrayHub.App -c Release -r win-x64 --self-contained true -o dist/TrayHub
```

To remove it: untick "Start with Windows", choose Exit, then delete the folder and `%LOCALAPPDATA%\TrayHub`.
