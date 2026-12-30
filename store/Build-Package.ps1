# Makes the package for the Microsoft Store, without a signature: the Store adds its own.
# The three names come from Partner Center > the app > Product identity.
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$Name = 'TrayHub.Test',
    [string]$Publisher = 'CN=TrayHub Test',
    [string]$PublisherDisplayName = 'TrayHub Test',
    [ValidateSet('x64', 'arm64')][string]$Architecture = 'x64')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = "$root\artifacts\store"
New-Item -ItemType Directory -Force $out | Out-Null

[xml]$manifest = Get-Content "$PSScriptRoot\Package.appxmanifest" -Raw
$manifest.Package.Identity.Name = $Name
$manifest.Package.Identity.Publisher = $Publisher
$manifest.Package.Identity.Version = "$Version.0"   # The Store keeps the last number for itself.
$manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
$manifest.Save("$out\Package.appxmanifest")

dotnet publish "$root\src\TrayHub.App" -c Release -r "win-$Architecture" --self-contained true "-p:Platform=$Architecture" "-p:Version=$Version" `
    "-p:StoreManifest=$out\Package.appxmanifest" -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never `
    "-p:AppxPackageDir=$out\"
if ($LASTEXITCODE) { throw 'The package was not built' }
Get-ChildItem $out -Recurse -Filter *.msix | Where-Object FullName -NotMatch 'Dependencies' | ForEach-Object { "$($_.FullName) $([math]::Round($_.Length / 1MB, 1)) MB" }
