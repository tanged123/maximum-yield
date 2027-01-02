# Wing Vapour

Every aircraft, the game's and the mods', gets the same vapour: thin streaks that rush back over the wings in hard turns, and one matching
shock cone near Mach 1. A new aircraft mod gets both without any work.

## When it shows

| | Needs |
| --- | --- |
| Wings | G. A fighter of 15 t starts at about 3 G in soaked air and 6.5 G in dry air, and has the thickest vapour 3 G later. Heavy aircraft start earlier. Close to Mach 1 it starts earlier too |
| Wings, slow | A steep angle (from 14°) above about 220 km/h gives thinner vapour, in damp air |
| Shock cone | Mach 0.94 to 1.05, strongest in the middle |

Damp air comes from the weather: clouds or rain of the mission, or the humidity of Dawn Visual Pack if it is there. It is dampest at the
height of the clouds, and there is hardly any vapour high up. The sums are in [`Rules.cs`](Rules.cs), the look is in [`Flow.cs`](Flow.cs).

## How it fits each aircraft

The first time a type flies fast, the plugin reads the shape that is drawn on the screen and finds the wings in it: where they begin and end
on each side, and how high their upper side is. That runs beside the game and once per type. The streaks start along the front of the wings,
and their length, width and number follow the wings' size. An aircraft whose wings aren't found keeps the vapour it has.

It doesn't use the collision shape, because some mods keep the one of the aircraft they were made from.

## What it replaces

- The game's own wing vapour and shock cone
- Dawn Visual Pack's shock cone
- The wing vapour of the J-20A, JF-17, J-16, J-36, KR-67, FS-42 and FS-20
- Vapour of other mods, when the name of their script says so (`Vapor`, `Airflow` or `Condensation`)

Wingtip trails, contrails and exhaust stay as they are.

## Cost

Only the ten nearest aircraft have vapour, out to 2 to 4 km depending on their size. Farther away they get fewer and wider streaks. All
streaks together are one particle system with at most 1,200 particles. The cost in the game hasn't been measured yet.

## Setting

`BepInEx/config/tanged123.wingvapour.cfg` has `Enabled`. Off: each aircraft keeps what the game or its mod gives it.

## Log

- Good: `On: one vapour for the wings of all aircraft`, `Replaced: ...` for each mod, and `<aircraft>: N m wide, wings N m deep` the first
  time a type flies fast.
- Bad: `Left as it is, drawn beside ours: ...`, `no wings found, it keeps what it has`, `Off until the next start: ...`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
```

`check/rules` runs the sums and the search for wings on made-up aircraft. `check/run.sh <game folder>` checks the plugin against the real code
of the mods it replaces, outside the game; it needs `mono`, `mcs` and `dotnet`. Neither shows how the vapour looks.
