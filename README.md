<div align="center">

<img src="docs/images/panels.png" alt="TrayHub: everything you reach for, in one Windows 11 tray icon. Its Wi-Fi and Bluetooth panels are open above the taskbar.">

<br><br>

[![Latest release](https://img.shields.io/github/v/release/granterogers/TrayHub?style=for-the-badge&label=Download&color=4CC2FF&labelColor=0B1030)](https://github.com/granterogers/TrayHub/releases/latest)
[![Build](https://img.shields.io/github/actions/workflow/status/granterogers/TrayHub/release.yml?style=for-the-badge&label=Build&labelColor=0B1030)](https://github.com/granterogers/TrayHub/actions/workflows/release.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-7B3DFF?style=for-the-badge&labelColor=0B1030)
[![MIT licence](https://img.shields.io/github/license/granterogers/TrayHub?style=for-the-badge&label=Licence&color=00B7C2&labelColor=0B1030)](LICENSE)

**Connect your headphones, change network, move the sound, dim the screen and check every battery.**<br>
One icon by the clock, one small flyout, no digging through Settings.

[**Install**](#install) &nbsp;·&nbsp; [**Features**](#features) &nbsp;·&nbsp; [**How to**](#how-to) &nbsp;·&nbsp; [**Hide Windows' icons**](#hide-windows-own-icons) &nbsp;·&nbsp; [**Privacy**](#privacy)

</div>

## Take the tour

<div align="center">
<img src="docs/images/tour.webp" alt="An animated tour. A click on the tray icon opens the flyout, then the Bluetooth, Wi-Fi and sound panels, then light mode. Last, hovering over the icon lists every reading.">
</div>

## Install

Paste this into PowerShell or Terminal:

```powershell
irm https://raw.githubusercontent.com/granterogers/TrayHub/main/install.ps1 | iex
```

Or download **`TrayHub-Setup-x64.exe`** from the [latest release](https://github.com/granterogers/TrayHub/releases/latest) and run it.

| | |
|---|---|
| **Needs** | Windows 11 on an Intel or AMD PC |
| **Administrator rights** | Never |
| **Appears in** | The Start menu, and Settings > Apps |
| **Its icon** | Windows hides new ones behind the ^ arrow by the clock. Drag it onto the taskbar to keep it in view |
| **Starts with Windows** | Yes, unless you untick it in the right-click menu |
| **Upgrade** | Run the same command again |
| **Remove** | Settings > Apps |

> [!NOTE]
> The installer isn't signed, so Windows may warn that it doesn't recognise it. GitHub builds and tests every release from the code here.

## Features

<table>
<tr>
<td width="50%" valign="top">
<img src="docs/images/bluetooth.webp" alt="The Bluetooth panel, and the same panel while devices are being renamed">
<h3>🎧 Bluetooth</h3>
Connect headphones and speakers in one click, and see the battery level of everything that reports one. Rename devices, hide the ones you never use, and send sound to a headset the moment it connects.
</td>
<td width="50%" valign="top">
<img src="docs/images/wifi.webp" alt="The Wi-Fi panel, and the same panel with one saved network opened">
<h3>📶 Wi-Fi</h3>
Join, rename or forget networks. Turn on auto-switch and TrayHub moves you to whichever saved network is clearly the strongest, leaving out any you choose, such as a phone's hotspot.
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="docs/images/sound.webp" alt="The sound output and sound input panels">
<h3>🔊 Sound</h3>
Pick your speakers and microphone, and scroll the mouse wheel to change either level. Live, colour-coded bars show what is playing and what your microphone hears.
</td>
<td width="50%" valign="top">
<img src="docs/images/icons.webp" alt="The six tray icons: battery, headphones, Wi-Fi signal, internet quality, download speed and volume">
<h3>🔋 A tray icon that tells you something</h3>
Choose from six: battery, headphone battery, Wi-Fi signal, internet quality, download speed or volume. Unplug the PC and it becomes the battery by itself. A red exclamation mark warns when Wi-Fi is connected but there is no internet.
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="docs/images/hover.webp" alt="The hover summary, listing batteries, time left, Wi-Fi, internet quality, volume and sound devices">
<h3>👀 Everything on hover</h3>
Rest the pointer on the icon for every battery, the time left, Wi-Fi, internet quality, volume and the sound devices in use. You choose the lines.
</td>
<td width="50%" valign="top">
<img src="docs/images/theme.webp" alt="The flyout in dark mode and in light mode">
<h3>🌗 Light and dark</h3>
One click on the sun or moon switches Windows and your apps together. TrayHub follows your theme, and you set how see-through it is.
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="docs/images/power.webp" alt="The power saving panel with a tick box for each thing it changes, and its list of the busiest apps with two of them paused">
<h3>🍃 Power saving</h3>
One switch stretches the battery, then puts your own settings back. Tick what it may change: Wi-Fi, Bluetooth, the screen, the processor and more. It also finds the apps that drain the battery, and can pause them for you meanwhile.
</td>
<td width="50%" valign="top">
<img src="docs/images/menu.webp" alt="The right-click menu, and the same menu with the tray icon choices open">
<h3>⚙️ Yours to arrange</h3>
Right-click for the icon, the hover lines, transparency, live levels and starting with Windows, plus shortcuts to the Windows settings behind each panel.
</td>
</tr>
</table>

**Also in there:** screen brightness · a warning when headphones drop below 20% · "Add device" for pairing · a plain-English message in the flyout when something fails, never a pop-up · keyboard and Narrator support

<sub>The pictures are drawn by TrayHub itself. The devices and networks in them are made up, and the tour is put together from those pictures.</sub>

## How to

Click the icon to open or close the flyout. Esc or a click elsewhere also closes it. If the icon is hidden, open the `^` menu by the clock and drag it onto the taskbar.

<details>
<summary><b>Hide or rename a device or network</b></summary>
<br>

- **Sound devices:** click the pencil beside one.
- **Bluetooth devices:** click "Edit devices".
- **Wi-Fi networks:** click one, then the pencil. Networks can be renamed but not hidden.

Untick a device to hide it, or type a new name. Clear the name to get the original back. Names apply only inside TrayHub.
</details>

<details>
<summary><b>Send sound to a headset when it connects</b></summary>
<br>

On the Bluetooth page click "Edit devices" and tick "Switch sound here" under the headset. Your microphone stays as it was.

Programs that listen all the time can make a Bluetooth headset sound poor, because using its microphone drops it to call quality. If that happens, choose another microphone in that program.
</details>

<details>
<summary><b>Stay on the strongest Wi-Fi</b></summary>
<br>

Tick "Auto-switch to strongest network" on the Wi-Fi page. It moves only between saved networks, when another is clearly stronger for two checks a minute apart. To leave one out, click it and untick "Use for auto-switch".
</details>

<details>
<summary><b>Choose the tray icon, and what its colours mean</b></summary>
<br>

Right-click the icon and open "Tray icon".

| Icon | What it shows |
|---|---|
| **Battery** | The percentage, over a bar that is green, amber at 50% or less, and red at 20% or less, with a bolt while charging. The number turns red too at 10% or less. |
| **Headphone battery** | The same colours for your Bluetooth headphones. Grey when none are connected, or they don't report it. |
| **Wi-Fi signal** | From red when weak to green when strong. |
| **Internet quality** | How quickly the internet answers, from green when quick to red when slow. |
| **Download speed** | How fast this PC is downloading at the moment, not the fastest it could. Grey when it isn't. |
| **Volume** | How loud the sound is set, and whether it is muted. |

Unplug the PC and the icon changes to the battery, then back when you plug it in. Pick another while unplugged and it stays.

**A red exclamation mark** on any of them means that Wi-Fi is connected but leads nowhere: either there is no internet, or the network wants you to sign in first. Hover over the icon to see which. It goes as soon as Windows finds the internet again.
</details>

<details>
<summary><b>Choose the hover summary's lines</b></summary>
<br>

Right-click the icon and open "Hover summary". Download speed is off to begin with. Nothing is measured until you hover.
</details>

<details>
<summary><b>Save power</b></summary>
<br>

Click the leaf. Its panel opens and asks whether you are sure, and says if Wi-Fi or Bluetooth would go off. "Yes" turns power saving on, and "No" closes the panel. To turn it off, click the leaf again, then the switch at the top. The leaf is lit while power is being saved, and TrayHub rests its switching between Wi-Fi networks meanwhile.

The tick boxes choose what changes. A box you change while power saving is on takes effect straight away. It is all built in, with nothing else to install.

- If the refresh rate changes, TrayHub asks whether the screen looks right. Without an answer it goes back after 15 seconds.
- Anything you change by hand meanwhile, such as the brightness, stays as you set it.
- Your own settings are saved before anything changes. Turning power saving off or closing TrayHub puts them back, and after a crash TrayHub picks up where it was.
- If you used the separate Travel Mode program, turn it off and remove it, so that the two don't get in each other's way.

**Busiest apps**, at the bottom of the panel, lists what keeps the processor and graphics busy, averaged over the last few minutes so that a short burst doesn't count. Hover over an app for the figures.

"Holds graphics memory" means an app is keeping a lot in a separate graphics chip while doing little, which can keep that chip awake. Closing the app frees it; pausing doesn't.

- **Press pause** to freeze an app. It is minimised, stops using the processor and loses nothing. Press play, or bring up its window, and it carries on where it was.
- **Press its X** to close it now. If it stays open, a second press forces it.
- **Tick an app** to have this done whenever power saving turns on, and undone when it turns off. Choose between "Pause them" and "Close them" above the list.
- Ticked apps are never forced. One that you are using, that is using sound, as in a call, or that asks about unsaved work is left alone, and TrayHub tells you.
- A paused app can't fetch messages, sync or remind you of anything, and may have to reconnect afterwards.
- Apps that handle all your typing or mouse moves, such as shortcut and autocorrect tools, can't be paused, as that would slow the whole PC.
- Every paused app wakes by itself when TrayHub closes, and before Windows signs out.
- Windows' own programs are never listed.

> **To begin with, it turns Wi-Fi and Bluetooth off, including a Bluetooth mouse or keyboard.** Untick those two to keep them.
</details>

<details>
<summary><b>Stop the headphone battery warning</b></summary>
<br>

Windows notifies you once when connected headphones fall below 20%. TrayHub checks once a minute, and you won't see it while Do not disturb is on. To stop it, turn TrayHub off under Settings > System > Notifications.
</details>

## Hide Windows' own icons

TrayHub's icon sits beside Windows' own network, volume and battery icons. Windows has no setting to hide those three, but [Windhawk](https://windhawk.net), a separate free program, can:

1. Install it: `winget install RamenSoftware.Windhawk`
2. In Windhawk, find and install [Taskbar tray system icon tweaks](https://windhawk.net/mods/taskbar-tray-system-icon-tweaks) by m417z.
3. In that mod's settings, turn on "Hide volume icon", "Hide network icon" and "Hide battery icon", then save.

To undo it, turn the mod off.

> [!WARNING]
> Windhawk works by changing Windows Explorer while it runs, so some antivirus programs object to it, and a Windows update can stop a mod working until it is updated. On a work PC, ask your IT team first.

## Privacy

- **No account, no adverts, no tracking.**
- **Wi-Fi passwords** go straight to Windows. TrayHub never saves or logs them.
- **Your microphone** is only measured, to draw its level while the flyout is open. The sound is never read or kept. Turn off "Live sound levels" to stop even that.
- **The internet** is contacted for one thing: timing a reply from the Microsoft server that Windows itself uses, only while the internet quality icon or hover line is showing.
- **Settings and logs** stay in `%LOCALAPPDATA%\TrayHub`. Uninstalling leaves that folder, so delete it too if you want nothing left.

The full version is in the [privacy policy](docs/PRIVACY.md).

## Good to know

- This is a personal project, tested on one PC.
- Only audio devices can be connected from the Bluetooth page. Mice, keyboards and others show a settings button instead, because Windows gives apps no safe way to connect them.
- The brightness slider controls the built-in screen only.
- Switching the default sound device uses an undocumented part of Windows (`IPolicyConfig`), as Windows offers no official way. An update could break it.

Found a problem? [Open an issue](https://github.com/granterogers/TrayHub/issues) with the version number, shown beside "Exit" in the right-click menu.

## Build it

C# on .NET 10 with WinUI 3. You need the .NET 10 SDK.

```powershell
dotnet publish src/TrayHub.App -c Release -r win-x64 --self-contained true -o dist/TrayHub
```

Then run `dist\TrayHub\TrayHub.exe`. Every version tag builds, tests and publishes a release: see [release.yml](.github/workflows/release.yml).

## Licence

MIT: see [LICENSE](LICENSE). It covers the code written for TrayHub. The files ending in `.g.cs` were generated by [CsWin32](https://github.com/microsoft/CsWin32), which is also MIT.
