# Testing

Record results in `PROGRESS.md` with the Windows build, which every spike prints.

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

## Manual checklist (from milestone 1)
- [ ] Headset
- [ ] Bluetooth speaker
- [ ] USB audio
- [ ] HDMI audio
- [ ] Wrong Wi-Fi password
- [ ] Hidden network
- [ ] Captive portal
- [ ] Airplane mode
- [ ] Multiple monitors
- [ ] Scaling from 100% to 225%, and 200% text size
- [ ] Theme changes while the flyout is open
- [ ] Sleep and resume
