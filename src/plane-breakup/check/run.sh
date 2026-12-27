#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the real mod and the game's code: check/run.sh <game folder> [folder with the pieces]
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
mod=$(find -L "$game/BepInEx/plugins" -name 'Su-35S_*.dll' -print -quit)
[ -n "$mod" ] || { echo "The Su-35S is not in $game"; exit 1; }
thunder=$(find -L "$game/BepInEx/plugins" -name 'JF17_Compat035.dll' -print -quit)
[ -n "$thunder" ] || { echo "The JF-17 is not in $game"; exit 1; }
holes=()
for name in MiG29Instruments MiG29SMTInstruments; do
  file=$(find -L "$game/BepInEx/plugins" -name "$name.dll" -print -quit)
  [ -n "$file" ] || { echo "$name.dll is not in $game"; exit 1; }
  holes+=("$file")
done
cp "$game"/BepInEx/core/*.dll "$work"
cp -r "$here/../"*.cs "$here/../"*.csproj "$work"
cp -r "${2:-$here/../data}" "$work/data"
dotnet build "$work/PlaneBreakup.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/PlaneBreakup.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:PlaneBreakup.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$mod" "$thunder" "${holes[@]}"
