$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'plugin\com.local.appswitcher.sdPlugin'
$destination = Join-Path $env:APPDATA 'opendeck\plugins\com.local.appswitcher.sdPlugin'
if (!(Test-Path (Join-Path $source 'AppSwitcher.exe'))) { throw 'Plugin is incomplete; run dotnet publish first.' }
if (Test-Path $destination) { throw "Destination already exists: $destination. Back up and remove it first to avoid overwriting files." }
New-Item -ItemType Directory -Force -Path (Split-Path $destination) | Out-Null
Copy-Item -Recurse $source $destination
Write-Host "Installed: $destination"
Write-Host 'Please completely exit and restart OpenDeck.'
