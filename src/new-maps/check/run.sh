#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder> [NoNukeAftermath.dll]
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
[ -z "${2:-}" ] || cp "$2" "$work/NoNukeAftermath.dll"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$here/../"*.txt "$work"
cp -r "$here/../boscali" "$work"
dotnet build "$work/NewMaps.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/NewMaps.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
cp -n "$game"/NuclearOption_Data/Managed/System.{Data,Runtime.Serialization,Xml,Xml.Linq,Numerics}.dll lib  # reading JSON asks for them
mcs -langversion:latest -out:check.exe -r:NewMaps.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$here/../data" lib .
