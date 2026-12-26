#!/usr/bin/env bash
# Writes the model as .obj files: model/run.sh <game folder> <folder to write to>. Needs dotnet, mcs and mono.
set -euo pipefail
game=$(realpath "$1"); mkdir -p "$2"; out=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
managed="$game/NuclearOption_Data/Managed"
cp "$managed/UnityEngine.CoreModule.dll" "$managed/UnityEngine.dll" "$managed/netstandard.dll" "$work"
mcs -langversion:latest -out:"$work/export.exe" -r:"$work/UnityEngine.CoreModule.dll" -r:"$work/netstandard.dll" "$here/Export.cs" "$here/../Shape.cs" "$here/../Crate.cs" "$here/../Letters.cs"
MONO_PATH="$work" mono "$work/export.exe" "$out"
