#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the game's real livery code: check/run.sh <game folder> <folder with the .bin files>
set -euo pipefail
game=$(realpath "$1"); data=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$game"/BepInEx/plugins/com.nikkorap.blueprinter/Blueprinter_*.dll "$work/com.nikkorap.blueprinter.dll" # Its assembly name.
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/J36Looks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/J36Looks.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:J36Looks.dll,BepInEx.dll,0Harmony.dll,com.nikkorap.blueprinter.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$data"
