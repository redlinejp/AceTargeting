# Building AceTargeting 0.5.6

Use a Windows x64 installation of Nuclear Option 0.35.4 with BepInEx 5.4.23.6 for Mono. The build uses Windows PowerShell 5.1 or PowerShell 7 and the 64-bit .NET Framework C# compiler. No other mod is required.

1. Download the source or clone the repository. Extract it outside the game folder.
2. Open PowerShell in the checkout. In Steam, browse Nuclear Option's local files and copy the game folder path.
3. Run these commands and paste the folder containing `NuclearOption.exe` when prompted.

```powershell
$game = Read-Host 'Nuclear Option folder'
.\Build.ps1 -GameDir $game
```

The script reads managed libraries from `NuclearOption_Data\Managed` and `BepInEx\core`. It writes [the plugin](#using-the-build) to `bin\AceTargeting.dll`. No game libraries are distributed here. The build runs locally and leaves the installed game unchanged.

## Using the build

With the game closed, follow the [installation instructions](README.md) using the new DLL in place of the one in the release. Keep only one active copy. Restore the release DLL to undo local changes.

## Source guide

[TargetingPlugin](src/TargetingPlugin.cs) is the entry point. [TargetInput](src/TargetInput.cs) reads both targeting shortcuts. [TargetSettings](src/TargetSettings.cs) stores multi-lock settings for both menu locations. [TargetCycle](src/TargetCycle.cs) and [ArcadeTargeting](src/ArcadeTargeting.cs) cover contact order and weapon assignments. [HudMapSelection](src/HudMapSelection.cs) handles native map ownership. [FlightviewLink](src/FlightviewLink.cs) connects to Flightview when present.

[ControlCatalog](src/ControlCatalog.cs) lists this mod's commands and defaults. [ControlSheet](src/ControlSheet.cs) draws the editor, [ShortcutEditor](src/ShortcutEditor.cs) checks pending changes and [FlightShortcuts](src/FlightShortcuts.cs) reads the saved buttons. Each plugin includes these files so it can run alone. [OptionsHub](src/OptionsHub.cs) manages tabs and saving. [MenuKit](src/MenuKit.cs) lays out the settings, and [MenuGuard](src/MenuGuard.cs) asks about unsaved changes before leaving Options. Each mod owns its data. The optional Flightview connection passes callbacks at runtime without a build dependency.

[OptionsPage](src/OptionsPage.cs) uses [SelectionRound](src/SelectionRound.cs) on sample contacts. The flight code supplies live candidates to the same ranking logic.

[ContactScan](src/ContactScan.cs) reads the aircraft’s sensor tracks and the game’s target filters. Map icons can disappear without removing those tracks. [LockAssignments](src/LockAssignments.cs) assigns multi-lock missiles, [TargetQueue](src/TargetQueue.cs) owns saved selections and [WeaponReadiness](src/WeaponReadiness.cs) supplies firing state. [TargetHooks](src/TargetHooks.cs) connects them to the game. The optional camera preview subscribes to accepted pilot picks through `SubscribeTargetPicksV1`.
