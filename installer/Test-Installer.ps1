# Installs, upgrades and removes TrayHub without any windows, checking each step. Meant for the build machine:
# it changes the current user's installed copy.
param([Parameter(Mandatory)][string]$Setup, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$app = "$env:LOCALAPPDATA\Programs\TrayHub"
$exe = "$app\TrayHub.exe"
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$log = "$env:LOCALAPPDATA\TrayHub"

function Assert($ok, $what) {
    if (-not $ok) {
        Get-ChildItem $log -Recurse -Filter *.log -ErrorAction SilentlyContinue | Get-Content -Tail 40
        throw "FAILED: $what"
    }
    "ok: $what"
}
function Invoke-Quiet($file) {
    # -Wait also waits for everything the installer started, as winget does, so this catches a launch that would hang them.
    $job = Start-Job { (Start-Process $using:file -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-' -PassThru -Wait).ExitCode }
    Assert (Wait-Job $job -Timeout 90) "$(Split-Path $file -Leaf) finished, with nothing left to wait for"
    Assert ((Receive-Job $job) -eq 0) "$(Split-Path $file -Leaf) succeeded"
}
function Get-Startup { (Get-ItemProperty $run -ErrorAction SilentlyContinue).TrayHub }

Invoke-Quiet $Setup
Assert ((Get-Item $exe).VersionInfo.ProductVersion -like "$Version*") "version is $Version"
Assert ((Get-Startup) -eq "`"$exe`"") 'starts with Windows'
Assert (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\TrayHub.lnk") 'is in the Start menu'
Start-Sleep 10
$first = Get-Process TrayHub -ErrorAction SilentlyContinue
Assert ($first.Path -eq $exe) 'is running ten seconds after installing'

Remove-ItemProperty $run -Name TrayHub
Invoke-Quiet $Setup
Start-Sleep 5
$second = Get-Process TrayHub -ErrorAction SilentlyContinue
Assert ($second -and $second.Id -ne $first.Id) 'an upgrade replaces the running copy'
Assert (-not (Get-Startup)) 'an upgrade leaves "Start with Windows" off if the user turned it off'

Set-ItemProperty $run -Name TrayHub -Value "`"$exe`""
Invoke-Quiet "$app\unins000.exe"
for ($i = 0; (Test-Path $exe) -and $i -lt 30; $i++) { Start-Sleep 1 }
Assert (-not (Get-Process TrayHub -ErrorAction SilentlyContinue)) 'uninstalling closes it'
Assert (-not (Test-Path $exe)) 'uninstalling removes the files'
Assert (-not (Get-Startup)) 'uninstalling removes the startup entry'
