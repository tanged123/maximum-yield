# Looks

New shapes and paint for the modpack's aircraft, weapons, ships and vehicles, in one plugin. The mods' own files stay as their authors made them.

Each folder has a README with what the look shows and why, and scripts in `model/` that make its data files. Up to Looks 1.3.0 these were eleven plugins, each with
its own way of waiting for the mods, loading pictures and coping with a changed mod.

| Folder | What changes | Data folder |
| --- | --- | --- |
| [`b52j`](b52j/README.md) | B-52J: paint, shapes, weapons that fly nose first | `b52j` |
| [`bombers`](bombers/README.md) | MRB-100 Centurion and SB-150 Praetor: paint and fittings. PB-22 Trident: paint | `centurion`, `praetor`, `trident` |
| [`jets`](jets/README.md) | B-1B Lancer: paint, shapes and cockpit. ADA-01B Adler: paint and shapes. XFA-27 Scarface: paint | `b1b`, `adler`, `scarface` |
| [`kr44`](kr44/README.md) | KR-44 Revenant: paint and shapes | `kr44` |
| [`j36`](j36/README.md) | J-36 Yulong: paint | `j36` |
| [`fq20an`](fq20an/README.md) | FQ-20AN: a smooth closed nose instead of a canopy, in the colours of every livery | `fq20an` |
| [`f4e`](f4e/README.md) | F-4E Phantom II: soft waves in the hot air behind its engines | none |
| [`poeing`](poeing/README.md) | E-9, P-5 and YAL-1: models and paint, and an E-9 without its radome | `poeing` |
| [`p220`](p220/README.md) | P220 Primrose: paint, engines, landing gear and wheels | `p220` |
| [`su25`](su25/README.md) | Su-25 Frogfoot: skin, shapes, landing gear and cockpit, and it breaks apart where it is hit | `su25` |
| [`variants`](variants/README.md) | The P-220M, MiG-29K, F-4J, Su-57M, B-1R, Su-34MP, AC-48, F-35B and J-20S of Plane Variants: paint, new nozzles and fittings, the F-4J's nose and the J-20S's canopy | `p220m`, `mig29k`, `f4j`, `su57m`, `b1r`, `su34mp`, `ac48`, `f35b`, `j20s` |
| [`varun`](varun/README.md) | HF-30 Varun: paint, nose, landing gear and small fittings | `varun` |
| [`eroge-weapons`](eroge-weapons/README.md) | Fifteen weapons of Eroge Weapon Pack: models and paint | `eroge-weapons` |
| [`models`](models/README.md) | Guns, weapons and vehicles of nine mods: models and paint | `models` |
| [`undertow`](undertow/README.md) | Undertow's weapons, SH-52, MR-7 and four submarines, and its cockpits without a stall | `undertow` |
| [`pilot`](pilot/README.md) | The first-person body of Client Effects & Weather: below the eye, hands on the controls | none |

The data files belong in `data/` beside `Looks.dll`. Most hold other authors' work in part, so they are not in this repository.

## How it works

Every look is a class that derives from `Look` and says what it needs and what it changes. All the rest is in `core/` and the same for all of them.

**When.** `Starter` calls a look at three moments:

1. `Start`, while the game starts: patch the mod, begin to read files in the background.
2. `ModsPainted`, when Blueprinter has given the mods the game's own materials. Before that, a copy of a mod's material has no shader.
3. `Steps`, while the first mission after that loads: whatever would hold up the game later, in small pieces. The battle behind the main menu counts as a mission
   and often loads before Blueprinter is done, so the plugin doesn't wait for just any mission.

**When something is wrong.** A look costs itself at most, never the game's start or another look:

- Without its mod, or with all of its switches off, a look isn't started.
- If a file is missing or `Start` fails, its patches are taken back and the mod's own look stays. The log names the look and the reason.
- What the game calls later runs in a `Part`, which stops for good after its first problem. The rest of the look goes on.
- An error at one of Blueprinter's stages would stop the loading of all mods, so none gets out.
- Beside one of the eleven earlier plugins, if somebody still has it, the looks that it already does aren't started.

**Pictures.** `Pictures` unpacks a big picture in the background when an aircraft first wears it, and hands it to the graphics card in a frame of its own
(`../shared/PackedPicture.cs`). The mod's picture shows until then. Whoever wants pictures names itself, and only its last wish counts: an aircraft that
changes its livery twice doesn't end up in the first one.

**After the encyclopedia.** A player who pages through it sees dozens of liveries, 22 MB each. When they leave, `Pictures.LetGo` forgets those that only
it has shown, and `LiveryPaint.LetGo` gives the mods' assets their own picture back. The game then frees them by itself. What missions have shown stays.

**Memory.** The game never gives back what its runtime once needed for ordinary arrays. So unpacked files are kept outside of that (`../shared/NativeBytes.cs`), and
the pictures in them are handed to the graphics card without another copy. Models, weapons and the KR-44 used to hold 400 MB of arrays from the start until their
mods were loaded.

**Settings.** One switch for each aircraft, and for each mod whose weapons or vehicles change, in `tanged123.looks.cfg`. At the first start, what was switched off
in one of the eleven earlier plugins stays off. Where one switch stands for several earlier ones, one of them off is enough. Their settings files are only read, so going back to them loses nothing.

## Adding a look

1. A class in a folder of its own that derives from `Look`. For an aircraft with the game's kind of liveries, `LiveryPaint` does the paint.
2. A line in `Plugin.All()`, and a `BepInDependency` for its mod.
3. A scene in `check/Acts.cs` that shows it the way the game would.

Find the mod's parts with `Find`, which names what is missing. Check that a mesh is the one yours was made for before you change it. Don't use `PatchAll`: Harmony
calls helpers in a patched class that happen to be called `Prepare` or `Cleanup`.

## Build and make the data files

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

The scripts take a mod's own file and write into the data folder. Their commands are in the READMEs of the folders. Some looks share tools: `poeing/model` paints the
B-52J too, `jets/model` the PB-22 and the J-36, and `eroge-weapons/model` has the brushes for `models`.

## Checks

```
check/run.sh <game folder> <folder with the mods' DLLs> <data folder> [<folder with other plugins>]
```

It needs mono with `mcs`, and runs outside the game: the plugins, Harmony, Blueprinter's stages and the mods' code are the real ones, and `Engine.cs` stands in for
Unity. It takes about a minute.

- `Core.cs` tries the rules above with looks that go wrong on purpose, and the hooks into the four superplanes, which don't come through Blueprinter. For those the mods
  folder needs `ADA01B.Adler.dll`, `ADFX02.dll`, `CFA44.Nosferatu.dll` and `X02S.StrikeWyvern.dll` too.
- `Acts.cs` has a scene for each aircraft, weapon and ship, and writes down every mesh, picture and material afterwards. Each is played without looks, with ours, and
  with damaged files.
- With another folder of plugins, it plays the scenes with those too and compares. That way a new version can be compared with the last one.

What it can't show is how things look. Unity's own drawing, and how long a frame takes, are only there in the game.
