$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'plugin\com.local.appswitcher.sdPlugin'
$destination = Join-Path $env:APPDATA 'opendeck\plugins\com.local.appswitcher.sdPlugin'
if (!(Test-Path (Join-Path $source 'AppSwitcher.exe'))) { throw 'Plugin build not found.' }
if (Get-Process opendeck,AppSwitcher -ErrorAction SilentlyContinue) { throw 'Close OpenDeck completely, including the system tray, then run this script again.' }
New-Item -ItemType Directory -Force -Path $destination | Out-Null
Copy-Item -Path (Join-Path $source '*') -Destination $destination -Recurse -Force
Write-Host "Plugin updated: $destination"
Write-Host 'Start OpenDeck again.'
