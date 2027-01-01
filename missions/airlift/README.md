# Modpack Airlift

A cargo mission over the Heartland, made for the JFD-28 Courier. Two airstrips are cut off. Fly vehicles in to both,
then hold the second one against an armoured column. You can fly again after being shot down.

To install it by hand, copy the folder `Modpack Airlift` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

| Stage | Starts | Against you | Ends |
| --- | --- | --- | --- |
| South Boscali | At once | Two T/A-30 from halfway on. Two F-15EX fly with you. | A delivered vehicle secures the airfield |
| Dustbowl | Then | Two JF-17 after 2.5 minutes | A delivered vehicle secures the strip |
| The attack | Then | Three tanks and two trucks by road; after 5 minutes two A-19 and two JF-17 | Four of the five vehicles destroyed, or 20 minutes held: you win |

You lose when 50 minutes pass before both deliveries are in, or when the column takes Dustbowl.

## Loading and dropping

- Spawn at North Boscali, choose **Custom Cargo** for the cargo bay and add vehicles. Their price comes out of your
  100M.
- The game has no objective for a delivery. The mission waits for the airfield to become yours, which takes a vehicle
  that can capture, inside the airfield. An AFV6 APC does it in about 13 seconds, tanks and air defence vehicles in
  about a minute. Trailers, containers and the small Hexhound robots can't.
- Every transport loads and drops the same way. In the air, only vehicles marked `^` in the cargo list have a parachute
  and land safely. On the ground, stop, be level and unload over the ramp. Of the two strips only Dustbowl's highway and
  South Boscali's 1199 m runway are there to land on, both short for a Courier, so drop from the air.
- These have a parachute and can capture: the four AFV6 (APC, IFV, AT, AA), the LCV45, both LCV25 and the MSV MRAP. For
  holding Dustbowl, take several AFV6 AT against the tanks and AFV6 AA against the raid. Tanks, AFV8, Linebreakers and
  trucks have no parachute.
- The C-75, the MC-260 and the VL-49 can do the same job with less. So can the CAH-621 Behemoth, a helicopter that can
  also land on the strip: its hold takes an LCV25 but no AFV6.
- The Courier only works in single player. In co-op, take the others.
- What you deliver stays where it lands and fights by itself.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to wins and losses. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here as
well.

- `CAPTURE_DEFENSE` divided by the strength of what stands there gives the seconds until a strip changes hands.
- Cargo can only be loaded at an airbase with a vehicle depot, so the mission brings two for North Boscali.
