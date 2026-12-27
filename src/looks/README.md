# Looks

New shapes and paint for the modpack's aircraft, weapons, ships and vehicles, in one plugin. The mods' own files stay as their authors made them.

It takes the place of eleven plugins that each had their own way of waiting for the mods, loading pictures and coping with a changed mod: B-52, Bomber, Eroge
Weapon, J-36, KR-44, Macmillan, Model and Poeing Looks, Undertow Models, P220 Fixes and Su-25 Fixes. **It isn't in the pack yet.** Until it is, those eleven stay in this repository, and
what each look shows and why is in their READMEs. What this plugin leaves behind in the game is the same, mesh by mesh and picture by picture (see [Checks](#checks)).

| Folder | What changes | Data folder |
| --- | --- | --- |
| `b52j` | B-52J: paint, shapes, weapons that fly nose first | `b52j` |
| `bombers` | MRB-100 Centurion and SB-150 Praetor: paint and fittings. PB-22 Trident: paint | `centurion`, `praetor`, `trident` |
| `jets` | B-1B Lancer and ADA-01B Adler: paint and shapes. XFA-27 Scarface: paint | `b1b`, `adler`, `scarface` |
| `kr44` | KR-44 Revenant: paint and shapes | `kr44` |
| `j36` | J-36 Yulong: paint | `j36` |
| `poeing` | E-9, P-5 and YAL-1: models and paint, and an E-9 without its radome | `poeing` |
| `p220` | P220 Primrose: paint, engines, landing gear and wheels | `p220` |
| `su25` | Su-25 Frogfoot: skin, shapes and landing gear, and it breaks apart where it is hit | `su25` |
| `eroge-weapons` | Fifteen weapons of Eroge Weapon Pack: models and paint | `eroge-weapons` |
| `models` | Guns, weapons and vehicles of six mods, and three weapons of the superplanes: models and paint | `models` |
| `undertow` | Undertow's weapons, SH-52, MR-7 and four submarines, and its cockpits without a stall | `undertow` |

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
- Beside one of the eleven earlier plugins, the looks that it already does aren't started.

**Pictures.** `Pictures` unpacks a big picture in the background when an aircraft first wears it, and hands it to the graphics card in a frame of its own
(`../shared/PackedPicture.cs`). The mod's picture shows until then. Whoever wants pictures names itself, and only its last wish counts: an aircraft that
changes its livery twice doesn't end up in the first one.

**Settings.** One switch for each aircraft, and for each mod whose weapons or vehicles change, in `tanged123.looks.cfg`. At the first start, what was switched off
in one of the eleven earlier plugins stays off. Where one switch stands for several earlier ones, one of them off is enough. Their settings files are only read, so going back to them loses nothing.

## Adding a look

1. A class in a folder of its own that derives from `Look`. For an aircraft with the game's kind of liveries, `LiveryPaint` does the paint.
2. A line in `Plugin.All()`, and a `BepInDependency` for its mod.
3. A scene in `check/Acts.cs` that shows it the way the game would.

Find the mod's parts with `Find`, which names what is missing. Check that a mesh is the one yours was made for before you change it. Don't use `PatchAll`: Harmony
calls helpers in a patched class that happen to be called `Prepare` or `Cleanup`.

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
- With another folder of plugins, it plays the scenes with those too and compares. That is how this plugin was compared with the eleven: 15 scenes, no difference.

What it can't show is how things look. Unity's own drawing, and how long a frame takes, are only there in the game.
