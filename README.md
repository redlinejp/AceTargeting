# AceTargeting 0.4.6

**[Download AceTargeting ZIP](https://github.com/redlinejp/AceTargeting/releases/latest/download/AceTargeting.zip)** · [All releases](https://github.com/redlinejp/AceTargeting/releases) · [Build from source](BUILD.md)

AceTargeting changes how you designate and cycle targets in Nuclear Option. It works with the stock HUD or with Flightview 0.4.6. Nuclear Option controls detection, guidance, ammunition and actual weapon release.

## Screenshots

Offline previews of the 0.4.6 menus using substitute lettering and simulated controllers. In-game fonts may differ. [Jump to installation](#install-or-upgrade).

**Standalone settings**

Choose when to cycle to a contact behind you and whether to favor attackers. Set multi-lock for your next aircraft.

[![Standalone AceTargeting settings with Adaptive off-screen contacts and Prefer attackers enabled](screenshots/targeting-settings.png)](screenshots/targeting-settings.png)

**Controls in Flightview**

Bind the same action to a keyboard, an Xbox shoulder button and a joystick button. Each slot works independently.

[![The AceTargeting tab in Flightview showing one keyboard shortcut and two controller buttons for Select next target](screenshots/controller-bindings.png)](screenshots/controller-bindings.png)

## Install or upgrade

1. Quit Nuclear Option and the mod manager. Open the game folder using **Steam → Nuclear Option → Manage → Browse local files**.
2. If this is the first mod, install [BepInEx 5 for Windows x64 Mono](https://github.com/BepInEx/BepInEx/releases) beside `NuclearOption.exe`. This build targets Nuclear Option 0.35.4 and BepInEx 5.4.23.6.
3. If you used the earlier **FlightviewTargeting** companion, move that folder outside the game. Check both `BepInEx/plugins` and `BepInEx/disabledPlugins`. Keep any existing configuration and controller bindings. Only one targeting plugin can be active.
4. Copy the **AceTargeting** folder into `BepInEx/plugins`. The installed file is `BepInEx/plugins/AceTargeting/AceTargeting.dll`.
5. For the optional Flightview HUD and camera integration, use **Flightview 0.4.6** alongside AceTargeting. Older all-in-one Flightview builds must be replaced or removed first. If you use Nuclear Option Mod Manager, enable AceTargeting and update any saved mod packs containing the earlier companion.
6. In **Options → AceTargeting** (or **Options → Flightview → AceTargeting** with the HUD installed), choose your settings and **Save changes**. If the page is missing, check `BepInEx/LogOutput.log` for `AceTargeting 0.4.6 ready` and messages about the old plugin.

### Steam Deck

Use the same package with the Windows game under Proton and x64 BepInEx 5. Follow the steps above in Desktop Mode. For a new setup, put the following in Steam launch options.

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

Keep existing game arguments after `%command%`. After the first run, close the game and check that `HideManagerGameObject = true` under `[Chainloader]` in `BepInEx/config/BepInEx.cfg`. Preserve directory capitalization. This release has offline checks only. Gameplay on Steam Deck remains unverified.

## Rebind buttons

Open **Options → AceTargeting → Controls**. With Flightview 0.4.6 installed, use **Options → Flightview → Controls → AceTargeting**. Either route saves to AceTargeting. Enabling or removing the HUD keeps these settings.

**Select next target** defaults to **Left Ctrl + F9**. **Toggle multi-lock** starts unbound and gives you a one-press alternative to holding Next Weapon. These shortcuts work in assisted mode. The normal game actions still work. Existing Flightview targeting shortcuts supply initial values when upgrading with both mods active. Saved AceTargeting bindings take priority.

Each action accepts **Keyboard or mouse** plus two **Gamepad or joystick** buttons. To use both an Xbox controller and a flight stick, select slot **1** and press the Xbox button you want, then select slot **2** and press the stick button. Either slot accepts either device. The numbers identify alternatives for the action, independent of USB port or connection order.

- Use a device assigned to your pilot in Nuclear Option. Select a digital button the game recognizes. Set axes, triggers reported as axes, calibration and native flight actions in the game's own Controls menu.
- Press **Esc** or wait 12 seconds to cancel capture. **Clear** removes one slot. **Reset defaults** previews this page's original bindings. **Revert changes** discards edits. Choose **Save controls** before switching pages. Other settings have separate Save buttons.
- The editor checks for duplicate shortcuts across Flightview, AceTargeting and TracerCam. A warning about a native control means both actions could run. Check other mods separately. Changing shortcuts leaves the game's bindings alone.
- If you see **Check device**, reconnect the controller or select the slot and press a button on the replacement. When no persistent device ID is available, the model must be unique. Two indistinguishable devices cannot share this fallback.

## Controls and settings

- **Tap Select** to choose an eligible contact near the center of your view, then aim at another or tap again to cycle. Your existing game bindings apply.
- **Off-screen contacts** defaults to **Adaptive**, which allows nearby rear threats into the cycle. **If view is clear** searches behind you only when there are no eligible contacts in view. **On-screen only** stays in view.
- **Prefer attackers** defaults to on. Aircraft targeting you have priority on later taps after deliberate aim. Aircraft-launched air-to-air missiles are excluded from the cycle.
- **Hold Next Weapon** to toggle multi-lock for compatible weapons. **Start with multi-lock** defaults to on and applies on your next aircraft. Select a primary to start filling additional compatible slots in view and in range. When a locked contact is lost, the next remaining lock can become primary.
- **Guided rockets** use manual designation. Each tap adds at most one eligible target in the rocket cone. A single trigger command hands the ready assignments to the game as a salvo.
- **Native tactical map** selections take priority until cleared. Selecting a contact does not guarantee that a shot is ready. Locking, weapon range, alignment and guidance are separate checks.
- **With Flightview 0.4.6** you can also hold Select to follow a target temporarily, bind that camera action under **Flightview → Controls → Flightview**, and open targeting settings through **Options → Flightview → AceTargeting**. AceTargeting alone leaves cameras and the instrument layout to the game.

## Preferences and removal

On first use AceTargeting imports the four targeting choices from the former `[Targeting]` section of `local.flightview.cfg` when present, including an opt-out. It saves to `BepInEx/config/local.acetargeting.cfg`. It does not change the old file or your controls.

Choose **Nuclear Option** and save to restore native selection in game. To uninstall, close the game and remove just the **AceTargeting** folder from the plugin list, then refresh your mod packs. Flightview can remain enabled. To roll back from the pair, restore both previous plugin folders together from your backup. Keep all settings files.

## Source and compatibility

[Plugin source](src/) · [Build instructions](BUILD.md)

This mod can be installed on its own. The five standalone plugins passed offline loader checks individually and together on Nuclear Option 0.35.4. Controls were checked offline using simulated controller inputs. Physical controllers, gameplay and Steam Deck operation still need in-game verification.

Other Nuclear Option mods — [CI-22B](https://github.com/redlinejp/CI-22B) · [GP-06-Crossfire](https://github.com/redlinejp/GP-06-Crossfire) · [Flightview](https://github.com/redlinejp/Flightview) · [TracerCam](https://github.com/redlinejp/TracerCam)
