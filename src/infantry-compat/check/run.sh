#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the real mods: check/run.sh <game folder> <NOInfantry.dll> <the Aigaion's DLL>
set -euo pipefail
game=$(realpath "$1"); infantry=$(realpath "$2"); fleet=$(realpath "$3"); here=$(cd "$(dirname "$0")" && pwd)
managed="$game/NuclearOption_Data/Managed"
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir -p "$work/lib" "$work/game/BepInEx/config"
cp "$game"/BepInEx/core/*.dll "$work/lib"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
cp "$here/../leo.no.infantry.cfg" "$work/game/BepInEx/config"
dotnet build "$work/InfantryCompat.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/InfantryCompat.dll" "$infantry" "$work/lib"
cp "$fleet" "$work/lib/Fleet.dll"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:lib/Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:lib/stub.exe
mono lib/stub.exe "$managed" lib
cp "$managed/netstandard.dll" lib
mcs -langversion:latest -out:lib/check.exe -r:lib/BepInEx.dll,lib/0Harmony.dll,lib/netstandard.dll \
  -r:lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll "$here/Check.cs"
# Each in its own process, as patches stay for good.
mono lib/check.exe "$work" without
mono lib/check.exe "$work" with
