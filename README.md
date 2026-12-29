# Object-195 · Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download v0.1.4](https://github.com/kare984/GHPC-Object_195/releases/download/v0.1.4/Object-195-0.1.4-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-Object_195/issues)

![Object-195 on the range in GHPC](docs/images/object-195.jpg)

Drive an Object-195 with a three-person hull crew, an unmanned turret and a 152 mm 2A83. Switch to the dual-feed 30 mm 2A42 for lighter targets, look through the hull periscope while the turret turns, or take over the gun from the commander’s panoramic sight.

## Take the driver’s seat

1. This release was tested with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`. No other vehicle mod is required.
2. Close GHPC. Extract [`Object-195-0.1.4-full.zip`](https://github.com/kare984/GHPC-Object_195/releases/download/v0.1.4/Object-195-0.1.4-full.zip) into the game’s `Bin` folder, alongside `GHPC.exe`. Merge the `Mods` folders. Check for both `Mods/Object-195.dll` and `Mods/Object-195/mesh_manifest.json`.
3. Enter the proving ground. Find **Object-195** beside the vehicle display line and use the game’s vehicle switch control. Mission vehicles stay as they are.

To remove the mod, close the game and move both `Object-195.dll` and the `Object-195` folder out of `Mods`. The game keeps your settings under `UserData`.

## Controls

| Default key | What it does |
| --- | --- |
| F | Switch between the 2A83 and the 2A42 |
| 1–4 | Select a main gun round |
| 1 / 2, B | With the 2A42 selected, choose a 250-round belt or use B to switch between 300 and 550 rpm |
| C | From the gunner’s sight, look ahead through the hull periscope |
| Comma / Period | Enter or leave the panoramic sight, then take or release gun control while in that sight |
| T | Switch between daylight and thermal views in the gunner’s or commander’s sight |

While the 2A83 reloads, press **F** to aim and fire the 2A42. The main gun will finish loading even if you keep the autocannon selected. You can also open the panorama from binoculars. If the panoramic sight is damaged, a message appears in the HUD.

| Forward hull periscope | Illuminated vehicle number |
| :---: | :---: |
| [![Hull view](docs/images/periscope.jpg)](docs/images/periscope.jpg) | [![Convoy light](docs/images/convoy.jpg)](docs/images/convoy.jpg) |

## Try the optional TV missile

The fourth slot starts with `9M-195`. After the first launch, close the game and edit the existing `[Object-195]` section of `Bin/UserData/MelonPreferences.cfg`. Change the missile line, then restart GHPC. To use English instrument labels, set `"Panel Language"` to `"EN"`.

```toml
"2A83 Missile" = "9M-195 TV"
```

Select **4** and wait for loading to finish. Firing opens the missile’s thermal view. Move the mouse to look and scroll to zoom. The small square indicates the aim point. Two amber marks show where the missile is pointing when it trails the view. Rapid mouse input still produces a gradual turn.

- **X** locks a visible enemy vehicle in the square. Press X again to release it.
- **Backspace** returns to the previous view. A lock continues while the target remains visible. Without a lock, the missile continues toward the last point or along the last direction if you aimed at the sky.
- To restore the original missile, change the value back to `"9M-195"`.

![9M-195 TV thermal view at 2× with a target locked](docs/images/missile.jpg)

## Ammunition and damage

The 38 rounds include the one in the breech. The ready rack accounts for 24 rounds, the three hull racks for eight and the turret bustle for six. The two rows in the bustle hold projectiles and charges separately. A bustle cook-off opens the panels and empties that rack. A hit to the 2A42 ammunition can disable the autocannon while the main gun remains usable.

| Bustle in X-ray | The same empty trays after a cook-off |
| :---: | :---: |
| [![Loaded ammunition](docs/images/bustle.jpg)](docs/images/bustle.jpg) | [![Damaged ammunition rack](docs/images/damage.jpg)](docs/images/damage.jpg) |

| Slot | Round | Default count | In-game launch speed |
| --- | --- | ---: | ---: |
| 1 | 3BM-195 APFSDS | 20 | 1,980 m/s |
| 2 | 3BK195 HEAT | 6 | 1,200 m/s |
| 3 | 3OF-195 HE | 8 | 1,000 m/s |
| 4 | 9M-195 or 9M-195 TV | 4 | 500 m/s, easing to 400 m/s |

- In `MelonPreferences.cfg`, `"2A83 Loadout"` takes four comma-separated counts totaling 38 with at least one round in slot 1. `"2A42 Belt 1"` and `"2A42 Belt 2"` select the autocannon feeds.
- The game creates `Bin/UserData/Object-195/penetration.ini` on first launch. With GHPC closed, edit the values of the existing entries there. Both missiles share one value. HE, projectile speeds, types and names are fixed. All values are gameplay choices.
- Drozd-2 has ten individually expended tubes. Laser warning and the two five-round smoke salvos work independently of active protection.

## Build the DLL

Use the .NET 8 SDK and PowerShell in the repository root. Set `-Bin` to the folder containing your copy of GHPC and MelonLoader.

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

The script reads the installed assemblies and writes `Staging/Mods/Object-195.dll`. Install the matching [full package](https://github.com/kare984/GHPC-Object_195/releases/tag/v0.1.4) for the external meshes, sights and textures before replacing its DLL. The source archive contains the build inputs.

An unofficial GHPC mod by KARE. Game and third-party assets belong to their respective owners.
