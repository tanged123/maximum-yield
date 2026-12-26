#!/usr/bin/env bash
# Builds the plugin and runs Patches.cs against an installed game: check/patches/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/src"
cp "$game"/BepInEx/core/*.dll "$game/BepInEx/plugins/Macmillan-Jets/F15EX.MTD.dll" "$work"
cp "$here"/../../*.cs "$here"/../../*.csproj "$work/src"
dotnet build "$work/src/F15Eagle.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/F15Eagle.dll" "$work"
cd "$work"
mcs -langversion:latest -r:Mono.Cecil.dll "$here/../../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
mcs -langversion:latest -out:patches.exe \
  -r:F15Eagle.dll,F15EX.MTD.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:/usr/lib/mono/4.5/Facades/netstandard.dll "$here/Patches.cs"
mono patches.exe lib .
