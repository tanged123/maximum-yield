# Mission maps

Draws the briefing maps that [Mission Pictures](../../src/mission-pictures/README.md) shows. One style for all: the
modpack's missions and the game's own.

```
pip install Pillow UnityPy
python tools/mission-maps/extract.py "<game folder>/NuclearOption_Data" work
```

`extract.py` takes the three map pictures and the game's own missions out of an installed game. They are the game's files,
so they aren't in this repository. Then draw:

```
# a modpack mission
python tools/mission-maps/draw.py --maps work/maps --out out "missions/fleet-duel/Modpack Fleet Duel/Modpack Fleet Duel.json"

# all of the game's own, the plain maps, and one sheet to look them over
python tools/mission-maps/draw.py --maps work/maps --out out --sheet sheet.png --plain work/missions
```

Copy a modpack mission's picture over the `preview.jpg` in its folder, the game's own to
`src/mission-pictures/pictures/missions`, and the plain maps to `src/mission-pictures/pictures/maps`.

`new_maps.py` makes the same kind of picture for the maps of the [New Maps](../../src/new-maps/README.md) plugin.

## A new mission

Units, bases and sides come from the mission's file. Without more, the map shows all of its units. For a better one, add the
mission to `views.py`: which part of the map to show, and arrows for where each side is going. The top of that file
explains every setting.

- Blue is the player's side. Where the player can choose, Boscali is blue and Primeva red.
- Units that a mission spawns later are left out, unless an objective the player can see names them. `surprises` shows them.
- Submarines are drawn as a search area, never where they are.
- "X Co-op as BDF" and "X Co-op as PALA" use the view of X.

The font is Saira Semi Condensed, under the SIL Open Font License (`OFL-Saira.txt`).
