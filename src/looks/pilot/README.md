# First-person pilot

Client Effects & Weather shows the pilot's own body to whoever looks out of a cockpit. This part has no body of its own: it corrects where that one sits and what it
holds. Without that mod it does nothing, and the mod's settings still decide whether there is a body at all.

**What was wrong.** The body is a copy of the aircraft's own pilot in the pose of the game's jets, and its hands take hold only of the controls on the lists of the
game's `Cockpit` script. Many aircraft mods empty those lists and move their own stick, or put the eye somewhere else than above the seat. There the hands hung in
the air in front of the panel.

**What it does.**

- `Body` moves the whole body when its head is more than 6 cm away from where the game's pilots have it, below the eye.
- `Lever` finds the stick, yoke or throttle that is really drawn, by the name of the part or of its holder, within an arm's reach of the eye. The mod's own code then
  moves the arm, so the hand follows the control. Where the game's lists work, nothing changes, except that a yoke is held at its end and not in the middle.
- A hand without a control, or with one that is too far away, lies on its thigh. That is so in cockpits without a drawn stick, such as the ADA-01B's.

A new aircraft needs nothing here if its parts are called something with "stick", "yoke" or "cyclic", and "throttle" or "collective". For each aircraft the log says what the
hands hold: `First-person pilot <aircraft>: stick <part>, throttle <part>`.
