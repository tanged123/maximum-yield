#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
managed="$game/NuclearOption_Data/Managed"
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/LegacyModCompat.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/LegacyModCompat.dll" "$work"
cp "$game"/BepInEx/plugins/com.nikkorap.blueprinter/Blueprinter_2.2.2.dll "$work/com.nikkorap.blueprinter.dll"
cp "$game"/BepInEx/plugins/ColdWarNavalPack/ColdWarNavalPack.dll "$work"
cp "$game"/BepInEx/plugins/JF17/JF17_Compat035.dll "$work"
cp "$game"/BepInEx/plugins/ErogeJ20B/Eroge_J20A_Weilong_*.dll "$work/J20.dll"
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
FAKE_COMPONENTS=1 mono stub.exe "$managed" lib
cp "$managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:LegacyModCompat.dll,com.nikkorap.blueprinter.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.PhysicsModule.dll,lib/UnityEngine.AudioModule.dll,lib/Assembly-CSharp.dll,lib/Mirage.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe "$game/NuclearOption_Data/resources.assets"
