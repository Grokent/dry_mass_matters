# Changelog

## 1.1.0

- Show **Mass** in the spacecraft cargo line (`Mass 40T` prepended to the
  vanilla cargo value and its capacity icon) and in the hover card above cargo
  and propellant capacity, matching the order in the Spacecraft Info window.
- Replace the generic "This Launch Vehicle cannot lift this payload" tooltip
  with `Dry mass XT plus cargo YT exceeds lift capacity of ZT`, rounded to
  whole tonnes to match the game's 1 t unit.
- Add `[Display] ShowDryMass` and `[Display] DetailedPayloadMessage` toggles.
- Log every payload check with `Verbose = true` (spacecraft mass, cargo,
  capacity and required total).

## 1.0.0

- Include the spacecraft's dry mass (times the spacecraft count) in the launch
  vehicle payload check, so a Falcon can no longer lift more than its rating.
- Subtract the spacecraft dry mass from the free-capacity value shown in the
  launch vehicle selection tooltip.
- Log the required mass, cargo, spacecraft mass and LV capacity when a launch
  is blocked (with `Verbose = true`).
