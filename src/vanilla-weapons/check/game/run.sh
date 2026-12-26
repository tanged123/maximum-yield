#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game with the changed mods: check/game/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../../"*.cs "$here/../../"*.csproj "$work"
dotnet build "$work/VanillaWeapons.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/VanillaWeapons.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:VanillaWeapons.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll \
  -r:lib/netstandard.dll,lib/Mirage.dll "$here/Check.cs"
mapfile -t mods < <(find -L "$game/BepInEx/plugins" -name "MiG29*Instruments.dll" -o -name "ErogeWeaponPack*.dll" -o -name "Su-35S*.dll")
MONO_PATH=lib mono check.exe lib . "${mods[@]}"
