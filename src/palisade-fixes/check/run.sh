#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against the game: DATA=<folder of Exhaust.shapes and Exhaust.paint> check/run.sh <game folder> <NOAirborneCarrier.dll>,
# with the mod's Palisade.airframe beside the DLL
set -euo pipefail
data=$(realpath "$DATA")
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
shift; airframe=$(dirname "$(realpath "$1")")/Palisade.airframe; mkdir "$work/others" "$work/lib"; for other in "$@"; do cp "$other" "$work/others"; done
cp "$game"/BepInEx/core/*.dll "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/PalisadeFixes.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/PalisadeFixes.dll" "$work"
head -c 4000000 "$airframe" | grep -aoE '"[A-Z]+(\.[A-Z0-9]+)*"' | tr -d '"' | sort -u > "$work/sections.txt"
cd "$work"; cp "$data"/Exhaust.* .
head -c 4000000 "$airframe" | grep -aoE '"name": ?"[^"]*"' | sort -u > names.txt
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:PalisadeFixes.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe lib others .
