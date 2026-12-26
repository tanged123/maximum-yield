#!/usr/bin/env bash
# Usage: check/run.sh <game folder> [folder with the .tank files] [work folder]. Needs mono, mcs and dotnet. Changes nothing in the game folder.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
game=$(realpath "$1"); data=$(realpath "${2:-$here/../data}"); work=${3:-$(mktemp -d)}
mkdir -p "$work/lib"; cd "$work"
cp "$game"/BepInEx/core/*.dll lib/
cp "$game/BepInEx/core/Mono.Cecil.dll" .
mcs -nologo -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mono stub.exe "$game/NuclearOption_Data/Managed" lib
dotnet build "$here/.." -c Release "-p:GameDir=$game/" "-p:DataDir=$data/" -o "$work/plugin" -v q -nologo -clp:ErrorsOnly
rm -rf "$here/../bin" "$here/../obj"
cp plugin/TankPack.dll lib/
mcs -nologo -langversion:latest -r:lib/0Harmony.dll,lib/Assembly-CSharp.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/TankPack.dll,lib/Mirage.dll,lib/BepInEx.dll,lib/netstandard.dll "$here/Check.cs" -out:lib/check.exe
mono lib/check.exe plugin
