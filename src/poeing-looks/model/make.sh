#!/usr/bin/env bash
# Makes the plugin's models and paint: model/make.sh <PoeingPack.dll> <work folder> <folder for the plugin's files> [planes]
# Needs Python with numpy, scipy, numba, Pillow, etcpak and dnfile, the font Inter, about 12 GB of memory and six minutes.
set -euo pipefail
dll=$(realpath "$1"); mkdir -p "$2" "$3"; to=$(realpath "$3"); export POEING_WORK=$(realpath "$2")
cd "$(dirname "$0")"
[ -f "$POEING_WORK/shape.bin" ] || python3 -I extract.py "$dll" "$POEING_WORK"
for plane in ${4:-e9 p5 yal}; do
  size=8192; [ "$plane" = p5 ] && size=6144
  python3 geo.py "$plane"
  [ "$plane" = e9 ] || python3 atlas.py "$plane"             # the E-9 keeps the places on its sheet
  python3 prep.py "$plane" "$size"
  python3 paint.py "$plane"
  python3 export.py "$plane" "$to"
done
