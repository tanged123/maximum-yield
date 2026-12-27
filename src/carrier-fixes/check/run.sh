#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
core="$game/BepInEx/core"
mkdir "$work/lib"
cp "$core"/*.dll "$work"
cp -r "$here/../"*.cs "$here/../"*.csproj "$work" && dotnet build "$work/CarrierFixes.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/CarrierFixes.dll" "$work"
cd "$work"
mcs -langversion:latest -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:CarrierFixes.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe lib . "$game"/BepInEx/plugins/com.nikkorap.blueprinter/addons/aryx.fs41/Aryx_FS-41*.dll "$game"/BepInEx/plugins/F35A/F35A.Vector.dll "$game"/BepInEx/plugins/ErogeJ20B/Eroge_J20?_Weilong_*.dll "$game"/BepInEx/plugins/ErogeNavalCollection/*.dll
