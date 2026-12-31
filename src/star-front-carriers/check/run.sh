#!/usr/bin/env bash
# Runs the plugin with the real Star Front, outside the game: check/run.sh <game folder> <StarFront.dll>
# Needs mono, mcs and dotnet. Changes nothing in the game folder.
set -euo pipefail
game=$(realpath "$1"); starfront=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/src"
cp "$here/../"*.cs "$here/../"*.csproj "$work/src"
dotnet build "$work/src" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$game"/BepInEx/core/*.dll "$work/lib"
cp "$work/out/StarFrontCarriers.dll" "$starfront" "$work/lib"
cd "$work"
cp lib/Mono.Cecil.dll .
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -nologo -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
FAKE_COMPONENTS=1 mono stub.exe "$game/NuclearOption_Data/Managed" lib
mcs -nologo -langversion:latest -r:lib/BepInEx.dll,lib/0Harmony.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/StarFrontCarriers.dll \
  -r:lib/netstandard.dll "$here/Check.cs" -out:lib/check.exe
mono lib/check.exe lib/StarFront.dll
