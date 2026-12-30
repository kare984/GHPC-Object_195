# Object-195 · Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download v0.1.5](https://github.com/kare984/GHPC-Object_195/releases/download/v0.1.5/Object-195-0.1.5-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-Object_195/issues)

![Object-195 on the range in GHPC](docs/images/object-195.jpg)

Drive an Object-195 with a three-person hull crew, an unmanned turret and a 152 mm 2A83. Switch to the dual-feed 30 mm 2A42 for lighter targets, look through the hull periscope while the turret turns, or take over the gun from the commander’s panoramic sight.

## Take the driver’s seat

1. This release was tested with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`. No other vehicle mod is required.
2. Close GHPC. Extract [`Object-195-0.1.5-full.zip`](https://github.com/kare984/GHPC-Object_195/releases/download/v0.1.5/Object-195-0.1.5-full.zip) into the game’s `Bin` folder, alongside `GHPC.exe`. Merge the `Mods` folders. Check for both `Mods/Object-195.dll` and `Mods/Object-195/mesh_manifest.json`.
3. Open **Instant Action → Grafenwoehr Training Range**, select **Object 195 Training Range** and press **Start**. With the default language, look for **195 工程训练靶场**. You start in the Object-195.

You can also open **Showcase** and use the game’s vehicle switch control to board the **Object-195** beside the display line. The extra vehicle appears by default and leaves the original lineup intact.

To remove the mod, close the game and move both `Object-195.dll` and the `Object-195` folder out of `Mods`. The game keeps your settings under `UserData`.

## Object 195 Training Range

The range is open for free fire. Choose any of the 12 target vehicles, including three moving vehicles and others behind the ridge. The targets do not fire back. The gunner and commander sights and the TV missile retain their normal controls.

![Free fire at Grafenwoehr](docs/images/195-range.jpg)

### Armour and active protection

In each demonstration, a GHPC AI crew finds and fires on a separate Object-195. Watch from your own vehicle at the start.

- **Ctrl + F6** starts the armour test ahead on the left. Active protection is off on the demonstration tank.
- **Ctrl + F7** starts the Drozd-2 test ahead on the right.
- **Ctrl + F8** stops the demonstration and returns to free fire.

![AI crews demonstrating armour and active protection in separate lanes](docs/images/195-range-ai.jpg)

Once Drozd-2 has intercepted a round, open GHPC’s after-action review. On the first viewing it selects the latest interception from the demonstration. Watch the countermeasure launch, the fragments spread and the incoming round break up. Leave both `Drozd-2` and `Drozd Effects` enabled.

![Drozd-2 interception and GHPC after-action review](docs/images/195-drozd.jpg)

### Range language

The range defaults to Simplified Chinese (`"ZH"`). To switch the range title and briefing to English, close GHPC and set `"Range Language" = "EN"` under `[Object-195]` in `Bin/UserData/MelonPreferences.cfg`. Save and restart. Use `"RU"` for Russian. `"Panel Language"` controls the vehicle instruments separately.

## Sight instruments

The gunner and commander share a dark sight housing. The upper left dial reads turret angle relative to the hull, with zero straight ahead. The second dial shows speed in km/h, including when reversing. Each has a recessed Nixie display. The mechanical counters below show remaining interceptors on each side and the smoke grenade count.

Four dashes in the range field mean there is no valid reading. White lamps indicate readiness. Yellow marks thermal mode, a pending reload or an empty interceptor bank. Red signals laser illumination or a blocked override. The panel dims at night.

Selecting the next round leaves the chambered round on display. After the main gun fires, a dash replaces the round type until the next round enters the breech. EMPTY means the chamber is empty and idle. LOAD marks a reload in progress. Between autocannon shots the panel identifies the belt in use. Barrel, breech or autocannon ammunition box damage lights the red lamp and shows FAIL on the glass.

The right-hand compass stays north-up. The white hull shows vehicle heading, the yellow pointer shows gun direction and the red arc marks the most recent laser source. Read its map bearing beside the compass. Traversing the turret only moves the yellow pointer. The red arc and bearing clear after four seconds without another pulse.

The lower edge of the glass shows readiness, ammunition type, range and sight channel or commander mode. The right-hand key indicators show the zoom step, available zoom directions and thermal mode. Use the mouse wheel and **T** as before.

Set `"Panel Layout"` under `[Object-195]` and restart GHPC. All three options keep the same side instruments and reticle.

| Setting | Range on glass | Lower bezel |
|---|---|---|
| `"C"` (default) | Always visible | Slim rail and nameplate, with more of the view exposed |
| `"B"` | Always visible | Gun compass bearing in degrees clockwise from north |
| `"A"` | Three seconds after a successful measurement | Continuous range in metres |

Under `[Object-195]`, set `"FCS Panel Enabled"` and `"Turret Azimuth Enabled"` independently. Choose `"ZH"`, `"EN"` or `"RU"` for `"Panel Language"`.

![Object-195 gunner and commander instruments](docs/images/195-panel.jpg)

## Controls

The gunner looks out through the rectangular window on the left of the gun. At the widest daylight setting, part of the barrel appears at the lower right and leaves the frame as you zoom in. Day and thermal channels share a viewpoint. The commander retains an independent panoramic view.

| Default key | What it does |
| --- | --- |
| F | Switch between the 2A83 and the 2A42 |
| 1–4 | Select a main gun round |
| 1 / 2, B | With the 2A42 selected, choose a 250-round belt or use B to switch between 300 and 550 rpm |
| C | From the gunner’s sight, look ahead through the hull periscope |
| Comma / Period | Enter or leave the panoramic sight, then take or release gun control while in that sight |
| T | Switch between daylight and thermal views in the gunner’s or commander’s sight |
| Mouse wheel | Step through nine zoom levels in the gunner’s or commander’s day and thermal channels. T keeps the same step within a sight. |
| X | Lock or release a visible enemy vehicle through either thermal sight with point stabilization on |

In observation mode the panorama tracks independently. Press **Period** to take over with the same target selected. Returning control, leaving the panorama, switching to daylight or disabling stabilization clears the lock.

After switching to the 2A42, range again with point stabilization and automatic elevation on. Both belts now use the offset autocannon muzzle at the selected range. Normal dispersion and elevation limits still apply.

While the 2A83 reloads, press **F** to aim and fire the 2A42. The main gun will finish loading even if you keep the autocannon selected. You can also open the panorama from binoculars. If the panoramic sight is damaged, a message appears in the HUD.

| Forward hull periscope | Illuminated vehicle number |
| :---: | :---: |
| [![Hull view](docs/images/periscope.jpg)](docs/images/periscope.jpg) | [![Convoy light](docs/images/convoy.jpg)](docs/images/convoy.jpg) |

## Turning and turret separation

![The detached carousel and the turret opening after a magazine detonation](docs/images/separation.jpg)

The stabilized 2A42 checks alignment after hull and turret motion for the current frame. This reduces interruptions in a turn. The normal firing tolerance, elevation limits and drive damage still apply. The autocannon can elevate and fire during the main gun’s fixed-angle reload.

When a magazine explosion triggers the game’s turret separation, the carousel, cradle and lift leave with the turret. The fixed race, bulkheads and floor remain inside the hull. Scorch marks follow the carousel and the race, with charred fragments scattered across the floor. Rear and side bins can lose their own covers and net sections independently.

## Paint and seasonal netting

The original finish, Armata green, parade paint and winter whitewash now show smoother paint across broad plates, with wear concentrated around edges and seams. Bolts, brackets and cast parts catch the light differently. The parade finish keeps its star and stripes.

![Paint, seams and fittings on the Object-195](docs/images/195-paint.jpg)

The net fits around the turret roof, hull front and gun collar, with tie points clear of the sensors. Loose edges and strips move in the wind and as the vehicle moves, even on damaged panels.

![Armata green, winter and both parade net settings](docs/images/seasonal-195.jpg)

After the first launch, close GHPC before editing `UserData/MelonPreferences.cfg`. Use the `[Object-195]` section.

| Setting | Default | Effect |
| --- | --- | --- |
| `Appearance Season` | `"Auto"` | Follow the scene or use `"Summer"` for spring and summer, `"Autumn"` for dry leaves or `"Winter"` for snow. |
| `Summer Camouflage Net`, `Autumn Camouflage Net`, `Winter Camouflage Net` | `true` each | Set the corresponding season to `false` to stow the net. |
| `Barrel Net` | `true` | Include the main gun wrap when the net is fitted. |
| `Winter Paint` | `true` | Use worn white camouflage in winter. The net has a separate switch. |
| `Paint Scheme` | `"Armata"` | Choose `"Armata"`, `"Original"` or `"Parade"`. Parade keeps its star and stripes in winter. |
| `Parade Camouflage Net` | `false` | Set to `true` to use the seasonal switches with parade paint. |

The nets are cosmetic. They add no hit surfaces or armor. Install the full package to include the new paint files.

## Try the optional TV missile

The fourth slot starts with `9M-195`. After the first launch, close the game and edit the existing `[Object-195]` section of `Bin/UserData/MelonPreferences.cfg`. Change the missile line, then restart GHPC.

```toml
"2A83 Missile" = "9M-195 TV"
```

Select **4** and wait for loading to finish. Firing opens the missile’s thermal view. Move the mouse to look and scroll to zoom. The small square indicates the aim point. Two amber marks show where the missile is pointing when it trails the view. Rapid mouse input still produces a gradual turn.

- **X** selects the enemy surface under the centre dot. A spot on the turret follows its rotation. Aim again if the dot falls in a gap. Press X again to unlock. Cover, destruction and the tracking angle can break the lock.
- **Backspace** returns to the previous view. A lock continues while the target remains visible. Without a lock, the missile continues toward the last point or along the last direction if you aimed at the sky.
- To restore the original missile, change the value back to `"9M-195"`.

![9M-195 TV thermal view at 2× with a target locked](docs/images/missile.jpg)

## Ammunition and damage

Reactive blocks tear nearby netting as they fire. The rear rack and the 2A42 ammunition bin each have a damaged net. When a carousel explosion triggers GHPC’s turret separation, the gun, autocannon and turret net go with the turret. The side skirts keep their net.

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
- Find the eight `Penetration` entries under `[Object-195]` in `Bin/UserData/MelonPreferences.cfg`. For example, `"Penetration 9M-195 TV" = 1400` applies only to the TV variant. Edit with the game closed. The valid range in mm RHA is above 0 through 10000. The old `Object-195/penetration.ini` supplies initial values only for missing entries. HE, velocities and explosive loads stay fixed.
- Drozd-2 has ten individually expended tubes. Laser warning and the two five-round smoke salvos work independently of active protection.

## Build the DLL

Use the .NET 8 SDK and PowerShell in the repository root. Set `-Bin` to the folder containing your copy of GHPC and MelonLoader.

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

The script reads the installed assemblies and writes `Staging/Mods/Object-195.dll`. Install the matching [full package](https://github.com/kare984/GHPC-Object_195/releases/tag/v0.1.5) for the external meshes, sights and textures before replacing its DLL. The source archive contains the build inputs.

An unofficial GHPC mod by KARE. Game and third-party assets belong to their respective owners.
