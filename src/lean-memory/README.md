# Lean Memory

With the whole pack the game held 25 GB once loaded, about half of it textures. This plugin
(`BepInEx/plugins/LeanMemory/LeanMemory.dll`) brings that to 17 GB (measured on the pack's main PC, December 25)
without removing anything. Each part has a switch in `BepInEx/config/tanged123.leanmemory.cfg`.

| Setting | What it does | Less memory (estimate) |
| --- | --- | --- |
| Compress Large Pictures | Mods that carry paint as PNG or JPEG get it unpacked by the game, up to 341 MB a picture (Poeing Pack, Macmillan), and others put their paint together from the game's own. Pictures of 512 x 512 and up are kept as BC7, a quarter the size, unless one would lose too much (under 33 dB, or 40 dB below 1024 x 1024). Pictures that scripts still read are left alone. | 2.5 GB, and up to 0.8 GB more since 1.4.0 |
| Shrink J-20 Textures | The J-20's damage textures are saved uncompressed and with a second copy for scripts that nothing reads. | 1.2 GB |
| Stream Pack Textures | Unity can load a texture only as sharp as the cameras can show it, but only if its author ticked a box, and hardly any mod does. This ticks it for every Blueprinter pack, new ones included. | 4 GB, measured |
| Lighter F-4E | The F-4E Phantom II unpacks its text models, pictures and voice clips from its DLL on every start. See below. | about 1 GB |
| Keep Su-34 Pictures | The Su-34 unpacks and compresses its paint on every start, and each further paint scheme in flight. See below. | none; it saves time |
| Smaller HD Relief Maps | The four HD aircraft of Cosmetic Enhancement load a relief map of 8192 x 8192 each. This loads them at half that width and height. See below. | 0.25 GB, calculated, mostly graphics memory |
| Smaller Ship Relief | The arsenal ship and the missile boat of Baanish Industries carry relief maps of up to 8192 x 6144. This loads their relief and gloss at half that width and height. See below. | 80 MB, calculated, mostly graphics memory |
| Free Viewed Liveries | The Macmillan jets keep every paint scheme they have ever shown. When the player leaves the encyclopedia, the ones that only it has shown are freed. See below. | about 0.6 GB after looking through them all, estimated from a log |

The first start compresses the pictures and keeps them in `BepInEx/cache/LeanMemory`, so it takes longer. Later
starts read those files. The folder can be deleted at any time; a changed picture gets a new file by itself.

One more part, which stores the Submarine Pack's large models in less memory, follows that mod's own code closely, so it is not in this
repository. C# files in `data/`, or in the folder that `-p:DataDir=<folder>/` names, are built into the plugin. `Plugin.InstallMore` is where
they start.

## Pack textures

Before Blueprinter loads its packs, `PackTextures` marks their textures in Blueprinter's cache
(`BepInEx/Blueprinter_Cache`, files that Blueprinter makes itself; the mods' own files are not touched). It changes
one byte per texture, and only for textures of 512 x 512 and up that ordinary models wear and nothing else shows.
The game's paint schemes count as worn. Particles, icons, decals and menus keep theirs at full size, as do
textures that scripts may read. It took 5.5 seconds for all 31 packs; later only new or changed ones are looked at.

Since 1.10.0 it also marks songs of a minute and more that a pack would unpack into memory whole, so that they stay
compressed and are unpacked while they play: a sixth of the memory, with the same sound. Six takeoff songs held 137 MB.

In the game, a texture loads at a quarter of its width and height and gets sharper when a camera comes close.
Unseen ones are dropped to that size again when the room for them is full. The room follows what is in view: Unity's own
figure for that plus 384 MB, at least 1024 MB and at most `Streaming Room MB` (2048). Before 1.5.0 it was always 2048, which
half an hour of looking at different aircraft filled.
Too small a value would make textures blurry. Without this plugin the marks do nothing.

`check/packs.sh` marks copies of real packs outside the game and checks that nothing else in them changed.

## Pictures

`check/pictures.sh` compresses real pictures with `Bc7Encoder` outside the game, unpacks them with another decoder and
prints how close they are. The Poeing Pack's come out at 45 to 51 dB, where 40 is hard to tell from the original.

Since 1.7.0 six large textures of the AFV8 pack (GLCM-75, cargo retro kit) are covered too, which were held twice although
nothing reads the second copy (`SecondCopies.cs` lists them by name).

Since 1.6.0 that includes pictures of 512 x 512 up to 1024 x 1024, many of them gauges and outlines, and pictures whose sides
are not a multiple of 4, which are stretched by up to 3 pixels first (`Stretch.cs`). Of 73 of those from 14 mods, 68 come out
at 40 dB or more; the others are refused and stay as they are.

Of 91 pictures from eleven mods, nearly all paint and metal maps come out at 44 dB and more, the lowest at 36.6.
Normal maps come out at 34 to 52. The lowest are the damage maps, where the edges of bullet holes look slightly
rougher up close. One picture (21 dB) is refused and stays as it is.

Since 1.14.1 opaque black stays black. Before, it came out as 1 of 255, which nobody sees in paint. But a mask for glowing lights is
black nearly everywhere, and a mod multiplies it by the strength of its lamps: the whole hull of the flying carrier Aigaion glowed green.
Files that an older version kept are mended when they are next read, so the first start with 1.14.1 writes some of them again. Going back
to an older version compresses the pictures anew.

Since 1.13.0 a picture that is seen for the first time ever during a mission, such as another paint scheme, no longer stops the
game while it is compressed (`InFlight.cs`). It is shown unpacked, compressed beside the game on two processors, and swapped.
The F-16XL also no longer reads its relief and damage pictures again for each paint scheme (`SharedPaint.cs`): its first Strike
Viper of a match in a new one stood still for 0.35 seconds.

Halving the largest paints was tried and left out: the Poeing Pack's 8192 and 6144 pictures hold the cockpit's gauges
too, and their small labels became hard to read.

## The F-4E Phantom II

Version 1.4.8 of that mod took 12 seconds of every start and 2.2 GB. `Phantom.cs` changes these things in memory, not in its files:

- **Pictures:** 27 of them (2048 x 2048) were held unpacked and twice. They now go through the same cache as other mods' pictures. The
  three that its cockpit builder reads, and the two it paints a radar antenna into, are compressed after that. Its icons and damage
  display stay as they are, because they are cut into sprites. All but one come out at 33 dB or more; that one (the cockpit tub's
  normal map, 32.2 dB) stays unpacked, but is held once.
- **Models:** 26 MB of text is read line by line. The first start keeps the finished models in `BepInEx/cache/LeanMemory/f4e-<version>`,
  number for number, and later starts read those. A model file that lies beside the mod's DLL is still preferred.
- **Drawn pictures:** sixteen textures of the cockpit's lamps, arch and radar warner and of three weapons are drawn pixel by pixel, the
  same ones on every start: 2.3 seconds, and 250 MB of numbers on the way. Most were then held unpacked and twice. `DrawnOnce.cs`
  keeps them compressed after the first start. They come out at 39 to 54 dB, the radar warner's grainy relief at 32.6.
- **Voice:** its 447 voice clips are only loaded while `EnableWsoVoice` in the mod's own settings is on.

## The Su-34

Version 2.0.0 of that mod carries its pictures as JPEG and PNG. The game unpacks and compresses them on every start, and each
paint scheme of 4096 x 4096 again the first time a Su-34 flies in it: 475 ms in which nothing moves, measured in an RTS match.
`FinishedPictures.cs` keeps the finished pictures in `BepInEx/cache/LeanMemory/su34-<version>`, byte for byte what the mod
makes, and reads those from the second time on (11 MB for a paint scheme). They look and weigh the same as before.

## The HD aircraft's relief maps

VortexHD, ChicaneHD, BrawlerHD and VagrantHD skip the largest level of their 8192 pictures on graphics cards with under 6 GB.
`ReliefMaps.cs` makes them do that for relief maps on every card: 21 MB instead of 85 each. Paint and metal maps are loaded as
before. Drawn outside the game as if from one to two metres away, the Brawler's nose and hull hardly differ: 99% of the pixels
by less than 7 of 255 steps. Rivets and panel lines stay. The setting undoes it at the next start.

## Baanish Industries' ships

The arsenal ship and the missile boat carry finished DXT pictures with all their smaller levels. `ShipPaint.cs` starts reading
their relief and gloss at the second level, and leaves the paint as it is: 72 MB instead of 152. It also reads all of them in
small pieces, where the mod unpacks each into one array of up to 64 MB; the runtime keeps the space of such arrays until the game
closes. If a file ever looks different, the log says so and the mod loads it its own way.

## Liveries seen in the encyclopedia

Paging through the encyclopedia for 13 minutes added 3 GB that never came back. `ViewedLiveries.cs` notes which paint schemes eleven
Macmillan jets hold when the encyclopedia opens, and takes the newer ones out of the mods' lists when the player leaves it. It destroys nothing
itself: the game frees what nothing refers to any more as the last step of loading a scene, so paint that something still wears stays.
Within the encyclopedia nothing is freed, so paging back stays as quick as before. Schemes that missions have shown stay too. One that was
freed loads again as on its first view. The MiG-31B, Su-33 and Adler shrink unused schemes themselves, and the Nosferatu and the Strike Wyvern
keep more copies than this could follow, so those five are left alone.

The FS-20 Vortex Family paints over three small spots of every livery, and copied the whole picture into three arrays for it: 805 MB for the one
of 8192 x 8192, which the runtime keeps until the game closes. `VortexPaint.cs` does the same sums on the picture itself. The result is the
same byte for byte. It has no switch; if the mod changes, the log says so and the mod does it its own way.

`check/liveries.sh` tries both on the mods' real code outside the game. `src/looks` does the same with its own pictures.
