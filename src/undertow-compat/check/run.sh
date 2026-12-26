#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder> <Undertow.Core.dll> <Submarine Pack DLL> <NuclearOcean.dll>
set -euo pipefail
game=$(realpath "$1"); undertow=$(realpath "$2"); pack=$(realpath "$3"); ocean=$(realpath "$4"); here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/UndertowCompat.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" \
  "-p:GameDir=$game/" "-p:Undertow=$undertow" "-p:SubmarinePack=$pack"
cp "$work/out/UndertowCompat.dll" "$undertow" "$work"
# Assemblies are found by their name, which is not the pack's file name.
name=$(monodis --assembly "$pack" | sed -n 's/^Name: *//p')
cp "$pack" "$work/$name.dll"
ln -s "$ocean" "$work/NuclearOcean.dll"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe "-r:UndertowCompat.dll,Undertow.Core.dll,$name.dll,BepInEx.dll,0Harmony.dll" \
  -r:lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe lib .
