# Smooth Frames

A plugin (`BepInEx/plugins/SmoothFrames/SmoothFrames.dll`) for frame rate.

**Fixes.** Drawing steps written for Unity's old renderer no longer run, but each wrote the same warning to the log in
every frame. In one flight Unified Better Night's street light haze did so 21,161 times. The warning is skipped; the
picture is the same, because the step already drew nothing.

**Scene searches.** Unity's `FindObjectsOfType` walks every object in memory, about 11 ms with this many mods. The J-20
did that four times a second, the PB-22 and both MiG-29s every two seconds, each time a visible hitch; the submarine pack does it every
second and a half. Each kind of Undertow ship fitting looked for the hangar menu twice a second, 16 ms each time, as long as the menu wasn't
there, which is always in flight. In those methods the call now answers from a list of the aircraft, ships, airbases, downwash effects,
flight HUDs, hangar menus, dismounted pilots and Centurions that exist (`SceneSearch.cs`; add a mod's method to `Searchers` to cover it). Twice after each scene load
the answer is compared with Unity's own; if they ever differ, that kind goes back to Unity's search and the log says so.

**Under water.** While a camera is under water, Undertow looks for all smoke, trails, lines, lights and lens flares, to hide
those above the surface: five searches at once, about 18 ms together, up to seven times a second. It now does one of them at
a time and remembers the others, so something new above the water is hidden up to a second later (`UnderwaterScans.cs`).

**New Bastions.** For each new BG-280 Bastion, in the menu, at the loadout check and when one spawns, the Courier mod goes
through every point of its bay doors at 101 positions. Now each door is measured once and its box shifted (`BayDoorBoxes`).

**Undertow's ships.** For each Fathom frigate and Dynamo-S destroyer that is put to sea, Undertow cuts the hull into the sections it can
break into. Putting one to sea stopped the game for 0.5 to 0.9 seconds in an RTS match; how much of that was the cutting isn't measured yet. All ships of a class get the same sections, so
they are now cut once, by Undertow's own code, on a hidden hull while the first mission loads, and shared (`ShipSections.cs`,
setting `Cut Ships Once`). A hull that isn't the one that was cut is still cut by Undertow.

**The F-4E on the ground.** The mod works out every point of its three landing gear models again when a strut has moved
by a hundredth of a millimetre, so in every frame while the plane rolls. One F-4E took about 2 ms a frame there. The
models are now redone when a strut has moved about one pixel on the screen; the wheels still move in every frame
(`PhantomGear.cs`). Its 74 pieces of skin asked in every frame whether the part under them had come off; the ones in place
now take turns, each in every third frame (`PhantomDamage.cs`).

**The F-4E in the hangar.** Picking it stopped the game for 3 seconds the first time and 0.4 seconds each time after that,
against 0.03 to 0.1 for most planes. It looks for hundreds of words in the names and descriptions of weapons to decide what
it can carry: in all 2,400 of all mods the first time, in its own 570 every time. Each weapon's texts are now put in upper
case once, which makes the search about nine times as fast (measured outside the game) and changes none of its answers
(`PhantomWords.cs`).

**The sharper Brawler, Vagrant and Chicane.** When one first appears, its mod makes an empty texture of up to 8192 x 8192 for its
paint, which Unity fills while the game waits, and then reads the paint over it in the background. The filling is left
out (`SharpPaints.cs`). Those frames took 82 to 150 ms in an RTS match; how much of that was the filling isn't measured yet.

**The first plane of a type.** The game turns a mod's methods into machine code when they first run. For the Super
Buccaneer's largest class that alone took 68 ms and for the F-4E's flight code 63 ms (measured outside the game), in the
frame in which the plane launches. The code of all mods' components, and all of NO Aces High and Ace Tiers, is now prepared before: 3 ms in each
frame of the main menu, also with NOWT's battle behind it, and 25 ms on loading screens, never in flight. The log says how much there was (`EarlyCompile.cs`, setting
`Compile Mods Early`). Classes that set themselves up with code of their own are left for their first use.

**Searches through all enemies.** Every two seconds each turret without a radar goes through all contacts of its side for those
in its firing cones. For each contact the game asks Unity where the unit is, and turns two vectors for each cone. The first search
of a frame still asks for the positions, with the game's own method, and the others of that side use them again. A cone is tested with
one multiplication. The answers are the game's: its own search still runs as well for the first 40 searches and for one in 256 after
that, and after three differences in a row it is used for good. One in 256 is left to the game alone, to time it, and every ten minutes
or so the log says how long both ways take (`ContactSearch.cs`, `ConeTest.cs`, setting `Shared Contact Searches`). Looking up the
positions of all contacts for the searches for the nearest enemy and for everything in range as well, as 1.35.2 did, cost more than it saved.

**Work of mods that can't be seen.** In the same match: each of about 250 infantry squads inside vehicles switched its bodies
off again in every physics step, now in every fifth; the BT-01 worked out its rotor's blur also when no camera saw it, now
only when one does, and in every sixth frame beyond 1.5 km; Overwatch looked at every unit twice a second, and while the
player has no aircraft it now does so once a second, so a radio call can come half a second later (`ModRests.cs`, setting
`Less Unseen Mod Work`).

**Reflections.** Once a second the game redraws the sky picture that shiny surfaces reflect, and each redraw makes a
frame about 4 frames later and another about 40 frames later wait 20 to 40 ms. Measured by leaving it out in every second
stretch of ten seconds: 477 slow frames in 300 s with the redraw, 219 in 300 s without. Now it is redrawn when the sun,
the weather or the camera's height near the clouds has changed, and otherwise every ten seconds. The sun's brightness doesn't count: the weather mod dims it under every cloud,
which caused up to 56 redraws a minute (`Reflections.cs`, setting
`Redraw Only When The Sky Changes`).

**Moving the world.** When the camera is 1,024 m from the centre of the scene, the game moves everything back under it,
about 17 ms each time and every 4 to 8 seconds in a fast jet. It now waits for 2,048 m, so this happens half as often
(`WorldShift.cs`, setting `Move The World Half As Often`).

**Errors about far away parts.** In simplified flight, which the game uses for distant aircraft, it writes an error for
every part whose lift acts too far from the aircraft's middle, at every physics step. The J-36 wrote 193,000 of them (50 MB)
in one flight. The lift is applied either way, so only the first ten are written now (`PartWarnings.cs`).

**Switched-off sounds.** The game starts the sound of an open airbrake again in every frame in which it isn't playing. On a
plane whose mod has switched that sound off, as the F-4E's seems to, that wrote 71,938 lines to the log in one match. Such
a sound is now left alone (`SilentSounds.cs`), and so is the rolling sound of a wheel (118,362 lines in another match).

**Planes without lift.** When a plane changes to simplified flight, its parts give up their physics bodies at the end of
the frame. A part that broke off in that same frame ended up without one, and the game's sum of the air forces then stopped
at it in every physics step: in one long match no plane had any lift for about 7 seconds, and again for about 10. Such a
part now keeps the old body until the frame ends and then gets a new one (`PartBodies.cs`).

**Slow stretches.** When ten seconds of a mission take more than 16 ms a frame, the log says what the time went into: the
simulation, the drawing thread, the graphics card or waiting for it, with the number of triangles, units and, on New Maps' maps, pieces of ground. A
slow stretch that lasts gets a line every 30 seconds, and the first quick one after it gets one to compare with. A pause gets
one line only. This is always on: it reads the clock a few times a frame and six of Unity's own counters (`SlowWatch.cs`, `SlowSpell.cs`).

**Picture test.** With `Picture Test` on, the next pause in which the graphics card needs 12 ms or more leaves out one part of
the picture after the other for a few frames each, such as the sun's shadows, New Maps' ground, each added drawing step and each layer. The log then says what each part
costs, the dearest first. The picture flickers for about ten seconds, and everything comes back at once when the pause ends. It is off
by default and turns itself off when it is through (`PictureTest.cs`, `PictureCost.cs`).

**Lost sound.** When the sound can't be mixed in time, it crackles or stutters. The log now says when that happened, how
much was lost and the frame rate at that time (`SoundWatch.cs`). A standstill of a tenth of a second or more is written at
once, with the memory Windows had to fetch back from the disk meanwhile and the sounds that had just begun (`SoundStall.cs`,
`DiskReads.cs`): a recording that lies on the disk because memory is short would make the sound wait. Below 40 frames a second it also
counts, twice a minute, how many sounds play and how many Unity silences because too many play at once (`SoundVoices.cs`),
and how often the mix is too loud and gets cut off, and it names the code behind Unity's complaints about sounds. Time in the pause menu and on loading screens doesn't count. It only measures; it changes nothing.

**Missiles that borrow their flames.** The Eroge weapon pack's PL-10, PL-15, PL-16 and PL-17 take their flames and sounds from
one of the game's missiles, and went through all objects in memory up to three times per launch to find it. The answer is
always the same, so it is now kept (`MissileDonors.cs`).

**Quiet while loading.** Loading a mission stops the game for up to about a second at a time, and the sound system then
repeats its last moment, like in a crash. All sound is off while the loading screen shows and fades back in once the game
runs evenly (`LoadingSound.cs`, setting `Quiet While Loading`). The log says how long the game and the sound stood still.
In the first two loads measured the sound system itself never stood still, so what makes the music stutter isn't known yet.

**Lighter models.** A model with far more triangles than can be seen costs frame rate every time it is drawn, shadows
included. `models/simplify.py` makes a lighter version offline, and the plugin puts it in place of the original once the
packs are loaded. So far there is one: Multi-Missile's CUDA has 202,022 triangles and no simpler version for a distance;
the lighter one has 43,975, and no surface moves by more than about 1 mm. The model files aren't in this repository, as
they are made from the mod's own.

**Whose part is it.** The KR-67 and FS-20 families mark the parts of their own planes with a component, and ask every part
of every plane for it in each physics step. With 60 planes that is 1,800 parts, 60 times a second, five times over. Each
plane is now asked once, and again after 10 seconds, in case a mod adds the mark late (`PartMarkers.cs`).

**Helicopter rotors.** The game works out each blade in 12 pieces per physics step, and for each piece it turns three
objects and asks Unity where they are. `RotorMath.cs` does the same sums with plain numbers as seen from the hub. The
game's own loop still runs for a new rotor's first 60 steps and for one step in 64 after that, and `Rotors.cs` compares
the two: a rotor for which they differ three times in a row keeps the game's loop, and the log says so. The
game's torque is itself rough far from the map's origin, where positions are only good to millimetres and the blades
pull with tons: the comparison allows for that, and the shorter sums don't have the error. Another mod may change the same method, but not the
loop itself: the log then names it, and the game's loop stays. A mod that changes the blades of its own aircraft only,
like the CAH-621 Behemoth's, is listed in `Rotors.cs`: that aircraft keeps the game's loop, and all others get the
shorter sums. `check/rotor` compares them outside the
game: `dotnet run -c Release --project src/smooth-frames/check/rotor`. Setting: `Shorter Rotor Sums`.

**Flight sums.** In every physics step the game hands each part of each plane to its flight sums and takes a force back. About
twenty changes by plane mods run for each of those parts too, although each only concerns the mod's own plane. Planes that
none of these mods own now take a short way (`FlightSums.cs`): the game's own code without the changes, and in simplified
flight, where all parts push the same body, one push per plane with the sum of the forces (`ForceSum.cs`). A plane belongs
to such a mod if its key is in the list there, or if it carries one of the mod's components. Each change was read before it
went on the list. If a mod makes one that isn't there, all planes keep the long way and the log names it: read it, then add it
to `KnownChanges.cs`. `dotnet run --project src/smooth-frames/check/plugins -- <folder of plugins>` finds such changes before an
install.
A plane's first 60 steps on the short way, and one in 64 after that, are worked out both ways; a plane for which they differ
keeps the long way, and the log says so. `check/rotor` also compares the sums of forces. Setting: `Shorter Flight Sums`.

**Measuring.** Set `Measure Next Flight` to true in `BepInEx/config/tanged123.smoothframes.cfg`, start the game and fly.
About a minute after the menu appears, every method that mods and the game run each frame gets a timer: Unity messages
such as `Update`, coroutines, drawing steps, and the mods' changes to the game's methods. That takes about a minute and a half, in which the menu runs at about half its frame rate. `BepInEx/frame-cost.log` then
gets a table once a minute of flight, and lines for each much slower frame with what took longest in it. The steps Unity
itself runs, such as physics, drawing and waiting, are timed too, and a slow frame's line has the time of the graphics card and
of the drawing thread. Each camera has a line too (`Cameras.cs`), as every extra view draws the scene again. Unity draws all menus with the last one, so `Menus.cs` compares its time with the map or the RTS view open and closed, and lists how much each canvas gives it to draw. NOWT's battle behind the main menu gets its own reports, every 15 seconds, and doesn't count towards the ten minutes. After ten
minutes of flight the setting turns itself off; the timers go away with the next start.

Many slow frames show no script at fault: the game only waits. `Suspects.cs` compares what ran just before those frames
(methods, cameras, memory given to the graphics card) with what runs before any frame, and lists the likeliest causes. `Contacts.cs` counts which objects touch in the physics steps. `Creations.cs` adds who made meshes, buffers and
render textures, and which objects and effects started, and each slow frame's lines show how the graphics memory changed in the frames up to it.

Each minute's table also lists what is drawn at that moment: the units and the models with the most triangles
(`Content.cs`). `BepInEx/content-sizes.log` lists every texture and model above half a megabyte with the first object
that wears it, once, when measuring begins.

Each method is charged only with its own time. Very short methods look a little slower than they are, because of the
timer. Of a method that runs more than 500 times a frame only every sixteenth call is timed and counts for all: in a big
battle the clock itself would otherwise take most of the frame. Unity's own steps include the scripts that run in them.

**Memory pointer errors.** Unity sometimes writes many "Invalid memory pointer" errors while the view is in a cockpit
(`PointerErrors.cs`). The plugin doesn't stop them; it logs which lines, trails and particles were drawn when they began.

`check/` tests the timer outside the game: `dotnet run --project src/smooth-frames/check`.
