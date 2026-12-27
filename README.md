# Desktop Icon Keeper

**Keep selected desktop icons in familiar places and sort the rest on Windows.** This is a tray application. Its controls live beside the system clock.

[Setup](#build-and-install) · [First layout](#usage) · [How it works](#how-it-works) · [Recovery](#troubleshooting-and-removal)

> The app moves icons and registers itself for your Windows account on first launch. Take a screenshot of the current desktop first. If Explorer has **View → Auto arrange icons** enabled, turn it off so positions can be restored.

## Build and install

Use a Windows desktop with Explorer and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). The SDK includes the build tools. If you downloaded the ZIP, extract it and open PowerShell in the folder containing `DesktopIconKeeper.csproj`. Otherwise start with these two commands.

```powershell
git clone https://github.com/danyalwg/DesktopIconKeeper.git
cd DesktopIconKeeper
```

```powershell
dotnet --list-sdks
dotnet build -c Release
dotnet publish -c Release --self-contained false -o "$env:LOCALAPPDATA\DesktopIconKeeper"
Start-Process "$env:LOCALAPPDATA\DesktopIconKeeper\DesktopIconKeeper.exe"
```

Keep the entire published folder together. A framework-dependent installation needs the .NET 8 Desktop Runtime. Exit any existing tray instance before publishing an update. The startup entry points to the executable you launched, so launch the installed copy instead of a temporary download.

A lightweight Windows tray utility that saves a left-side desktop icon group and restores it on demand.

## Behavior

- Runs from the Windows system tray.
- Registers itself under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- Adds a desktop background right-click command named `Custom Arrange Desktop Icons`.
- Restores the saved layout once on the first app launch after each Windows startup.
- Saves icons currently positioned on the left half of the primary desktop as the selected left-side group.
- Restores selected icons to their saved coordinates and arranges all other icons compactly on the right side using the current Windows desktop grid.
- Sorts right-side icons by the same item-type labels exposed by Windows Explorer, then alphabetically within each type.

## Usage

1. Arrange the important icons on the left side of the desktop.
2. Right-click the tray icon and choose `Save Current Layout`.
3. Use `Restore Saved Layout` to restore saved left-side icons and move all other icons right.
4. Use `Refresh / Organize Desktop` to apply the same organization immediately.
5. Use `Clear Saved Layout` when you want to define a new left-side group.
6. Right-click the desktop background and choose `Custom Arrange Desktop Icons` for quick organizing without opening the tray menu.

Saved layout data is stored at `%APPDATA%\DesktopIconKeeper\layout.json`.


## How it works

The first launch after a Windows boot can restore a saved layout. **Exit** ends the tray session. **Clear Saved Layout** forgets positions. Neither control uninstalls the utility.

| File | Responsibility |
|---|---|
| Program.cs | Starts the tray session. The `--organize-once` switch applies a saved layout once and exits. |
| TrayApplicationContext.cs | Owns the tray menu, boot check and restore actions. Double-click restores. |
| DesktopIconManager.cs | Reads Explorer positions and applies the two groups. |
| DesktopIcon.cs and IconSnapshot.cs | Describe an icon and the saved state. |
| LayoutStore.cs | Reads and writes the per-user JSON snapshot. |
| StartupManager.cs | Registers login startup and the desktop background command. |

## Check your installation

Save a layout with two distinctive left-side icons. Move one, restore, then check its position and the right-side order. Repeat after signing back in. Avoid changing display scale or resolution during this check. There is no automated UI suite.

## Troubleshooting and removal

* **No tray icon** — expand the hidden icons beside the clock. Verify the .NET Desktop Runtime with `dotnet --list-runtimes`.
* **Positions change again** — check Explorer auto-arrange, display scaling, primary monitor and other desktop managers. Save a fresh layout after changing monitors.
* **Context command missing** — check **Show more options** on Windows 11 and launch the installed copy once.
* **Remove the utility** — exit it first. In Registry Editor remove only the `DesktopIconKeeper` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` and the `DesktopIconKeeper` subkey under `HKCU\Software\Classes\Directory\Background\shell`. Keep a backup of your layout before removing the installed files.

## Reuse

[Source-available terms](LICENSE.md) permit reuse with attribution and restrict AI training on the original material. Third-party terms remain in effect.
