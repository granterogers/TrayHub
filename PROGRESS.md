# Progress

## Current state
The whole app is built and runs from `dist\TrayHub\TrayHub.exe`. On 2026-12-28 the user asked for the milestones to be built without stopping between them.
Next: the hardware checks in `TESTING.md` that need the user, then anything found there.

## Switch to the strongest Wi-Fi network
Built, off by default. The rule is in `WifiSwitchRule.cs`. It uses every saved network except those left out with "Use for auto-switch". Up to 1.7.0 it used only the ones Windows joins automatically, which the user took for a fault: a much stronger saved network was ignored because Windows had it as manual.

## Milestones
| Milestone | Status |
|---|---|
| 0. Risky parts | Built. Headset, LE and Wi-Fi connection tests outstanding |
| 1. Shell | Built and run |
| 2. Sound | Built. Volume tested live. Switching tested in the spike, not through the app |
| 3. Bluetooth | Built. Listing tested; connecting not proven |
| 4. Wi-Fi | Built. Listing tested; connecting not tested |
| 5. Polish | Partly tested |

## Test results
All on 2026-12-28, Windows build 26300.10251, not elevated.

| Check | Result |
|---|---|
| Unit tests | Pass: 218 of 218 (2026-12-30, build 26300) |
| Power saving on and off three times, and by closing (`LiveCheck power --go`: processor, timers, power mode and background apps only) | Pass (2026-12-30, build 26300): every value and the whole `powercfg` plan as before |
| Power saving after a crash (carries on, or `--restore` ends it), closing the app, and uninstalling after a crash | Pass on GitHub's machine (2026-12-30, build 26100): every value back. It has no battery, Wi-Fi, Bluetooth or screen brightness |
| Microsoft Store package: install, update, remove, and the certification kit | Pass on GitHub's machine (2026-12-30, build 26100), except that removing it during power saving leaves the settings changed until it is installed again. Details in `docs/STORE.md` |
| Power saving with real Wi-Fi, Bluetooth, brightness and refresh rate | Not tested for real, only with a pretend laptop in the unit tests |
| Flyout opens and closes from the icon messages, menu, second launch, Exit | Pass, using simulated icon messages |
| Closes when another window takes focus | Pass |
| Home, sound output, Bluetooth, Wi-Fi and menu pages | Pass in the dark theme at 125% |
| Hide and rename a sound device, restart, undo both; menu, corner position and no scroll bar | Pass |
| Compare networks for auto-switching (`LiveCheck strongest`), tick box saves | Pass |
| CPU while hidden with auto-switching on | 188 ms in 65 s, about 0.3% of one core; 112 MB private |
| Move to another network and back (`LiveCheck strongest --go`) | Not run |
| Auto-switch in daily use | Pass (build 26300): moved by itself from signal 33 to 88, and stayed connected. A move to a manual network has not been seen yet; it is now listed as a candidate |
| Mark on the icon for Wi-Fi without internet | Tests and pictures pass for every icon at 16 to 32 pixels, light and dark (build 26300, 2026-12-30). Not yet seen with a real loss, as testing that drops the network |
| Graphics use in the busiest apps | Pass with real apps (`LiveCheck apps`, build 26300, 2026-12-30). Memory matches Windows' own counter |
| Percentage on the battery icon | Pass from pictures at 16, 20, 24 and 32 pixels, light and dark; tests check every number at seven sizes |
| Headphone battery icon and low battery notification | Pass on GitHub's Windows Server 2025 machine (build 26100) with pretend headphones draining from 22%: one banner, at 19%. Not yet seen with real headphones |
| Tray icons for Wi-Fi, internet, download and volume | Pass with real readings in a test copy (build 26300, 2026-12-29). The menu and "Use for auto-switch" were pressed in an unseen window. "Not connected" and "muted" checked from pictures only |
| Flyout and right-click menu roll up from the bottom on opening | Pass, filmed (build 26300) |
| Flyout rolls down on closing, with or without a panel open | Pass, filmed (build 26300) |
| Background opacity slider changes the glass, and is saved on closing | Pass (build 26300) |
| Text still readable at low opacity over a bright window | Not run |
| Panels glide and fade when opened, closed, swapped or reversed part-way: controls still in every filmed frame | Pass (build 26300) |
| Clicks above the panel reach the window behind | Pass (build 26300) |
| Panel glide with the taskbar at the top, transparency off, or animations off | Not run |
| Mouse wheel over output and input levels, up and down | Pass |
| Built-in screen brightness: slider, wheel, ten fast drags, and a change made outside the app | Pass (build 26300) |
| Battery tray icon at 100%, in the real tray; 40 redraws leak no handles | Pass (build 26300) |
| Panels open and close above the home controls, which stay put | Pass (build 26300) |
| "Add device" opens the Windows 11 Add a device window: Settings closed, already on the Bluetooth page, on another page, pressed twice, and TrayHub exited meanwhile | Pass, closed without pairing (build 26300). Takes about 1.5 s; Settings shows for one frame at most |
| Live levels: output and microphone bars move and change colour with a rising tone; zero after stopping | Pass (build 26300). Orange and red not seen on screen, as the tone was quiet |
| Windows' microphone icon while the levels show | Did not appear (build 26300) |
| Headset microphone left alone, so music keeps its quality | Not run: no headset on |
| CPU while the flyout is open, four readings each in an unseen test window | Average of one core (this PC has 20): old level bars 6%, current ones 3%, levels off 4%. Readings vary by a few percent, so the current ones cost too little to see |
| Real memory in use while closed | 16 to 26 MB after ten seconds, was 163 MB (build 26300) |
| Installer: install, start, upgrade, uninstall | Pass on GitHub's Windows Server 2025 machine (build 26100). Not yet run on a Windows 11 PC |
| One-line install and winget install of the published release | Pass on the same kind of machine. SmartScreen's question was turned off for winget there |
| Wi-Fi network renamed, saved, and its real name restored; blue panel titles; about 10% more vertical space | Pass, by a test copy in an unseen window (build 26300) |
| Sound pages: gear at the top right, a pencil beside each device, tick to finish; Bluetooth: plus for Add device | Pass for pencil and tick, pressed by a test copy in an unseen window (build 26300). The gear and plus were seen but not pressed |
| "Live sound levels" switch and matching slider lines | Pass, from pictures of an unseen window (build 26300). The switch itself was not clicked |
| Compact layout of every panel at 125% | Pass, by eye (build 26300) |
| Wi-Fi icon with fewer bars on a weak signal | Not run: the signal here is strong |
| Battery icon changing as the real battery drains, and on unplugging | Not run: needs the charger unplugged |
| Brightness with the lid closed, on battery, or on an external monitor | Not run; external monitors are not supported yet |
| "Play sound here when it connects" tick box saves | Pass |
| Light and dark mode button: pressed three times, both ways | Pass on GitHub's Windows Server 2025 machine (build 26100): taskbar, flyout and icon all follow. Not yet pressed on build 26300 |
| Sound moving to a real headset when it connects | Failed in 1.3.0 (moved back 0.2 s later, no second try). Pass in 1.6.0 (build 26300): output moved and stayed, calls microphone put back, but Windows ignored the first request and the second came 1.1 s later. 1.7.0 asks again every 0.1 s: took 0.53 s and stayed |
| Volume changes made elsewhere arrive live, output and input | Pass |
| Time from open request to first frame callback | 4 to 38 ms over 13 openings in the release build (target 150). Not measured on the screen itself |
| CPU while hidden | 47 ms in 30 s, about 0.2% of one core |
| Private memory | 80 to 87 MB in the first minutes, was 99 to 105 (target 90). Not measured over a day |
| Processor time while closed | 3.9 ms a second over a minute (0.4% of one core), was 5.9 in 1.20.0; 37 threads, was 78 (build 26300). Short measurements vary a lot |
| Default device switching (spike) | Partial: all roles switch. Within 8 s another program switched output back; inputs held |
| Trace two headsets to their filters | Pass: 3 of 3 endpoints each |
| Headset connect | Inconclusive: requests accepted, no link in 15 s. The headsets may have been off |
| Wi-Fi scan, list, saved profiles, location on | Pass |
| Wi-Fi connect, disconnect, forget; location off | Not run |
| `GattSession` | Not run: the only LE devices are pairings of the mouse |

## Decisions
- The project lives in `My Apps\DEV\TrayHub`.
- Wi-Fi calls `wlanapi.dll` directly not through ManagedNativeWifi (MIT). It gives exact error codes and control over which attempt created a profile.
- The release build is not precompiled (ReadyToRun). It raised memory to 116 MB and the folder from 172 to 217 MB.

- Hidden devices and custom names are stored by ID in `settings.json`; Windows keeps its own names. New devices show by default. If only hidden devices are connected, the Bluetooth summary says "On".
- The flyout sits in the corner by the clock, 8 dips from the taskbar and 24 from the right edge, clear of a maximised window's scroll bar. It has no scroll bar and may use the full screen height; a longer list still scrolls with the wheel.

- CsWin32 is no longer used. The definitions it had generated are now source files in each project's `Interop` folder. Do not add the package back.

- A chosen headset takes the sound output when its "Headphones" output appears, once per connection. Its "Headset" (hands-free) output is ignored. Windows and other programs also choose devices in the first seconds, so `HeadsetArrival` moves the sound at once and repeats that within about 0.15 s whenever it is moved back, up to 20 times. Windows gives calls the headset's microphone, which drops the headset to call quality once any program listens to it, so the microphone used before is put back. A device the user picks stops both. A failure, such as another app switching back, shows when the flyout next opens.
- `GlassBackdrop` is frosted glass with an adjustable strength, set in the right-click menu: 30 to 100%, 80% by default. Only the background is see-through; text and controls stay solid.
- Opening is a glide up from zero height and closing is a glide down to zero. Changing between the home controls and the right-click menu starts afresh, as their widths differ.
- The window is see-through, as tall as the screen allows, and never resizes while open. Only `Panel` inside it changes height. Resizing the window itself made the controls jump by up to 70 pixels, because Windows moves the edge before the app redraws. `Screens.SetShape` cuts the window to the panel so clicks elsewhere pass through.
- The home controls stay at the bottom of the one window, 260 dips wide. The Bluetooth and Wi-Fi buttons are icons only, and only open and close their panels; on and off is the switch in the panel's title bar. New features go in as further buttons.
- The Wi-Fi icon's solid arcs follow `GetSignalBars`, read every two seconds while open. It needs no location permission.
- "Add device" opens the Windows 11 window, not `DevicePairingWizard.exe`, which the user rejected as old-fashioned. That window belongs to Settings and closes with it, and there is no link to it. So `AddDeviceWindow` opens Settings invisibly, presses its button through UI Automation, and closes Settings when the window goes. A Settings window the user already had open is used as it is and left open. If anything fails, Settings shows at the Bluetooth page. A Windows update could rename the button (`SystemSettings_Device_Discovery_Button`).
- Rows are one line. Connect and disconnect are one link button: blue means connected, as on the Bluetooth and Wi-Fi buttons. Devices that cannot be disconnected have a cog.
- The live levels replace the blue part of the sound sliders (`LevelBar`). The colours span the part up to the handle. Windows measures before the volume setting, so the level is scaled to the handle. The scale is -60 to 0 dB.
- `LevelBar` draws the line for all three home sliders, so they always match. It moves a clip, not a width, so the page is not laid out 30 times a second.
- Ten seconds after closing, `SpareMemory` hands unused memory back to Windows. This lowers real memory in use, not private bytes, which stay near 100 MB: that is mostly WinUI and the graphics driver.
- `GraphicsChoice` puts TrayHub on the power saving graphics chip, through the per-app choice that Windows' own Settings writes, unless the user has chosen there. Windows gave it the NVIDIA one here. The NVIDIA driver brought about 40 threads and most of the processor time used while closed.
- Solid background instead of glass made no measurable difference to TrayHub's own CPU use, so it has no switch beyond the opacity slider.
- Releases are built, tested and published by GitHub (`release.yml`) for each version tag, using Inno Setup. The installer is per-user and unsigned.
- The installer starts TrayHub through Explorer. As a child of the installer it made winget and `Start-Process -Wait` wait until TrayHub closed.
- Windows 11 has no confirmed official way to hide its network, volume and battery icons. The Windhawk mod that does it runs inside `explorer.exe`, finds unnamed functions through Microsoft's debug symbols, and is GPL v3, so none of its code can go in this MIT project. The README points to it instead.
- After a release, update the version and hash in `winget/`, run the "Check install" workflow, then submit them to `microsoft/winget-pkgs`.
- Windows has no API to change light and dark mode. `SystemTheme` sets the two registry values and broadcasts the change, as Microsoft's PowerToys does.
- "Also use for calls" is gone, at the user's request. Picking a device always moves the calls default too, for that direction only. The headset rule changes the output. It touches microphones only to put back the one used before the headset connected.
- Wi-Fi names are stored in `settings.json` under `wifi:` plus the SSID. The list is not re-sorted while a name is being typed.
- A microphone has no level unless something listens, so `SoundService` opens it while the flyout is open and never reads the sound. It leaves headset and Bluetooth microphones alone, as opening one drops music to call quality.
- The hidden network form was removed at the user's request. `ConnectNewAsync` still supports it.

- The README's pictures come from a separate test copy with made-up devices, which draws each page with `RenderTargetBitmap` at three times the size. `docs/images/panels.png` is the banner, and keeps that name because every release's notes link to it.
- Reading the current Wi-Fi network asks for the connection in use first. Listing all remembered networks each time cost about 2% of a processor core here with the Wi-Fi tray icon.
- Internet quality asks an IPv4 server first, then an IPv6 one if that fails or takes over 0.6 s. On 2026-12-30, after the network restarted, IPv6 worked within a second and IPv4 only after 93 seconds; up to 1.24.0 TrayHub knew only IPv4 and said "No reply" while web pages opened.
- Wi-Fi without internet: Windows decides, and announces it, so nothing is measured. It counts a network that wants a sign-in too. On 2026-12-30 it noticed a real loss within 16 seconds. `TrayStatus` waits 5 seconds before showing the mark, as every new connection starts without internet. A cable or VPN that has internet clears it. The log says when it starts and ends.
- Graphics use: `GraphicsUse` asks Windows' graphics kernel through `gdi32.dll`, about 2 ms a look. The header gives running time in microseconds, but it is in units of 100 ns: Windows' own counter showed 10.2% and 2% where these gave 9.5% and 1.75%. Memory counts only in a chip that has its own.
- Busiest apps: `AppLoadService` looks once a minute, and every two seconds while the power panel is open. Listing processes with their details costs about 45 ms here, so programs stay open between looks and only their times are read, which is too little to measure.
- Tested with real programs on GitHub's machine (build 26100): an ordinary one and one that hides beside the clock closed and came back, also after TrayHub was ended meanwhile; one that refuses stayed and was reported. Leaving an app in a call open is not tested there, as that machine has no sound.
- Pausing uses `NtChangeProcessState` in ntdll, which Microsoft does not document. The pause belongs to a handle, so Windows wakes the program when TrayHub ends in any way. `NtSuspendProcess` would leave it frozen for good. Apps are minimised first, or Windows would bring one back to the front as the flyout closes. After each pause `AppPauser` sends a mouse movement of nothing and the release of a key that does not exist: if Windows takes over 150 ms, the app handles all input and is woken again. TrayHub asks to be told first when Windows signs out, so that no paused app holds that up.
- The taskbar and Alt+Tab only send a message to the app, which a frozen one never reads, and Windows reports no window coming to the front. So `AppPauser` lets paused apps run for 60 ms, six times after each switch of windows and otherwise every ten seconds, and wakes one whose window came up. Tested on GitHub's machine (build 26100): up 0.3 s after a taskbar click, and with real Alt+Tab key presses. Apps with a keyboard or a mouse hook were refused, a sign-out message and ending TrayHub woke all, and TrayHub's own processor time while pausing was too little to measure.
- Closing asks in two steps: WM_CLOSE to visible windows, then, only if no window is left, the Restart Manager without force, for apps that hide beside the clock. Only a second press of the X ends a program. Ticks are kept by `AppLoad.KeyOf`, as many apps have their version in the folder name. What was closed is in settings.json, so it reopens after a restart too.
- Power saving is all in TrayHub, at the user's request: no separate program. It was rewritten in C# from the user's own Travel Mode project (EnergySaverSwitch). `PowerEngine` decides, `PowerBackend` talks to Windows, and `PowerSavingService` runs both on one thread at a time. Never change a setting outside the engine: it writes the user's own value to `%LOCALAPPDATA%\TrayHub\power.json` first, and that record is the only way back after a crash.
- A setting goes back only if it still has the value TrayHub gave it. Anything else is the user's own change and stays. What can't be put back, such as a screen that is unplugged, stays in the record and is tried again at start, after sleep and when a screen changes.
- Changing Windows' power mode resets both processor preferences (seen on build 26300), so the engine saves them first and writes them again afterwards. The settings had all reported success; only reading them back showed it.
- Closing TrayHub ends power saving, so `--exit` waits up to 75 s. `--restore` does the same and also works when TrayHub is not running; the uninstaller uses it. At sign-out the settings go back only if TrayHub does not start with Windows; otherwise it carries on at the next sign-in.
- Brightness uses Windows' `\\.\LCD` interface, not WMI, and sets the plugged-in and battery levels together. Windows can lose changes that come close together, so `BrightnessService` spaces them out and checks the result.

- The tray icons are drawn in code as one set: a plain white shape (dark on a light taskbar), one part coloured by level, and one line thickness with round ends. Three fixed colours, as a blend passes through brown. The battery (`BatteryIcon`) is the percentage over a slim bar, with a bolt beside it while charging; at 100% there is no room for the bolt. `IconNumber` starts each digit on a whole pixel, as smoothed uprights blur. The user rejected thin outlines, a shaded upright cylinder, and then chunky digits on top of a coloured battery. Microsoft's own symbols were tried and are too thin at 20 pixels. Windows reports level changes, so nothing polls. PCs without a battery keep the old .ico files.
- The hover summary is our own window (`HoverWindow`), because Windows' hover text holds only 127 characters. Leaving out `NIF_SHOWTIP` makes Windows send `NIN_POPUPOPEN` and `NIN_POPUPCLOSE` instead of showing its own. The lines are written in `HoverSummary`. Settings keep the lines turned off, so new ones appear by themselves. Nothing is measured while it is hidden.
- Unplugging shows the battery icon until the PC is plugged in again or the user picks another (`TrayIconChooser`). It never changes the saved choice, and starting on battery changes nothing.

- The other tray icons are drawn by `StatusIcon` in the same style. `TrayStatus` takes only the chosen reading: Wi-Fi every 10 s, internet every 15 s (5 s while there is no reply), download every 3 s, and nothing for battery and volume.
- "Internet quality" is response time, not speed. A real speed test would download many megabytes each time and slow everything else down. `ReplyTimer` opens a connection to `www.msftconnecttest.com`, which Windows itself contacts, and uses the middle of the last three times.

- Headphones are the one device whose battery is read while the flyout is closed: once a minute, and only while some are connected. Windows does not announce changes and keeps the old level after a disconnection, so `LowBatteryRule` ignores the first reading after connecting. It warns once below 20% and again only after a charge to 25%. The warning is a tray notification (`NIF_INFO`), the only one TrayHub sends. Windows drops these while Do not disturb is on and does not keep them in its list.

## Findings
- GitHub's build can enforce compiler rules that the build here does not (CsWinRT1032 stopped 1.8.0, which has a tag but no release). Push app changes to a `ci-*` branch before main.
- Never pipe `dotnet publish` into `select -First`: it stops the publish part-way and leaves the old app in `dist`.
- For a network with several access points, Windows lists the best signal in range, not the one in use. The adapter can be on 5 GHz at 24% while the list says 53%. `WifiSwitchRule` compares the listed figures for both networks, because comparing the real one with a listed one would make it switch back and forth.
- Building `TrayHub.slnx` puts the tests in `bin/x64`, but `dotnet test --project` runs `bin`. Never add `--no-build`, or old tests run.
- Memory: removing the acrylic background made no real difference. Background garbage collection and `TieredPGO` are off, as a small app gains nothing from them.
- .NET shares one `MMDeviceEnumerator` object per process, so it is created by class ID. Two generated classes for it cannot be cast to each other.
- In XAML, a function used in `x:Bind` for `Visibility` must return `Visibility`; a `bool` does not compile.
- `KSPROPSETID_BtAudio` and the 0/1 values are confirmed in `ksmedia.h`.
- `IPolicyConfig`: EarTrumpet and AudioDeviceCmdlets agree on IID, CLSID and `SetDefaultEndpoint` as the 11th method.
- The battery key returns one-byte percentages here, on the hands-free node for headsets and the main node for LE mice. No published source was found for it.
- Each headset has three endpoints on this PC: one output through the Bluetooth driver, plus an output and a microphone through Intel Smart Sound. The Intel ones are "not present" when disconnected, so enumeration must include that state.
- WLAN profile XML uses the `http://` namespace. Some Microsoft Learn pages show `https://`.
- A sound enhancer is the likely cause of output switching back, but that is not proven.
