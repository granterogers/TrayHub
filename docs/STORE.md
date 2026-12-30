# Microsoft Store plan

Checked on 2026-12-30. Nothing has been submitted yet.

## Route
A full package (MSIX): the Store signs and hosts it for free and updates it. The other route, submitting the `.exe` installer, needs every file signed with our own certificate.

## What must change in the package
| Part | Why | Plan |
|---|---|---|
| Light and dark mode, graphics chip choice | A package's registry writes are private to it, so Windows would not see them | Ask for `unvirtualizedResources`, which Microsoft must approve. If refused, leave both out of the Store copy |
| Start with Windows | It writes the `Run` registry value | Use the package's own startup task |
| Settings folder | A package gets a private copy of `%LOCALAPPDATA%` | Check that the power saving record survives updates |
| Uninstalling during power saving | A package cannot run `--restore` when it is removed | Find out what is possible. At the least, say so in the listing |
| Installed copy beside the Store copy | Both would run | Detect it and say so |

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
