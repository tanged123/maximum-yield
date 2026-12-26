#!/usr/bin/env bash
# Makes the plugin's shapes and paint: model/make.sh <the mod's .nobp file> <work folder> <folder for the plugin's files>
# Needs Python with numpy, scipy, numba, Pillow, etcpak and UnityPy, the font Inter, about 12 GB of memory and four minutes.
set -euo pipefail
mod=$(realpath "$1"); mkdir -p "$2" "$3"; to=$(realpath "$3"); POEING_WORK=$(realpath "$2"); export POEING_WORK
cd "$(dirname "$0")"
shared=$(realpath ../../poeing-looks/model)            # the tools that both plugins use
export PYTHONPATH="$shared:$PWD"
[ -f "$POEING_WORK/mesh.pkl" ] || PYTHONPATH= python3 -I extract.py "$mod" "$POEING_WORK"
python3 shapes.py
python3 "$shared/prep.py" b52 6144
python3 "$shared/paint.py" b52
python3 export.py "$to"
