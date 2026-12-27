#!/usr/bin/env bash
# Makes a smaller copy of the Ka-50 mod: slim/slim.sh <game folder> <Ka50.dll> <new DLL>
# It needs Mono, and Python with UnityPy, etcpak and Pillow. PYTHON picks another Python.
set -euo pipefail
known=2de7c210
game=$(realpath "$1"); mod=$(realpath "$2"); target=$(realpath -m "$3"); here=$(cd "$(dirname "$0")" && pwd)
python=${PYTHON:-python3}
[[ "$mod" != "$target" ]] || { echo "The new DLL needs its own place" >&2; exit 1; }
[[ $(sha256sum "$mod") == $known* ]] || echo "This isn't version 0.9.2, which this was made for. Look at the result closely." >&2
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/bundles" "$work/pictures"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/Ka50Fixes.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/Ka50Fixes.dll" "$work"
cd "$work"
cp "$game/NuclearOption_Data/Managed/netstandard.dll" .
mcs -langversion:latest -r:Mono.Cecil.dll,Ka50Fixes.dll,netstandard.dll "$here/Slim.cs" -out:slim.exe
mono slim.exe unpack "$mod" bundles
"$python" "$here/bundles.py" export bundles pictures
mono slim.exe shrink pictures
"$python" "$here/bundles.py" import bundles pictures
mono slim.exe pack "$mod" bundles "$target"

mkdir "$work/original" "$work/new"
mono slim.exe unpack "$mod" original
mono slim.exe unpack "$target" new
"$python" "$here/compare.py" original new
ls -l "$mod" "$target"
