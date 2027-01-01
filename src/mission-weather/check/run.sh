#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the real weather mods: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/mod"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/MissionWeather.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/MissionWeather.dll" "$work"
ln -s "$game/BepInEx/plugins/UnifiedEffects.dll" "$work/mod/UnifiedEffects.dll"
ln -s "$game/BepInEx/plugins/DawnVisualPack/DawnVisualPack.dll" "$work/mod/DawnVisualPack.dll"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:MissionWeather.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/netstandard.dll \
  "$here"/*.cs
MONO_PATH=lib mono check.exe mod lib .
