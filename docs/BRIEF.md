# TrayHub brief

Condensed from the user's brief of 2026-12-28. Working rules, stack and code rules are in `CLAUDE.md`.

## Goal
A single tray icon. Left-clicking opens one flyout beside the taskbar to connect and disconnect Bluetooth devices and Wi-Fi networks, and to choose and adjust sound output and input. Menus drill in inside that window. It should look like Windows 11 Quick Settings and follow the Windows theme live.

## Version 1 scope
- **Bluetooth:** radio on/off; paired devices with type icon, live state and battery where available; connect and disconnect within the limits below; "Add device" opens Windows settings.
- **Wi-Fi:** radio on/off; current network; nearby networks with signal and secured/open; connect to saved, new (password) or hidden networks; disconnect; forget with confirmation.
- **Sound output and input:** list active devices, show and switch the default, volume and mute for each, updating live. Setting "Also use for calls" (on by default) moves the communications device too.
- **Right-click menu:** open Bluetooth, network or sound settings; Start with Windows; Exit.
- **Not in version 1:** per-app volume or routing, built-in pairing, forced disconnect of mice, keyboards or controllers, enterprise Wi-Fi setup, VPN, hotspot, brightness, media controls, telemetry, auto-update, Store submission.

## Technical guidance
### Bluetooth
- List with `DeviceWatcher` and the paired selectors for `BluetoothDevice` and `BluetoothLEDevice`, requesting `System.Devices.Aep.IsConnected` and the container ID. Group by container ID. The watcher is the source of truth. Radio: `Windows.Devices.Radios`.
- Battery: `{104EA319-6EE2-4701-BD47-8DDBF425BBE5}` pid 2 through `CM_Get_DevNode_PropertyW`, often on the hands-free node. Show only while connected.
- Audio connect/disconnect: match endpoints (including unplugged) by container ID; `IDeviceTopology` -> `GetConnector(0)` -> `GetConnectedTo` -> `IPart` -> `GetTopologyObject` -> `GetDeviceId`; activate `IKsControl`; send `KSPROPSETID_BtAudio` reconnect (0) or disconnect (1) as a GET to every matching filter. Confirm the real state for up to 15 s, retry once after about 5 s, then report failure.
- LE: try `GattSession.MaintainConnection = true`. Windows may keep the device connected.
- Mice, keyboards, controllers and phones: status, battery and "Open Bluetooth settings" only.

### Wi-Fi
- Use the `Wlan*` functions with ACM notifications.
- Location: Windows 11 24H2 and later return `ERROR_ACCESS_DENIED` without consent. First scan only when the Wi-Fi menu opens. If denied, explain inline with a button to `ms-settings:privacy-location`, and still offer saved networks.
- Home view must not trigger the location prompt: `WlanQueryInterface` for the current connection needs consent. Learn recommends `WlanConnectionProfileDetails.GetConnectedSsid`.
- Profile XML for open, WPA2 and WPA3, properly escaped; `nonBroadcast` for hidden networks. On failure remove the profile only if this attempt created it.
- Enterprise: `ms-availablenetworks:`, then `ms-settings:network-wifi`. Captive portal: detect `ConstrainedInternetAccess`, offer "Sign in to network".

### Sound
- `IMMDeviceEnumerator`, `IAudioEndpointVolume` with its callback, `IMMNotificationClient`. An event context GUID lets the app ignore its own changes.
- Default switching through `IPolicyConfig::SetDefaultEndpoint`: console and multimedia, plus communications if "Also use for calls" is on. Check every HRESULT, read back, and on a mismatch report failure and offer `ms-settings:sound`.

### Tray icon and window
- Small `Shell_NotifyIcon` wrapper; re-add on `TaskbarCreated`; position with `Shell_NotifyIconGetRect`.
- One borderless, non-resizable, rounded window, absent from Alt+Tab and the taskbar, created hidden at startup. Beside the taskbar near the icon, clamped to the work area; handle mixed DPI and the overflow area.
- Close on click-away, Esc or a second icon click, which must not reopen it. Single instance: launching again opens the flyout. Start with Windows through the user's `Run` key, off by default.

### Look and behaviour
- Home: four rows or tiles (Bluetooth, Wi-Fi, Sound output, Sound input) with state, quick toggles for radios and mute, and output and input sliders.
- A section slides to its list with a back button and title. Rows show icon, name, secondary text such as "Connected, 80%", and a progress ring while working. The default sound device has a tick.
- About 360 effective pixels wide; height fits content up to 70% of the work area, then scrolls.
- `DesktopAcrylicBackdrop`, solid colour when transparency is off. Follow `SystemUsesLightTheme` for flyout and icon. Update live for mode, accent, contrast theme and transparency.
- Standard WinUI controls, theme resources, default type ramp, Segoe Fluent Icons. No hard-coded colours or custom branding. Short transitions, off when Windows animations are off. Plain UK English.

### Errors
- Inline in the relevant section: what happened, plus the matching Windows settings page. Handle missing adapter, radio off, airplane mode, stopped services and devices vanishing mid-action.
- Small rolling logs with error codes in `%LOCALAPPDATA%\TrayHub\logs`. No passwords.

## Quality targets (measure and report real figures)
- Idle CPU near 0%, event-driven, polling only while confirming a connection
- Idle memory at or below 90 MB private bytes
- Flyout visible within 150 ms of a click once running
- Fully usable by keyboard and Narrator, including spoken status changes
- Correct at 100% to 225% scaling and 200% text size

## Milestones
0. **Risky parts, console only.** Headset connects and disconnects 10 times in a row without administrator rights, state confirmed. Default output and input switch for all three roles, and the user hears it. Wi-Fi scan, saved and new connect, disconnect and forget with location on, and the denied case detected with it off. Report what `GattSession` can do on a chosen LE device. If Bluetooth audio or default switching fails, stop and give options.
1. **Shell.** Tray icon, flyout, positioning, theming, click-away, single instance. Looks right beside Quick Settings in light and dark; survives an Explorer restart.
2. **Sound.** Changes made in Windows appear in the flyout live, and vice versa.
3. **Bluetooth.** Works with the user's devices; unsupported types offer the settings link.
4. **Wi-Fi.** Everything, including location permission and wrong passwords. A failed attempt never damages a saved network.
5. **Polish.** Accessibility check, performance figures, start with Windows, short README, self-contained release build.

## Testing
Unit test the connection state machine, Wi-Fi profile XML, positioning maths and error mapping. Manual checks are in `TESTING.md`.

## References
- https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/ksproperty-oneshot-reconnect
- https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/kspropsetid-btaudio
- https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes
- https://learn.microsoft.com/en-us/windows/apps/develop/launch/multi-instance-apps
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels
- https://github.com/m2jean/ToothTray (BSD 2-Clause)
- https://github.com/File-New-Project/EarTrumpet (read the licence in full before any reuse)
