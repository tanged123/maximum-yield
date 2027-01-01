#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game with Better Weather and Dawn: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
managed="$game/NuclearOption_Data/Managed"
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
for mod in BetterWeather DawnVisualPack; do cp "$(find -L "$game/BepInEx/plugins" -name $mod.dll | head -1)" "$work"; done
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/CanopyWater.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/CanopyWater.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
FAKE_COMPONENTS=1 mono stub.exe "$managed" lib
cp "$managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:CanopyWater.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe BetterWeather.dll DawnVisualPack.dll
