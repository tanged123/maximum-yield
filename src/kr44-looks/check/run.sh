#!/usr/bin/env bash
# Builds the plugin and runs Check.cs on the mod's real code: check/run.sh <game folder> <Phantasm.KR44.dll> <folder with the .bin files>
set -euo pipefail
game=$(realpath "$1"); mod=$(realpath "$2"); data=$(realpath "$3"); here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/src"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work/src"
dotnet build "$work/src/Kr44Looks.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/" "-p:Shared=$here/../../shared/"
cp "$work/out/Kr44Looks.dll" "$mod" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
unity=lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/netstandard.dll
mcs -langversion:latest -t:library -r:$unity "$here/FakeUnity.cs" -out:FakeUnity.dll
mcs -langversion:latest -r:Mono.Cecil.dll "$here/Redirect.cs" -out:redirect.exe
mono redirect.exe lib
mcs -langversion:latest -r:$unity,Kr44Looks.dll,FakeUnity.dll,BepInEx.dll,0Harmony.dll,lib/Assembly-CSharp.dll "$here/Check.cs" -out:check.exe
MONO_PATH=lib:. mono check.exe "$(basename "$mod")" "$data"
