# Modpack Superweapon

A railgun on Ashwood island closes the strait, and you have thirty minutes to silence it, in a storm. For one player
or co-op. You can fly again after being shot down.

To install it by hand, copy the folder `Modpack Superweapon` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Against you | Ends |
| --- | --- | --- | --- |
| Entry point | At once | Nobody | Within 6 km of the entry point. Two Rafale M join you, and the clock starts. |
| The battery | Then | A cruiser, a destroyer and a frigate in the strait, air defences on the island | Railgun and heavy gun destroyed |
| The aces | 22 seconds later | An ADF-01 Falken with two XFA-27 | All three down, or after 10 minutes: you win |

You lose if the battery still stands 30 minutes after the entry point. The ships are optional.

With Gunmageddon in (see `PACKS_IN` in `parts.py`), the railgun is Stonehenge, and its fire-control bunker must go too. It
fires nuclear airbursts at players, starting 20 seconds after the entry point. The plugin
[Stonehenge Duel](../../src/stonehenge-duel/README.md) makes that survivable: it can't see you below 600 m, warns you twice
over the radio, needs about 50 seconds between shots, and leaves the area around your bases alone. Without the plugin it
fires much faster and at everybody, so don't play this mission without it.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well.
