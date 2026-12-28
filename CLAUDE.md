# TrayHub

One Windows 11 tray flyout for Bluetooth, Wi-Fi and sound. Personal use, possibly distributed later.
Read `docs/BRIEF.md` for scope, technical guidance and milestones, and `PROGRESS.md` for the current state.

## How to work
- The user asked for autonomous work: build without stopping for confirmation or asking questions. Commits, merges and pushes are approved. Report results as a green/amber/red table (item, status, one-line note).
- Ask before installing anything.
- Only claim something works if you ran it. If it needs the user's hardware or eyes, say so and ask.
- Never guess an API signature, GUID, vtable order, enum value, glyph code or package version. Check Microsoft Learn, the SDK headers or NuGet and add a `// Source:` comment. If it can't be verified, tell the user.
- Warn before any test that drops Wi-Fi, Bluetooth or sound. Wi-Fi is this PC's only network, so dropping it also cuts off Claude.
- Never disconnect or unpair the mouse or keyboard, and never forget a Wi-Fi network, unless the user names it.
- Open-source projects are for understanding only. Check the licence and ask before copying any code.
- Keep this file, `PROGRESS.md` and `TESTING.md` current. Record the Windows build with every test result.
- Do not create version tags. A hook does that on pushes to main.

## Stack
- C# on .NET 10, WinUI 3, current stable Windows App SDK. Unpackaged, self-contained, x64 first with arm64 kept possible. If WinUI 3 proves unsuitable in milestone 1, stop and discuss; the fallback is WPF with the Fluent theme.
- `Microsoft.Windows.CsWin32` for Win32. Hand-written COM interop only where no metadata exists, one interface per file.
- `CommunityToolkit.Mvvm`; xUnit for tests. Wi-Fi calls `wlanapi.dll` directly.
- No `netsh`, PowerShell or WMI at runtime. Nullable on, warnings as errors.
- Package versions live only in `Directory.Packages.props`.

## Code rules
- The UI never calls Win32 directly. System calls run off the UI thread; COM callbacks are marshalled to it.
- Release COM objects and handles deterministically.
- Everything that uses `IPolicyConfig` stays in one file.
- Never log or store Wi-Fi passwords. Never overwrite or delete a profile this attempt did not create.
- Do not use `BluetoothSetServiceState`: it adds and removes drivers.
- Never report a connect or disconnect that wasn't confirmed.
- Run as a standard user. Never ask for administrator rights.
- UI text is plain UK English. Failures show inline, never in pop-ups.

## Layout
- `src/` App, Shell, Bluetooth, Wifi, Audio, Core ; `tests/` unit tests, and `LiveCheck` for this PC's real devices
- `dist/` the published app (not in git)
- `spikes/` milestone 0 console projects. Commands that change anything need `--go`.

## Commands
```powershell
dotnet build TrayHub.slnx
dotnet test --project tests/TrayHub.Tests
dotnet run --project tests/LiveCheck
dotnet publish src/TrayHub.App -c Release -r win-x64 --self-contained true -o dist/TrayHub
```
