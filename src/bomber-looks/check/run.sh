#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the game's real code: check/run.sh <game folder> <folder of the .bin files>
# The game folder must hold the B-1B's mod in BepInEx/plugins/Macmillan-Jets.
set -euo pipefail
game=$(realpath "$1"); data=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/BomberLooks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/BomberLooks.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:BomberLooks.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$data" "$game/BepInEx/plugins/Macmillan-Jets/B1B.Lancer.dll"
