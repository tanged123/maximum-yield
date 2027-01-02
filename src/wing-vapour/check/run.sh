#!/usr/bin/env bash
# Builds the plugin and runs Check.cs against an installed game with the mods it replaces: check/run.sh <game folder>
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/lib" "$work/mods"
cp "$game"/BepInEx/core/*.dll "$work"
cp "$here/../"*.cs "$here/../"*.csproj "$work"
dotnet build "$work/WingVapour.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/out" "-p:GameDir=$game/"
cp "$work/out/WingVapour.dll" "$work"
for mod in DawnVisualPack Kr67Ngad Fs42 VortexConventional JF17_Compat035 J16_Compat035 Eroge.J36.Runtime Mirage4000 'Eroge_J20A_Weilong_*'; do
  find -L "$game/BepInEx/plugins" -name "$mod.dll" -exec cp {} "$work/mods" \;
done
cd "$work"
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$here/../../startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
mcs -langversion:latest -out:check.exe \
  -r:WingVapour.dll,BepInEx.dll,0Harmony.dll,lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.ParticleSystemModule.dll,lib/Assembly-CSharp.dll \
  -r:lib/netstandard.dll "$here/Check.cs"
MONO_PATH=lib mono check.exe mods lib .
