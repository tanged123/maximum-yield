#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder> [folder for the wave's shape and picture, or ""] [NoNukeAftermath.dll]
set -euo pipefail
game=$(realpath "$1"); dump=${2:+$(realpath "$2")}; here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
[ -z "${3:-}" ] || cp "$3" "$work/NoNukeAftermath.dll"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/Tsunami.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/Tsunami.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
for dll in "$game"/NuclearOption_Data/Managed/*.dll; do [ "$(basename "$dll")" = mscorlib.dll ] || [ -e "lib/$(basename "$dll")" ] || cp "$dll" lib; done
mcs -langversion:latest -out:check.exe -r:Tsunami.dll,BepInEx.dll,0Harmony.dll,lib/Assembly-CSharp.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe $dump
