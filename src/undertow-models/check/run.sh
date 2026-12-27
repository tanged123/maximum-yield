#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against the real mod: check/run.sh <game folder> <Undertow.Core.dll> <folder with stores/, aircraft/ and boats/> <Undertow's models folder>
set -euo pipefail
game=$(realpath "$1"); undertow=$(realpath "$2"); models=$(realpath "$3"); theirs=$(realpath "$4"); here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$here/../"*.cs "$here/../"*.csproj "$here/../small.bin" "$work"
dotnet build "$work/UndertowModels.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/UndertowModels.dll" "$undertow" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe -r:UndertowModels.dll,BepInEx.dll,0Harmony.dll \
  -r:lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/netstandard.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$models" "$theirs" lib .
