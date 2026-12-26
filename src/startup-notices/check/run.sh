#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$game"/BepInEx/plugins/com.nikkorap.blueprinter/Blueprinter_*.dll "$work/com.nikkorap.blueprinter.dll" # Its assembly name.
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/StartupNotices.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/StartupNotices.dll" "$work"
cd "$work"
mcs -langversion:latest -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
mcs -langversion:latest -out:check.exe \
  -r:StartupNotices.dll,BepInEx.dll,0Harmony.dll,com.nikkorap.blueprinter.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AssetBundleModule.dll \
  -r:/usr/lib/mono/4.5/Facades/netstandard.dll "$here/Check.cs"
shopt -s nullglob
mono check.exe lib . "$game"/BepInEx/plugins/{Vortex,Chicane,Brawler,Vagrant}HD/*HD.dll "$game"/BepInEx/plugins/Macmillan/C31.HeavyTransport.dll
