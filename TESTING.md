# Testing

Record results in `PROGRESS.md` with the Windows build, which every spike prints.

## Automatic and live checks
| Check | Command | Effect |
|---|---|---|
| Unit tests | `dotnet test --project tests/TrayHub.Tests` | None |
| Live volume | `dotnet run --project tests/LiveCheck -- sound` | Nudges both volumes by 5%, then restores them. Adding `--mute` cuts sound for a moment |
| Live levels | `dotnet run --project tests/LiveCheck -- levels` | Listens to the microphone for 4 s and keeps nothing |
| Headset takes the sound | `dotnet run --project tests/LiveCheck -- arrival "<name>"` | Moves the sound to that headset. Turn it on first, not yet connected |
| Headset, 10 cycles | `dotnet run --project tests/LiveCheck -- headset "<name>"` | Connects and disconnects that headset. Turn it on first |
| Bluetooth batteries | `dotnet run --project tests/LiveCheck -- battery` | None |
| Busiest apps | `dotnet run --project tests/LiveCheck -- apps` | None |
| Power settings | `dotnet run --project tests/LiveCheck -- power` | None |
| Power saving, quietly | `dotnet run --project tests/LiveCheck -- power --go` | Changes the processor, timers, power mode and background apps for a few seconds, then restores them |
| Power saving, everything | `dotnet run --project tests/LiveCheck -- power --go --all` | **Turns off Wi-Fi and Bluetooth**, dims the screen and changes its refresh rate, then restores them |
| Compare Wi-Fi strengths | `dotnet run --project tests/LiveCheck -- strongest` | None |
| Auto-switch there and back | `dotnet run --project tests/LiveCheck -- strongest --go` | **Drops Wi-Fi** briefly, twice |
| Wi-Fi failure and recovery | `dotnet run --project tests/LiveCheck -- wifi --go` | **Drops Wi-Fi** for up to a minute, then reconnects |

## Milestone 0 checks (rerun after Windows updates)
Build first: `dotnet build TrayHub.slnx`

| Check | Command | Effect |
|---|---|---|
| Sound devices | `dotnet run --project spikes/Sound -- list` | None |
| Default switching | `dotnet run --project spikes/Sound -- switch --output "<name>" --input "<name>" --go` | Changes defaults for about 15 s, plays quiet tones, restores |
| Headset drivers | `dotnet run --project spikes/Bluetooth -- list` | None |
| Headset, 10 cycles | `dotnet run --project spikes/Bluetooth -- cycle "<name>" --go` | Connects and disconnects that headset |
| Wi-Fi scan | `dotnet run --project spikes/Wifi -- scan` | None |
| Location denied | Turn location off, then `dotnet run --project spikes/Wifi -- location` | None |
| Wi-Fi connect and forget | `dotnet run --project spikes/Wifi -- test --ssid "<name>" --go` | Drops Wi-Fi for up to 2 minutes, forgets the test network, returns |
| LE devices | `dotnet run --project spikes/Ble -- list` | None |
| LE connection | `dotnet run --project spikes/Ble -- probe <tag> --go` | Tries one LE device that is not connected |

## Manual checklist
- [ ] Light and dark mode button, both ways, with several apps open
- [ ] Installer on a Windows 11 PC, including the SmartScreen warning on a downloaded copy
- [ ] Click, second click, Esc and right-click with a real mouse and keyboard
- [ ] Restart Explorer: the icon comes back
- [ ] Narrator
- [ ] Location turned off
- [ ] Headset
- [ ] Headset ticked "Play sound here when it connects": output moves, microphone does not; choosing other speakers afterwards sticks
- [ ] Open the flyout while music plays on a Bluetooth headset: the sound quality must not change
- [ ] Right-click menu: turn "Live sound levels" off and on
- [ ] Sound output and input: the gear opens Sound settings
- [ ] Bluetooth: the plus opens the Add a device window
- [ ] Add a device: pair something real
- [ ] Bluetooth speaker
- [ ] USB audio
- [ ] HDMI audio
- [ ] Wrong Wi-Fi password
- [ ] Wi-Fi icon loses bars further from the router
- [ ] Captive portal
- [ ] Airplane mode
- [ ] Bluetooth and Wi-Fi switches in the panel title (Bluetooth drops the mouse, Wi-Fi drops the network)
- [ ] Battery icon: unplug and plug in (the bolt and the hover summary change), and watch the level fall
- [ ] Tray icon: try each choice in the right-click menu; mute the sound and turn Wi-Fi off to see the red cross
- [ ] Wi-Fi without internet (unplug the router's line, or join a phone hotspot with its mobile data off): a red exclamation mark on the icon within about a minute, and it goes when the internet is back
- [ ] Headphone battery: the icon matches the headphones, and a notification comes once below 20%
- [ ] Auto-switch moves to a stronger saved network that Windows has as manual
- [ ] Multiple monitors
- [ ] Power saving (TURNS OFF WI-FI AND BLUETOOTH unless they are unticked in the panel): press the leaf, then Yes, and later the switch at the top; on and off five times; changing a box while it is on; Wi-Fi, Bluetooth and brightness come back; the question about the refresh rate, answered and left alone; Exit puts everything back
- [ ] Busiest apps (CLOSES OR PAUSES THE TICKED ONES): tick one, switch on and off; one in a call is left alone
- [ ] Pause an app you use, bring it up from the taskbar, and check that it carries on
- [ ] Brightness: keyboard keys move the slider while the flyout is open; the slider goes away with the lid closed and an external monitor in use
- [ ] Scaling from 100% to 225%, and 200% text size
- [ ] Theme changes while the flyout is open
- [ ] Sleep and resume
- [ ] Microsoft Store package, once there is an account: Wi-Fi, Bluetooth, microphone levels, and beside the installed copy
