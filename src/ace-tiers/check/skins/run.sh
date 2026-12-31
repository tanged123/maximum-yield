#!/usr/bin/env bash
# Paints stand-ins of the jets that need help outside the game: check/skins/run.sh <game folder>
# Unity is the stand-in of the Looks check. Needs mono, mcs and dotnet, and changes nothing in the game folder.
set -euo pipefail
game=$(realpath "$1"); here=$(cd "$(dirname "$0")" && pwd); src=$(realpath "$here/../../..")
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
dotnet build "$here/../.." -c Release -v q -nologo -clp:ErrorsOnly -o "$work/built" "-p:GameDir=$game/"
rm -rf "$here/../../bin" "$here/../../obj"
cd "$work"; mkdir lib; cp "$game"/BepInEx/core/*.dll .; cp built/AceTiers.dll .
mcs -langversion:latest -nowarn:0168 -r:Mono.Cecil.dll "$src/startup-check/Stub.cs" -out:stub.exe
mono stub.exe "$game/NuclearOption_Data/Managed" lib
cp "$game/NuclearOption_Data/Managed/netstandard.dll" lib
unity=lib/UnityEngine.dll,lib/UnityEngine.CoreModule.dll,lib/UnityEngine.AssetBundleModule.dll,lib/UnityEngine.ImageConversionModule.dll,lib/netstandard.dll
sed 's/public static class Engine/public static partial class Engine/' "$src/looks/check/Engine.cs" > Engine.cs
mcs -langversion:latest -t:library -r:$unity Engine.cs "$here/Blocks.cs" -out:Engine.dll
mcs -langversion:latest -r:Mono.Cecil.dll "$src/looks/check/Redirect.cs" -out:redirect.exe
mono redirect.exe lib
mcs -langversion:latest -r:$unity,lib/Assembly-CSharp.dll,lib/Mirage.dll,BepInEx.dll,0Harmony.dll,Engine.dll,AceTiers.dll "$here/Check.cs" -out:check.exe
MONO_PATH=lib:. timeout 100 mono check.exe
