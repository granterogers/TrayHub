# Installs the Store package, uses it through its own buttons, updates it and removes it. Only for the build machine:
# it trusts a throwaway certificate and switches power saving and dark mode.
param([Parameter(Mandatory)][string]$First, [Parameter(Mandatory)][string]$Update)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Test -Name Native -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, uint m, IntPtr a, IntPtr b);
[DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint a, bool i, int p);
[DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int GetPackageFamilyName(IntPtr p, ref uint n, System.Text.StringBuilder s);
'@
$logs = "$env:LOCALAPPDATA\Packages\*TrayHub*\LocalCache\Local\TrayHub\logs\trayhub.log"
$failed = @()
function Check($ok, $what) { if ($ok) { "ok: $what" } else { "FAILED: $what"; $script:failed += $what } }
function Family($id) { $n = 200; $s = [Text.StringBuilder]::new(200); if ([Test.Native]::GetPackageFamilyName([Test.Native]::OpenProcess(0x1000, $false, $id), [ref]$n, $s) -eq 0) { "$s" } else { 'none' } }
$A = [Windows.Automation.AutomationElement]
function Named($like) {
    foreach ($w in $A::RootElement.FindAll('Children', [Windows.Automation.PropertyCondition]::new($A::NameProperty, 'TrayHub'))) {
        $w.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like $like -and $_.Current.IsKeyboardFocusable } | Select-Object -First 1
    }
}
function Press($like) {
    for ($i = 0; -not ($e = Named $like | Select-Object -First 1) -and $i -lt 10; $i++) { Start-Sleep 1 }
    if (-not $e) {
        "windows: $(($A::RootElement.FindAll('Children', [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' | ')"
        "buttons: $((Named '*' | ForEach-Object { $_.Current.Name }) -join ' | ')"
        throw "No button $like"
    }
    $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 2
}
function Open($lParam, $message = 0x8001) { [void][Test.Native]::PostMessage([Test.Native]::FindWindow('TrayHub.TrayWindow', [NullString]::Value), $message, 0, $lParam); Start-Sleep 2 }
function Open-Home { Open 0 0x8002 }
function Open-Menu { Open 0x7B }   # WM_CONTEXTMENU, as from a right click on the icon.
function Theme { (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize -ErrorAction SilentlyContinue).AppsUseLightTheme }
function Read-Power { (dotnet run --project tests/LiveCheck -c Release --no-build -- power) | Where-Object { $_ -match '^\s+\w+ \((Battery|PluggedIn|Device)\)' } }
function Same($a, $b) { -not (Compare-Object $a $b) }
function Start-It { Start-Process "shell:AppsFolder\$family!App"; for ($i = 0; -not [int64][Test.Native]::FindWindow('TrayHub.TrayWindow', [NullString]::Value) -and $i -lt 30; $i++) { Start-Sleep 1 }; Start-Sleep 4 }

$tool = (Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windows.sdk.buildtools\*\bin\*\x64\signtool.exe" | Select-Object -Last 1).FullName
$cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=TrayHub Test' -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My -TextExtension '2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}'
Export-Certificate -Cert $cert -FilePath "$env:TEMP\trayhub-test.cer" | Out-Null
Import-Certificate "$env:TEMP\trayhub-test.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
foreach ($p in $First, $Update) { & $tool sign /q /fd SHA256 /sha1 $cert.Thumbprint $p; if ($LASTEXITCODE) { throw 'Not signed' } }
dotnet build tests/LiveCheck -c Release | Select-Object -Last 3

try {
    $before = Read-Power
    Add-AppxPackage $First
    $package = Get-AppxPackage TrayHub.Test; $family = $package.PackageFamilyName
    Check $package "installed $($package.PackageFullName)"
    Start-It
    $app = Get-Process TrayHub
    Check ((Family $app.Id) -eq $family) 'runs inside its package'
    Check (Get-Item $logs -ErrorAction SilentlyContinue) 'keeps its files in the package folder'

    Open-Home; $was = Theme; Press 'Switch to*mode'
    Check ((Theme) -ne $was) "the light and dark mode button changes Windows ($was to $(Theme))"
    Open-Home; Press 'Switch to*mode'

    $state = { (Get-ItemProperty "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\$family\TrayHub" -ErrorAction SilentlyContinue).State }
    Open-Menu; Check (Named 'Start with Windows, off') 'does not start with Windows at first'
    Press 'Start with Windows*'; Check ((Named 'Start with Windows, on') -and (& $state) -eq 2) "starts with Windows when asked (state $(& $state))"
    Press 'Start with Windows*'; Check (Named 'Start with Windows, off') "and stops again (state $(& $state))"

    # Programs that it opens must not become part of the package.
    Invoke-CommandInDesktopPackage -PackageFamilyName $family -AppId App -Command cmd.exe -Args '/c start "" charmap.exe' -ErrorAction Continue
    Start-Sleep 4; $child = Get-Process charmap -ErrorAction SilentlyContinue
    if ($child) { "a program opened from inside the package belongs to: $(Family $child.Id)"; $child | Stop-Process -Force } else { 'the other program did not open' }

    # The panel closes whenever another window comes to the front, so this may take more than one try.
    function Open-Power($wanted) { for ($i = 0; -not (Named $wanted) -and $i -lt 6; $i++) { Open-Home; if (-not (Named $wanted) -and (Named 'Power saving*')) { Press 'Power saving*' } } }
    function Save-Power { Open-Power 'Yes, turn on*'; Press 'Yes, turn on power saving'; Start-Sleep 5; Check (-not (Same $before (Read-Power))) 'power saving changes the settings' }
    Save-Power
    Add-AppxPackage $Update -ForceApplicationShutdown; Start-Sleep 3
    Check ((Get-AppxPackage TrayHub.Test).Version -ne $package.Version) "updated to $((Get-AppxPackage TrayHub.Test).Version) while saving"
    "after the update: settings are $(if (Same $before (Read-Power)) { 'back' } else { 'still changed' }); running: $([bool](Get-Process TrayHub -ErrorAction SilentlyContinue))"
    Start-It
    if (-not (Same $before (Read-Power))) { Open-Power 'Power saving'; (Named 'Power saving').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep 5 }
    Check (Same $before (Read-Power)) 'the settings come back after the update'

    Save-Power
    $keep = Get-Content $logs -Raw
    $stop = [Diagnostics.Stopwatch]::StartNew(); $watch = Start-ThreadJob { param($p) $t = ''; for ($i = 0; $i -lt 300; $i++) { $t = (Get-Content $p -Tail 6 -ErrorAction SilentlyContinue) ?? $t; Start-Sleep -Milliseconds 50 }; $t } -ArgumentList $logs
    Remove-AppxPackage (Get-AppxPackage TrayHub.Test).PackageFullName
    "removed in $($stop.Elapsed.TotalSeconds) s"; Start-Sleep 3
    Check (-not (Get-Process TrayHub -ErrorAction SilentlyContinue)) 'removing closes it'
    Check (-not (Test-Path "$env:LOCALAPPDATA\Packages\$family")) 'removing deletes its files'
    $record = Test-Path "$env:LOCALAPPDATA\TrayHub\Power\power.json"; $after = Read-Power
    if (Same $before $after) { "the settings came back when it was removed while saving; record left: $record" }
    else {
        # Windows may end it too soon. Then the record has to outlive it, so that installing it again brings the settings back.
        'NOT BACK after removing while saving:'; Compare-Object $before $after | ForEach-Object { "  $($_.SideIndicator) $($_.InputObject)" }
        Check $record 'the record of the settings outlives it'
        Add-AppxPackage $Update; Start-It; Open-Power 'Power saving'; (Named 'Power saving').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep 5
        Check (Same $before (Read-Power)) 'installing it again and turning power saving off brings them back'
    }
    '--- last lines of the log'; Receive-Job $watch -Wait
}
catch { "STOPPED: $_ $($_.ScriptStackTrace)"; $failed += "$_" }
finally { '--- log'; (Get-Content $logs -Tail 60 -ErrorAction SilentlyContinue) ?? $keep }
if ($failed) { throw "$($failed.Count) failed: $($failed -join '; ')" }
