<p align="center">
  <img src="SolarExpanse.DryMassMatters.png" alt="Dry Mass Matters — retro-futurist poster" width="512">
</p>

# Dry Mass Matters

A BepInEx 5 / Harmony mod for **Solar Expanse** that puts the spacecraft's dry
mass back into the launch-vehicle payload check. Vanilla lets a 42 t Falcon
launch a spacecraft whose dry mass plus cargo exceeds 42 t, because the mission
check compares the LV's max payload against cargo only. This mod makes the
check use the same mass the fuel calculation already uses: cargo plus the
spacecraft's dry mass.

## The problem

`PMMissionParameter.CheckLV()` asks for the spacecraft mass and then discards
it:

```csharp
if (SC != null)
{
    SC.GetMass();          // result never used
}
double num = 0.0;
if (cargoAll != null)
{
    num = cargoAll.CargoCurrent;   // cargo only
    ...
}
if (lv.GetLaunchVehicleType().MaxPayloadOnThisObject(Start, FlyCompany) * lvCount >= num)
{
    return true;           // cargo fits -> passes; spacecraft mass is ignored
}
```

The LV selection tooltip has the same omission (`maxPayload - cargo`), so it
reports the full rating as free capacity even with a spacecraft selected. The
row's "Too low" label comes from `CheckMaximumPayload`, which does include the
mass, but that label never disables the row or the Next button. The AI path
also uses the correct mass check, so this was player-only.

The generic **"This Launch Vehicle cannot lift this payload"** warning also
gave no numbers, so the rejection looked arbitrary. The mod replaces it with
the actual dry mass, cargo and lift capacity.

The fuel calculation, `GetMassToCalculateFuel()`, already includes
`SC.GetMass() * SCCount`. When the mass exceeds the rated payload, the launch
fuel is extrapolated past the advertised full-load price, so the illegal launch
is also more expensive than the tooltip suggests.

## The fix

- Postfixes `PMMissionParameter.CheckLV()` so a mission passes only when
  `cargo + spacecraft.GetMass() × spacecraftCount` fits in
  `maxPayload × launchVehicleCount`.
- Corrects the free-capacity line in the LV selection tooltip by subtracting
  the spacecraft's dry mass.
- Leaves the vanilla fuel calculation untouched. Once the mass fits, the
  launch fraction is at or below 100%, so the listed launch cost is the real
  full-load cost.

A spacecraft plus cargo that exceeds the Falcon's 42 t rating now needs a
second Falcon or a heavier launch vehicle. The mission can still be flown; it
simply has to carry enough launch capacity.

## UI additions

- The spacecraft **cargo line** now has `Mass 40T` prepended to the vanilla
  cargo value, keeping the capacity icon:
  `Mass 40T  100T [icon]`.
- The spacecraft **hover card** shows **Mass** above **Cargo capacity** and
  **Propellant capacity**, matching the order in the Spacecraft Info window
  (Mass, Cargo, Propellant).
- The generic **"This Launch Vehicle cannot lift this payload"** Next-button
  tooltip is replaced, when the mass is the problem, with:
  `Dry mass 40T plus cargo 10T exceeds lift capacity of 42T`
  (whole tonnes only, since the game's smallest unit is 1 t).

## Requirements

- Solar Expanse (Steam), built and tested against 0.26.12.2.15.
- **BepInEx 5** (Windows x64 build; tested with 5.4.23.6).

The mod references the game's `Assembly-CSharp.dll` at build time. If a patch
target is missing in a future game version, the mod logs a warning and leaves
vanilla behaviour in place.

## Install

1. Close the game.
2. Copy `SolarExpanse.DryMassMatters.dll` into
   `<Solar Expanse>/BepInEx/plugins/DryMassMatters/`.
3. Start the game and check `BepInEx/LogOutput.log` for:

   ```
   [Info   :Dry Mass Matters] Dry Mass Matters 1.1.0 loaded; 7 patch(es) applied.
   ```

## Config

`BepInEx/config/jason.solarexpanse.drymassmatters.cfg`:

```ini
[General]
Enabled = true

[Display]
ShowDryMass = true
DetailedPayloadMessage = true

[Debug]
Verbose = false
```

Set `Verbose = true` to log every payload check (spacecraft mass, cargo,
capacity, required) as well as the over-mass blocks.

## Compatibility

- Works alongside **Cyclic Launch Fix**. That mod adjusts cyclical cargo rows;
  this mod only adds the missing dry-mass term to the final comparison.
- The AI already checked the full mass, so its behaviour is unchanged.

## Build

```bash
./build.sh
```

Requires the .NET SDK and a Solar Expanse install containing BepInEx 5 and
`Assembly-CSharp.dll`. Set `DOTNET=/path/to/dotnet` if the SDK is not on
`PATH`. The build copies the DLL and preview into
`<game>/BepInEx/plugins/DryMassMatters/`.

## Steam Workshop

Workshop page: <https://steamcommunity.com/sharedfiles/filedetails/?id=3851954522>

Upload from the in-game console on the title/main-menu screen:

```
SendToWorkshop jason.solarexpanse.drymassmatters "BepInEx;Fixes"
```

For later updates, pass the Workshop ID as the third argument:

```
SendToWorkshop jason.solarexpanse.drymassmatters "BepInEx;Fixes" 3851954522
```

> **The open console swallows every mouse click.** Close it with the **X in
> its upper-left corner** before clicking the uploader's OK button.

The in-game uploader only writes the version number, so the Workshop
description is maintained by hand from [`workshop_description.txt`](workshop_description.txt).

## License and credits

The plugin's own code is MIT licensed (see `LICENSE`). BepInEx and Harmony are
compile-time references and are not redistributed here; see
`THIRD_PARTY_NOTICES.md`.

Solar Expanse and all related content are © SpaceOps. This is an unofficial,
fan-made mod with no affiliation with or endorsement from SpaceOps. All rights
to the game and its assets remain with them.

Repository: <https://github.com/Grokent/solar_expanse_dry_mass_matters>
