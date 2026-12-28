# Progress

## Current state
The whole app is built and runs from `dist\TrayHub\TrayHub.exe`. On 2026-12-28 the user asked for the milestones to be built without stopping between them.
Next: the hardware checks in `TESTING.md` that need the user, then memory use.

## Switch to the strongest Wi-Fi network
Built, off by default. The rule is in `WifiSwitchRule.cs`. The comparison, tick box and background check have been run; **an actual switch has not**, because it drops Wi-Fi.

## Milestones
| Milestone | Status |
|---|---|
| 0. Risky parts | Built. Headset, LE and Wi-Fi connection tests outstanding |
| 1. Shell | Built and run |
| 2. Sound | Built. Volume tested live. Switching tested in the spike, not through the app |
| 3. Bluetooth | Built. Listing tested; connecting not proven |
| 4. Wi-Fi | Built. Listing tested; connecting not tested |
| 5. Polish | Partly tested; memory is over target |

## Test results
All on 2026-12-28, Windows build 26300.10251, not elevated.

| Check | Result |
|---|---|
| Unit tests | Pass: 78 of 78 |
| Flyout opens and closes from the icon messages, menu, second launch, Exit | Pass, using simulated icon messages |
| Closes when another window takes focus | Pass |
| Home, sound output, Bluetooth, Wi-Fi and menu pages | Pass in the dark theme at 125% |
| Hide and rename a sound device, restart, undo both; menu, corner position and no scroll bar | Pass |
| Compare networks for auto-switching (`LiveCheck strongest`), tick box saves | Pass |
| CPU while hidden with auto-switching on | 188 ms in 65 s, about 0.3% of one core; 112 MB private |
| Move to another network and back (`LiveCheck strongest --go`) | Not run |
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
| "Add device" opens Windows' Add a device window, in front | Pass (build 26300) |
| Wi-Fi icon with fewer bars on a weak signal | Not run: the signal here is strong |
| Battery icon changing as the real battery drains, and on unplugging | Not run: needs the charger unplugged |
| Brightness with the lid closed, on battery, or on an external monitor | Not run; external monitors are not supported yet |
| "Play sound here when it connects" tick box saves | Pass |
| Sound moving to a real headset when it connects | Not run: no headset on |
| Volume changes made elsewhere arrive live, output and input | Pass |
| Time from open request to first frame callback | 4 to 38 ms over 13 openings in the release build (target 150). Not measured on the screen itself |
| CPU while hidden | 47 ms in 30 s, about 0.2% of one core |
| Private memory | **Over target:** 99 to 111 MB (target 90) |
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

- A chosen headset takes the sound output when its "Headphones" output appears, once per connection. Its "Headset" (hands-free) output and all microphones are ignored. A failure, such as another app switching back, shows when the flyout next opens.
- `GlassBackdrop` is frosted glass with an adjustable strength, set in the right-click menu: 30 to 100%, 80% by default. Only the background is see-through; text and controls stay solid.
- Opening is a glide up from zero height and closing is a glide down to zero. Changing between the home controls and the right-click menu starts afresh, as their widths differ.
- The window is see-through, as tall as the screen allows, and never resizes while open. Only `Panel` inside it changes height. Resizing the window itself made the controls jump by up to 70 pixels, because Windows moves the edge before the app redraws. `Screens.SetShape` cuts the window to the panel so clicks elsewhere pass through.
- The home controls stay at the bottom of the one window, 300 dips wide. The Bluetooth and Wi-Fi buttons are icons only, and only open and close their panels; on and off is the switch in the panel's title bar. New features go in as further buttons.
- The Wi-Fi icon's solid arcs follow `GetSignalBars`, read every two seconds while open. It needs no location permission.
- "Add device" starts `DevicePairingWizard.exe`. Microsoft documents no link to that window, so it falls back to Bluetooth settings.
- The hidden network form was removed at the user's request. `ConnectNewAsync` still supports it.

- Brightness uses Windows' `\\.\LCD` interface, not WMI, and sets the plugged-in and battery levels together. Windows can lose changes that come close together, so `BrightnessService` spaces them out and checks the result.

- The tray icon is drawn in code by `BatteryIcon`: a fat shaded cylinder, no outline, with a bolt when plugged in. The user rejected thin lines and white outlines. Windows reports level changes, so nothing polls. At 10% or less on battery it is all red. PCs without a battery keep the old .ico files.

## Findings
- Building `TrayHub.slnx` puts the tests in `bin/x64`, but `dotnet test --project` runs `bin`. Never add `--no-build`, or old tests run.
- Memory: garbage collector settings and removing the acrylic background made no real difference.
- .NET shares one `MMDeviceEnumerator` object per process, so it is created by class ID. Two generated classes for it cannot be cast to each other.
- In XAML, a function used in `x:Bind` for `Visibility` must return `Visibility`; a `bool` does not compile.
- `KSPROPSETID_BtAudio` and the 0/1 values are confirmed in `ksmedia.h`.
- `IPolicyConfig`: EarTrumpet and AudioDeviceCmdlets agree on IID, CLSID and `SetDefaultEndpoint` as the 11th method.
- The battery key returns one-byte percentages here, on the hands-free node for headsets and the main node for LE mice. No published source was found for it.
- Each headset has three endpoints on this PC: one output through the Bluetooth driver, plus an output and a microphone through Intel Smart Sound. The Intel ones are "not present" when disconnected, so enumeration must include that state.
- WLAN profile XML uses the `http://` namespace. Some Microsoft Learn pages show `https://`.
- A sound enhancer is the likely cause of output switching back, but that is not proven.
