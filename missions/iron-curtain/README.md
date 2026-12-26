# Modpack Iron Curtain

A strike through layered air defences on Inverno Highlands, on a winter morning, for one player or co-op. A plant in
the mountains is making warhead material behind four radar sites. You can fly again after being shot down.

To install it by hand, copy the folder `Modpack Iron Curtain` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | What is there | Ends |
| --- | --- | --- | --- |
| Assembly | At once | Tyrzo, Karst and Murani are open | Within 5 km of the assembly point. An EA-36 jammer and an F-35A join, and the clock starts. |
| The hunt | On assembly | Four radar sites, all optional, and a guarded plant 75 km south | Plant and warhead store destroyed |
| Bombers | When Baftan and Achernar are blind | Two B-1B fly to the plant. The other sites are no longer goals. | |
| Scramble | Near Achernar | Two Su-57 from the east | |
| Way home | 10 seconds after the plant | An X-02S Strike Wyvern with a MiG-31B | Within 9 km of the border point: you win |

You lose if the plant still stands 35 minutes after assembly.

With the Cold War SAM Pack in (see `PACKS_IN` in `parts.py`), the sites are old Soviet batteries: an S-125 at Red Belt, an S-300P at Baftan
and an S-75 at Achernar, with a Shilka and an Osa among the guards. The S-125 and S-75 can't hit anything below 100 m.
With the Jp.T Ground Units Pack, one Linebreaker at Baftan also has a 35 mm gun.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well.

The air defences stand where the game's own Cold Front mission has some, because the mountains leave little level
ground. If you move one, take its height from the map.
