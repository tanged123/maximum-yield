#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/game/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$game"/BepInEx/plugins/com.nikkorap.blueprinter/*.dll "$work"
cp -r "$here/../../"*.cs "$here/../../"*.csproj "$here/../../family" "$here/../../look" "$work"
dotnet build "$work/Mantis.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/Mantis.dll" "$work"
cp "$work"/Blueprinter_*.dll "$work/com.nikkorap.blueprinter.dll" # looked up by its own name, which its file does not have
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:Mantis.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
cat "$here/../../"*.cs "$here/../../family/"*.cs "$here/../../look/"*.cs > all.txt
MONO_PATH=lib mono check.exe all.txt lib .
