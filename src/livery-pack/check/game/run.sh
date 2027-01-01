#!/usr/bin/env bash
# Puts our liveries on a KR-44 outside the game, with the mod's own paint code: check/game/run.sh <game folder> <Phantasm.KR44.dll>
# Unity is the stand-in of the Looks check. Needs mono, mcs and dotnet, and changes nothing in the game folder.
set -euo pipefail
game=$(realpath "$1"); mod=$(realpath "$2"); here=$(cd "$(dirname "$0")" && pwd); src=$(realpath "$here/../../..")
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/src"; cp "$here/../../"*.cs "$here/../../"*.csproj "$here/../../"*.txt "$work/src"
dotnet build "$work/src/LiveryPack.csproj" -c Release -v q --nologo -clp:ErrorsOnly -o "$work/built" "-p:GameDir=$game/"
cd "$work"; mkdir lib; cp "$game"/BepInEx/core/*.dll .; cp built/LiveryPack.dll .; cp "$mod" Phantasm.KR44.dll
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$src/startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
unity=lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AssetBundleModule.dll,lib/UnityEngine.ImageConversionModule.dll,lib/netstandard.dll
mcs -langversion:latest -t:library -r:$unity "$src/looks/check/Engine.cs" -out:Engine.dll
mcs -langversion:latest -r:Mono.Cecil.dll "$src/looks/check/Redirect.cs" -out:redirect.exe
mono redirect.exe lib
mcs -langversion:latest -r:$unity,lib/Assembly-CSharp.dll,lib/Mirage.dll,lib/Unity.Addressables.dll,lib/Unity.ResourceManager.dll,BepInEx.dll,0Harmony.dll,Engine.dll,LiveryPack.dll,Phantasm.KR44.dll "$here/Check.cs" -out:check.exe
MONO_PATH=lib:. timeout 100 mono check.exe
