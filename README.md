# AceTargeting 0.5.6

**[Download AceTargeting ZIP](https://github.com/redlinejp/AceTargeting/releases/latest/download/AceTargeting.zip)** · [All releases](https://github.com/redlinejp/AceTargeting/releases) · [Build from source](BUILD.md)

AceTargeting adds multi-lock to the **AAM-29**, **AGM-48** and **ATP-1**. A tap of Select can mark several targets. Press Fire to launch at the ready targets in a single salvo. It works with the stock HUD or with Flightview 0.5.7.

Nuclear Option controls single lock and every other weapon, including AGRs, bombs, guns and turrets. The game supplies all reticles, detection, weapon release, guidance and ammunition. Flightview and TracerCam are optional.

## Screenshots

The first two captures show the in-game selection settings and practice view. The controller example uses simulated devices. [Jump to installation](#install-or-upgrade).

[![Multi-lock settings, supported missiles and tips for firing a salvo](screenshots/selection-rules.jpg)](screenshots/selection-rules.jpg)

**Standalone settings**

Set the starting mode for your next aircraft. Use **Primary target order → Practice targeting** to try the rules on sample contacts.

[![The second tap picks the attacker during practice](screenshots/targeting-practice.jpg)](screenshots/targeting-practice.jpg)

**Controls in Flightview**

Bind the same action to a keyboard, an Xbox shoulder button and a joystick button. Each slot works independently.

[![The AceTargeting tab in Flightview showing one keyboard shortcut and two controller buttons for Select next target](screenshots/controller-bindings.png)](screenshots/controller-bindings.png)

## Install or upgrade

1. Quit Nuclear Option and the mod manager. Open the game folder using **Steam → Nuclear Option → Manage → Browse local files**.
2. If this is the first mod, install [BepInEx 5 for Windows x64 Mono](https://github.com/BepInEx/BepInEx/releases) beside `NuclearOption.exe`. This build targets Nuclear Option 0.35.4 and BepInEx 5.4.23.6.
3. If you used the earlier **FlightviewTargeting** companion, move that folder outside the game. Check both `BepInEx/plugins` and `BepInEx/disabledPlugins`. Keep any existing configuration and controller bindings. Only one targeting plugin can be active.
4. Copy the **AceTargeting** folder into `BepInEx/plugins`. The installed file is `BepInEx/plugins/AceTargeting/AceTargeting.dll`.
5. For the optional Flightview HUD and shared settings, use **Flightview 0.5.7** alongside AceTargeting. Older all-in-one Flightview builds must be replaced or removed first. If you use Nuclear Option Mod Manager, enable AceTargeting and update any saved mod packs containing the earlier companion.
6. In **Options → AceTargeting** (or **Options → Flightview → Targeting → Multi-lock missiles** with the HUD installed), choose your settings and **Save all changes**. If the page is missing, check `BepInEx/LogOutput.log` for `AceTargeting 0.5.6 ready` and messages about the old plugin.

### Steam Deck

Use the same package with the Windows game under Proton and x64 BepInEx 5. Follow the steps above in Desktop Mode. For a new setup, put the following in Steam launch options.

```text
WINEDLLOVERRIDES="winhttp.dll=n,b" %command%
```

Keep existing game arguments after `%command%`. After the first run, close the game and check that `HideManagerGameObject = true` under `[Chainloader]` in `BepInEx/config/BepInEx.cfg`. Preserve directory capitalization. Gameplay on Steam Deck remains unverified.

## Rebind buttons

Open **Options → AceTargeting → Controls**. With Flightview 0.5.7 installed, use **Options → Flightview → Controls → AceTargeting**. Either route saves to AceTargeting. Enabling or removing the HUD keeps these settings.

**Select next target** defaults to **Left Ctrl + F9**. It sends a normal Select tap when you use a weapon outside multi-lock. **Toggle multi-lock** starts unbound. Set it for a one-press alternative to holding **Next Weapon** with a supported missile selected. These shortcuts work with or without Flightview. Existing bindings take priority when upgrading.

Each action has a **Keyboard or mouse** slot and two controller slots. For example, bind an Xbox button in **Controller slot 1** and a joystick button in **Controller slot 2**. Press any one of the assigned buttons or keys to use the action. The slots are independent of connection order.

- Use a device assigned to your pilot in Nuclear Option. Select a digital button the game recognizes. Set axes, triggers reported as axes, calibration and native flight actions in the game's own Controls menu.
- Click a slot, then press your key, mouse button or controller button. Choose **Clear binding** to remove only that slot. Cancel with **Esc**, **Cancel**, or a 12-second timeout.
- An asterisk marks unsaved changes. The reset button names the controls it affects. **Discard all edits** asks before dropping changes across tabs. **Save all changes** writes every edited tab.
- The editor checks for duplicate shortcuts across Flightview, AceTargeting and TracerCam. If a modifier already operates a control on its own, clear or change it before using it in a combination. For example, use Right Alt in a new shortcut if Left Alt controls the camera. A warning about a native control means both actions could run. Check other mods separately. Changing shortcuts leaves the game's bindings alone.
- If you see **Offline**, reconnect the controller or bind a replacement. For **Unassigned**, assign the device to your pilot in the game’s Controls menu. When no persistent device ID is available, the model must be unique. Two indistinguishable devices cannot share this fallback.

## Fire a salvo

Open **Options → AceTargeting → Targeting** or **Options → Flightview → Targeting → Multi-lock missiles**.

1. Turn **Multi-lock missiles** on. Under **When you enter an aircraft**, choose **Multi-lock**. Save all changes.
2. In flight, select an AAM-29, AGM-48 or ATP-1. Hold **Next Weapon** to switch between modes on the current aircraft.
3. Tap **Select**. The first pick favors the eligible enemy nearest the center of your view. Spare missiles can acquire other targets in view and in range. A selected enemy can still be waiting for a lock.
4. Press **Fire** to send the ready group to Nuclear Option for release. Actual launches depend on the missiles and the game’s firing checks.

AceTargeting checks the aircraft’s sensor contacts even when map icons are hidden. The game’s target filters still apply. Check the firing hint before releasing. If no targets are ready, the game can still launch a missile straight ahead.

**Only one target?** Check that multi-lock is active on your current aircraft and that you have several missiles loaded. Clear any selection from the tactical map. Keep several detected enemies in view and in range, then tap **Select** once. The AGM-48 has a 1 km minimum range in Nuclear Option 0.35.4.

Switching to **Single lock** returns targeting to Nuclear Option. It keeps the primary target and any earlier manual selections. A normal weapon change leaves the game’s target list in place. Selections made on the tactical map take priority until cleared.

## Change the next target

Open **Primary target order**. These settings affect later taps of Select in multi-lock. They leave the rules for filling spare slots alone.

| Setting | What happens |
| --- | --- |
| **If closer** | An aircraft behind you can come next if it is closer to you than the enemy nearest the middle of your view. |
| **If none in view** | Consider an aircraft outside your view only when no eligible target is on screen. |
| **Never** | Keep the cycle on screen. |
| **Prefer aircraft targeting you** | Give an eligible attacker priority on later taps, even if it is farther away. |

Choose **Practice targeting** and press **Select next**. Try **Hide targets ahead** to see how an empty view changes the result. **Show targets ahead** restores the example. Practice leaves your actual targets alone.

## Other weapons

With AGR-18 or AGR-24, tap Select for one target or hold it to paint several. The game draws and hides both rings, displays firing hints and handles the salvo. Single-lock missiles, bombs and guns also keep their usual controls and sights. The game controls the Cricket’s belly turret.

## Preferences and removal

AceTargeting saves its options to `BepInEx/config/local.acetargeting.cfg`. On first use it can import previous Flightview targeting preferences. Older settings for custom single-lock behavior are ignored. The game’s control bindings stay unchanged.

To return all weapons to Nuclear Option, turn **Multi-lock missiles** off and choose **Save all changes**. To uninstall, close the game, remove the **AceTargeting** folder from the plugin list and refresh your mod packs. You can keep Flightview, TracerCam and all settings files.

## Source and compatibility

[Plugin source](src/) · [Build instructions](BUILD.md)

The plugin works alone or with the other four mods. We checked the plugins together and separately on Nuclear Option 0.35.4. The flight trials used an isolated single-player game and simulated inputs. Physical controllers, Steam Deck and multiplayer still need separate testing.

Other Nuclear Option mods — [CI-22B](https://github.com/redlinejp/CI-22B) · [GP-06-Crossfire](https://github.com/redlinejp/GP-06-Crossfire) · [Flightview](https://github.com/redlinejp/Flightview) · [TracerCam](https://github.com/redlinejp/TracerCam)
