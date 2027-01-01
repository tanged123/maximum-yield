# Far Horizon

The view into the distance: forests, the sea, condensation trails, lightning and lights at night. Each part has its own setting in
`BepInEx/config/tanged123.farhorizon.cfg`. They apply at once, soft contrails to new trails only.

## Far forests

The game draws trees up to about 4 km away, so from the air forests end in a circle around you. This draws them three times as far,
20 km at most. Near trees stay the game's own models. Farther ones are small pictures of those same models, which the plugin makes when a map
opens. Blasts and fire clear distant trees as they do near ones. It follows the game's own tree range setting and works on every map.

It costs about 11 MB of graphics memory for each kind of forest, plus a list of the trees. If anything goes wrong, the game draws that forest as
before and `BepInEx/LogOutput.log` says why.

This part is from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by GrabowMar, under the MIT licence in
[`forests/LICENSE`](forests/LICENSE). `forests/trees.bundle` holds its shaders, unchanged, as built by its author.

## The edge of the sea

The game's camera draws nothing beyond 80 km. From high up the sea is cut off there in a straight line, below the curved horizon that the
sky draws, and only the haze hides it. The plain game leaves about 9 % of the sea's colour at that distance. Two weather mods leave more:

- Dawn thins the haze by about 30 % from a few kilometres up. At 10 km about 19 % of the sea's colour is left, and the edge shows.
- Client Effects & Weather (`UnifiedEffects.dll`) and Dawn both thin it above 12 km, for a picture of the Earth that neither draws here. From
  60 km up about 80 % is left.

This plugin does two things about it, each with its own setting:

- **Draw the sea to the horizon.** The game's sea is a sheet that reaches 181 km to each side of the camera. The camera now sees it to 180 km,
  where Dawn's haze leaves about 2 %. Everything else still ends at 80 km, so nothing more is drawn than the rest of that sheet. If the
  game or another mod has given the camera another distance, that stays.
- **Keep the haze at great height.** Above 12 km the haze stays as it is at 12 km. From above, the ground looks paler again, as in the plain game.

If a later version of one of the mods is built differently, the plugin leaves its haze alone and says so in `BepInEx/LogOutput.log`.

## Soft contrails

The game has no condensation trails. Client Effects & Weather draws them between 5 and 12 km up, behind aircraft and
burning missiles, as ribbons that last three minutes. They
looked like hard white lines, for four reasons:

- After ten seconds a trail stopped spreading, and it kept its full opacity almost to the end. Now it spreads on to three times the mod's
  final width and thins out with age.
- Its picture had no smaller copies for the distance, so far trails had rough, bright edges. Now it has.
- A trail holds at most 1,000 points, 50 m apart. A jet above about 1,000 km/h used them up, and the rest of its way became one straight line with a
  sharp corner at each end: 19 km long at 400 m/s. Now the points of fast aircraft lie farther apart, 76 m at that speed, so they last.
- They were drawn in full in front of clouds, even from behind or inside them. Now they use the shader of the game's own smoke, which clouds cover.

There are no more points than before, so it costs nothing on the processor. The mod's own settings for trails still count. If a later
version of the mod is built differently, its trails stay as they are and `BepInEx/LogOutput.log` says so.

## Nights

Days stay as they are. Everything here comes in while the sun goes down.

- **Night glow.** At night the game makes its bloom six times as strong as by day, and lets everything that is a little bright glow: HUD
  markers, text and cockpit screens as well as flames. `Night glow` sets how much of that is left. 1 is the game's own, 0 is as by day. At the
  default of 0.4, markers and text stay crisp, and flames and lamps, which are many times brighter, keep about half of their glow.
- **Clearer storm nights.** In the heaviest storm the game's haze leaves about 5 % of a light 6 km away, and Dawn's rain haze takes most of
  that, so a burning aircraft can't be seen. At night the game's storm haze is now 40 % as thick, Dawn's rain and overcast count half, and the
  storm no longer darkens the haze. About 11 % of that light is left.

## Lightning inside the clouds

The game lights a whole storm with one lamp that hangs in the open air below the clouds and is set to 20 million. The haze around it shows as
a huge violet-white ball, while the bolt beside it is a hair-thin line that ends halfway down. With `Lightning inside the clouds` on:

- **A flash is four dimmer lights inside the clouds**, along a channel 3 to 7 km long. They flicker one after the other for about a second, so
  only parts of the clouds light up. The place, the timing and the thunder are still the game's.
- **About half of the flashes show branching bolts** that run along the underside of the clouds.
- **Dawn's storms light the clouds too.** Three of four of Dawn's strikes stay inside the clouds, and with the game's clouds they were only
  heard. Dawn's setting for hiding flashes counts here as well.
- **Strikes that come down are the bright ones.** Dawn draws the bolt; here the cloud above it and the ground around it light up in the same
  rhythm. The game's own bolt is left out when Dawn is there.

At most three flashes and two strikes are on at once, 14 lights of the 16 the game's clouds can take, and none between flashes. With the
game's simpler clouds, which can't be lit from inside, the game's flash stays.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/bands
check/run.sh <game folder>
```

`check/bands` checks how far each kind of tree reaches. `check/run.sh` runs the plugin on the real game and mod outside the game. It needs Mono.
How the forests and trails look, and what they cost, can only be seen in the game.
