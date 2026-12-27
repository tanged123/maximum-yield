#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against the real Blueprinter: check/run.sh <game folder> <Blueprinter DLL> <folder with the .looks files> <folder with the Macmillan DLLs>
set -euo pipefail
game=$(realpath "$1"); blueprinter=$(realpath "$2"); looks=$(realpath "$3"); superplanes=$(realpath "$4"); here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/ModelLooks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/ModelLooks.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe -r:ModelLooks.dll,BepInEx.dll,0Harmony.dll \
  -r:lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$blueprinter" "$looks" "$superplanes"
