#!/usr/bin/env python3
"""Takes what draw.py needs out of an installed game: its three map pictures and its own missions.

    extract.py <game folder>/NuclearOption_Data <work folder>

Writes maps/*.png and missions/*.json into the work folder. They are the game's own files, so they stay out of this
repository. Needs UnityPy (pip install UnityPy).
"""
import sys
from pathlib import Path

import UnityPy

MAPS = {  # the picture's name in the game -> (the file it is in, its name here)
    "terrain2_map": ("sharedassets2.assets", "heartland"),
    "terrain_naval_map": ("sharedassets7.assets", "ignus"),
    "terrain_inland_map": ("sharedassets8.assets", "inverno"),
}
FOLDERS = ("missions/", "tutorials/", "defaultmission/")  # where the game's resources keep its missions


def main(data, work):
    (work / "maps").mkdir(parents=True, exist_ok=True)
    (work / "missions").mkdir(parents=True, exist_ok=True)
    for texture, (file, name) in MAPS.items():
        for item in UnityPy.load(str(data / file)).objects:
            if item.type.name == "Texture2D" and item.peek_name() == texture:
                item.read().image.convert("L").save(work / "maps" / f"{name}.png")
                print("map", name)

    paths = {}
    for item in UnityPy.load(str(data / "globalgamemanagers")).objects:
        if item.type.name == "ResourceManager":
            paths = {pointer["m_PathID"] for path, pointer in item.read_typetree()["m_Container"] if path.startswith(FOLDERS)}
    for item in UnityPy.load(str(data / "resources.assets")).objects:
        if item.type.name == "TextAsset" and item.path_id in paths:
            mission = item.read()
            (work / "missions" / f"{mission.m_Name}.json").write_text(mission.m_Script, "utf-8")
            print("mission", mission.m_Name)


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]))
