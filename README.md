<p align="center">
  <img src="docs/assets/logo.png" width="96" alt="GestureSign V2 Logo">
</p>

<h1 align="center">GestureSign V2</h1>

<p align="center">
  Touchpad, touchscreen and mouse gestures for Windows 11, with TipTap and edge interaction.
</p>

This is a personal version, focused on touchscreen, touchpad and mouse gestures. It does not include Intent Learning, Quick Actions or the Microsoft Store package.

## Screenshots

### Actions

Manage gestures and commands per app, with trail thumbnails, import, export and backup.

| Light | Dark |
| --- | --- |
| ![Actions page in light mode](docs/assets/screenshots/actions.png) | ![Actions page in dark mode](docs/assets/screenshots/actions-dark.png) |

### Gesture library

Browse trail previews by finger count, and retrain, rename, import or export gestures.

![Gesture library with multi-finger trail previews](docs/assets/screenshots/gestures.png)

### TipTap and edges

Hold one or more fingers and tap with another in different directions. Each combination, and each edge of the touchpad and touchscreen, can have its own action.

![TipTap finger combinations and direction settings](docs/assets/screenshots/tiptap.png)

### Input devices

Manage mouse and touchscreen input, choose the mouse button that starts a gesture, and set touchscreen edge exclusion zones.

![Input device, mouse button and touchscreen exclusion settings](docs/assets/screenshots/input-settings.png)

### Accessibility

Larger controls, gesture trail numbering and adjustable touchpad edge width.

![Accessibility display and interaction settings](docs/assets/screenshots/accessibility.png)

### Xbox full-screen experience

The app hides the title bar and window border in big-screen mode. This screenshot was taken on Windows with a simulated big-screen signal.

![GestureSign V2 with a simulated Xbox full-screen signal](docs/assets/screenshots/xbox-big-screen.png)

## Features

- WinUI 3 interface with Windows 11 rounded corners, Mica styling, and light / dark theme support.
- Touchpad, touchscreen, and mouse gestures with gesture trails and thumbnail previews.
- Edge Interaction page for touchpad and touchscreen edge taps and edge swipes, including inward swipes from each touchscreen edge.
- Edge gestures can also be added to regular app groups; app-specific actions take priority and fall back to global actions when no executable app action is found.
- Per-app actions with matching by executable, window class, title, and groups.
- Common commands such as hotkeys, browser actions, window actions, media controls, system operations, file launching, volume, brightness, and command execution.
- Ignore list support for excluding specific apps, windows, or matching rules.
- Options to prefer Windows touchpad gestures or built-in browser gestures, with fullscreen exclusions.
- Optional OneDrive sync stores configuration under `OneDrive\Apps\GestureSign V2`.
- Tray icon, tray menu, single-instance startup, readable gesture logs, and one-click pause/resume from the tray.
- 90 Windows language and regional variants, with right-to-left layout support.
- Support for high-DPI and high-refresh-rate displays.

## Download

Get the MSI installer or portable ZIP from [Releases](../../releases/latest). Only x64 builds are provided.

Both need the x64 version of these runtimes:

- .NET 11 Desktop Runtime
- [Windows App Runtime 2.7.2 or a later 2.x release](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads)

For the portable version, extract the ZIP and run `GestureSignV2.WinUI.exe`. Exit the settings window and tray daemon before replacing the files by hand.

Installed copies can update themselves from new releases. See [Publishing a release](docs/RELEASING.md).

## Installation

1. Download the MSI installer.
2. Double-click the installer and follow the setup prompts.
3. Open `GestureSign V2` from the desktop shortcut or Start menu.
4. Go to the Actions page, enable gesture recognition, and add apps, gestures, and commands as needed.

Configuration files are stored in:

```text
%USERPROFILE%\.GestureSignV2
```

When OneDrive sync is enabled, configuration is stored in:

```text
%UserProfile%\OneDrive\Apps\GestureSign V2
```

Log files are stored in:

```text
%LocalAppData%\GestureSign V2
```

## Quick Start

1. Open the Actions page and make sure gesture recognition is enabled.
2. Select Global Actions or an app group on the left.
3. Click **New Action**. On the first card in the list, click **Edit**, draw or select a gesture, then save.
4. Click **Set Command**, then **Add command** to choose what the gesture should do.
5. Return to the desktop or target app and trigger the gesture.

If an app already has system-level or built-in gestures, such as Windows 11 touchpad gestures or Microsoft Edge mouse gestures, you can enable the related preference options on the Options page.

## Pages

- Actions: Manage global actions, app actions, groups, gestures, and commands.
- Ignore: Exclude apps, windows, or matching rules from gesture recognition.
- Gestures: View, import, export, retrain, and organize the gesture library.
- Action Library: Browse and reuse saved actions.
- Edge Interaction: Configure taps and swipes along all four edges of the touchpad and touchscreen, and swipes inward from every touchscreen edge except the taskbar's. Edge areas of adjustable size keep swipes away from the apps underneath, while taps still reach them. It also has touchpad TipTap actions: hold one, two, or three fingers and tap with another finger to the left, right, above, or below the held finger group. Each of the 12 combinations can have its own action, and repeated taps are supported.
- Options: Adjust trails, input devices, fullscreen exclusions and startup behavior.
- About: View the version, project links, logs, and maintenance information.

## Compatibility

- Recommended OS: Windows 11 x64.
- Windows 10 may run some features, but Windows 11 is the primary target.

## Development

Build the solution:

```powershell
dotnet build .\GestureSign.sln -c Release -p:Platform=x64
```

Build and check the portable files without creating an MSI:

```powershell
.\installer\Build-GestureSignV2-Msi.ps1 -PayloadOnly -PublishDir .\publish\portable
.\tools\Test-PortablePackage.ps1 -PackagePath .\publish\portable -MinimumFileCount 200 -SharedRuntimeOnly
```

The package check confirms that required files are present and rejects bundled .NET / WinUI runtimes, PDB files, dumps and diagnostic logs.

CI compares build warnings with `tools/warning-baseline.json` and fails when a new one appears. To run the same check locally:

```powershell
dotnet build GestureSign.Daemon/GestureSign.Daemon.csproj -c Release *> daemon-build.log
dotnet build GestureSign.WinUI/GestureSign.WinUI.csproj -c Release *> winui-build.log
.\tools\Test-WarningBaseline.ps1 -LogPath daemon-build.log,winui-build.log
```

## Credits and license

Modified from GestureSign V2 by Tomclanc, which is based on GestureSign by TransposonY. Thanks also to Pianism1108, Lambchop1020, HighSign, MahApps.Metro, WGestures, and the other projects this work builds on.

Licensed under the [GNU General Public License v2](LICENSE).
