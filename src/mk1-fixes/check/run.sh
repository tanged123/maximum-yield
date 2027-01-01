#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder> <Mk.1 mod DLL> [folder with shapes.bin and the pictures]
set -euo pipefail
game=$(realpath "$1"); mod=$(realpath "$2"); files=${3:+$(realpath "$3")}; here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/mod"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/Mk1Fixes.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/" "-p:Peregrine=$here/../../peregrine/"
cp "$work/out/Mk1Fixes.dll" "$work"
cp -r "$here/../patcher" "$work/patcher"
dotnet build "$work/patcher/Mk1Patcher.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/Mk1Patcher.dll" "$work"
ln -s "$mod" "$work/mod/PWMk1.dll"
find -L "$game/BepInEx/plugins" -iname '*blueprinter*.dll' -exec cp {} "$work/lib/com.nikkorap.blueprinter.dll" \; -quit
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:Mk1Fixes.dll,Mk1Patcher.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AudioModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe mod lib . $files
