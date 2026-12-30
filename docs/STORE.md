# Microsoft Store plan

Checked on 2026-12-30. Nothing has been submitted yet.

## Route
A full package (MSIX): the Store signs and hosts it for free and updates it. The other route, submitting the `.exe` installer, needs every file signed with our own certificate.

## The package
`store/Build-Package.ps1` makes it and `store/Test-Package.ps1` tests it. The test installs a certificate, so run it on a build machine only. The name and publisher are placeholders until the Store account gives the real ones. Build the copy to submit on GitHub.

Tested on GitHub's Windows Server 2025 machine (build 26100) on 2026-12-30:

| Part | Result |
|---|---|
| Windows App Certification Kit | Pass overall. Two optional checks fail: "General metadata correctness", in Microsoft's own files, and "Blocked executables", mostly in Microsoft's files but also because TrayHub opens other programs |
| Installing, updating, removing | Pass. An update closes TrayHub and does not start it again |
| Light and dark mode | Pass, with the `unvirtualizedResources` permission, which Microsoft must approve. If refused, leave the button out of the Store copy |
| Start with Windows | Pass, through the package's own startup task. Off until the user turns it on |
| Programs opened from TrayHub | Pass: they do not become part of the package |
| Power saving across an update | Pass: TrayHub carries on with it when next started, and turning it off puts everything back |
| Removing it while power saving is on | **The settings stay changed.** Windows ends TrayHub within a few milliseconds; a second copy and an uninstall event were both tried and are too slow. The record of the user's settings is kept outside the package, so installing it again and turning power saving off puts everything back (pass) |
| Wi-Fi, Bluetooth and microphone inside a package | Not tested: that machine has none |
| Graphics chip choice | Left out of the package |
| The installer's copy beside the Store copy | Not tested. Only one can run at a time |

## Left to do
1. The user opens the account and reserves the name.
2. Put the real name and publisher into the build.
3. Try the package on a real laptop.
4. Write the listing, with "Turn power saving off before you uninstall", and the notes for certification.

## Risks with the rules
Policy 10.2.8 asks for supported methods and the user's consent when changing Windows settings, and names undocumented APIs.
- `IPolicyConfig` (default sound device): EarTrumpet has it in its source and is in the Store as a package.
- `NtChangeProcessState` (pausing apps): no example found. Leave it out of the Store copy if it is refused; closing apps still works.
- Say plainly in the certification notes what each one does, and that the user starts it.

## Sources
- [Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)
- [Developer account](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account)
- [Capabilities and their approval](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations)
- [Registry and files in a package](https://learn.microsoft.com/en-us/windows/msix/desktop/flexible-virtualization)
- [Requirements for an .exe installer](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msi/app-package-requirements)
