#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the game's real code: check/run.sh <game folder> <B52Systems.dll> <folder with the shapes and paint>
set -euo pipefail
game=$(realpath "$1"); mod=$(realpath "$2"); files=$(realpath "$3"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp -r "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/B52Looks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/B52Looks.dll" "$files"/*.bin "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
cp "$mod" lib/B52Systems.dll
mcs -langversion:latest -out:check.exe \
  -r:Mono.Cecil.dll,B52Looks.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe
