#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
naval=$(find -L "$game/BepInEx/plugins" -name 'ErogeNavalCollection*.dll' -print -quit)
[ -n "$naval" ] || { echo "The Eroge Naval Collection is not in $game"; exit 1; }
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/ShipDamage.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/ShipDamage.dll" "$work"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
mcs -langversion:latest -out:check.exe \
  -r:ShipDamage.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:/usr/lib/mono/4.5/Facades/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$naval" lib .
