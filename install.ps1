# Installs the latest TrayHub for the current user, then starts it. Run it again to upgrade.
#   irm https://raw.githubusercontent.com/granterogers/TrayHub/main/install.ps1 | iex
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'   # Windows PowerShell downloads far more slowly while drawing a progress bar.
    if ([Environment]::OSVersion.Version.Build -lt 22000) { throw 'TrayHub needs Windows 11.' }

    $release = Invoke-RestMethod 'https://api.github.com/repos/granterogers/TrayHub/releases/latest'
    $asset = $release.assets | Where-Object name -eq 'TrayHub-Setup-x64.exe'
    if (-not $asset) { throw 'The latest release has no installer.' }

    $folder = Join-Path ([IO.Path]::GetTempPath()) "TrayHub-$([guid]::NewGuid().ToString('N'))"
    $setup = Join-Path $folder $asset.name
    New-Item -ItemType Directory $folder | Out-Null
    try {
        Write-Host "Downloading $($release.name)..."
        Invoke-WebRequest $asset.browser_download_url -OutFile $setup -UseBasicParsing
        $expected = $asset.digest -replace '^sha256:'
        if (-not $expected -or (Get-FileHash $setup -Algorithm SHA256).Hash -ne $expected) { throw 'The download does not match the published file, so it was not run.' }

        Write-Host 'Installing...'
        $process = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-' -PassThru
        $process.Handle | Out-Null   # Keeps the exit code available. Not -Wait, which would also wait for TrayHub itself to close.
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "The installer stopped with code $($process.ExitCode)." }
        Write-Host "$($release.name) is installed and running."
        Write-Host "Windows hides new icons behind the ^ arrow by the clock. Drag TrayHub's icon from there onto the taskbar to keep it in view."
    }
    finally {
        Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
    }
}
