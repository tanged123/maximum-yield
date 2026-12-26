# Modpack Sub Hunt

Three supply ships sail past Primeva's submarines to Ashwood, and you find and sink the submarines first. For one player
or co-op. The base is close enough to rearm, and you can fly again after being shot down.

It needs the Submarine Pack and [Submarine Fixes](../../src/submarine-fixes/README.md). Without that plugin the submarines
have no crew and lie on the surface, and the P-5 Mako has no sonobuoys.

To install it by hand, copy the folder `Modpack Sub Hunt` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Against you | Ends |
| --- | --- | --- | --- |
| The first one | At once | An Akula ahead of the convoy, with torpedoes only | It is sunk |
| Two at once | A minute later | A Borei with eight anti-ship missiles, and another Akula | Both are sunk |
| The Belgorod | A minute later, with two Rafale M for you | The Belgorod, a Type 056A corvette and two Su-33 | The Belgorod is sunk: you win |

You lose when two of the three supply ships are sunk.

- A submarine has no marker until it is found. Then it gets one, which stays on it.
- If one isn't found within seven minutes, headquarters gives you its position.
- A sonobuoy hears a quiet submarine from about 5 km, and a noisy one from up to 15 km. It lasts four minutes.
- One MK 54 or one heavy torpedo that explodes beside a submarine should be enough. It then floods for up to a minute.
- Torpedoes work on the corvette too, and so do anti-ship missiles.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well.

- Write every submarine's loadout out in full. The standard ones can hold nuclear missiles.
- A crew hears ships within 12 km and fires torpedoes from 9.5 km. A submarine further from the convoy's way than that
  is no threat to it.
- Keep submarines with missiles 28 km or more from Ashwood, or they fire at the base.
