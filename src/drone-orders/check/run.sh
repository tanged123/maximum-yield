#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder> <MercatorStealthPods.dll> [DLLs of other mods, such as the Vortex, or the J-20A and the plugins packed inside it]
set -euo pipefail
game=$(realpath "$1"); mod=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); shift 2; mkdir "$work/others"; for other in "$@"; do cp "$other" "$work/others"; done; cp "$here/../../../units/aircraft.toml" "$work"; trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$mod" "$work/MercatorStealthPods.dll"
cp "$(find "$game/BepInEx/plugins" -iname 'Blueprinter*.dll' | head -1)" "$work/com.nikkorap.blueprinter.dll" # other mods look it up by its own name, which its file does not have
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/DroneOrders.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/DroneOrders.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:DroneOrders.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.InputLegacyModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe lib .
