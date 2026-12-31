# The pack's tools

These scripts record, install and publish a modpack. The pack itself is in a private repo, because it holds other authors' mods, which
we may not hand out. Our own plugins come from the release [plugins](https://github.com/tanged123/maximum-yield/releases/tag/plugins) here,
and the missions from [`missions/`](../missions/README.md).

| File | What it does |
| --- | --- |
| `start.ps1` | A copy of it is in the pack. It fetches this folder and the missions at the commit that the pack names, and runs one of the scripts. |
| `install.ps1` | Downloads the mods, checks every file and installs them |
| `publish.ps1` | Uploads new mod files from the PC they are installed on, and publishes a version of the pack |
| `record.py` | Records new or changed files from a folder, or only a new version |
| `capture.py` | Records a whole game folder |
| `make_docs.py` | Writes the pack's list of mods with their licences |
| `check.py` | Checks that the pack is whole, and that test switches are off in its settings |
| `common.ps1`, `PackFiles.cs`, `bundle.py` | Shared parts |
| `plugins.txt` | Which plugins may be built into the release here |
| `tests/` | `test_record.py`, `test_check.py`, and `roundtrip.ps1`, which records, publishes and installs a made-up game on Windows |

The Python scripts work on the pack in the current folder.

## What a pack holds

| Path | Contents |
| --- | --- |
| `pack.json` | Edited by hand: each mod with its files, version, source and licence. `"public": true` marks our own plugins. `public.commit` is the commit of this repo whose installer and missions the pack uses. |
| `manifest.json`, `lists/` | Written by the scripts: the zip of each mod and the SHA-256 of every file |
| `overlay/` | Settings. `{{GAME_DIR}}` stands for the game folder. |
| `missions/<name>/` | The `preview.jpg` of every mission, and whole missions that can't be public |

## Release one of our plugins

1. Build it, and put the files in a folder laid out like the game folder, such as `new/BepInEx/plugins/ShipDamage/ShipDamage.dll`.
2. In the pack, raise its version in `pack.json` and run `python <this folder>/record.py --from new`. That writes a zip to `dist/plugins/`.
3. Commit the zip in a folder `builds/` on a new branch `builds/<anything>` of this repo and push it. GitHub checks it, adds it to the
   release and deletes the branch. Don't merge that branch.

A plugin with shapes, paint or code made from another mod isn't in `plugins.txt`. It stays in the pack like any other mod.
