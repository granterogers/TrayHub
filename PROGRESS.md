# Progress

## Current state
The whole app is built and runs from `dist\TrayHub\TrayHub.exe`. On 2026-12-28 the user asked for the milestones to be built without stopping between them.
Next: the hardware checks in `TESTING.md` that need the user, then memory use.

## Blocked: switch to the strongest Wi-Fi network
On branch `strongest-wifi`. The rule in `WifiSwitchRule.cs` is tested (57 of 57 unit tests). The Wi-Fi service, setting and `LiveCheck strongest` are written but have **never been compiled**.
`Windows.Win32.winmd`, which CsWin32 needs, is missing from the NuGet cache here, so projects using CsWin32 do not build.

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
| Unit tests | Pass: 48 of 48 |
| Flyout opens and closes from the icon messages, menu, second launch, Exit | Pass, using simulated icon messages |
| Closes when another window takes focus | Pass |
| Home, sound output, Bluetooth, Wi-Fi and menu pages | Pass in the dark theme at 125% |
| Hide and rename a sound device, restart, undo both; menu, corner position and no scroll bar | Pass |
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
- Wi-Fi calls `wlanapi.dll` directly through CsWin32, not ManagedNativeWifi (MIT). It gives exact error codes and control over which attempt created a profile.
- The release build is not precompiled (ReadyToRun). It raised memory to 116 MB and the folder from 172 to 217 MB.

- Hidden devices and custom names are stored by ID in `settings.json`; Windows keeps its own names. New devices show by default. If only hidden devices are connected, the Bluetooth summary says "On".
- The flyout sits in the corner by the clock, 8 dips from the edges, not centred on the icon. It has no scroll bar and may use the full screen height; a longer list still scrolls with the wheel.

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
