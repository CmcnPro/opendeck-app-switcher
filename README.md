# OpenDeck Application Switcher

English | [简体中文](README.zh-CN.md)

A Windows plugin for [OpenDeck](https://github.com/nekename/OpenDeck) that launches or switches to desktop and Windows Store apps. Each key can target a different app. If a matching window is already open, the plugin brings it forward and restores it if minimized; otherwise, it launches the app. The app's icon is displayed on the key.

## Features

- Launch a desktop EXE or a packaged Windows Store app, or switch to an existing matching window.
- Automatically display the selected app's icon; configure different apps on different keys.
- Select apps with a file picker or a searchable Windows Store app list.
- Follow OpenDeck's English or Simplified Chinese language setting.

## Requirements

- Windows 10 or later, OpenDeck, and a supported device.
- .NET 10 Windows Desktop Runtime x64 for the framework-dependent build below.
- .NET 10 SDK to build from source; Node.js is needed only for the protocol test.

## Download and install

1. Download `app-switcher-win-x64.zip` from [GitHub Releases](https://github.com/CmcnPro/opendeck-app-switcher/releases). The Windows x64 build is self-contained and does not require a separate .NET installation.
2. Completely exit OpenDeck, including the system tray. Extract the archive and copy the enclosed `com.local.appswitcher.sdPlugin` folder into `%APPDATA%\opendeck\plugins\`. For updates, back up any files you want to keep in the old plugin folder, then replace it with the extracted folder.
3. Restart OpenDeck and add the desired action to a key. Existing key settings are stored by OpenDeck, not in the plugin folder.

## Build and install from source

Run these commands in this plugin's directory in PowerShell. Build the plugin before installing it:

```powershell
dotnet publish .\src\AppSwitcher.csproj -c Release -r win-x64 --self-contained false -o .\plugin\com.local.appswitcher.sdPlugin
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The installer copies the plugin to `%APPDATA%\opendeck\plugins\com.local.appswitcher.sdPlugin` and will not overwrite an existing installation. Completely exit OpenDeck, including the system tray, and restart it. Drag **Application Switcher → Launch or Switch App** onto a key.

To update an existing installation, rebuild, completely exit OpenDeck, and run `powershell -ExecutionPolicy Bypass -File .\update.ps1`; then restart OpenDeck. Existing key settings are preserved.

## Usage

Select the action on a key. In its property inspector, choose **Browse…** to select an EXE, or paste a full path and move focus away to save it. Paths can contain Windows environment variables such as `%LOCALAPPDATA%`. For a Store app, choose **Choose Windows Store app…**, then search and select an app; loading the list may take a few seconds.

Wait for the icon to refresh and test the key. If the app cannot be found, the key shows an alert.

## Language

The plugin supports English and Simplified Chinese, following OpenDeck's language setting. Other languages fall back to English. Reopen the action settings after changing the language; restart OpenDeck if necessary. OpenDeck currently displays plugin category names from the manifest, so the category remains in English.

## Limitations

- The Store app picker lists the current user's `Get-StartApps` entries with packaged app IDs containing `!`. Apps not listed cannot be selected with this picker. Store apps launch through Windows AppsFolder. Some windows are hosted by other processes or hidden, which can limit switching; icon resolution depends on Windows Shell.
- Shortcuts, URLs, launch arguments, and scripts are not directly supported.
- Desktop windows are matched by the **full EXE path of the owning process**. Launchers, child processes, or a different executable path may not match. Background programs without visible main windows may be launched again. If multiple windows match, the first is selected rather than cycling through them.
- Windows foreground restrictions, privilege differences, virtual desktops, and application-specific window hosting may prevent switching. The EXE icon may differ from the taskbar icon.
- If an icon cannot be read, the plugin uses its default icon. If you previously customized the key image in OpenDeck, restore the default image to see the plugin's icon.
- If the file picker fails to open, check `plugin.log` in the plugin directory or paste the path directly.

## Tested environment

The following local environment was used for the automated tests; it is an example of what was tested, not a complete compatibility list:

| Component | Environment |
| --- | --- |
| OS | Windows 11 Pro x64, build 26300.10251 |
| .NET SDK | 10.0.203 |
| .NET Windows Desktop Runtime | 10.0.7 and 10.0.16 installed |
| Node.js | 26.12.1 |
| OpenDeck | 2.14.3 installed; protocol tests use a mock host, not the running application |
| Device | Mirabox M18 is a target device; physical-device behavior was not verified by these automated tests |

The protocol test passed locally: registration, EXE icon generation, invalid-path handling, and a locally installed packaged app's icon. It does not prove actual Store app launching or window activation.

## Tests

After publishing, run:

```powershell
node .\tests\protocol.cjs
```

The mock OpenDeck WebSocket test checks registration, EXE icon PNG output, icon reset and alert for an invalid path, and an installed packaged app's icon. Device behavior, Store app launching, and window activation require manual testing. Plugin exceptions are written to `plugin.log` in the plugin directory.

## Publishing a release

Push a version tag (for example, `git tag v1.2.0` followed by `git push origin v1.2.0`) to build a self-contained Windows x64 ZIP and publish it as a GitHub Release. Tags containing `-` are marked as prereleases. Update the manifest version before tagging.

## License

This project is licensed under the [GNU Affero General Public License v3.0 only](LICENSE) (AGPL-3.0-only).
