#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against the real pack: check/run.sh <game folder> <ErogeWeaponPack DLL> <folder with the weapons' files>
set -euo pipefail
game=$(realpath "$1"); pack=$(realpath "$2"); weapons=$(realpath "$3"); here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/ErogeWeaponLooks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/ErogeWeaponLooks.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe -r:ErogeWeaponLooks.dll,BepInEx.dll,0Harmony.dll \
  -r:lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$pack" "$weapons"
