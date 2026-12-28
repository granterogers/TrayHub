# Progress

## Current state
Milestone 0 in progress. All four spikes build. Read-only commands have been run; no disruptive test has.
Next: the user writes the rule in `spikes/Bluetooth/ConnectionRule.cs`, then the live tests.

## Milestones
| Milestone | Status |
|---|---|
| 0. Risky parts | In progress |
| 1. Shell | Not started |
| 2. Sound | Not started |
| 3. Bluetooth | Not started |
| 4. Wi-Fi | Not started |
| 5. Polish | Not started |

## Test results
| Date | Windows build | Check | Result |
|---|---|---|---|
| 2026-12-28 | 26300.10251 | List sound devices and defaults | Pass |
| 2026-12-28 | 26300.10251 | Trace two headsets endpoints to their filters | Pass: 3 of 3 endpoints each, `IKsControl` opens as a standard user |
| 2026-12-28 | 26300.10251 | Wi-Fi scan, list and saved profiles, location on | Pass |
| 2026-12-28 | 26300.10251 | Headset connect/disconnect | Not run |
| 2026-12-28 | 26300.10251 | Default device switching | Not run |
| 2026-12-28 | 26300.10251 | Wi-Fi connect, disconnect, forget; location off | Not run |
| 2026-12-28 | 26300.10251 | `GattSession` | Not run: the only LE devices are pairings of the mouse |

## Decisions
- 2026-12-28: The project lives in `My Apps\DEV\TrayHub`.
- 2026-12-28: Wi-Fi calls `wlanapi.dll` directly through CsWin32, not ManagedNativeWifi (MIT). It gives exact error codes and control over which attempt created a profile.
- 2026-12-28: CsWin32 0.3.382, a stable release.

## Findings
- `KSPROPSETID_BtAudio` and the 0/1 values are confirmed in `ksmedia.h`.
- `IPolicyConfig`: EarTrumpet and AudioDeviceCmdlets agree on IID, CLSID and `SetDefaultEndpoint` as the 11th method.
- The battery key returns one-byte percentages here, on the hands-free node for headsets and the main node for LE mice. No published source was found for it.
- Each headset has three endpoints on this PC: one output through the Bluetooth driver, plus an output and a microphone through Intel Smart Sound. The Intel ones are "not present" when disconnected, so enumeration must include that state.
- WLAN profile XML uses the `http://` namespace. Some Microsoft Learn pages show `https://`.
- A sound enhancer may change the default device by itself; the sound test checks for this.
